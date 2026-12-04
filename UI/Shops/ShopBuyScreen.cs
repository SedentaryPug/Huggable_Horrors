using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Tela de COMPRA (moedas, vida, sanidade ou um pagamento seu): à esquerda as ofertas, à direita tudo o que a oferta escolhida
    /// entrega, o preço e o botão COMPRAR. A mochila não aparece. Só se algo comprado não couber a tela muda para a de arrumação:
    /// a mochila de um lado e a compra do outro. O que continuar sem lugar ao sair fica no chão.
    /// Preços que machucam (vida, sanidade) pedem um segundo aperto.
    /// </summary>
    public class ShopBuyScreen : ShopScreenBase
    {
        const float ConfirmSeconds = 4f, ConfirmGuard = 0.35f;
        const float ListW = 440f, DetailX = 472f, DetailW = 472f;
        const float GoodsTop = 196f, GoodsRowH = 40f;
        const int GoodsRows = 5;

        bool delivering;
        ShopOffer armed, shownGoods;
        float armedAt;

        // vitrine
        Text balances, detailTitle, detailText, priceText, status;
        ScreenButtonView buy;
        RectTransform goodsRoot;
        readonly List<RectTransform> goodsRects = new List<RectTransform>();
        readonly List<ItemInstance> goodsItems = new List<ItemInstance>();
        // arrumação
        TrayView pickupView;
        ScreenButtonView takeAll;

        public ShopBuyScreen(ShopVisit visit) : base(visit) { }

        public bool Delivering { get { return delivering; } }
        public override string Title { get { return delivering ? UIText.ShopDeliveryTitle : string.Format(UIText.ShopBuyTitle, visit.Shop.merchantName.ToUpperInvariant()); } }
        public override Vector2 WindowSize { get { return delivering ? new Vector2(760f, 650f) : new Vector2(960f, 600f); } }
        public override bool ShowsInventory { get { return delivering; } }

        protected override void BuildContent()
        {
            if (delivering) BuildDelivery();
            else BuildStore();
        }

        public override void Teardown()
        {
            base.Teardown();
            balances = null; detailTitle = null; detailText = null; priceText = null; status = null;
            buy = null; takeAll = null; pickupView = null; goodsRoot = null; shownGoods = null;
            goodsRects.Clear(); goodsItems.Clear();
        }

        // ------------------------------------------------------------------ vitrine
        void BuildStore()
        {
            balances = AddLabel(16f, 58f, WindowSize.x - 32f, 22f, "", 13, InvUI.TextColor);
            offerList = Ui.AddView(new OfferListView(Ui, this, Ui.ModeRoot, 16f, 84f, ListW, 452f));

            Image back = InvUI.Img(Ui.ModeRoot, "detail", InvUI.PanelLight);
            InvUI.TopLeft(back.rectTransform, DetailX, 84f, DetailW, 452f);
            float x = DetailX + 12f, w = DetailW - 24f;
            detailTitle = AddLabel(x, 90f, w, 26f, "", 16, InvUI.Accent);
            detailText = AddLabel(x, 118f, w, 54f, "", 12, InvUI.TextColor, TextAnchor.UpperLeft);
            AddLabel(x, 176f, w, 18f, UIText.ShopYouReceive, 12, InvUI.TextDim);
            AddLabel(x, 398f, w, 18f, UIText.ShopPriceLabel, 12, InvUI.TextDim);
            priceText = AddLabel(x, 418f, w, 52f, "", 13, InvUI.TextColor, TextAnchor.UpperLeft);
            status = AddLabel(x, 472f, w, 18f, "", 11, InvUI.TextDim);
            buy = AddButton(x, 492f, w, 38f, UIText.ShopBuy, true, Buy);

            if (pickup.Count > 0) AddButton(16f, 550f, 300f, 34f, string.Format(UIText.ShopArrange, pickup.Count), false, ShowDelivery);
            AddButton(WindowSize.x - 156f, 550f, 140f, 34f, UIText.ShopLeave, false, Leave);
        }

        void BuildGoods(ShopOffer offer)
        {
            if (goodsRoot != null) Object.Destroy(goodsRoot.gameObject);
            goodsRects.Clear(); goodsItems.Clear();
            shownGoods = offer;
            goodsRoot = InvUI.Rect(Ui.ModeRoot, "goods");
            InvUI.TopLeft(goodsRoot, DetailX + 12f, GoodsTop, DetailW - 24f, GoodsRows * GoodsRowH);
            if (offer == null) return;

            float w = DetailW - 24f;
            string extras = Shops.DescribeExtras(offer.extras);
            int count = offer.gives != null ? offer.gives.Count : 0;
            int total = count + (extras.Length > 0 ? 1 : 0);
            int shown = total > GoodsRows ? GoodsRows - 1 : total;
            for (int i = 0; i < shown; i++)
            {
                RectTransform row = InvUI.Rect(goodsRoot, "row");
                InvUI.TopLeft(row, 0f, i * GoodsRowH, w, GoodsRowH - 2f);
                Image bg = InvUI.Img(row, "bg", InvUI.Cell);
                InvUI.Stretch(bg.rectTransform);
                ItemInstance item = i < count ? DisplayFor(offer.gives[i]) : null;
                string text = "+ " + extras;
                if (item != null)
                {
                    Vector2Int size = item.data.shape.GetSize(0);
                    float cell = Mathf.Min(17f, 34f / Mathf.Max(1, size.y), 52f / Mathf.Max(1, size.x));
                    RectTransform shape = ItemVisual.BuildShape(row, item, 0, cell, item.data.color, 1f);
                    shape.anchoredPosition = new Vector2(6f + (52f - size.x * cell) * 0.5f, -(GoodsRowH - 2f - size.y * cell) * 0.5f);
                    text = (offer.gives[i].count > 1 ? offer.gives[i].count + "x " : "") + item.GetName(Ui);
                    goodsRects.Add(row);
                    goodsItems.Add(item);
                }
                Text label = InvUI.Label(row, "name", text, 13, TextAnchor.MiddleLeft, item != null ? InvUI.TextColor : InvUI.Accent);
                InvUI.TopLeft(label.rectTransform, 68f, 0f, w - 76f, GoodsRowH - 2f);
            }
            if (shown < total)
            {
                StringBuilder rest = new StringBuilder();
                for (int i = shown; i < count; i++)
                {
                    if (rest.Length > 0) rest.Append(", ");
                    rest.Append(Shops.Describe(offer.gives[i].item, offer.gives[i].count));
                }
                if (extras.Length > 0) rest.Append(rest.Length > 0 ? ", " : "").Append(extras);
                Text more = InvUI.Label(goodsRoot, "more", "+ " + rest, 11, TextAnchor.UpperLeft, InvUI.TextDim);
                InvUI.TopLeft(more.rectTransform, 6f, shown * GoodsRowH + 2f, w - 12f, GoodsRowH - 4f);
            }
        }

        // ------------------------------------------------------------------ arrumação
        void BuildDelivery()
        {
            List<InventoryTab> tabs = new List<InventoryTab>();
            CollectTabs(new ItemContainer[] { pickup }, tabs);
            BuildBag(16f, 60f, 400f, 506f, 48f, tabs);
            pickupView = Ui.AddTray(pickup, 432f, 60f, 312f, 340f, 36f, UIText.ShopBoughtTray, UIText.ShopBoughtTrayHint);
            takeAll = AddButton(432f, 406f, 312f, 38f, UIText.ShopTakeAll, true, TakeAll);
            AddButton(432f, 450f, 312f, 30f, UIText.ShopBackToShop, false, ShowStore);
            AddLabel(16f, 508f, 728f, 18f, UIText.ShopArrangeHint, 11, InvUI.TextDim);
            Ui.AddInfoPanel(16f, 528f, WindowSize.x - 32f, 110f);
        }

        void ShowStore()
        {
            if (!delivering) return;
            delivering = false;
            Ui.RequestRelayout();
        }

        void ShowDelivery()
        {
            if (delivering) return;
            delivering = true;
            armed = null;
            Ui.RequestRelayout();
        }

        void Leave() { Ui.Close(); }

        public override bool Back()
        {
            if (delivering) { ShowStore(); return true; }
            if (armed == null) return false;
            armed = null;
            UpdateState();
            return true;
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (pickupView != null) pickupView.Tick(dt);
            if (armed != null && Time.unscaledTime - armedAt > ConfirmSeconds) { armed = null; UpdateState(); }
            if (!delivering && detailText != null) detailText.text = HoveredDescription();
        }

        string HoveredDescription()
        {
            for (int i = 0; i < goodsRects.Count; i++)
                if (InvUI.Hit(goodsRects[i], Ui.CursorPoint)) return goodsItems[i].GetDescription(Ui);
            return DescriptionOf(selected);
        }

        // ------------------------------------------------------------------ estado
        protected override void UpdateState()
        {
            if (delivering)
            {
                if (takeAll != null) takeAll.Set(UIText.ShopTakeAll, pickup.Count > 0);
                return;
            }
            if (buy == null) return;

            DropHiddenSelection();
            if (selected == null && offerList != null && offerList.Offers.Count > 0) selected = offerList.Offers[0];
            if (armed != null && armed != selected) armed = null;
            if (shownGoods != selected || goodsRoot == null) BuildGoods(selected);

            balances.text = Balances();
            if (selected == null)
            {
                detailTitle.text = ""; detailText.text = ""; priceText.text = ""; status.text = "";
                buy.Set(UIText.ShopBuy, false);
            }
            else
            {
                detailTitle.text = InvUI.Truncate(Shops.TitleOf(selected), 44);
                string reason;
                OfferState state = Shops.Check(visit, selected, out reason);
                List<ShopPrice> price = visit.PriceOf(selected);
                string why = "";
                bool affordable = state == OfferState.Available && Shops.CanPay(visit, price, out why);
                if (state == OfferState.Available) reason = why;
                int left = Shops.StockLeft(visit.Shop, selected);
                priceText.text = PriceDetail(price);
                status.text = !string.IsNullOrEmpty(reason) ? reason : (left > 0 ? string.Format(UIText.ShopStockLeft, left) : "");
                status.color = affordable ? InvUI.TextDim : new Color(0.9f, 0.45f, 0.38f, 1f);
                bool asking = armed == selected;
                buy.Set(asking ? string.Format(UIText.ShopConfirmBuy, Shops.Describe(price)) : UIText.ShopBuy, affordable, reason, asking);
            }
            if (offerList != null) offerList.Paint();
        }

        /// <summary>O que o jogador tem de cada coisa que a loja aceita.</summary>
        string Balances()
        {
            List<string> parts = new List<string>();
            List<string> seen = new List<string>();
            IList<ShopOffer> offers = offerList != null ? offerList.Offers : null;
            for (int i = 0; offers != null && i < offers.Count; i++)
            {
                List<ShopPrice> price = visit.PriceOf(offers[i]);
                for (int k = 0; k < price.Count; k++)
                {
                    ShopPrice p = price[k];
                    string name = NameOf(p);
                    if (seen.Contains(name)) continue;
                    seen.Add(name);
                    parts.Add(name + ": " + Shops.Balance(visit, p));
                }
            }
            return parts.Count == 0 ? "" : string.Format(UIText.ShopYourBalances, string.Join("   •   ", parts.ToArray()));
        }

        static string NameOf(ShopPrice p)
        {
            switch (p.kind)
            {
                case PriceKind.Coins: return Wallet.Normalize(p.currency);
                case PriceKind.Health: return UIText.ShopHealthName;
                case PriceKind.Sanity: return UIText.ShopSanityName;
                default: return p.payment != null ? p.payment.DisplayName : "?";
            }
        }

        string PriceDetail(List<ShopPrice> price)
        {
            if (price.Count == 0) return UIText.ShopFree;
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < price.Count; i++)
            {
                if (i > 0) text.Append('\n');
                bool ok = Shops.CanPayPart(visit, price[i]);
                text.Append(ok ? "● " : "<color=#e07060>○ ").Append(Shops.Describe(price[i]));
                text.Append("   <color=#8a8a80>(").Append(string.Format(UIText.ShopYouHave, Shops.Balance(visit, price[i]))).Append(")</color>");
                if (!ok) text.Append("</color>");
            }
            return text.ToString();
        }

        public override string CostLine(ShopOffer offer)
        {
            return string.Format(UIText.ShopPriceLine, Shops.Describe(visit.PriceOf(offer)));
        }

        public override string CardStatus(ShopOffer offer, out Color color, out bool dim)
        {
            string text = base.CardStatus(offer, out color, out dim);
            string why;
            if (dim || Shops.CanPay(visit, visit.PriceOf(offer), out why)) return text;
            color = new Color(0.9f, 0.45f, 0.38f, 1f);
            return why;
        }

        public override void Select(ShopOffer offer)
        {
            if (offer != selected) armed = null;
            base.Select(offer);
        }

        // ------------------------------------------------------------------ comprar
        void Buy()
        {
            if (selected == null) return;
            if (Shops.NeedsConfirmation(visit.PriceOf(selected)))
            {
                if (armed != selected) { armed = selected; armedAt = Time.unscaledTime; UpdateState(); return; }
                if (Time.unscaledTime - armedAt < ConfirmGuard) return;      // um aperto duplo sem querer não confirma
            }
            armed = null;
            ShopResult result = Shops.Buy(visit, selected);
            if (!result.ok)
            {
                Ui.Notify(result.reason);
                Ui.ModeSound(InvSound.DropReject);
                Ui.Invalidate();
                return;
            }
            Ui.ModeSound(InvSound.DropFit);
            string done = string.IsNullOrEmpty(result.summary) ? UIText.ShopBuyDone : UIText.ShopBuyDone + " " + string.Format(UIText.RewardReceived, result.summary);
            if (result.goods.Count > 0)
            {
                Hold(result.goods);
                done = UIText.ShopBoughtNoRoom;
                delivering = true;
                Ui.RequestRelayout();
            }
            Ui.Notify(done);
            Ui.Invalidate();
        }

        /// <summary>Guarda na retirada o que não coube na mochila.</summary>
        void Hold(List<ItemInstance> goods)
        {
            for (int i = 0; i < goods.Count; i++)
            {
                if (pickup.TryAdd(goods[i])) continue;
                if (!Rewards.DropAtFeet(goods[i], visit.Player)) Debug.LogWarning("[Shops] Não consegui pôr '" + goods[i] + "' no chão.");
            }
            goods.Clear();
        }
    }
}
