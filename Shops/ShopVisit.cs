using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Um jogador numa loja: quem é o NPC (para a memória), como ele trata este jogador, quais ofertas aparecem e os preços
    /// já com o desconto ou o acréscimo.
    /// </summary>
    public class ShopVisit
    {
        public ShopData Shop { get; private set; }
        public PlayerContext Player { get; private set; }
        /// <summary>O objeto do NPC na cena (pode ser nulo).</summary>
        public GameObject Merchant { get; private set; }
        public string NpcId { get; private set; }

        readonly bool hadMerchant;
        readonly DialogueContext context;

        public ShopVisit(ShopData shop, PlayerContext player, GameObject merchant = null)
        {
            Shop = shop;
            Player = player;
            Merchant = merchant;
            hadMerchant = merchant != null;

            DialogueActor actor = merchant != null ? merchant.GetComponentInParent<DialogueActor>() : null;
            bool written = shop != null && !string.IsNullOrEmpty(shop.npcId);
            NpcId = written ? shop.npcId : NpcMemory.IdOf(actor);

            context = new DialogueContext();
            context.Player = player;
            context.Speaker = written ? null : actor;
            context.NpcId = NpcId;
        }

        /// <summary>O NPC saiu de cena (destruído ou desligado) com a loja aberta?</summary>
        public bool MerchantGone
        {
            get { return hadMerchant && (Merchant == null || !Merchant.activeInHierarchy); }
        }

        /// <summary>A primeira atitude cujas condições passam (ou nula).</summary>
        public ShopAttitude Attitude
        {
            get
            {
                if (Shop == null || Shop.attitudes == null) return null;
                for (int i = 0; i < Shop.attitudes.Count; i++)
                {
                    ShopAttitude a = Shop.attitudes[i];
                    if (a != null && DialogueConditions.All(a.conditions, context)) return a;
                }
                return null;
            }
        }

        public bool Refused
        {
            get { ShopAttitude a = Attitude; return a != null && a.refuse; }
        }

        /// <summary>O que o NPC diz: a fala da atitude ou, sem ela, a saudação da loja.</summary>
        public string Line
        {
            get
            {
                ShopAttitude a = Attitude;
                if (a != null && !string.IsNullOrEmpty(a.line)) return a.line;
                return Shop != null ? Shop.greeting : "";
            }
        }

        public int PriceChange
        {
            get { ShopAttitude a = Attitude; return a != null ? a.priceChange : 0; }
        }

        public bool IsUnlocked(ShopOffer offer)
        {
            return offer != null && DialogueConditions.All(offer.conditions, context);
        }

        /// <summary>Ofertas que aparecem na tela: as liberadas e as bloqueadas que têm texto de bloqueio.</summary>
        public void GetVisibleOffers(List<ShopOffer> buffer)
        {
            buffer.Clear();
            if (Shop == null || Shop.offers == null) return;
            for (int i = 0; i < Shop.offers.Count; i++)
            {
                ShopOffer o = Shop.offers[i];
                if (o == null) continue;
                if (!string.IsNullOrEmpty(o.lockedText) || IsUnlocked(o)) buffer.Add(o);
            }
        }

        /// <summary>O preço da oferta para este jogador, com linhas iguais somadas.</summary>
        public List<ShopPrice> PriceOf(ShopOffer offer)
        {
            List<ShopPrice> result = new List<ShopPrice>();
            if (offer == null || offer.price == null) return result;
            int change = PriceChange;
            for (int i = 0; i < offer.price.Count; i++)
            {
                ShopPrice p = offer.price[i];
                if (p == null || p.amount <= 0) continue;
                ShopPrice same = null;
                for (int k = 0; k < result.Count; k++)
                    if (result[k].kind == p.kind
                        && (p.kind != PriceKind.Coins || Wallet.Normalize(result[k].currency) == Wallet.Normalize(p.currency))
                        && (p.kind != PriceKind.Custom || result[k].payment == p.payment)) { same = result[k]; break; }
                if (same != null) { same.amount += p.amount; continue; }
                ShopPrice copy = new ShopPrice();
                copy.kind = p.kind; copy.amount = p.amount; copy.currency = p.currency; copy.payment = p.payment;
                result.Add(copy);
            }
            for (int i = 0; i < result.Count; i++) result[i].amount = Scale(result[i].amount, change);
            return result;
        }

        /// <summary>Os itens que o NPC pede deste jogador, com linhas do mesmo item somadas.</summary>
        public List<ShopStack> WantsOf(ShopOffer offer)
        {
            List<ShopStack> result = new List<ShopStack>();
            if (offer == null || offer.wants == null) return result;
            for (int i = 0; i < offer.wants.Count; i++)
            {
                ShopStack w = offer.wants[i];
                if (w == null || w.item == null) continue;
                ShopStack same = null;
                for (int k = 0; k < result.Count; k++) if (result[k].item == w.item) { same = result[k]; break; }
                if (same != null) same.count += Mathf.Max(1, w.count);
                else result.Add(new ShopStack(w.item, Mathf.Max(1, w.count)));
            }
            int change = PriceChange;
            for (int i = 0; i < result.Count; i++)
                if (result[i].item.stackable) result[i].count = Scale(result[i].count, change);      // peça única não vira duas
            return result;
        }

        /// <summary>Aplica a porcentagem arredondando contra quem paga no acréscimo e a favor no desconto. Nunca zera.</summary>
        public static int Scale(int amount, int percent)
        {
            if (amount <= 0 || percent == 0) return amount;
            long raw = (long)amount * (100 + Mathf.Max(-99, percent));
            long result = percent > 0 ? (raw + 99L) / 100L : raw / 100L;
            if (result < 1L) return 1;
            return result > int.MaxValue ? int.MaxValue : (int)result;
        }
    }
}
