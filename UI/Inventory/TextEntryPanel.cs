using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Painel de digitação por cima de uma área da tela (usado nas anotações do mapa; serve para qualquer texto curto).
    /// Mouse + teclado: digita no teclado físico (Enter confirma, Backspace apaga) ou clica nas teclas da tela.
    /// Controle: teclado na tela com o D-pad (move o cursor de tecla em tecla) ou o analógico; A aperta, B cancela, LB/RB trocam a cor.
    /// Só enquanto está aberto o painel escuta o teclado; quem o abre deve parar de tratar atalhos (veja InventoryScreen.CapturingText).
    /// </summary>
    public class TextEntryPanel
    {
        const int KChar = 0, KShift = 1, KSpace = 2, KBack = 3, KOk = 4, KCancel = 5;
        const int Cols = 12;
        const float Gap = 4f;

        static readonly string[] Rows =
        {
            "1234567890,.",
            "qwertyuiop!?",
            "asdfghjklç-:",
            "zxcvbnmáéíóú",
            "ãõâêô()\"'/+&",
        };

        class Key
        {
            public RectTransform rt;
            public Image bg;
            public Text label;
            public int kind;
            public string ch;
            public Color baseColor;
        }

        readonly RectTransform root;
        readonly Text titleText, bodyText, placeholder, countText;
        readonly List<List<Key>> grid = new List<List<Key>>();
        readonly List<Key> keys = new List<Key>();
        readonly List<Image> swatches = new List<Image>();
        readonly Queue<char> typed = new Queue<char>();
        readonly Action<char> onChar;

        string text = "";
        int maxLen = 100;
        int color;
        bool shift;
        bool startCursor;
        bool listening;
        float repeatAt;
        Action<string, int> onOk;
        Action onCancel;

        public bool IsOpen { get; private set; }

        public TextEntryPanel(RectTransform parent, float areaW, float areaH)
        {
            onChar = delegate (char c) { if (!char.IsControl(c)) typed.Enqueue(c); };

            float pw = Mathf.Min(areaW - 16f, 640f);
            float kw = (pw - 24f - Gap * (Cols - 1)) / Cols;
            float kh = Mathf.Clamp((areaH - 16f - 104f - 6f * Gap) / 6f, 24f, 38f);
            float ph = 104f + 6f * (kh + Gap) + 10f;

            root = InvUI.Rect(parent, "TextEntry");
            InvUI.BottomCenter(root, pw, ph, 8f);
            Image back = InvUI.Img(root, "back", new Color(0.04f, 0.045f, 0.05f, 0.985f));
            InvUI.Stretch(back.rectTransform);
            Image border = InvUI.Img(root, "border", new Color(InvUI.Accent.r, InvUI.Accent.g, InvUI.Accent.b, 0.55f));
            InvUI.Stretch(border.rectTransform);
            Image inner = InvUI.Img(root, "inner", new Color(0.04f, 0.045f, 0.05f, 1f));
            InvUI.Stretch(inner.rectTransform, 2f, 2f, 2f, 2f);

            titleText = InvUI.Label(root, "title", "", 13, TextAnchor.MiddleLeft, InvUI.Accent);
            InvUI.TopLeft(titleText.rectTransform, 12f, 6f, pw - 24f - 5f * 24f, 22f);
            titleText.supportRichText = false;

            for (int i = 0; i < MapPins.Palette.Length; i++)
            {
                Image s = InvUI.Img(root, "swatch" + i, MapPins.Palette[i], MapPins.Circle);
                InvUI.TopLeft(s.rectTransform, pw - 12f - (MapPins.Palette.Length - i) * 24f, 8f, 18f, 18f);
                swatches.Add(s);
            }

            Image box = InvUI.Img(root, "box", new Color(0.12f, 0.125f, 0.13f, 1f));
            InvUI.TopLeft(box.rectTransform, 12f, 32f, pw - 24f, 62f);
            bodyText = InvUI.Label(root, "body", "", 16, TextAnchor.UpperLeft, InvUI.TextColor);
            InvUI.TopLeft(bodyText.rectTransform, 20f, 36f, pw - 40f, 54f);
            bodyText.supportRichText = false;
            placeholder = InvUI.Label(root, "ph", "Escreva a anotação…", 16, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.28f));
            InvUI.TopLeft(placeholder.rectTransform, 20f, 36f, pw - 40f, 54f);
            countText = InvUI.Label(root, "count", "", 11, TextAnchor.LowerRight, new Color(1f, 1f, 1f, 0.4f));
            InvUI.TopLeft(countText.rectTransform, 20f, 74f, pw - 40f, 18f);

            float top = 104f;
            for (int r = 0; r < Rows.Length; r++)
            {
                List<Key> row = new List<Key>();
                for (int c = 0; c < Cols && c < Rows[r].Length; c++)
                    row.Add(MakeKey(Rows[r].Substring(c, 1), KChar, Rows[r].Substring(c, 1), 12f + c * (kw + Gap), top + r * (kh + Gap), kw, kh));
                grid.Add(row);
            }
            // última linha: Aa (2) | Espaço (4) | Apagar (2) | Cancelar (2) | OK (2) = 12 colunas
            List<Key> last = new List<Key>();
            float y = top + Rows.Length * (kh + Gap);
            int[] spans = { 2, 4, 2, 2, 2 };
            int[] kinds = { KShift, KSpace, KBack, KCancel, KOk };
            string[] labels = { "Aa", "Espaço", "Apagar", "Cancelar", "OK" };
            int col = 0;
            for (int i = 0; i < spans.Length; i++)
            {
                float x = 12f + col * (kw + Gap);
                float w = spans[i] * kw + (spans[i] - 1) * Gap;
                last.Add(MakeKey(labels[i], kinds[i], "", x, y, w, kh));
                col += spans[i];
            }
            grid.Add(last);

            root.gameObject.SetActive(false);
        }

        Key MakeKey(string label, int kind, string ch, float x, float y, float w, float h)
        {
            Key k = new Key();
            k.kind = kind;
            k.ch = ch;
            k.baseColor = kind == KOk ? new Color(0.22f, 0.46f, 0.28f, 1f)
                : kind == KCancel ? new Color(0.46f, 0.2f, 0.2f, 1f)
                : kind == KChar ? new Color(0.2f, 0.21f, 0.215f, 1f)
                : new Color(0.27f, 0.28f, 0.29f, 1f);
            k.bg = InvUI.Img(root, "key", k.baseColor);
            k.rt = k.bg.rectTransform;
            InvUI.TopLeft(k.rt, x, y, w, h);
            k.label = InvUI.Label(k.rt, "t", label, Mathf.RoundToInt(Mathf.Clamp(h * 0.5f, 12f, 18f)), TextAnchor.MiddleCenter, InvUI.TextColor);
            k.label.supportRichText = false;
            k.label.horizontalOverflow = HorizontalWrapMode.Overflow;
            InvUI.Stretch(k.label.rectTransform);
            keys.Add(k);
            return k;
        }

        // ------------------------------------------------------------------ abrir / fechar
        /// <summary>Abre o painel. 'pad' = quem digita usa controle (o cursor vai para o teclado na tela e o teclado físico é ignorado).</summary>
        public void Begin(string title, string initial, int maxLength, int startColor, bool pad, Action<string, int> ok, Action cancel)
        {
            titleText.text = title;
            text = initial ?? "";
            maxLen = Mathf.Max(1, maxLength);
            color = Mathf.Clamp(startColor, 0, MapPins.Palette.Length - 1);
            shift = text.Length == 0;
            onOk = ok;
            onCancel = cancel;
            typed.Clear();
            repeatAt = 0f;
            startCursor = pad;
            IsOpen = true;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Listen(!pad);
            Refresh();
        }

        void Listen(bool on)
        {
            Keyboard kb = Keyboard.current;
            if (on && !listening && kb != null) { kb.onTextInput += onChar; listening = true; }
            else if (!on && listening)
            {
                if (kb != null) kb.onTextInput -= onChar;
                listening = false;
            }
        }

        void Close()
        {
            IsOpen = false;
            Listen(false);
            typed.Clear();
            root.gameObject.SetActive(false);
        }

        void Confirm()
        {
            Action<string, int> cb = onOk;
            string t = text.Trim();
            int c = color;
            Close();
            if (cb != null) cb(t, c);
        }

        void Cancel()
        {
            Action cb = onCancel;
            Close();
            if (cb != null) cb();
        }

        public void Destroy()
        {
            Listen(false);
            IsOpen = false;
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }

        // ------------------------------------------------------------------ quadro a quadro
        /// <summary>
        /// 'click' = botão de clicar (mouse esquerdo ou A). 'pad' = controle: D-pad/'nav' move o cursor entre teclas, 'padCancel' (B) cancela,
        /// 'colorStep' (LB/RB) troca a cor. Devolve true se o cursor deve ir para 'moveTo'.
        /// </summary>
        public bool Tick(Vector2 cursor, bool click, bool pad, Vector2Int nav, bool padCancel, int colorStep, out Vector2 moveTo)
        {
            moveTo = cursor;
            if (!IsOpen) return false;
            bool moved = false;

            if (!pad)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    Listen(true);
                    while (typed.Count > 0) Append(typed.Dequeue().ToString());
                    float now = Time.unscaledTime;
                    if (kb.backspaceKey.wasPressedThisFrame) { Backspace(); repeatAt = now + 0.4f; }
                    else if (kb.backspaceKey.isPressed && now >= repeatAt) { Backspace(); repeatAt = now + 0.05f; }
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Confirm(); return false; }
                }
            }
            else
            {
                Listen(false);
                typed.Clear();
                if (padCancel) { Cancel(); return false; }
                if (colorStep != 0) { color = (color + colorStep + MapPins.Palette.Length) % MapPins.Palette.Length; Refresh(); }
                if (startCursor)
                {
                    startCursor = false;
                    moveTo = CenterOf(grid[1][0]);
                    return true;
                }
                if (nav != Vector2Int.zero) moved = MoveFocus(nav, cursor, out moveTo);
            }

            Key hover = KeyAt(cursor);
            for (int i = 0; i < keys.Count; i++)
            {
                Key k = keys[i];
                bool on = k == hover;
                bool active = k.kind == KShift && shift;
                Color c = k.baseColor;
                if (active) c = InvUI.Accent * 0.75f;
                if (on) c = Color.Lerp(c, InvUI.Accent, 0.55f);
                c.a = 1f;
                k.bg.color = c;
            }

            if (click)
            {
                if (hover != null) { Press(hover); return moved; }
                for (int i = 0; i < swatches.Count; i++)
                    if (InvUI.Hit(swatches[i].rectTransform, cursor)) { color = i; Refresh(); break; }
            }

            // cursor piscando no fim do texto
            bool caret = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
            bodyText.text = text + (caret ? "|" : " ");
            return moved;
        }

        void Press(Key k)
        {
            switch (k.kind)
            {
                case KChar: Append(shift ? k.ch.ToUpperInvariant() : k.ch); break;
                case KSpace: Append(" "); break;
                case KBack: Backspace(); break;
                case KShift: shift = !shift; RefreshLabels(); break;
                case KOk: Confirm(); break;
                case KCancel: Cancel(); break;
            }
        }

        void Append(string s)
        {
            if (string.IsNullOrEmpty(s) || text.Length + s.Length > maxLen) return;
            text += s;
            if (shift && s != " ") { shift = false; RefreshLabels(); }
            Refresh();
        }

        void Backspace()
        {
            if (text.Length == 0) return;
            text = text.Substring(0, text.Length - 1);
            if (text.Length == 0) { shift = true; RefreshLabels(); }
            Refresh();
        }

        void Refresh()
        {
            bodyText.text = text + "|";
            placeholder.gameObject.SetActive(text.Length == 0);
            countText.text = text.Length + "/" + maxLen;
            for (int i = 0; i < swatches.Count; i++)
            {
                Color c = MapPins.Palette[i];
                swatches[i].color = i == color ? c : new Color(c.r, c.g, c.b, 0.35f);
                swatches[i].rectTransform.sizeDelta = i == color ? new Vector2(22f, 22f) : new Vector2(16f, 16f);
            }
            RefreshLabels();
        }

        void RefreshLabels()
        {
            for (int i = 0; i < keys.Count; i++)
            {
                Key k = keys[i];
                if (k.kind == KChar) k.label.text = shift ? k.ch.ToUpperInvariant() : k.ch;
            }
        }

        // ------------------------------------------------------------------ teclas sob o cursor / navegação por D-pad
        Key KeyAt(Vector2 cursor)
        {
            for (int i = 0; i < keys.Count; i++) if (InvUI.Hit(keys[i].rt, cursor)) return keys[i];
            return null;
        }

        static Vector2 CenterOf(Key k)
        {
            Vector3 w = k.rt.TransformPoint(k.rt.rect.center);
            return new Vector2(w.x, w.y);
        }

        bool MoveFocus(Vector2Int nav, Vector2 cursor, out Vector2 to)
        {
            to = cursor;
            Key cur = KeyAt(cursor);
            if (cur == null) { to = CenterOf(grid[1][0]); return true; }
            int r = 0, c = 0;
            for (int i = 0; i < grid.Count; i++)
            {
                int j = grid[i].IndexOf(cur);
                if (j >= 0) { r = i; c = j; break; }
            }
            if (nav.x != 0)
            {
                c = Mathf.Clamp(c + nav.x, 0, grid[r].Count - 1);
            }
            else if (nav.y != 0)
            {
                int nr = Mathf.Clamp(r + nav.y, 0, grid.Count - 1);
                if (nr != r)
                {
                    float x = CenterOf(cur).x;
                    int best = 0;
                    float bd = float.MaxValue;
                    for (int j = 0; j < grid[nr].Count; j++)
                    {
                        float d = Mathf.Abs(CenterOf(grid[nr][j]).x - x);
                        if (d < bd) { bd = d; best = j; }
                    }
                    r = nr; c = best;
                }
            }
            to = CenterOf(grid[r][c]);
            return true;
        }
    }
}
