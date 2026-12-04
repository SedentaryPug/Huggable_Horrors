using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// As regras do comércio: estoque, preço, compra e troca. As telas só mostram o que isto decide.
    ///
    ///   Shops.Open(loja, jogador, npc);                 // abre a tela (compra ou troca, conforme a loja)
    ///   var visita = new ShopVisit(loja, jogador, npc);
    ///   ShopResult r = Shops.Buy(visita, oferta);       // paga e entrega; r.goods = o que não coube
    ///   ShopResult t = Shops.Barter(visita, oferta, bandejas, retirada);
    ///
    /// Nada acontece pela metade: se qualquer parte do pagamento falha, o que já saiu volta. O que o jogador pagou nunca some:
    /// item sem lugar volta para quem chamou (ou cai aos pés).
    /// </summary>
    public static class Shops
    {
        public const string KeyPrefix = "shop.";
        const string Reason = "shop";

        /// <summary>O estoque de uma loja mudou (outro jogador pode estar com ela aberta).</summary>
        public static event Action<ShopData> Changed;
        /// <summary>Uma compra ou troca foi efetivada.</summary>
        public static event Action<ShopVisit, ShopOffer> Completed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; Completed = null; }

        // ------------------------------------------------------------------ abrir

        /// <summary>Abre a loja na tela do jogador. 'merchant' é o objeto do NPC (para a memória). Falso se não abriu.</summary>
        public static bool Open(ShopData shop, PlayerContext player, GameObject merchant = null)
        {
            if (shop == null || player == null) { Debug.LogWarning("[Shops] Open sem loja ou sem jogador."); return false; }
            ShopVisit visit = new ShopVisit(shop, player, merchant);
            if (visit.Refused)
            {
                PlayerMessages.Show(player, string.IsNullOrEmpty(visit.Line) ? string.Format(UIText.ShopRefused, shop.merchantName) : visit.Line);
                return false;
            }
            InventoryScreen screen = PlayerRef.Find<InventoryScreen>(player);
            if (screen == null) { Debug.LogWarning("[Shops] O jogador não tem Inventory Screen."); return false; }
            InventoryScreenMode mode;
            if (shop.mode == ShopMode.Barter) mode = new ShopBarterScreen(visit);
            else mode = new ShopBuyScreen(visit);
            return screen.OpenMode(mode);
        }

        // ------------------------------------------------------------------ estoque

        static string StockKey(ShopData shop, ShopOffer offer) { return KeyPrefix + shop.Id + "." + offer.id + ".n"; }

        /// <summary>Quantas vezes a oferta já foi feita.</summary>
        public static int TimesDone(ShopData shop, ShopOffer offer)
        {
            return shop == null || offer == null ? 0 : GameSession.GetInt(StockKey(shop, offer));
        }

        /// <summary>Quantas vezes ainda dá para fazer. -1 = sem limite.</summary>
        public static int StockLeft(ShopData shop, ShopOffer offer)
        {
            if (offer == null || offer.stock <= 0) return -1;
            return Mathf.Max(0, offer.stock - TimesDone(shop, offer));
        }

        /// <summary>Repõe o estoque de todas as ofertas (ex.: num novo capítulo, por um UnityEvent do Shop Interactable).</summary>
        public static void Restock(ShopData shop)
        {
            if (shop == null || shop.offers == null) return;
            for (int i = 0; i < shop.offers.Count; i++)
                if (shop.offers[i] != null) GameSession.Remove(StockKey(shop, shop.offers[i]));
            RaiseChanged(shop);
        }

        static void MarkDone(ShopData shop, ShopOffer offer)
        {
            GameSession.AddInt(StockKey(shop, offer), 1);
        }

        // ------------------------------------------------------------------ textos

        public static string TitleOf(ShopOffer offer)
        {
            if (offer == null) return "";
            if (!string.IsNullOrEmpty(offer.title)) return offer.title;
            if (offer.gives != null)
                for (int i = 0; i < offer.gives.Count; i++)
                    if (offer.gives[i] != null && offer.gives[i].item != null) return Describe(offer.gives[i].item, offer.gives[i].count);
            if (offer.extras != null && !string.IsNullOrEmpty(offer.extras.label)) return offer.extras.label;
            return UIText.ShopOfferFallback;
        }

        /// <summary>"Munição" ou "3x Munição".</summary>
        public static string Describe(ItemData item, int count)
        {
            if (item == null) return "?";
            return count > 1 ? count + "x " + item.DisplayNameBase : item.DisplayNameBase;
        }

        public static string Describe(List<ShopStack> stacks)
        {
            if (stacks == null || stacks.Count == 0) return "";
            List<string> parts = new List<string>(stacks.Count);
            for (int i = 0; i < stacks.Count; i++)
                if (stacks[i] != null && stacks[i].item != null) parts.Add(Describe(stacks[i].item, stacks[i].count));
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>
        /// O que vem junto dos itens numa oferta (moedas, sanidade, cura...). Variáveis, memórias e missões não aparecem; um
        /// contador (almas, favores) aparece com o 'Label' do pacote, se houver.
        /// </summary>
        public static string DescribeExtras(RewardBundle extras)
        {
            if (extras == null || extras.IsEmpty) return "";
            List<string> parts = new List<string>();
            for (int i = 0; i < extras.rewards.Count; i++)
            {
                Reward r = extras.rewards[i];
                if (r == null) continue;
                switch (r.kind)
                {
                    case RewardKind.Item:
                        ItemData data = r.item != null ? r.item : ItemDatabase.Find(r.key);
                        if (data != null) parts.Add(Describe(data, Mathf.Max(1, r.amount)));
                        break;
                    case RewardKind.Coins: parts.Add(Signed(r.amount) + " " + Wallet.Normalize(r.key)); break;
                    case RewardKind.Sanity:
                    case RewardKind.SanityAll: parts.Add(string.Format(UIText.RewardSanity, Signed(r.amount))); break;
                    case RewardKind.Heal: parts.Add(string.Format(UIText.RewardHeal, r.amount)); break;
                    case RewardKind.JournalEntry: parts.Add(UIText.ShopExtraRecord); break;
                }
            }
            string counter = CounterLabel(extras);
            if (counter.Length > 0) parts.Add(counter);
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>O 'Label' do pacote, quando ele soma num contador (que não tem nome próprio para mostrar).</summary>
        static string CounterLabel(RewardBundle extras)
        {
            if (extras == null || extras.rewards == null || string.IsNullOrEmpty(extras.label)) return "";
            for (int i = 0; i < extras.rewards.Count; i++)
                if (extras.rewards[i] != null && extras.rewards[i].kind == RewardKind.AddCounter) return extras.label;
            return "";
        }

        static string Signed(int value) { return value > 0 ? "+" + value : value.ToString(); }

        public static string Describe(ShopPrice price)
        {
            if (price == null) return "";
            switch (price.kind)
            {
                case PriceKind.Coins: return price.amount + " " + Wallet.Normalize(price.currency);
                case PriceKind.Health: return string.Format(UIText.ShopPriceHealth, price.amount);
                case PriceKind.Sanity: return string.Format(UIText.ShopPriceSanity, price.amount);
                default: return price.payment != null ? price.payment.Describe(price.amount) : "?";
            }
        }

        public static string Describe(List<ShopPrice> price)
        {
            if (price == null || price.Count == 0) return UIText.ShopFree;
            List<string> parts = new List<string>(price.Count);
            for (int i = 0; i < price.Count; i++) parts.Add(Describe(price[i]));
            return string.Join(" + ", parts.ToArray());
        }

        // ------------------------------------------------------------------ pagamento

        /// <summary>Quanto o jogador tem daquilo com que o preço é pago.</summary>
        public static int Balance(ShopVisit visit, ShopPrice price)
        {
            if (visit == null || price == null) return 0;
            switch (price.kind)
            {
                case PriceKind.Coins:
                    return Wallet.Get(visit.Player, price.currency);
                case PriceKind.Health:
                    {
                        StatsComponent stats = StatsOf(visit.Player);
                        return stats != null ? Mathf.FloorToInt(stats.GetCurrent(StatType.Health) + 0.001f) : 0;
                    }
                case PriceKind.Sanity:
                    {
                        SanityComponent sanity = SanityComponent.Of(visit.Player);
                        return sanity != null ? Mathf.FloorToInt(sanity.Points + 0.001f) : 0;
                    }
                default:
                    return price.payment != null ? price.payment.Balance(visit.Player) : 0;
            }
        }

        /// <summary>O jogador consegue pagar esta parte do preço?</summary>
        public static bool CanPayPart(ShopVisit visit, ShopPrice price)
        {
            if (price.amount <= 0) return true;
            switch (price.kind)
            {
                case PriceKind.Coins:
                    return Wallet.CanAfford(visit.Player, price.amount, price.currency);
                case PriceKind.Health:
                    {
                        StatsComponent stats = StatsOf(visit.Player);
                        return stats != null && stats.GetCurrent(StatType.Health) - price.amount >= Mathf.Max(1, visit.Shop.minHealthLeft);
                    }
                case PriceKind.Sanity:
                    {
                        SanityComponent sanity = SanityComponent.Of(visit.Player);
                        return sanity != null && sanity.Points - price.amount >= Mathf.Max(0, visit.Shop.minSanityLeft);
                    }
                default:
                    return price.payment != null && price.payment.CanPay(visit.Player, price.amount);
            }
        }

        public static bool CanPay(ShopVisit visit, List<ShopPrice> price, out string reason)
        {
            reason = "";
            if (visit == null || visit.Player == null) return false;
            if (price == null) return true;
            for (int i = 0; i < price.Count; i++)
            {
                if (CanPayPart(visit, price[i])) continue;
                ShopPrice p = price[i];
                if (p.kind == PriceKind.Health) reason = string.Format(UIText.ShopHealthTooLow, Mathf.Max(1, visit.Shop.minHealthLeft));
                else if (p.kind == PriceKind.Sanity) reason = string.Format(UIText.ShopSanityTooLow, Mathf.Max(0, visit.Shop.minSanityLeft));
                else reason = string.Format(UIText.ShopMissing, Describe(p));
                return false;
            }
            return true;
        }

        /// <summary>O preço machuca (vida, sanidade ou um pagamento que pede): a tela exige um segundo aperto.</summary>
        public static bool NeedsConfirmation(List<ShopPrice> price)
        {
            if (price == null) return false;
            for (int i = 0; i < price.Count; i++)
            {
                if (price[i].kind == PriceKind.Health || price[i].kind == PriceKind.Sanity) return true;
                if (price[i].kind == PriceKind.Custom && price[i].payment != null && price[i].payment.NeedsConfirmation) return true;
            }
            return false;
        }

        static bool Pay(ShopVisit visit, ShopPrice price)
        {
            if (price.amount <= 0) return true;
            if (!CanPayPart(visit, price)) return false;
            switch (price.kind)
            {
                case PriceKind.Coins:
                    return Wallet.TrySpend(visit.Player, price.amount, price.currency);
                case PriceKind.Health:
                    StatsOf(visit.Player).Modify(StatType.Health, -price.amount);      // direto: armadura e invulnerabilidade não entram na conta
                    DialogueBridge.Shake(visit.Player, 0.35f);
                    return true;
                case PriceKind.Sanity:
                    SanityComponent.Of(visit.Player).Add(-price.amount, Reason);
                    return true;
                default:
                    return price.payment.Pay(visit.Player, price.amount);
            }
        }

        static void Refund(ShopVisit visit, ShopPrice price)
        {
            if (price.amount <= 0) return;
            switch (price.kind)
            {
                case PriceKind.Coins:
                    Wallet.Add(visit.Player, price.amount, price.currency);
                    break;
                case PriceKind.Health:
                    StatsOf(visit.Player).Modify(StatType.Health, price.amount);
                    break;
                case PriceKind.Sanity:
                    SanityComponent.Of(visit.Player).Add(price.amount, Reason);
                    break;
                default:
                    price.payment.Refund(visit.Player, price.amount);
                    break;
            }
        }

        static StatsComponent StatsOf(PlayerContext p)
        {
            return p != null ? p.GetComponentInChildren<StatsComponent>(true) : null;
        }

        // ------------------------------------------------------------------ pode fazer?

        /// <summary>Tudo menos o pagamento: configuração, condições, estoque e itens que não repetem.</summary>
        public static OfferState Check(ShopVisit visit, ShopOffer offer, out string reason)
        {
            reason = "";
            if (visit == null || visit.Shop == null || visit.Player == null || offer == null) return Fail(OfferState.Invalid, UIText.ShopBroken, out reason);
            InventoryOwner inv = DialogueBridge.InventoryOf(visit.Player);
            if (inv == null) return Fail(OfferState.Invalid, UIText.ShopBroken, out reason);

            bool gives = false;
            if (offer.gives != null)
                for (int i = 0; i < offer.gives.Count; i++)
                {
                    if (offer.gives[i] == null || offer.gives[i].item == null) return Fail(OfferState.Invalid, UIText.ShopBroken, out reason);
                    gives = true;
                }
            if (!gives && (offer.extras == null || offer.extras.IsEmpty)) return Fail(OfferState.Invalid, UIText.ShopBroken, out reason);

            List<ShopStack> wants = null;
            if (visit.Shop.mode == ShopMode.Barter)
            {
                wants = visit.WantsOf(offer);
                if (wants.Count == 0) return Fail(OfferState.Invalid, UIText.ShopBroken, out reason);
            }
            else if (offer.price != null)
                for (int i = 0; i < offer.price.Count; i++)
                {
                    ShopPrice p = offer.price[i];
                    if (p != null && p.amount > 0 && p.kind == PriceKind.Custom && p.payment == null) return Fail(OfferState.Invalid, UIText.ShopBroken, out reason);
                }

            if (!visit.IsUnlocked(offer))
                return Fail(OfferState.Locked, string.IsNullOrEmpty(offer.lockedText) ? UIText.ShopLocked : offer.lockedText, out reason);
            if (StockLeft(visit.Shop, offer) == 0) return Fail(OfferState.SoldOut, UIText.ShopSoldOut, out reason);

            if (offer.gives != null)
                for (int i = 0; i < offer.gives.Count; i++)
                {
                    ItemData item = offer.gives[i].item;
                    if (!inv.BlocksDuplicate(item) || Asks(wants, item)) continue;     // trocar um por outro igual não é repetir
                    return Fail(OfferState.AlreadyOwned, string.Format(UIText.ShopAlreadyOwned, item.DisplayNameBase), out reason);
                }
            return OfferState.Available;
        }

        static OfferState Fail(OfferState state, string why, out string reason)
        {
            reason = why;
            return state;
        }

        static bool Asks(List<ShopStack> wants, ItemData item)
        {
            if (wants == null) return false;
            for (int i = 0; i < wants.Count; i++) if (wants[i].item == item) return true;
            return false;
        }

        // ------------------------------------------------------------------ compra

        /// <summary>
        /// Paga e entrega. Em 'goods' do resultado ficam os itens que NÃO couberam no inventário: já são do jogador, e quem chamou
        /// precisa dar um lugar a eles (a tela abre a mochila; sem tela, use DropGoods).
        /// </summary>
        public static ShopResult Buy(ShopVisit visit, ShopOffer offer)
        {
            ShopResult result = new ShopResult();
            result.state = Check(visit, offer, out result.reason);
            if (result.state == OfferState.Available && visit.Shop.mode != ShopMode.Buy) result.state = Fail(OfferState.Invalid, UIText.ShopBroken, out result.reason);
            if (result.state == OfferState.Available && visit.Refused) result.state = Fail(OfferState.Locked, string.Format(UIText.ShopRefused, visit.Shop.merchantName), out result.reason);
            if (result.state != OfferState.Available) return result;

            List<ShopPrice> price = visit.PriceOf(offer);
            if (!CanPay(visit, price, out result.reason)) { result.state = OfferState.CannotPay; return result; }
            int paid = 0;
            while (paid < price.Count && Pay(visit, price[paid])) paid++;
            if (paid < price.Count)
            {
                for (int i = paid - 1; i >= 0; i--) Refund(visit, price[i]);
                result.state = OfferState.CannotPay;
                result.reason = UIText.ShopPaymentFailed;
                return result;
            }
            MarkDone(visit.Shop, offer);

            InventoryOwner inv = DialogueBridge.InventoryOf(visit.Player);
            List<ItemInstance> goods = CreateGoods(offer);
            for (int i = 0; i < goods.Count; i++)
            {
                ItemInstance item = goods[i];
                if (item.data.IsCarryOnly) { PutOnFloor(item, visit.Player, result); continue; }      // item de carregar não vai para a mochila
                inv.AddInstance(item);
                if (item.container == null && item.stack > 0) result.goods.Add(item);
            }
            Finish(visit, offer, result);
            return result;
        }

        /// <summary>Joga aos pés do jogador o que sobrou de uma compra (para quem usa Buy sem a tela).</summary>
        public static void DropGoods(ShopResult result, PlayerContext player)
        {
            if (result == null) return;
            for (int i = 0; i < result.goods.Count; i++) Rewards.DropAtFeet(result.goods[i], player);
            result.goods.Clear();
        }

        // ------------------------------------------------------------------ troca

        /// <summary>Quantas unidades do item o jogador está oferecendo: o que está nas bandejas e, se for item de carregar, o que está nas mãos.</summary>
        public static int CountOffered(InventoryOwner inv, ItemData item, IList<ItemContainer> trays)
        {
            if (item == null) return 0;
            int n = 0;
            if (trays != null)
                for (int i = 0; i < trays.Count; i++) if (trays[i] != null) n += trays[i].CountOf(item.Id);
            if (inv != null && item.IsCarryOnly)
            {
                List<ItemInstance> held = new List<ItemInstance>();
                inv.GetCarried(held);
                for (int i = 0; i < held.Count; i++) if (held[i].data == item) n += held[i].stack;
            }
            return n;
        }

        /// <summary>O que está oferecido cobre o pedido? 'missing' descreve o que falta.</summary>
        public static bool Covers(ShopVisit visit, ShopOffer offer, IList<ItemContainer> trays, out string missing)
        {
            missing = "";
            if (visit == null) return false;
            InventoryOwner inv = DialogueBridge.InventoryOf(visit.Player);
            List<ShopStack> wants = visit.WantsOf(offer);
            if (wants.Count == 0) return false;
            List<ShopStack> lack = new List<ShopStack>();
            for (int i = 0; i < wants.Count; i++)
            {
                int have = CountOffered(inv, wants[i].item, trays);
                if (have < wants[i].count) lack.Add(new ShopStack(wants[i].item, wants[i].count - have));
            }
            if (lack.Count == 0) return true;
            missing = string.Format(UIText.ShopMissing, Describe(lack));
            return false;
        }

        /// <summary>
        /// Efetiva a troca: tira das bandejas (e das mãos, para itens de carregar) exatamente o que foi pedido e põe em 'pickup'
        /// o que o NPC deixa, para o jogador pegar. O que sobrar nas bandejas continua lá. Sem tudo o que é pedido, nada muda.
        /// </summary>
        public static ShopResult Barter(ShopVisit visit, ShopOffer offer, IList<ItemContainer> trays, ItemContainer pickup)
        {
            ShopResult result = new ShopResult();
            result.state = Check(visit, offer, out result.reason);
            if (result.state == OfferState.Available && (visit.Shop.mode != ShopMode.Barter || pickup == null)) result.state = Fail(OfferState.Invalid, UIText.ShopBroken, out result.reason);
            if (result.state == OfferState.Available && visit.Refused) result.state = Fail(OfferState.Locked, string.Format(UIText.ShopRefused, visit.Shop.merchantName), out result.reason);
            if (result.state != OfferState.Available) return result;
            if (!Covers(visit, offer, trays, out result.reason)) { result.state = OfferState.CannotPay; return result; }

            InventoryOwner inv = DialogueBridge.InventoryOf(visit.Player);
            List<ShopStack> wants = visit.WantsOf(offer);
            MarkDone(visit.Shop, offer);
            for (int i = 0; i < wants.Count; i++) Consume(inv, wants[i], trays);

            List<ItemInstance> goods = CreateGoods(offer);
            for (int i = 0; i < goods.Count; i++)
            {
                ItemInstance item = goods[i];
                if (item.data.IsCarryOnly || !pickup.TryAdd(item)) { PutOnFloor(item, visit.Player, result); continue; }
                ItemInstance placed = item.container != null ? item : pickup.FindFirst(item.data.Id);     // pode ter juntado numa pilha
                if (placed == null) continue;
                if (!result.goods.Contains(placed)) result.goods.Add(placed);
                if (inv != null) inv.NotifyAcquired(placed);
            }
            Finish(visit, offer, result);
            return result;
        }

        static void Consume(InventoryOwner inv, ShopStack want, IList<ItemContainer> trays)
        {
            int left = want.count;
            if (trays != null)
                for (int i = 0; i < trays.Count && left > 0; i++) if (trays[i] != null) left -= trays[i].RemoveUnits(want.item.Id, left);
            if (left <= 0 || inv == null || !want.item.IsCarryOnly) return;
            List<ItemInstance> held = new List<ItemInstance>();
            inv.GetCarried(held);
            for (int i = 0; i < held.Count && left > 0; i++)
                if (held[i].data == want.item) { left -= held[i].stack; inv.ConsumeHeld(held[i]); }
        }

        // ------------------------------------------------------------------ comum

        static List<ItemInstance> CreateGoods(ShopOffer offer)
        {
            List<ItemInstance> list = new List<ItemInstance>();
            if (offer.gives == null) return list;
            for (int i = 0; i < offer.gives.Count; i++)
            {
                ItemData data = offer.gives[i].item;
                int count = data.AllowsDuplicates ? Mathf.Max(1, offer.gives[i].count) : 1;
                while (count > 0)
                {
                    int stack = data.stackable ? Mathf.Min(count, Mathf.Max(1, data.maxStack)) : 1;
                    list.Add(new ItemInstance(data, stack));
                    count -= stack;
                }
            }
            return list;
        }

        static void PutOnFloor(ItemInstance item, PlayerContext player, ShopResult result)
        {
            string text = string.Format(UIText.RewardOnFloor, Describe(item.data, item.stack));
            if (!Rewards.DropAtFeet(item, player)) { Debug.LogWarning("[Shops] Não consegui pôr '" + item + "' no chão."); return; }
            result.summary = Rewards.Join(result.summary, text);
        }

        static void Finish(ShopVisit visit, ShopOffer offer, ShopResult result)
        {
            result.ok = true;
            result.summary = Rewards.Join(result.summary, Rewards.Grant(offer.extras, visit.Player, visit.NpcId));
            result.summary = Rewards.Join(result.summary, CounterLabel(offer.extras));
            if (!string.IsNullOrEmpty(offer.questSignal)) Quests.Signal(offer.questSignal, 1);
            RaiseChanged(visit.Shop);
            Action<ShopVisit, ShopOffer> h = Completed;
            if (h == null) return;
            try { h(visit, offer); }
            catch (Exception e) { Debug.LogException(e); }       // um ouvinte com erro não desfaz o negócio
        }

        static void RaiseChanged(ShopData shop)
        {
            Action<ShopData> h = Changed;
            if (h == null) return;
            try { h(shop); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
