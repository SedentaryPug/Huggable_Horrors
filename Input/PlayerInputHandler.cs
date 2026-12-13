using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorrorFPS
{
    /// <summary>
    /// Única ponte entre o PlayerInput (um por jogador local) e o gameplay.
    /// Nenhum outro script lê InputAction diretamente: tudo passa por aqui, então
    /// pausar, travar controles (escada, cutscene) ou trocar de esquema fica num lugar só.
    /// </summary>
    [RequireComponent(typeof(PlayerInput))]
    [DefaultExecutionOrder(-100)]
    [AddComponentMenu("Huggable Horrors/Input/Player Input Handler")]
    public class PlayerInputHandler : MonoBehaviour
    {
        PlayerInput playerInput;
        InputActionAsset asset;
        InputActionMap map;
        InputAction moveAction, lookAction, jumpAction, sprintAction, crouchAction;
        InputAction interactAction, grabAction, pauseAction;
        bool initialized;
        bool crouchToggled;
        bool sprintToggled, sprintMoved;

        public event Action ControlsChanged;
        public event Action<PlayerInputHandler> DeviceLost;
        public event Action<PlayerInputHandler> DeviceRegained;

        /// <summary>Quando false, todo input de gameplay retorna zero (menu de pausa, cutscene...). Pause continua funcionando.</summary>
        public bool GameplayEnabled { get; set; } = true;

        /// <summary>
        /// Trava independente da pausa (cutscene, tela de loading). A pausa mexe em GameplayEnabled; quem usa esta trava
        /// (via PlayerContext.AddControlLock) não é destravado por engano quando o jogo é despausado.
        /// </summary>
        public bool ExternallyLocked { get; set; }

        public PlayerInput PlayerInput { get { EnsureInit(); return playerInput; } }
        public InputActionAsset Asset { get { EnsureInit(); return asset; } }
        public int PlayerIndex { get { EnsureInit(); return playerInput != null ? playerInput.playerIndex : 0; } }
        public string CurrentScheme { get { EnsureInit(); return playerInput != null ? playerInput.currentControlScheme : null; } }
        public bool IsGamepad { get { return CurrentScheme == InputNames.SchemeGamepad; } }

        bool Active { get { return EnsureInit() && GameplayEnabled && !ExternallyLocked; } }

        /// <summary>Falso com o gameplay desligado ou travado (pausa, menu, cutscene): os botões "soltos" assim não contam.</summary>
        public bool IsActive { get { return Active; } }

        bool EnsureInit()
        {
            if (initialized) return map != null;
            initialized = true;

            playerInput = GetComponent<PlayerInput>();
            asset = playerInput != null ? playerInput.actions : null;
            if (asset == null)
            {
                Debug.LogError("[HorrorFPS] O PlayerInput deste jogador está sem InputActionAsset (HorrorControls).", this);
                return false;
            }

            InputBindingStore.Reload(asset);
            map = asset.FindActionMap(InputNames.MapGameplay, true);
            moveAction = map.FindAction(InputNames.Move, true);
            lookAction = map.FindAction(InputNames.Look, true);
            jumpAction = map.FindAction(InputNames.Jump, true);
            sprintAction = map.FindAction(InputNames.Sprint, true);
            crouchAction = map.FindAction(InputNames.Crouch, true);
            interactAction = map.FindAction(InputNames.Interact, true);
            grabAction = map.FindAction(InputNames.Grab, true);
            pauseAction = map.FindAction(InputNames.Pause, true);
            if (!map.enabled) map.Enable();

            playerInput.onControlsChanged += HandleControlsChanged;
            playerInput.onDeviceLost += HandleDeviceLost;
            playerInput.onDeviceRegained += HandleDeviceRegained;
            InputBindingStore.Changed += HandleStoreChanged;
            return true;
        }

        void Start() { EnsureInit(); }

        void OnDestroy()
        {
            if (!initialized) return;
            InputBindingStore.Changed -= HandleStoreChanged;
            if (playerInput != null)
            {
                playerInput.onControlsChanged -= HandleControlsChanged;
                playerInput.onDeviceLost -= HandleDeviceLost;
                playerInput.onDeviceRegained -= HandleDeviceRegained;
            }
        }

        void Update()
        {
            if (!EnsureInit()) return;
            if (GameplayEnabled && !ExternallyLocked && GameSettings.CrouchMode == HoldMode.Toggle && crouchAction.WasPressedThisFrame())
                crouchToggled = !crouchToggled;

            // correr em modo "alternar": aperta uma vez; para de correr quando para de andar para a frente
            if (GameplayEnabled && !ExternallyLocked && GameSettings.SprintMode == HoldMode.Toggle)
            {
                if (sprintAction.WasPressedThisFrame()) sprintToggled = !sprintToggled;
                if (moveAction.ReadValue<Vector2>().y > 0.1f) sprintMoved = true;
                else if (sprintMoved) { sprintToggled = false; sprintMoved = false; }
                if (!sprintToggled) sprintMoved = false;
            }
            else { sprintToggled = false; sprintMoved = false; }

            if (grabSide != HandSide.None && !grabAction.IsPressed() && grabSideFrame != Time.frameCount) grabSide = HandSide.None;
        }

        void HandleControlsChanged(PlayerInput _) { ControlsChanged?.Invoke(); }
        void HandleDeviceLost(PlayerInput _) { DeviceLost?.Invoke(this); }
        void HandleDeviceRegained(PlayerInput _) { DeviceRegained?.Invoke(this); }

        void HandleStoreChanged()
        {
            if (asset != null) InputBindingStore.Reload(asset);
            ControlsChanged?.Invoke();
        }

        // ------------------------------------------------------------------ gameplay

        public Vector2 MoveInput { get { return Active ? moveAction.ReadValue<Vector2>() : Vector2.zero; } }

        /// <summary>Rotação de câmera deste frame, em graus (x = yaw, y = pitch). Já aplica sensibilidade e inversão.</summary>
        public Vector2 LookDelta
        {
            get
            {
                if (!Active || lookLocks.Count > 0) return Vector2.zero;
                Vector2 raw = lookAction.ReadValue<Vector2>();
                float pessoal = PerfilDeJogador.Sensibilidade(PlayerIndex);
                Vector2 d = IsGamepad
                    ? raw * (GameSettings.GamepadSensitivity * pessoal * Time.unscaledDeltaTime)
                    : raw * (GameSettings.MouseSensitivity * pessoal);
                if (PerfilDeJogador.InverteY(PlayerIndex)) d.y = -d.y;
                return d;
            }
        }

        // ------------------------------------------------------------------ travas parciais (roda de itens / Switch mode)
        readonly System.Collections.Generic.HashSet<object> lookLocks = new System.Collections.Generic.HashSet<object>();
        readonly System.Collections.Generic.HashSet<object> jumpLocks = new System.Collections.Generic.HashSet<object>();
        int jumpBlockedFrame = -1;

        /// <summary>Trava só a câmera (o resto, andar e correr, continua). Quem trava destrava com a mesma chave.</summary>
        public void SetLookLocked(object key, bool locked)
        {
            if (key == null) return;
            if (locked) lookLocks.Add(key); else lookLocks.Remove(key);
        }

        /// <summary>Segura o botão de pular (A vira "confirmar" dentro da roda). Quem trava destrava com a mesma chave.</summary>
        public void SetJumpBlocked(object key, bool blocked)
        {
            if (key == null) return;
            if (blocked) jumpLocks.Add(key); else { jumpLocks.Remove(key); jumpBlockedFrame = Time.frameCount; }
        }

        public bool LookLocked { get { return lookLocks.Count > 0; } }

        /// <summary>Hora do aperto: o botão de agachar foi apertado neste quadro (a roda fecha e o agachar acontece).</summary>
        public bool CrouchPressed { get { return Active && crouchAction.WasPressedThisFrame(); } }

        public bool JumpPressed { get { return Active && jumpLocks.Count == 0 && Time.frameCount != jumpBlockedFrame && jumpAction.WasPressedThisFrame(); } }
        public bool SprintHeld { get { return Active && (GameSettings.SprintMode == HoldMode.Toggle ? sprintToggled : sprintAction.IsPressed()); } }
        public bool InteractPressed { get { return Active && interactAction.WasPressedThisFrame(); } }

        // ------------------------------------------------------------------ agarrar: só com a MÃO VAZIA, e o botão é o daquela mão
        // Esquerdo do mouse / LT = mão esquerda; direito do mouse / RT = mão direita. A mão tem que estar vazia.
        HandSide grabSide = HandSide.None;
        int grabSideFrame = -1;
        InventoryOwner grabOwner;

        InventoryOwner GrabOwner
        {
            get
            {
                if (grabOwner == null) grabOwner = PlayerRef.Find<InventoryOwner>(this);
                return grabOwner;
            }
        }

        /// <summary>A mão está vazia (pode agarrar)? Sem inventário no jogador, toda mão conta como vazia.</summary>
        public bool HandIsFree(HandSide side)
        {
            InventoryOwner o = GrabOwner;
            return side != HandSide.None && (o == null || o.GetHandItem(side) == null);
        }

        /// <summary>Alguma mão vazia: dá para agarrar (a dica do objeto aparece).</summary>
        public bool AnyHandFree { get { return HandIsFree(HandSide.Left) || HandIsFree(HandSide.Right); } }

        /// <summary>Texto do botão de agarrar agora ("LT", "RT", "LT / RT", "Botão esquerdo"...), segundo as mãos livres.</summary>
        public string GrabHint
        {
            get
            {
                bool l = HandIsFree(HandSide.Left), r = HandIsFree(HandSide.Right);
                if (IsGamepad) return l && r ? "LT / RT" : (l ? "LT" : "RT");
                return l && r ? "Botão esquerdo / direito" : (l ? "Botão esquerdo" : "Botão direito");
            }
        }

        /// <summary>A mão que está agarrando (a do botão apertado). None = não está agarrando.</summary>
        public HandSide GrabSide { get { return grabSide; } }

        static HandSide SideOfControl(InputControl c)
        {
            if (c == null) return HandSide.None;
            string path = c.path;
            if (path.EndsWith("leftTrigger") || path.EndsWith("leftButton")) return HandSide.Left;
            if (path.EndsWith("rightTrigger") || path.EndsWith("rightButton")) return HandSide.Right;
            return HandSide.None;
        }

        public bool GrabPressed
        {
            get
            {
                if (!Active || !grabAction.WasPressedThisFrame()) return false;
                HandSide side = SideOfControl(grabAction.activeControl);
                if (side == HandSide.None) side = HandSide.Right;
                if (!HandIsFree(side))
                {
                    // o botão apertado é de uma mão ocupada (o item usa o botão): tenta a outra, se ela estiver livre e o botão dela também desceu
                    return false;
                }
                grabSide = side;
                grabSideFrame = Time.frameCount;
                return true;
            }
        }

        public bool GrabHeld { get { return Active && grabSide != HandSide.None && grabAction.IsPressed() && HandIsFree(grabSide); } }
        public bool GrabReleased { get { return Active && grabAction.WasReleasedThisFrame(); } }

        public bool CrouchHeld
        {
            get
            {
                if (!Active) return false;
                return GameSettings.CrouchMode == HoldMode.Toggle ? crouchToggled : crouchAction.IsPressed();
            }
        }

        public void ResetCrouchToggle() { crouchToggled = false; }

        /// <summary>Pause funciona mesmo com GameplayEnabled = false (é assim que o dono do menu retoma o jogo).</summary>
        public bool PausePressed { get { return EnsureInit() && pauseAction.WasPressedThisFrame(); } }

        // ------------------------------------------------------------------ acesso genérico (usado pelo Interactor)

        public InputAction GetAction(string actionName)
        {
            return EnsureInit() ? map.FindAction(actionName, false) : null;
        }

        public bool WasPressed(string actionName)
        {
            if (actionName == InputNames.Grab) return GrabPressed;      // agarrar só vale com a mão vazia (e guarda qual mão)
            InputAction a = GetAction(actionName);
            return a != null && GameplayEnabled && !ExternallyLocked && a.WasPressedThisFrame();
        }

        public bool IsHeld(string actionName)
        {
            if (actionName == InputNames.Grab) return GrabHeld;
            InputAction a = GetAction(actionName);
            return a != null && GameplayEnabled && !ExternallyLocked && a.IsPressed();
        }

        /// <summary>Lê o botão mesmo com o gameplay travado (ex.: segurar para pular a cutscene).</summary>
        public bool IsHeldIgnoringLock(string actionName)
        {
            InputAction a = GetAction(actionName);
            return a != null && a.IsPressed();
        }
    }
}
