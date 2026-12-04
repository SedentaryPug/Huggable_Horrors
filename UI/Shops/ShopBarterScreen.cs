using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Tela de TROCA. À esquerda a mochila; no meio a bandeja de troca (o jogador põe ali o que o NPC pede), o botão EFETIVAR TROCA
    /// e a retirada (o que o NPC deixou); à direita a mercadoria dele, em cartões. A mercadoria só passa a existir como item quando
    /// a troca é efetivada: antes disso não há o que pegar. Fechar a tela devolve ao lugar tudo o que não foi trocado.
    /// </summary>
    public class ShopBarterScreen : ShopScreenBase
    {
        class Origin
        {
            public ItemContainer container;
            public Vector2Int pos;
            public int rot;
        }

        const float BagX = 16f, BagW = 330f;
        const float MidX = 362f, MidW = 330f;
        const float GoodsX = 708f;
        const float Top = 60f, Bottom = 568f;

        ListContainer offered;
        TrayView offeredView, pickupView;
        Text checklist;
        ScreenButtonView confirm, separate, takeAll;
        Origin pending;
        bool hooked;
        readonly Dictionary<string, Origin> origins = new Dictionary<string, Origin>();
        readonly List<ItemContainer> trays = new List<ItemContainer>();

        public ShopBarterScreen(ShopVisit visit) : base(visit) { }

        public override string Title { get { return string.Format(UIText.ShopBarterTitle, visit.Shop.merchantName.ToUpperInvariant()); } }
        public override Vector2 WindowSize { get { return new Vector2(1160f, 700f); } }

        protected override void BuildContent()
        {
            offered = owner.EnsureManualContainer(OfferContainerId, UIText.ShopOfferContainer);
            trays.Clear();
            trays.Add(offered);
            if (!hooked) { offered.ItemAdded += OnOffered; hooked = true; }

            List<InventoryTab> tabs = new List<InventoryTab>();
            List<ShopOffer> offers = new List<ShopOffer>();
            visit.GetVisibleOffers(offers);
            for (int i = 0; i < offers.Count; i++)
            {
                List<ShopStack> wants = visit.WantsOf(offers[i]);
                for (int k = 0; k < wants.Count; k++) AddTab(wants[k].item, tabs);     // ele pede uma chave? as chaves aparecem
            }
            BuildBag(BagX, Top, BagW, Bottom, 40f, tabs);

            offeredView = Ui.AddTray(offered, MidX, Top, MidW, 150f, 32f, UIText.ShopOfferTray, UIText.ShopOfferTrayHint);
            checklist = AddLabel(MidX, 214f, MidW, 90f, "", 12, InvUI.TextColor, TextAnchor.UpperLeft);
            confirm = AddButton(MidX, 306f, MidW, 40f, UIText.ShopConfirmBarter, true, Confirm);
            separate = AddButton(MidX, 352f, MidW, 28f, UIText.ShopSeparate, false, Separate);
            pickupView = Ui.AddTray(pickup, MidX, 388f, MidW, 146f, 32f, UIText.ShopPickupTray, UIText.ShopPickupTrayHint);
            takeAll = AddButton(MidX, 540f, MidW, 28f, UIText.ShopTakeAll, false, TakeAll);

            float goodsW = WindowSize.x - GoodsX - 16f;
            AddLabel(GoodsX, Top, goodsW, 20f, string.Format(UIText.ShopGoodsLabel, visit.Shop.merchantName.ToUpperInvariant()), 12, InvUI.Accent);
            offerList = Ui.AddView(new OfferListView(Ui, this, Ui.ModeRoot, GoodsX, Top + 22f, goodsW, Bottom - Top - 22f));

            Ui.AddInfoPanel(16f, 576f, WindowSize.x - 32f, 110f);
        }

        public override void Teardown()
        {
            base.Teardown();
            offeredView = null; pickupView = null; checklist = null;
            confirm = null; separate = null; takeAll = null;
        }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (offeredView != null) offeredView.Tick(dt);
            if (pickupView != null) pickupView.Tick(dt);
        }

        // ------------------------------------------------------------------ estado
        protected override void UpdateState()
        {
            pending = null;
            if (offered == null || confirm == null) return;
            DropHiddenSelection();
            if (selected == null) AutoSelect();

            string reason = UIText.ShopPickAnOffer, missing = "";
            OfferState state = OfferState.Invalid;
            if (selected != null) state = Shops.Check(visit, selected, out reason);
            bool available = selected != null && state == OfferState.Available;
            bool covered = available && Shops.Covers(visit, selected, trays, out missing);

            checklist.text = Checklist(available, reason);
            confirm.Set(UIText.ShopConfirmBarter, covered, available ? missing : reason);
            separate.Set(UIText.ShopSeparate, available && !covered, available ? "" : reason);
            takeAll.Set(UIText.ShopTakeAll, pickup.Count > 0);
            if (offerList != null) offerList.Paint();
        }

        /// <summary>Se o que está na bandeja serve para uma única oferta, ela já fica escolhida.</summary>
        void AutoSelect()
        {
            if (offered.Count == 0) return;
            List<ShopOffer> offers = new List<ShopOffer>();
            visit.GetVisibleOffers(offers);
            ShopOffer only = null;
            for (int i = 0; i < offers.Count; i++)
            {
                string unused;
                if (Shops.Check(visit, offers[i], out unused) != OfferState.Available || !Shops.Covers(visit, offers[i], trays, out unused)) continue;
                if (only != null) return;
                only = offers[i];
            }
            selected = only;
        }

        string Checklist(bool available, string reason)
        {
            if (selected == null) return UIText.ShopPickAnOffer;
            StringBuilder text = new StringBuilder();
            text.Append("<b>").Append(InvUI.Truncate(Shops.TitleOf(selected), 40)).Append("</b>");
            if (!available) return text.Append("\n<color=#e07060>").Append(reason).Append("</color>").ToString();
            List<ShopStack> wants = visit.WantsOf(selected);
            for (int i = 0; i < wants.Count; i++)
            {
                ShopStack want = wants[i];
                int have = Shops.CountOffered(owner, want.item, trays);
                bool ok = have >= want.count;
                text.Append(ok ? "\n<color=#80e090>● " : "\n<color=#e07060>○ ");
                text.Append(Shops.Describe(want.item, want.count)).Append("  (").Append(Mathf.Min(have, want.count)).Append('/').Append(want.count).Append(')');
                if (want.item.IsCarryOnly && have > offered.CountOf(want.item.Id)) text.Append("  ").Append(UIText.ShopInHand);
                text.Append("</color>");
            }
            return text.ToString();
        }

        public override string CostLine(ShopOffer offer)
        {
            return string.Format(UIText.ShopWants, Shops.Describe(visit.WantsOf(offer)));
        }

        public override string CardStatus(ShopOffer offer, out Color color, out bool dim)
        {
            string text = base.CardStatus(offer, out color, out dim);
            string unused;
            if (dim || !Shops.Covers(visit, offer, trays, out unused)) return text;
            color = new Color(0.5f, 0.9f, 0.56f, 1f);
            return text.Length == 0 ? UIText.ShopReady : UIText.ShopReady + "  •  " + text;
        }

        // ------------------------------------------------------------------ ações
        void Confirm()
        {
            if (selected == null) return;
            ShopResult result = Shops.Barter(visit, selected, trays, pickup);
            if (!result.ok)
            {
                Ui.Notify(result.reason);
                Ui.ModeSound(InvSound.DropReject);
            }
            else
            {
                Ui.ModeSound(InvSound.DropSwap);
                Ui.Notify(string.IsNullOrEmpty(result.summary) ? UIText.ShopBarterDone : UIText.ShopBarterDone + " " + string.Format(UIText.RewardReceived, result.summary));
            }
            Ui.Invalidate();
        }

        /// <summary>Atalho: leva para a bandeja o que a oferta escolhida ainda pede (primeiro o que não está equipado).</summary>
        void Separate()
        {
            if (selected == null) return;
            List<ShopStack> wants = visit.WantsOf(selected);
            List<string> unequipped = new List<string>();
            bool moved = false;
            for (int w = 0; w < wants.Count; w++)
            {
                int need = wants[w].count - Shops.CountOffered(owner, wants[w].item, trays);
                for (int pass = 0; pass < 2 && need > 0; pass++)
                {
                    List<ItemInstance> found = ItemsOf(wants[w].item);
                    for (int i = 0; i < found.Count && need > 0; i++)
                    {
                        ItemInstance item = found[i];
                        bool equipped = owner.IsEquipped(item);
                        if (equipped != (pass == 1)) continue;
                        int take = Mathf.Min(need, item.stack);
                        string name = item.GetName(Ui);
                        if (!Offer(item, take)) continue;
                        if (equipped) unequipped.Add(name);
                        need -= take;
                        moved = true;
                    }
                }
            }
            if (!moved)
            {
                string missing;
                Shops.Covers(visit, selected, trays, out missing);
                Ui.Notify(missing);
                Ui.ModeSound(InvSound.DropReject);
            }
            else Ui.ModeSound(InvSound.DropTray);
            if (unequipped.Count > 0) Ui.Notify(string.Format(UIText.ShopUnequipped, string.Join(", ", unequipped.ToArray())));
            Ui.Invalidate();
        }

        List<ItemInstance> ItemsOf(ItemData data)
        {
            List<ItemInstance> list = new List<ItemInstance>();
            for (int i = 0; i < owner.Containers.Count; i++)
            {
                ItemContainer c = owner.Containers[i];
                if (c == offered) continue;
                for (int k = c.Items.Count - 1; k >= 0; k--) if (c.Items[k].data == data) list.Add(c.Items[k]);
            }
            return list;
        }

        /// <summary>Põe 'amount' unidades na bandeja, lembrando de onde saíram.</summary>
        bool Offer(ItemInstance item, int amount)
        {
            if (owner.IsEquipped(item)) owner.Unequip(item);
            pending = OriginOf(item);
            bool ok = ItemTransfer.Ok(ItemTransfer.Move(item, offered, amount));
            pending = null;
            return ok;
        }

        protected override void AddShopEntries(ItemInstance item, List<ItemMenu.Entry> entries)
        {
            ItemInstance it = item;
            if (item.container == offered)
            {
                entries.Add(new ItemMenu.Entry(UIText.ShopReturnItem, () => Return(it)));
                return;
            }
            int amount = item.stack;
            if (selected != null)
            {
                List<ShopStack> wants = visit.WantsOf(selected);
                for (int i = 0; i < wants.Count; i++)
                {
                    if (wants[i].item != item.data) continue;
                    int need = wants[i].count - Shops.CountOffered(owner, item.data, trays);
                    if (need > 0) amount = Mathf.Min(need, item.stack);       // da pilha, só o que falta
                }
            }
            int units = amount;
            string label = item.stack > 1 ? UIText.ShopOfferThis + " (" + units + ")" : UIText.ShopOfferThis;
            entries.Add(new ItemMenu.Entry(label, () =>
            {
                if (Offer(it, units)) Ui.ModeSound(InvSound.DropTray);
                Ui.Invalidate();
            }));
        }

        void Return(ItemInstance item)
        {
            Origin origin;
            if (!(origins.TryGetValue(item.uid, out origin) && TryReturn(item, origin))) Stow(item);
            else Ui.ModeSound(InvSound.ReturnToOrigin);
            Ui.Invalidate();
        }

        // ------------------------------------------------------------------ arrasto
        public override bool CanDrop(ItemInstance held, ContainerView view, out string reason)
        {
            if (!base.CanDrop(held, view, out reason)) return false;
            if (view.Container != null && view.Container == pickup && held.container != pickup)
            {
                reason = UIText.ShopPickupOnlyOwn;
                return false;
            }
            return true;
        }

        public override void BeforeDrop(ItemInstance held, ContainerView view)
        {
            pending = null;
            if (view.Container == null || view.Container != offered || held.container == offered) return;
            if (owner.IsEquipped(held)) owner.Unequip(held);        // o que vai à mesa deixa de estar equipado
            pending = OriginOf(held);
        }

        static Origin OriginOf(ItemInstance item)
        {
            Origin o = new Origin();
            o.container = item.container;
            o.pos = item.gridPos;
            o.rot = item.rotation;
            return o;
        }

        void OnOffered(ItemContainer container, ItemInstance item)
        {
            if (item != null && pending != null) origins[item.uid] = pending;
        }

        bool TryReturn(ItemInstance item, Origin origin)
        {
            ItemContainer home = origin.container;
            if (home == null || home == offered || home == pickup || home.Owner != owner) return false;
            GridContainer grid = home as GridContainer;
            if (grid != null && grid.CanPlace(item, origin.pos, origin.rot)) return ItemTransfer.Ok(ItemTransfer.DropOnGrid(item, grid, origin.pos, origin.rot));
            return ItemTransfer.Ok(ItemTransfer.Move(item, home));
        }

        protected override void ReturnOffered(List<string> dropped)
        {
            if (offered == null) return;
            if (hooked) { offered.ItemAdded -= OnOffered; hooked = false; }
            List<ItemInstance> items = new List<ItemInstance>(offered.Items);
            for (int i = 0; i < items.Count; i++)
            {
                Origin origin;
                if (origins.TryGetValue(items[i].uid, out origin) && TryReturn(items[i], origin)) continue;
                Leftover(items[i], dropped);
            }
            origins.Clear();
        }
    }
}
