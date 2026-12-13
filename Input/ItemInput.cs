using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace HorrorFPS
{
    /// <summary>
    /// Entrada do inventário/atalhos/inspeção para UM jogador. As ações são criadas por código e ficam presas aos
    /// dispositivos desse jogador (os mesmos do PlayerInput dele), então 4 jogadores usam seus inventários ao mesmo tempo.
    ///
    /// Observação: o framework base manda ler tudo pelo PlayerInputHandler. Como o código dele não estava acessível ao criar
    /// estes módulos, as ações novas ficam AQUI (arquivo único, fácil de migrar). Elas ainda não aparecem no painel de
    /// remapeamento; para mudar uma tecla, edite os caminhos em Build().
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Input/Item Input")]
    [PlayerModule("Entrada", 5)]
    public class ItemInput : MonoBehaviour
    {
        InputActionAsset asset;
        InputActionMap map;
        PlayerInput playerInput;
        float nextSync;

        public InputAction Toggle { get; private set; }       // abrir/fechar inventário na ÚLTIMA aba usada (Tab / Y)
        public InputAction ToggleBag { get; private set; }    // abrir/fechar inventário na MOCHILA (I)
        public InputAction CursorDelta { get; private set; }  // mouse: movimento do cursor virtual
        public InputAction Stick { get; private set; }        // analógico esquerdo: cursor virtual
        public InputAction RightStick { get; private set; }   // analógico direito: girar/zoom na inspeção, rolar listas
        public InputAction Select { get; private set; }       // pegar / soltar
        public InputAction Secondary { get; private set; }    // menu do item
        public InputAction MenuPick { get; private set; }     // com o menu do item aberto: escolhe a opção em foco (E / X)
        public InputAction Rotate { get; private set; }       // girar o item na mão no sentido horário (R / RB)
        public InputAction RotateBack { get; private set; }   // girar o item na mão no sentido anti-horário (Q / LB)
        public InputAction Cancel { get; private set; }       // voltar / soltar na origem
        public InputAction Drop { get; private set; }         // jogar fora o item sob o cursor
        public InputAction Inspect { get; private set; }      // inspecionar o item sob o cursor
        public InputAction Organize { get; private set; }     // organizar a grade sob o cursor (junta pilhas e reempacota)
        public InputAction NavUp { get; private set; }        // mover o cursor uma célula (setas/WASD/D-pad): permite usar só teclado ou só D-pad
        public InputAction NavDown { get; private set; }
        public InputAction NavLeft { get; private set; }
        public InputAction NavRight { get; private set; }
        public InputAction UseEquipped { get; private set; }  // qualquer botão de mão (esquerdo ou direito): aciona a ação principal de itens sem comportamento próprio
        public InputAction UseLeft { get; private set; }      // mão esquerda: botão esquerdo do mouse / LT (atirar, golpear com o item da mão esquerda)
        public InputAction UseRight { get; private set; }     // mão direita: botão direito do mouse / RT
        public InputAction TwoHand { get; private set; }      // G: item nas duas mãos (com um item em cada mão: toque = o da direita; segurar = o da esquerda)
        public InputAction Aim { get; private set; }          // arma de fogo nas duas mãos: SEGURAR para focar (botão direito do mouse / LT)
        public InputAction Fire { get; private set; }         // arma de fogo nas duas mãos: atirar (botão esquerdo do mouse / RT)
        public InputAction DropEquipped { get; private set; } // Q / D-pad cima: larga o item equipado no chão (com itens nas duas mãos, pergunta qual: clique esquerdo/direito)
        public InputAction SwitchStyle { get; private set; }  // V: troca o jeito de usar o item da mão (espingarda <-> coronhada). No controle: segurar D-pad baixo (Reload)
        public InputAction Scroll { get; private set; }       // roda do mouse
        public InputAction HotbarPrev { get; private set; }
        public InputAction HotbarNext { get; private set; }
        public InputAction HotbarUse { get; private set; }
        public InputAction[] HotbarKeys { get; private set; }
        public InputAction Reload { get; private set; }       // recarregar a arma equipada
        public InputAction TabPrev { get; private set; }      // aba anterior do inventário
        public InputAction TabNext { get; private set; }      // próxima aba do inventário
        public InputAction HoldBreath { get; private set; }   // segurar a respiração (esconderijo): H / clique do analógico direito
        // modo deus / depuração (lidos só no Editor e em Development Build: ver Debug/GodMode)
        public InputAction GodMaster { get; private set; }    // F1 / Select: liga/desliga o pacote de teste (invencível, invisível, estamina e munição infinitas)
        public InputAction GodInvincible { get; private set; }// F2
        public InputAction GodInvisible { get; private set; } // F3
        public InputAction GodStamina { get; private set; }   // F4
        public InputAction GodAmmo { get; private set; }      // F5
        public InputAction SecLeft { get; private set; }      // ação SECUNDÁRIA da mão esquerda: LB (toque e segurar). Hoje: focar a mira de uma arma de fogo
        public InputAction SecRight { get; private set; }     // ação SECUNDÁRIA da mão direita: RB (toque e segurar)
        public InputAction Objectives { get; private set; }   // abre o inventário na aba Registros (e fecha, se já está nela): J no teclado
        public InputAction OpenDiary { get; private set; }    // D-pad baixo (controle): abre o diário (aba Registros) com a mochila fechada. Separado do Objectives porque dentro do inventário o D-pad baixo navega

        /// <summary>True se o jogador usa mouse (cursor vem do delta do mouse); senão o cursor vem do analógico.</summary>
        public bool UsesMouse { get; private set; }

        /// <summary>Entrada bloqueada (pausa do jogo: Time.timeScale = 0).</summary>
        public bool Paused { get { return Time.timeScale <= 0f; } }

        void Awake()
        {
            playerInput = PlayerRef.InputOf(this);
            Build();
        }

        void OnEnable()
        {
            if (map != null) map.Enable();
            if (playerInput != null) playerInput.onControlsChanged += OnControlsChanged;
            SyncDevices();
        }

        void OnDisable()
        {
            if (map != null) map.Disable();
            if (playerInput != null) playerInput.onControlsChanged -= OnControlsChanged;
        }

        void OnDestroy()
        {
            foreach (InputAction t in tapActions) TapActions.Remove(t);
            if (asset != null) Destroy(asset);
        }

        void OnControlsChanged(PlayerInput pi) { SyncDevices(); }

        void Update()
        {
            if (Time.unscaledTime >= nextSync) { nextSync = Time.unscaledTime + 0.5f; SyncDevices(); }
        }

        void Build()
        {
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "HorrorFPS.ItemInput";
            map = asset.AddActionMap("Items");

            // controle: TOQUE no Back/View abre a mochila (segurar o Back abre o mapa rápido: MapaRapido). Só conta ao soltar, dentro de 0,3 s.
            Toggle = Button("Toggle", "<Keyboard>/tab");
            Toggle.AddBinding("<Gamepad>/select", interactions: "tap(duration=0.3)");
            tapActions.Add(Toggle);
            ToggleBag = Button("ToggleBag", "<Keyboard>/i");
            Select = Button("Select", "<Mouse>/leftButton", "<Gamepad>/buttonSouth", "<Keyboard>/enter", "<Keyboard>/space");
            Secondary = Button("Secondary", "<Mouse>/rightButton", "<Gamepad>/buttonWest", "<Keyboard>/e");
            // com o menu do item aberto: E (ou X no controle) ATIVA a opção em foco, em vez de reabrir o menu no item. Enter, Espaço e A também ativam (via Select).
            MenuPick = Button("MenuPick", "<Keyboard>/e", "<Gamepad>/buttonWest");
            // dentro do inventário: LT / RT giram o item na mão (e viram páginas / aproximam). LB / RB ficaram para trocar de seção (TabPrev / TabNext)
            Rotate = Button("Rotate", "<Keyboard>/r", "<Gamepad>/rightTrigger");
            RotateBack = Button("RotateBack", "<Keyboard>/q", "<Gamepad>/leftTrigger");
            Cancel = Button("Cancel", "<Keyboard>/backspace", "<Gamepad>/buttonEast");
            Drop = Button("Drop", "<Keyboard>/g");
            Inspect = Button("Inspect", "<Keyboard>/f", "<Gamepad>/buttonNorth");
            Organize = Button("Organize", "<Keyboard>/o", "<Gamepad>/leftStickPress");
            NavUp = Button("NavUp", "<Keyboard>/upArrow", "<Keyboard>/w", "<Gamepad>/dpad/up");
            NavDown = Button("NavDown", "<Keyboard>/downArrow", "<Keyboard>/s", "<Gamepad>/dpad/down");
            NavLeft = Button("NavLeft", "<Keyboard>/leftArrow", "<Keyboard>/a", "<Gamepad>/dpad/left");
            NavRight = Button("NavRight", "<Keyboard>/rightArrow", "<Keyboard>/d", "<Gamepad>/dpad/right");
            // itens nas mãos: botão ESQUERDO do mouse / LT usa o item da mão esquerda e botão DIREITO / RT o da mão direita (com duas mãos, qualquer um).
            // São os mesmos botões do arrastar objetos, que fica bloqueado enquanto há item equipado que bloqueia o arrastar (ItemEquip.blocksGrab).
            UseLeft = Button("UseLeft", "<Mouse>/leftButton", "<Gamepad>/leftTrigger");
            UseRight = Button("UseRight", "<Mouse>/rightButton", "<Gamepad>/rightTrigger");
            UseEquipped = Button("UseEquipped", "<Mouse>/leftButton", "<Mouse>/rightButton", "<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger");
            // G segura o item com as duas mãos. Com um item em cada mão: toque = o da direita, segurar = o da esquerda (como no Dark Souls). RB no controle.
            TwoHand = Button("TwoHand", "<Keyboard>/g");        // no controle: modo "duas mãos" do Switch mode (D-pad cima, RodaDeUso)
            // largar o item equipado (a tecla Q e o D-pad cima ficaram livres quando a mira e a lanterna saíram deles)
            DropEquipped = Button("DropEquipped", "<Keyboard>/q");      // no controle: "Largar" no Switch mode (D-pad cima)
            // ação SECUNDÁRIA de cada mão no controle: LB = mão esquerda, RB = mão direita (toque e segurar). Sem botão no teclado/mouse.
            SecLeft = Button("SecLeft", "<Gamepad>/leftShoulder");
            SecRight = Button("SecRight", "<Gamepad>/rightShoulder");
            // arma de fogo nas DUAS mãos, como nos jogos de tiro: direito / LT segurado foca, esquerdo / RT atira (não depende de qual mão a segurava)
            Aim = Button("Aim", "<Mouse>/rightButton", "<Gamepad>/rightShoulder", "<Gamepad>/leftShoulder");     // segurar a ação secundária (RB / LB) foca
            Fire = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger", "<Gamepad>/leftTrigger");     // gatilho: qualquer um dos dois

            // ações de valor (Vector2): forma curta do AddAction (nome, tipo, binding). Os controles já são Vector2,
            // então ReadValue<Vector2>() funciona sem declarar o tipo esperado.
            CursorDelta = map.AddAction("CursorDelta", InputActionType.Value, "<Mouse>/delta");
            Scroll = map.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll");
            Stick = map.AddAction("Stick", InputActionType.Value, "<Gamepad>/leftStick");
            RightStick = map.AddAction("RightStick", InputActionType.Value, "<Gamepad>/rightStick");

            // atalhos em jogo (o código só os lê com o inventário fechado)
            // no controle o hotbar virou a roda de itens por mão (D-pad esquerda / direita, RodaDeUso): estas ficam só para código / remapeamento
            HotbarPrev = Button("HotbarPrev");
            HotbarNext = Button("HotbarNext");
            HotbarUse = Button("HotbarUse");
            HotbarKeys = new InputAction[Hotbar.MaxSlots];
            for (int i = 0; i < HotbarKeys.Length; i++)
            {
                string key = Hotbar.KeyPath(i);         // nulo = slot sem tecla (só o D-pad chega nele)
                if (key != null) HotbarKeys[i] = Button("Hotbar" + (i + 1), key);
                else HotbarKeys[i] = Button("Hotbar" + (i + 1));
            }

            // equipamentos em jogo (lidos pelo EquipmentController com o inventário fechado)
            Reload = Button("Reload", "<Keyboard>/r", "<Gamepad>/buttonWest");        // X é o mesmo botão de Interagir: quem pega / interage tem prioridade (EquipmentController cede)
            // estilo de uso do item (espingarda <-> coronhada): V. No controle: D-pad cima abre o Switch mode (RodaDeUso)
            SwitchStyle = Button("SwitchStyle", "<Keyboard>/v");
            // a lanterna é item de mão: liga e desliga com o botão da mão em que está (UseLeft / UseRight)

            // abas do inventário (só lidas com a tela aberta)
            TabPrev = Button("TabPrev", "<Keyboard>/z", "<Keyboard>/pageUp", "<Gamepad>/leftShoulder");
            TabNext = Button("TabNext", "<Keyboard>/x", "<Keyboard>/pageDown", "<Gamepad>/rightShoulder");

            HoldBreath = Button("HoldBreath", "<Keyboard>/h", "<Gamepad>/rightStickPress");
            Objectives = Button("Objectives", "<Keyboard>/j");
            OpenDiary = Button("OpenDiary", "<Gamepad>/dpad/down");   // só lido com o inventário fechado (HandleClosed / abertura da mochila 3D)

            // modo deus (só lido em Editor / Development Build)
            GodMaster = Button("GodMaster", "<Keyboard>/f1");       // só no teclado
            GodInvincible = Button("GodInvincible", "<Keyboard>/f2");
            GodInvisible = Button("GodInvisible", "<Keyboard>/f3");
            GodStamina = Button("GodStamina", "<Keyboard>/f4");
            GodAmmo = Button("GodAmmo", "<Keyboard>/f5");

            foreach (InputAction t in tapActions) TapActions.Add(t);
        }

        // ações com interação (toque): "apertou" só vale quando a interação dispara
        readonly System.Collections.Generic.HashSet<InputAction> tapActions = new System.Collections.Generic.HashSet<InputAction>();
        // todas as ações com toque (de todos os jogadores): Pressed() olha aqui
        static readonly System.Collections.Generic.HashSet<InputAction> TapActions = new System.Collections.Generic.HashSet<InputAction>();

        InputAction Button(string name, params string[] paths)
        {
            InputAction a = map.AddAction(name, InputActionType.Button);
            for (int i = 0; i < paths.Length; i++) a.AddBinding(paths[i]);
            return a;
        }

        /// <summary>Prende as ações aos dispositivos do jogador (teclado+mouse ou o controle dele).</summary>
        public void SyncDevices()
        {
            if (asset == null) return;
            if (playerInput == null)
            {
                asset.devices = null;                      // sem PlayerInput: aceita qualquer dispositivo
                UsesMouse = Mouse.current != null;
                return;
            }
            ReadOnlyArray<InputDevice> devices = playerInput.devices;
            asset.devices = devices;
            bool mouse = false;
            for (int i = 0; i < devices.Count; i++) if (devices[i] is Mouse) mouse = true;
            UsesMouse = mouse;
        }

        // ------------------------------------------------------------------ leitura
        public static bool Pressed(InputAction a)
        {
            if (a == null) return false;
            return TapActions.Contains(a) ? a.WasPerformedThisFrame() : a.WasPressedThisFrame();
        }
        public static bool Released(InputAction a) { return a != null && a.WasReleasedThisFrame(); }
        public static bool Held(InputAction a) { return a != null && a.IsPressed(); }
        public static Vector2 Vec(InputAction a) { return a != null ? a.ReadValue<Vector2>() : Vector2.zero; }
    }
}
