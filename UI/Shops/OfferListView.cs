using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// A mercadoria do NPC: um cartão por oferta, com o desenho de tudo o que ele dá, o que cobra e o estoque. Não é um contêiner:
    /// nada aqui existe como item até a compra ou a troca ser efetivada, então não há o que arrastar para fora.
    /// </summary>
    public class OfferListView : ContainerView
    {
        const float CardH = 96f, Gap = 6f, FooterH = 18f;
        const float ShapeBox = 36f, MaxCell = 18f;

        static readonly Color Card = new Color(0.14f, 0.15f, 0.15f, 0.96f);
        static readonly Color CardHover = new Color(0.22f, 0.23f, 0.22f, 0.98f);
        static readonly Color CardChosen = new Color(0.3f, 0.24f, 0.11f, 0.98f);

        class Row
        {
            public ShopOffer offer;
            public RectTransform rt;
            public Image back, mark;
            public CanvasGroup goods;
            public Text title, cost, status;
            public readonly List<RectTransform> shapes = new List<RectTransform>();
            public readonly List<ItemInstance> shapeItems = new List<ItemInstance>();
        }

        readonly ShopScreenBase shop;
        readonly float width, height;
        readonly int maxCards;
        readonly Text empty, footer;
        readonly List<ShopOffer> offers = new List<ShopOffer>();
        readonly List<Row> rows = new List<Row>();
        int scroll, hover = -1;

        public override float Height { get { return height; } }
        /// <summary>As ofertas visíveis para o jogador (na ordem da loja).</summary>
        public IList<ShopOffer> Offers { get { return offers; } }

        public OfferListView(InventoryScreen screen, ShopScreenBase shop, RectTransform parent, float x, float y, float width, float height)
            : base(screen, null)
        {
            this.shop = shop;
            this.width = width;
            this.height = height;
            maxCards = Mathf.Max(1, Mathf.FloorToInt((height - FooterH + Gap) / (CardH + Gap)));
            Root = InvUI.Rect(parent, "Offers");
            InvUI.TopLeft(Root, x, y, width, height);
            empty = InvUI.Label(Root, "empty", UIText.ShopNothingForSale, 13, TextAnchor.MiddleCenter, InvUI.TextDim);
            InvUI.Stretch(empty.rectTransform);
            footer = InvUI.Label(Root, "footer", "", 11, TextAnchor.MiddleCenter, InvUI.TextDim);
            InvUI.TopLeft(footer.rectTransform, 0f, height - FooterH, width, FooterH);
            Rebuild();
        }

        // ------------------------------------------------------------------ desenho
        public override void Rebuild()
        {
            shop.Visit.GetVisibleOffers(offers);
            scroll = Mathf.Clamp(scroll, 0, Mathf.Max(0, offers.Count - maxCards));
            for (int i = 0; i < rows.Count; i++) Object.Destroy(rows[i].rt.gameObject);
            rows.Clear();
            hover = -1;
            for (int i = scroll; i < offers.Count && rows.Count < maxCards; i++) rows.Add(Build(offers[i], rows.Count * (CardH + Gap)));
            empty.gameObject.SetActive(offers.Count == 0);
            footer.text = offers.Count > maxCards
                ? string.Format(UIText.ShopMoreOffers, scroll + 1, scroll + rows.Count, offers.Count)
                : "";
            Paint();
        }

        Row Build(ShopOffer offer, float y)
        {
            Row r = new Row();
            r.offer = offer;
            r.rt = InvUI.Rect(Root, "offer");
            InvUI.TopLeft(r.rt, 0f, y, width, CardH);
            r.back = InvUI.Img(r.rt, "back", Card);
            InvUI.Stretch(r.back.rectTransform);
            r.mark = InvUI.Img(r.rt, "mark", InvUI.Accent);
            InvUI.TopLeft(r.mark.rectTransform, 0f, 0f, 3f, CardH);
            r.title = InvUI.Label(r.rt, "title", InvUI.Truncate(Shops.TitleOf(offer), 52), 14, TextAnchor.MiddleLeft, InvUI.TextColor);
            InvUI.TopLeft(r.title.rectTransform, 10f, 2f, width - 20f, 20f);

            RectTransform goods = InvUI.Rect(r.rt, "goods");
            InvUI.TopLeft(goods, 10f, 24f, width - 20f, ShapeBox);
            r.goods = goods.gameObject.AddComponent<CanvasGroup>();
            float x = 0f;
            if (offer.gives != null)
                for (int i = 0; i < offer.gives.Count; i++)
                {
                    ItemInstance item = shop.DisplayFor(offer.gives[i]);
                    if (item == null) continue;
                    Vector2Int size = item.data.shape.GetSize(0);
                    float cell = Mathf.Min(MaxCell, ShapeBox / Mathf.Max(1, size.y));
                    float w = Mathf.Max(size.x * cell, 22f);
                    if (x + w > width - 120f) break;
                    RectTransform shape = ItemVisual.BuildShape(goods, item, 0, cell, item.data.color, 1f);
                    ItemVisual.AddBadges(shape, item, 0, cell, false);
                    shape.anchoredPosition = new Vector2(x, -(ShapeBox - size.y * cell) * 0.5f);
                    r.shapes.Add(shape);
                    r.shapeItems.Add(item);
                    x += w + 8f;
                }
            string extras = Shops.DescribeExtras(offer.extras);
            if (extras.Length > 0)
            {
                Text e = InvUI.Label(goods, "extras", "+ " + extras, 12, TextAnchor.MiddleLeft, InvUI.Accent);
                InvUI.TopLeft(e.rectTransform, x, 0f, Mathf.Max(60f, width - 20f - x), ShapeBox);
            }

            r.cost = InvUI.Label(r.rt, "cost", "", 12, TextAnchor.MiddleLeft, InvUI.TextColor);
            InvUI.TopLeft(r.cost.rectTransform, 10f, 62f, width - 20f, 17f);
            r.status = InvUI.Label(r.rt, "status", "", 11, TextAnchor.MiddleLeft, InvUI.TextDim);
            InvUI.TopLeft(r.status.rectTransform, 10f, 78f, width - 20f, 16f);
            return r;
        }

        /// <summary>Atualiza textos e cores sem refazer os cartões.</summary>
        public void Paint()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                bool chosen = r.offer == shop.Selected;
                r.back.color = chosen ? CardChosen : (i == hover ? CardHover : Card);
                r.mark.gameObject.SetActive(chosen);
                bool dim;
                Color color;
                r.status.text = shop.CardStatus(r.offer, out color, out dim);
                r.status.color = color;
                r.cost.text = InvUI.Truncate(shop.CostLine(r.offer), 74);
                r.goods.alpha = dim ? 0.4f : 1f;
                r.title.color = dim ? InvUI.TextDim : InvUI.TextColor;
            }
        }

        // ------------------------------------------------------------------ ponteiro
        int RowAt(Vector2 screenPoint)
        {
            for (int i = 0; i < rows.Count; i++) if (InvUI.Hit(rows[i].rt, screenPoint)) return i;
            return -1;
        }

        public ShopOffer OfferAt(Vector2 screenPoint)
        {
            int r = RowAt(screenPoint);
            return r >= 0 ? rows[r].offer : null;
        }

        /// <summary>O desenho de mercadoria sob o ponto (só para mostrar o nome e a descrição).</summary>
        public ItemInstance ItemAt(Vector2 screenPoint)
        {
            int r = RowAt(screenPoint);
            if (r < 0) return null;
            for (int i = 0; i < rows[r].shapes.Count; i++) if (InvUI.Hit(rows[r].shapes[i], screenPoint)) return rows[r].shapeItems[i];
            return null;
        }

        public override ItemInstance PickAt(Vector2 screenPoint) { return null; }

        public override void UpdateHover(Vector2 screenPoint, ItemInstance held, int heldRotation)
        {
            int r = held == null ? RowAt(screenPoint) : -1;
            if (r == hover) return;
            hover = r;
            Paint();
        }

        public override void ClearHover()
        {
            if (hover < 0) return;
            hover = -1;
            Paint();
        }

        public override TransferResult DropHeld(ItemInstance held, int heldRotation, Vector2 screenPoint) { return TransferResult.Invalid; }

        // ------------------------------------------------------------------ sem mouse
        Vector2 CenterOfRow(int r)
        {
            return InvUI.TopLeftToScreen(rows[r].rt, new Vector2(width * 0.5f, CardH * 0.5f));
        }

        public override bool Step(Vector2 from, Vector2Int dir, out Vector2 to)
        {
            to = from;
            if (dir.y == 0 || rows.Count == 0) return false;
            int r = RowAt(from);
            if (r < 0) { to = CenterOfRow(0); return true; }
            int n = r + dir.y;
            if (n < 0)
            {
                if (scroll <= 0) return false;
                scroll--; Rebuild(); n = 0;
            }
            else if (n >= rows.Count)
            {
                if (scroll + maxCards >= offers.Count) return false;
                scroll++; Rebuild(); n = rows.Count - 1;
            }
            to = CenterOfRow(n);
            return true;
        }

        public override Vector2 EntryPoint(Vector2 from)
        {
            if (rows.Count == 0) return InvUI.TopLeftToScreen(Root, new Vector2(width * 0.5f, height * 0.5f));
            int best = 0;
            for (int i = 1; i < rows.Count; i++)
                if (Mathf.Abs(CenterOfRow(i).y - from.y) < Mathf.Abs(CenterOfRow(best).y - from.y)) best = i;
            return CenterOfRow(best);
        }

        public override void Scroll(float amount)
        {
            if (Mathf.Abs(amount) < 0.01f) return;
            int before = scroll;
            scroll = Mathf.Clamp(scroll + (amount > 0f ? -1 : 1), 0, Mathf.Max(0, offers.Count - maxCards));
            if (scroll != before) Rebuild();
        }
    }
}
