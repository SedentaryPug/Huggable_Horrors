using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// O que as telas de troca e de compra têm em comum: a fala do vendedor, a mercadoria em cartões, a "retirada" (onde ficam os
    /// itens que já são do jogador mas ainda não foram guardados), o menu dos itens e a limpeza ao fechar.
    /// </summary>
    public abstract class ShopScreenBase : InventoryScreenMode
    {
        public const string OfferContainerId = InventoryOwner.ShopContainerPrefix + "oferta";
        public const string PickupContainerId = InventoryOwner.ShopContainerPrefix + "retirada";

        const float ClickGuard = 0.2f;          // o aperto que abriu a loja não conta como aperto dentro dela
        const float MessageSeconds = 4.5f;
        const float RefreshEvery = 0.25f;       // vida, sanidade e condições mudam sem o inventário mudar

        protected readonly ShopVisit visit;
        protected InventoryOwner owner;
        protected ListContainer pickup;
        protected OfferListView offerList;
        protected ShopOffer selected;

        Text message;
        string messageText = "";
        float messageUntil, openedAt, refreshIn;
        bool opened, listening;
        readonly Dictionary<ShopStack, ItemInstance> displays = new Dictionary<ShopStack, ItemInstance>();
        readonly List<ShopOffer> visible = new List<ShopOffer>();

        public ShopVisit Visit { get { return visit; } }
        public ShopOffer Selected { get { return selected; } }

        protected ShopScreenBase(ShopVisit visit) { this.visit = visit; }

        public override bool ShouldClose
        {
            get { return visit.MerchantGone || visit.Player == null || visit.Player.IsDead || ReviveApi.IsDowned(visit.Player); }
        }

        // ------------------------------------------------------------------ montagem
        public override void Build()
        {
            owner = Ui.Owner;
            if (!opened)
            {
                opened = true;
                openedAt = Time.unscaledTime;
                Shops.Changed += OnShopChanged;
                listening = true;
            }
            pickup = owner.EnsureManualContainer(PickupContainerId, UIText.ShopPickupContainer);

            float half = WindowSize.x * 0.5f;
            Text greeting = InvUI.Label(Ui.ModeRoot, "greeting", Greeting(), 12, TextAnchor.MiddleLeft, InvUI.TextDim);
            InvUI.TopLeft(greeting.rectTransform, 16f, 32f, half - 24f, 24f);
            message = InvUI.Label(Ui.ModeRoot, "message", "", 13, TextAnchor.MiddleRight, InvUI.Accent);
            InvUI.TopLeft(message.rectTransform, half, 30f, half - 16f, 28f);

            BuildContent();
            UpdateState();
        }

        string Greeting()
        {
            string line = visit.Line;
            string text = string.IsNullOrEmpty(line) ? "" : "\"" + line + "\"";
            int change = visit.PriceChange;
            if (change == 0) return text;
            string note = change > 0 ? UIText.ShopAsksMore : UIText.ShopAsksLess;
            return text.Length == 0 ? note : text + "  •  " + note;
        }

        protected abstract void BuildContent();
        /// <summary>Atualiza textos e botões a partir do estado atual.</summary>
        protected abstract void UpdateState();

        public override void Teardown()
        {
            message = null;
            offerList = null;
        }

        public override void Refresh() { UpdateState(); }

        public override void Tick(float dt)
        {
            refreshIn -= dt;
            if (refreshIn <= 0f) { refreshIn = RefreshEvery; UpdateState(); }
            if (message != null) message.text = Time.unscaledTime < messageUntil ? messageText : "";
        }

        public override bool ShowMessage(string text)
        {
            messageText = text;
            messageUntil = Time.unscaledTime + MessageSeconds;
            if (message != null) message.text = text;
            return true;
        }

        void OnShopChanged(ShopData shop)
        {
            if (shop == visit.Shop && Ui != null) Ui.Invalidate();      // outro jogador mexeu no estoque
        }

        protected ScreenButtonView AddButton(float x, float y, float w, float h, string text, bool primary, System.Action onPress)
        {
            return Ui.AddView(new ScreenButtonView(Ui, Ui.ModeRoot, x, y, w, h, text, primary, onPress));
        }

        protected Text AddLabel(float x, float y, float w, float h, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            Text t = InvUI.Label(Ui.ModeRoot, "label", text, size, anchor, color);
            InvUI.TopLeft(t.rectTransform, x, y, w, h);
            return t;
        }

        /// <summary>Abas especiais (Chaves, Registros...) onde há algum dos itens, para mostrar junto da mochila.</summary>
        protected void CollectTabs(IList<ItemContainer> containers, List<InventoryTab> tabs)
        {
            for (int i = 0; i < containers.Count; i++)
            {
                IReadOnlyList<ItemInstance> items = containers[i].Items;
                for (int k = 0; k < items.Count; k++) AddTab(items[k].data, tabs);
            }
        }

        protected void AddTab(ItemData data, List<InventoryTab> tabs)
        {
            if (data == null) return;
            InventoryTab tab = data.ResolvedTab;
            if (tab != InventoryTab.Bag && !tabs.Contains(tab) && owner.HasTab(tab)) tabs.Add(tab);
        }

        /// <summary>A mochila e, embaixo, as abas especiais pedidas.</summary>
        protected void BuildBag(float x, float y, float width, float bottom, float cell, List<InventoryTab> tabs)
        {
            const float TabListH = 106f;        // cabeçalho + 3 linhas
            AddLabel(x, y, width, 20f, UIText.ShopBagLabel, 12, InvUI.Accent);
            float top = y + 22f;
            float used = Ui.AddOwnerColumn(x, top, width, bottom - top - tabs.Count * TabListH, cell, InventoryTab.Bag, 6);
            float next = top + used;
            for (int i = 0; i < tabs.Count; i++) next += Ui.AddOwnerColumn(x, next, width, TabListH, cell, tabs[i], 3);
        }

        // ------------------------------------------------------------------ ofertas
        /// <summary>Um item "de vitrine": existe só para desenhar e descrever a mercadoria.</summary>
        public ItemInstance DisplayFor(ShopStack stack)
        {
            if (stack == null || stack.item == null) return null;
            ItemInstance item;
            if (!displays.TryGetValue(stack, out item))
            {
                item = new ItemInstance(stack.item, stack.count);
                displays.Add(stack, item);
            }
            return item;
        }

        /// <summary>Tira a escolha se a oferta deixou de aparecer.</summary>
        protected void DropHiddenSelection()
        {
            if (selected == null) return;
            visit.GetVisibleOffers(visible);
            if (!visible.Contains(selected)) selected = null;
        }

        public virtual void Select(ShopOffer offer)
        {
            if (offer == selected) return;
            selected = offer;
            Ui.ModeSound(InvSound.MenuMove);
            UpdateState();
        }

        /// <summary>"Pede: ..." (troca) ou "Preço: ..." (compra).</summary>
        public abstract string CostLine(ShopOffer offer);

        /// <summary>A linha de situação do cartão. 'dim' apaga o cartão (não dá para fazer agora).</summary>
        public virtual string CardStatus(ShopOffer offer, out Color color, out bool dim)
        {
            string reason;
            OfferState state = Shops.Check(visit, offer, out reason);
            int left = Shops.StockLeft(visit.Shop, offer);
            string stock = left > 0 ? string.Format(UIText.ShopStockLeft, left) : "";
            dim = state != OfferState.Available;
            color = InvUI.TextDim;
            return dim ? reason : stock;
        }

        // ------------------------------------------------------------------ entrada
        public override bool Click(ContainerView view, Vector2 screenPoint)
        {
            ScreenButtonView button = view as ScreenButtonView;
            OfferListView list = view as OfferListView;
            if (button == null && list == null) return false;
            if (Time.unscaledTime - openedAt < ClickGuard) return true;
            if (button != null) button.Press();
            else
            {
                ShopOffer offer = list.OfferAt(screenPoint);
                if (offer != null) Select(offer);
            }
            return true;
        }

        public override bool CanDrop(ItemInstance held, ContainerView view, out string reason)
        {
            reason = "";
            return !(view is ScreenButtonView) && !(view is OfferListView);
        }

        public override bool WriteInfo(ItemInstance item, ContainerView view)
        {
            if (item != null) return false;                 // um item de verdade: o painel normal
            OfferListView list = view as OfferListView;
            ShopOffer offer = null;
            if (list != null)
            {
                ItemInstance shown = list.ItemAt(Ui.CursorPoint);
                if (shown != null) { Ui.ShowItemInfo(shown); return true; }
                offer = list.OfferAt(Ui.CursorPoint);
            }
            if (offer == null) offer = selected;
            if (offer == null) return false;
            Ui.SetInfo(Shops.TitleOf(offer), CostLine(offer), DescriptionOf(offer));
            return true;
        }

        protected string DescriptionOf(ShopOffer offer)
        {
            if (offer == null) return "";
            if (!string.IsNullOrEmpty(offer.description)) return offer.description;
            ItemInstance first = offer.gives != null && offer.gives.Count > 0 ? DisplayFor(offer.gives[0]) : null;
            return first != null ? first.GetDescription(Ui) : "";
        }

        public override void BuildMenu(ItemInstance item, List<ItemMenu.Entry> entries)
        {
            if (item.container == pickup)
            {
                ItemInstance it = item;
                entries.Add(new ItemMenu.Entry(UIText.ShopStow, () => Stow(it)));
            }
            AddShopEntries(item, entries);
            Ui.AddItemEntries(entries, item);
        }

        protected virtual void AddShopEntries(ItemInstance item, List<ItemMenu.Entry> entries) { }

        // ------------------------------------------------------------------ guardar
        protected void Stow(ItemInstance item)
        {
            if (owner.StowItem(item)) Ui.ModeSound(InvSound.DropFit);
            else
            {
                Ui.Notify(string.Format(UIText.ShopNoRoom, Shops.Describe(item.data, item.stack)));
                Ui.ModeSound(InvSound.DropReject);
            }
            Ui.Invalidate();
        }

        /// <summary>Guarda tudo o que está na retirada; avisa o que não coube.</summary>
        protected void TakeAll()
        {
            if (pickup == null) return;
            List<ItemInstance> items = new List<ItemInstance>(pickup.Items);
            List<string> stuck = new List<string>();
            for (int i = 0; i < items.Count; i++)
                if (!owner.StowItem(items[i])) stuck.Add(Shops.Describe(items[i].data, items[i].stack));
            if (stuck.Count > 0)
            {
                Ui.Notify(string.Format(UIText.ShopNoRoom, string.Join(", ", stuck.ToArray())));
                Ui.ModeSound(InvSound.DropReject);
            }
            else Ui.ModeSound(InvSound.DropFit);
            Ui.Invalidate();
        }

        // ------------------------------------------------------------------ fechar
        public override void Closing()
        {
            if (listening) { Shops.Changed -= OnShopChanged; listening = false; }
            if (owner == null) return;
            List<string> dropped = new List<string>();
            ReturnOffered(dropped);
            if (pickup != null)
            {
                List<ItemInstance> items = new List<ItemInstance>(pickup.Items);
                for (int i = 0; i < items.Count; i++) Leftover(items[i], dropped);
            }
            if (dropped.Count > 0) PlayerMessages.Show(visit.Player, string.Format(UIText.ShopLeftOnFloor, string.Join(", ", dropped.ToArray())));
        }

        /// <summary>Devolve o que o jogador pôs à mesa e não foi trocado.</summary>
        protected virtual void ReturnOffered(List<string> dropped) { }

        /// <summary>Um item que é do jogador e precisa sair de um contêiner da loja: guarda, ou deixa no chão se não couber.</summary>
        protected void Leftover(ItemInstance item, List<string> dropped)
        {
            if (item == null || item.data == null || item.container == null || owner.StowItem(item)) return;
            string name = Shops.Describe(item.data, item.stack);
            if (item.data.canDrop) owner.Drop(item, true);
            else
            {
                ItemContainer from = item.container;
                from.Remove(item);
                if (!Rewards.DropAtFeet(item, visit.Player)) { from.TryAdd(item); return; }      // continua guardado: nada se perde
            }
            dropped.Add(name);
        }
    }
}
