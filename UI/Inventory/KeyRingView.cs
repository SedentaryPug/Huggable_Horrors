using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// A aba Chaves: um chaveiro (painel de madeira escura) com um cartão por chave, no lugar da lista de itens. Os cartões se comportam
    /// como as linhas da lista: pegar, arrastar para as mãos, soltar chaves aqui, menu de contexto. O painel de detalhes (nome, tipo e
    /// descrição) é o painel de informações da janela, ao lado.
    /// </summary>
    public class KeyRingView : ContainerView
    {
        class Card
        {
            public RectTransform rt;
            public Image bg, plate, icon;
            public Text name, sub;
        }

        static readonly Color BoardColor = new Color(0.07f, 0.058f, 0.046f, 0.97f);
        static readonly Color RailColor = new Color(0.55f, 0.43f, 0.2f, 0.9f);
        static readonly Color CardColor = new Color(0.19f, 0.15f, 0.105f, 0.97f);
        static readonly Color CardHover = new Color(0.36f, 0.27f, 0.12f, 0.99f);
        static readonly Color CardHeld = new Color(0.12f, 0.1f, 0.08f, 0.8f);
        static readonly Color SlotColor = new Color(0.12f, 0.1f, 0.075f, 0.55f);
        static readonly Color PlateColor = new Color(0.06f, 0.048f, 0.036f, 1f);
        static readonly Color Brass = new Color(0.9f, 0.72f, 0.32f, 1f);
        static readonly Regex Tags = new Regex("<[^>]*>");

        const int Cols = 2;
        const float Pad = 12f, Gap = 10f;

        readonly ListContainer list;
        readonly float width, height, cardW, cardH, gridTop;
        readonly int rows;
        readonly Text header, emptyText;
        readonly Image dropTint;
        readonly Card[] cards;
        int scroll;                 // primeira LINHA de cartões visível
        int hoverSlot = -1;
        bool dropHover;

        public override float Height { get { return height; } }

        public KeyRingView(InventoryScreen screen, ListContainer list, RectTransform parent, float x, float y, float width, float height)
            : base(screen, list)
        {
            this.list = list;
            this.width = width;
            this.height = height;
            float k = Mathf.Max(1f, InvUI.TextScale);

            Root = InvUI.Rect(parent, "KeyRing_" + list.ContainerId);
            InvUI.TopLeft(Root, x, y, width, height);

            Image board = InvUI.Img(Root, "board", BoardColor);
            InvUI.Stretch(board.rectTransform);
            Image rail = InvUI.Img(Root, "rail", RailColor);
            InvUI.TopLeft(rail.rectTransform, 0f, 0f, width, 4f);

            float headerH = Mathf.Round(28f * k);
            header = InvUI.Label(Root, "header", "", 15, TextAnchor.MiddleLeft, InvUI.Accent);
            InvUI.TopLeft(header.rectTransform, Pad, 8f, width - 2f * Pad, headerH);
            gridTop = 8f + headerH + 6f;

            cardW = Mathf.Floor((width - 2f * Pad - Gap * (Cols - 1)) / Cols);
            cardH = Mathf.Round(60f * k);
            rows = Mathf.Max(2, Mathf.FloorToInt((height - gridTop - Pad + Gap) / (cardH + Gap)));

            cards = new Card[rows * Cols];
            float plateSize = cardH - 14f;
            float textX = 8f + plateSize + 12f;
            for (int i = 0; i < cards.Length; i++)
            {
                Card c = new Card();
                int r = i / Cols, col = i % Cols;
                c.rt = InvUI.Rect(Root, "card" + i);
                InvUI.TopLeft(c.rt, Pad + col * (cardW + Gap), gridTop + r * (cardH + Gap), cardW, cardH);
                c.bg = InvUI.Img(c.rt, "bg", SlotColor);
                InvUI.Stretch(c.bg.rectTransform);
                c.plate = InvUI.Img(c.rt, "plate", PlateColor, MapPins.Circle);
                InvUI.TopLeft(c.plate.rectTransform, 8f, 7f, plateSize, plateSize);
                c.icon = InvUI.Img(c.plate.transform, "icon", Brass, InvUI.Key);
                c.icon.preserveAspect = true;
                InvUI.Stretch(c.icon.rectTransform, 6f, 6f, 6f, 6f);
                c.name = InvUI.Label(c.rt, "n", "", 14, TextAnchor.UpperLeft, InvUI.TextColor);
                InvUI.TopLeft(c.name.rectTransform, textX, 6f, cardW - textX - 8f, cardH * 0.56f);
                c.sub = InvUI.Label(c.rt, "s", "", 11, TextAnchor.UpperLeft, InvUI.TextDim);
                InvUI.TopLeft(c.sub.rectTransform, textX, cardH * 0.60f, cardW - textX - 8f, cardH * 0.34f);
                cards[i] = c;
            }

            emptyText = InvUI.Label(Root, "empty", "Nenhuma chave ainda.\nAs chaves que você encontrar ficam penduradas aqui.", 13, TextAnchor.MiddleCenter, InvUI.TextDim);
            InvUI.Stretch(emptyText.rectTransform, 30f, gridTop, 30f, 30f);

            dropTint = InvUI.Img(Root, "drop", new Color(0.2f, 0.55f, 0.3f, 0.16f));
            InvUI.Stretch(dropTint.rectTransform);
            dropTint.gameObject.SetActive(false);

            Rebuild();
        }

        // ------------------------------------------------------------------ desenho
        public override void Rebuild()
        {
            int count = list.Items.Count;
            int maxScroll = Mathf.Max(0, Mathf.CeilToInt(count / (float)Cols) - rows);
            scroll = Mathf.Clamp(scroll, 0, maxScroll);
            InventoryOwner owner = list.Owner;

            string cap = list.Unlimited ? (count == 1 ? "1 chave" : count + " chaves") : list.UsedSlots + "/" + list.MaxSlots;
            if (maxScroll > 0) cap += "   ▲▼ role";
            header.text = list.DisplayName.ToUpperInvariant() + "   <color=#8a8a80>" + cap + "</color>";
            emptyText.gameObject.SetActive(count == 0);

            for (int i = 0; i < cards.Length; i++)
            {
                Card c = cards[i];
                int idx = scroll * Cols + i;
                bool has = idx < count;
                c.plate.gameObject.SetActive(has);
                c.name.gameObject.SetActive(has);
                c.sub.gameObject.SetActive(has);
                if (!has) { c.bg.color = SlotColor; continue; }

                ItemInstance it = list.Items[idx];
                bool isHeld = it == screen.Held;
                c.bg.color = isHeld ? CardHeld : (i == hoverSlot && screen.Held == null ? CardHover : CardColor);

                Sprite icon = it.data.icon;
                c.icon.sprite = icon != null ? icon : InvUI.Key;
                c.icon.color = icon != null ? Color.white : Color.Lerp(it.data.color, Brass, 0.55f);

                string name = it.GetName(screen);
                if (it.stack > 1) name += "  <color=#8a8a80>x" + it.stack + "</color>";
                c.name.text = name;

                string sub;
                if (owner != null && owner.IsEquipped(it)) sub = "<color=#80ff8c>na mão</color>";
                else sub = "<color=#a89c84>" + InvUI.Truncate(FirstLine(it.GetDescription(screen)), 30) + "</color>";
                if (it.hotkey >= 0) sub += "  <color=#c79e47>[" + Hotbar.KeyLabel(it.hotkey) + "]</color>";
                c.sub.text = sub;
            }
        }

        static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Tags.Replace(s, "");
            int nl = s.IndexOf('\n');
            if (nl >= 0) s = s.Substring(0, nl);
            return s.Trim();
        }

        // ------------------------------------------------------------------ acerto
        int SlotAt(Vector2 screenPoint)
        {
            Vector2 l;
            if (!InvUI.ToTopLeftLocal(Root, screenPoint, out l)) return -1;
            float x = l.x - Pad, y = l.y - gridTop;
            if (x < 0f || y < 0f) return -1;
            int c = Mathf.FloorToInt(x / (cardW + Gap)), r = Mathf.FloorToInt(y / (cardH + Gap));
            if (c < 0 || c >= Cols || r < 0 || r >= rows) return -1;
            if (x - c * (cardW + Gap) > cardW || y - r * (cardH + Gap) > cardH) return -1;      // no vão entre cartões
            return r * Cols + c;
        }

        public override ItemInstance PickAt(Vector2 screenPoint)
        {
            int s = SlotAt(screenPoint);
            if (s < 0) return null;
            int idx = scroll * Cols + s;
            return idx < list.Items.Count ? list.Items[idx] : null;
        }

        public override bool GetItemBox(ItemInstance item, RectTransform layer, out Rect box)
        {
            box = new Rect();
            if (item == null || layer == null) return false;
            int idx = -1;
            for (int i = 0; i < list.Items.Count; i++) if (list.Items[i] == item) { idx = i; break; }
            int s = idx - scroll * Cols;
            if (idx < 0 || s < 0 || s >= cards.Length) return false;
            box = InvUI.RectInLayer(layer, cards[s].rt);
            return true;
        }

        public override void UpdateHover(Vector2 screenPoint, ItemInstance held, int heldRotation)
        {
            int s = Contains(screenPoint) ? SlotAt(screenPoint) : -1;
            bool drop = held != null && Contains(screenPoint);
            if (s == hoverSlot && drop == dropHover) return;
            hoverSlot = s;
            dropHover = drop;
            if (drop)
            {
                bool ok = held.container == list || list.CanFit(held);
                dropTint.color = ok ? new Color(0.2f, 0.55f, 0.3f, 0.16f) : new Color(0.6f, 0.2f, 0.18f, 0.16f);
            }
            dropTint.gameObject.SetActive(drop);
            Rebuild();
        }

        public override void ClearHover()
        {
            if (hoverSlot == -1 && !dropHover) return;
            hoverSlot = -1;
            dropHover = false;
            dropTint.gameObject.SetActive(false);
            Rebuild();
        }

        // ------------------------------------------------------------------ soltar
        public override TransferResult DropHeld(ItemInstance held, int heldRotation, Vector2 screenPoint)
        {
            if (held == null) return TransferResult.Invalid;
            if (held.container == list) return TransferResult.Success;
            return ItemTransfer.Move(held, list);
        }

        public override TransferResult DropOne(ItemInstance held, int heldRotation, Vector2 screenPoint)
        {
            if (held == null || held.stack < 2 || held.container == list) return TransferResult.Invalid;
            return ItemTransfer.Move(held, list, 1);
        }

        // ------------------------------------------------------------------ cursor por teclado / controle
        Vector2 SlotCenter(int slot)
        {
            int r = slot / Cols, c = slot % Cols;
            return InvUI.TopLeftToScreen(Root, new Vector2(Pad + c * (cardW + Gap) + cardW * 0.5f, gridTop + r * (cardH + Gap) + cardH * 0.5f));
        }

        public override bool Step(Vector2 from, Vector2Int dir, out Vector2 to)
        {
            to = from;
            int count = list.Items.Count;
            if (count == 0) return false;
            int s = Contains(from) ? SlotAt(from) : -1;
            if (s < 0 || scroll * Cols + s >= count) { to = EntryPoint(from); return true; }

            int idx = scroll * Cols + s;
            int n;
            if (dir.x != 0)
            {
                int col = s % Cols;
                if (col + dir.x < 0 || col + dir.x >= Cols) return false;
                n = idx + dir.x;
                if (n < 0 || n >= count) return false;
            }
            else if (dir.y != 0)
            {
                n = idx + dir.y * Cols;
                if (n < 0) return false;
                if (n >= count)
                {
                    if (idx / Cols == (count - 1) / Cols) return false;        // já está na última linha
                    n = count - 1;
                }
            }
            else return false;

            int row = n / Cols;
            if (row < scroll) scroll = row;
            else if (row >= scroll + rows) scroll = row - rows + 1;
            Rebuild();
            to = SlotCenter(n - scroll * Cols);
            return true;
        }

        public override Vector2 EntryPoint(Vector2 from)
        {
            int count = list.Items.Count;
            int visible = Mathf.Min(cards.Length, count - scroll * Cols);
            if (visible <= 0) return InvUI.TopLeftToScreen(Root, new Vector2(width * 0.5f, height * 0.5f));
            int r = 0, c = 0;
            Vector2 l;
            if (InvUI.ToTopLeftLocal(Root, from, out l))
            {
                r = Mathf.Clamp(Mathf.FloorToInt((l.y - gridTop) / (cardH + Gap)), 0, rows - 1);
                c = Mathf.Clamp(Mathf.FloorToInt((l.x - Pad) / (cardW + Gap)), 0, Cols - 1);
            }
            return SlotCenter(Mathf.Min(r * Cols + c, visible - 1));
        }

        public override void Scroll(float amount)
        {
            if (Mathf.Abs(amount) < 0.01f) return;
            int before = scroll;
            scroll += amount > 0f ? -1 : 1;
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, Mathf.CeilToInt(list.Items.Count / (float)Cols) - rows));
            if (scroll != before) Rebuild();
        }
    }
}
