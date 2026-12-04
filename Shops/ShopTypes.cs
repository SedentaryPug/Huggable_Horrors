using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Como a loja funciona.</summary>
    public enum ShopMode
    {
        /// <summary>Compra: paga com moedas, vida, sanidade ou outra forma de pagamento. O inventário só aparece se faltar espaço.</summary>
        Buy,
        /// <summary>Troca: o jogador põe os itens pedidos na bandeja de troca e efetiva num botão.</summary>
        Barter
    }

    /// <summary>Com o que se paga numa loja de compra.</summary>
    public enum PriceKind
    {
        /// <summary>Moedas do grupo (Wallet).</summary>
        Coins,
        /// <summary>Vida de quem compra (nunca mata).</summary>
        Health,
        /// <summary>Sanidade de quem compra.</summary>
        Sanity,
        /// <summary>Forma de pagamento própria: um asset ShopPayment.</summary>
        Custom
    }

    /// <summary>Se uma oferta pode ser feita agora e, se não, por quê.</summary>
    public enum OfferState
    {
        Available,
        SoldOut,
        /// <summary>As condições da oferta não passaram.</summary>
        Locked,
        /// <summary>O jogador já tem um item que não pode repetir.</summary>
        AlreadyOwned,
        /// <summary>O pagamento (compra) ou a bandeja (troca) não cobre.</summary>
        CannotPay,
        /// <summary>Oferta mal configurada.</summary>
        Invalid
    }

    /// <summary>Um item e a quantidade.</summary>
    [Serializable]
    public class ShopStack
    {
        public ItemData item;
        [Min(1)] public int count = 1;

        public ShopStack() { }
        public ShopStack(ItemData item, int count) { this.item = item; this.count = count; }
    }

    /// <summary>Uma parte do preço.</summary>
    [Serializable]
    public class ShopPrice
    {
        public PriceKind kind = PriceKind.Coins;
        [Min(0)] public int amount = 10;
        [Tooltip("Coins: nome da moeda (vazio = moedas).")]
        public string currency = "";
        [Tooltip("Custom: a forma de pagamento (Create > HorrorFPS > Shop Payment).")]
        public ShopPayment payment;
    }

    /// <summary>Uma oferta da loja: o que o NPC dá e o que pede.</summary>
    [Serializable]
    public class ShopOffer
    {
        [Tooltip("Id estável: o estoque fica no save com ele. Preenchido sozinho.")]
        public string id = "";
        [Tooltip("Nome mostrado. Vazio = o nome do primeiro item.")]
        public string title = "";
        [TextArea(1, 3)] public string description = "";
        [Tooltip("Os itens que o NPC dá.")]
        public List<ShopStack> gives = new List<ShopStack>();
        [Tooltip("Outros ganhos além dos itens (cura, diário, memória do NPC...). Opcional.")]
        public RewardBundle extras = new RewardBundle();
        [Tooltip("TROCA: os itens que o NPC pede.")]
        public List<ShopStack> wants = new List<ShopStack>();
        [Tooltip("COMPRA: o preço. Várias linhas = paga todas juntas. Vazio = de graça.")]
        public List<ShopPrice> price = new List<ShopPrice>();
        [Tooltip("Quantas vezes a oferta pode ser feita no jogo todo (somando os jogadores). 0 = sem limite.")]
        [Min(0)] public int stock = 0;
        [Tooltip("A oferta só é liberada quando todas as condições passam.")]
        public List<DialogueCondition> conditions = new List<DialogueCondition>();
        [Tooltip("Texto mostrado quando as condições não passam. Vazio = a oferta fica escondida.")]
        public string lockedText = "";
        [Tooltip("Sinal enviado aos objetivos de missão quando a oferta é feita. Vazio = nenhum.")]
        public string questSignal = "";
    }

    /// <summary>Como o NPC trata o jogador, conforme o que ele lembra. Vale a primeira atitude cujas condições passam.</summary>
    [Serializable]
    public class ShopAttitude
    {
        [Tooltip("Nome só para você se organizar.")]
        public string label = "";
        [Tooltip("Ex.: Remembers 'me_agrediu', ou Impression menor que 0.")]
        public List<DialogueCondition> conditions = new List<DialogueCondition>();
        [Tooltip("Não atende o jogador.")]
        public bool refuse;
        [Tooltip("Preço em %: 50 = pede 50% a mais; -25 = 25% de desconto. Na troca, vale para os itens que empilham.")]
        [Range(-90, 300)] public int priceChange;
        [Tooltip("O que o NPC diz.")]
        public string line = "";
    }

    /// <summary>O que aconteceu numa compra ou troca.</summary>
    public class ShopResult
    {
        public bool ok;
        public OfferState state = OfferState.Available;
        /// <summary>Por que não deu (pronto para a tela).</summary>
        public string reason = "";
        /// <summary>Compra: o que não coube no inventário. Troca: tudo que o NPC deixou, para o jogador pegar.</summary>
        public readonly List<ItemInstance> goods = new List<ItemInstance>();
        /// <summary>Resumo do que veio além dos itens da lista 'goods' (extras, itens no chão).</summary>
        public string summary = "";
    }
}
