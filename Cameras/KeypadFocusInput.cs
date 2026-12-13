using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Modo "digitando" de um jogador: a câmera fica presa no teclado (PlayerFocusCamera), o olhar trava e as teclas são escolhidas por
    ///   mouse (apontar e clicar) • números do teclado, Enter = OK, Delete ou C = apagar •
    ///   controle: D-pad / analógico escolhem a tecla e A (ou o botão de Interagir) aperta.
    /// Voltar (Backspace / B), Tab ou I saem. Enquanto digita, atalhos, mãos e inventário ficam desligados.
    /// Sem Cinemachine, Begin devolve falso e o teclado funciona como antes (mirar com a câmera livre).
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Cameras/Keypad Focus Input")]
    [PlayerModule("Câmera", 2)]
    [DefaultExecutionOrder(600)]    // depois do InventoryScreen: no quadro em que Tab sai do teclado a mochila não abre junto
    public class KeypadFocusInput : MonoBehaviour
    {
        const float OpenGuard = 0.15f;
        const float StickRepeat = 0.22f;
        const float MarkerSize = 26f;

        static readonly RaycastHit[] hits = new RaycastHit[16];

        PlayerContext player;
        PlayerInput playerInput;
        ItemInput input;
        PlayerOverlay overlay;
        PlayerFocusCamera focusCamera;
        KeypadPanel panel;
        readonly List<KeypadKey> keys = new List<KeypadKey>();
        KeypadKey selected;
        RectTransform layer, marker;
        Vector2 cursor, lastMouse;
        bool mouseMode, prevLookLocked, prevVisible;
        CursorLockMode prevLock;
        bool cursorTaken;
        float startedAt, nextStick;

        public bool IsActive { get { return panel != null; } }

        public static KeypadFocusInput For(PlayerContext player)
        {
            return player != null ? player.GetComponentInChildren<KeypadFocusInput>(true) : null;
        }

        public static bool IsTyping(PlayerContext player)
        {
            KeypadFocusInput f = For(player);
            return f != null && f.IsActive;
        }

        public bool Begin(KeypadPanel target)
        {
            if (target == null || !target.CinematicFocus || !isActiveAndEnabled) return false;
            player = PlayerRef.ContextOf(this);
            playerInput = PlayerRef.InputOf(this);
            input = PlayerRef.Find<ItemInput>(this);
            overlay = PlayerRef.Find<PlayerOverlay>(this);
            focusCamera = PlayerFocusCamera.For(player);
            if (player == null || input == null || focusCamera == null) return false;

            Vector3 position;
            Quaternion rotation;
            float fov, blend;
            target.GetFocusView(out position, out rotation, out fov, out blend);
            if (!focusCamera.Focus(this, position, rotation, fov, blend)) return false;

            panel = target;
            keys.Clear();
            target.GetComponentsInChildren<KeypadKey>(false, keys);
            selected = FindKey("5");
            if (selected == null && keys.Count > 0) selected = keys[0];

            if (player.Controller != null)
            {
                prevLookLocked = player.Controller.LookLocked;
                player.Controller.LookLocked = true;
            }
            mouseMode = input.UsesMouse;
            lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            if (input.UsesMouse)
            {
                prevLock = Cursor.lockState;
                prevVisible = Cursor.visible;
                cursorTaken = true;
            }
            cursor = overlay != null ? overlay.ViewportCenter : lastMouse;
            startedAt = Time.unscaledTime;
            return true;
        }

        public void End(KeypadPanel target)
        {
            if (panel == null || !ReferenceEquals(panel, target)) return;
            Stop();
        }

        void Stop()
        {
            panel = null;
            selected = null;
            keys.Clear();
            if (focusCamera != null) focusCamera.Release(this);
            if (player != null)
            {
                if (player.Controller != null) player.Controller.LookLocked = prevLookLocked;
                if (player.Interactor != null) player.Interactor.AimRay = null;
            }
            if (cursorTaken)
            {
                cursorTaken = false;
                Cursor.lockState = prevLock;
                Cursor.visible = prevVisible;
            }
            if (layer != null) layer.gameObject.SetActive(false);
        }

        void OnDisable() { if (IsActive) Stop(); }

        void Update()
        {
            if (ReferenceEquals(panel, null)) return;
            if (panel == null) { Stop(); return; }                  // o teclado foi destruído
            if (input.Paused)
            {
                if (layer != null) layer.gameObject.SetActive(false);
                return;
            }
            Camera cam = player.Camera;
            if (cam == null) return;
            bool ready = Time.unscaledTime - startedAt > OpenGuard;

            if (ready && (ItemInput.Pressed(input.Toggle) || ItemInput.Pressed(input.ToggleBag) || ItemInput.Pressed(input.Objectives)))
            {
                panel.StopUsing();
                return;
            }

            MovePointer(cam);
            Ray ray = cam.ScreenPointToRay(cursor);
            if (player.Interactor != null) player.Interactor.AimRay = ray;
            UpdateMarker();
            if (!ready) return;

            Mouse mouse = input.UsesMouse ? Mouse.current : null;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Press(KeyUnder(ray));

            Gamepad pad = Device<Gamepad>();
            if (pad != null && pad.buttonSouth.wasPressedThisFrame) Press(selected);

            Keyboard keyboard = Device<Keyboard>();
            if (keyboard != null) Type(keyboard);
        }

        void LateUpdate()
        {
            if (!cursorTaken || input == null || input.Paused) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void MovePointer(Camera cam)
        {
            if (input.UsesMouse && Mouse.current != null)
            {
                Vector2 mp = Mouse.current.position.ReadValue();
                if ((mp - lastMouse).sqrMagnitude > 0.25f) mouseMode = true;
                lastMouse = mp;
            }

            Vector2 dir = Vector2.zero;
            if (ItemInput.Pressed(input.NavUp)) dir = Vector2.up;
            else if (ItemInput.Pressed(input.NavDown)) dir = Vector2.down;
            else if (ItemInput.Pressed(input.NavLeft)) dir = Vector2.left;
            else if (ItemInput.Pressed(input.NavRight)) dir = Vector2.right;

            Vector2 stick = ItemInput.Vec(input.Stick);
            if (stick.sqrMagnitude < 0.25f) nextStick = 0f;
            else if (dir == Vector2.zero && Time.unscaledTime >= nextStick)
            {
                nextStick = Time.unscaledTime + StickRepeat;
                dir = Mathf.Abs(stick.x) > Mathf.Abs(stick.y) ? new Vector2(Mathf.Sign(stick.x), 0f) : new Vector2(0f, Mathf.Sign(stick.y));
            }

            if (dir != Vector2.zero)
            {
                mouseMode = false;
                Select(cam, dir);
            }

            if (mouseMode) cursor = overlay != null ? overlay.ClampToViewport(lastMouse) : lastMouse;
            else if (selected != null) cursor = cam.WorldToScreenPoint(selected.TouchPoint);
        }

        /// <summary>Vizinha mais próxima na direção pedida, comparando as posições na tela.</summary>
        void Select(Camera cam, Vector2 dir)
        {
            if (selected == null) return;
            Vector2 from = cam.WorldToScreenPoint(selected.TouchPoint);
            KeypadKey best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] == selected) continue;
                Vector2 d = (Vector2)cam.WorldToScreenPoint(keys[i].TouchPoint) - from;
                float along = Vector2.Dot(d, dir);
                if (along <= 1f) continue;
                float side = Mathf.Abs(d.x * dir.y - d.y * dir.x);
                float score = along + side * 3f;
                if (score < bestScore) { bestScore = score; best = keys[i]; }
            }
            if (best != null) selected = best;
        }

        KeypadKey KeyUnder(Ray ray)
        {
            int n = Physics.RaycastNonAlloc(ray, hits, 3f, ~0, QueryTriggerInteraction.Collide);
            KeypadKey best = null;
            float distance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                KeypadKey k = hits[i].collider.GetComponentInParent<KeypadKey>();
                if (k != null && keys.Contains(k) && hits[i].distance < distance) { best = k; distance = hits[i].distance; }
            }
            return best;
        }

        void Type(Keyboard kb)
        {
            for (int i = 0; i < 10; i++)
            {
                Key top = i == 0 ? Key.Digit0 : (Key)((int)Key.Digit1 + i - 1);      // no enum o 0 vem depois do 9
                Key pad = (Key)((int)Key.Numpad0 + i);
                if (kb[top].wasPressedThisFrame || kb[pad].wasPressedThisFrame) Press(FindKey(i.ToString()));
            }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Press(FindKey("OK"));
            if (kb.deleteKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) Press(FindKey("C"));
        }

        /// <summary>O dispositivo deste jogador (no split-screen um não digita no teclado do outro).</summary>
        T Device<T>() where T : InputDevice
        {
            if (playerInput == null) return InputSystem.GetDevice<T>();
            var devices = playerInput.devices;
            for (int i = 0; i < devices.Count; i++)
            {
                T d = devices[i] as T;
                if (d != null) return d;
            }
            return null;
        }

        KeypadKey FindKey(string symbol)
        {
            for (int i = 0; i < keys.Count; i++)
                if (string.Equals(keys[i].Symbol, symbol, System.StringComparison.OrdinalIgnoreCase)) return keys[i];
            return null;
        }

        void Press(KeypadKey key)
        {
            if (key == null || panel == null) return;
            selected = key;
            panel.Press(key, player);
        }

        /// <summary>Marcador na tecla escolhida para quem não usa o mouse.</summary>
        void UpdateMarker()
        {
            if (overlay == null) return;
            if (layer == null)
            {
                layer = overlay.NewLayer("KeypadFocus");
                Image img = InvUI.Img(layer, "Marcador", new Color(1f, 0.85f, 0.35f, 0.35f));
                marker = img.rectTransform;
                marker.anchorMin = marker.anchorMax = marker.pivot = new Vector2(0.5f, 0.5f);
                marker.sizeDelta = new Vector2(MarkerSize, MarkerSize);
            }
            layer.gameObject.SetActive(!mouseMode && selected != null);
            marker.anchoredPosition = (cursor - overlay.ScreenRect.center) / Mathf.Max(0.01f, overlay.Scale);
        }
    }
}
