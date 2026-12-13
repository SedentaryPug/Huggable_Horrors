using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Um vendedor ou trocador na cena: ao interagir, abre a loja (de compra ou de troca, conforme o Shop). Se o objeto (ou um
    /// pai) tiver um Dialogue Actor, a loja usa a memória daquele NPC. Para vender no meio de uma conversa, use a ação de diálogo
    /// "Open Shop" em vez deste componente.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Shops/Shop Interactable")]
    public class ShopInteractable : Interactable
    {
        [Header("Loja")]
        [SerializeField] ShopData shop;
        [Tooltip("Verbo da dica.")]
        [SerializeField] string openVerb = UIText.ShopOpenVerb;
        [Tooltip("Variável (bool) exigida para negociar, ex.: 'loja_aberta'. Vazio = sempre aberta.")]
        [SerializeField] string requiredVariable = "";
        [SerializeField] string lockedMessage = UIText.ShopClosed;

        [Tooltip("Disparado a cada compra ou troca efetivada nesta loja, com este objeto como vendedor.")]
        public UnityEvent onTraded = new UnityEvent();

        public ShopData Shop { get { return shop; } set { shop = value; } }

        protected override string DefaultVerb { get { return openVerb; } }

        void OnEnable() { Shops.Completed += OnCompleted; }
        void OnDisable() { Shops.Completed -= OnCompleted; }

        void OnCompleted(ShopVisit visit, ShopOffer offer)
        {
            if (visit.Merchant == gameObject) onTraded.Invoke();
        }

        bool IsOpenFor(PlayerContext p)
        {
            if (shop == null || PlayerRef.Find<InventoryScreen>(p) == null) return false;
            return string.IsNullOrEmpty(requiredVariable) || FrameworkBridge.GetBool(requiredVariable);
        }

        public override bool CanInteract(PlayerContext p) { return IsOpenFor(p); }

        public override string GetBlockedReason(PlayerContext p) { return lockedMessage; }

        public override void Interact(PlayerContext p)
        {
            Shops.Open(shop, p, gameObject);
        }

        /// <summary>Repõe o estoque (para ligar a um UnityEvent).</summary>
        public void Restock() { Shops.Restock(shop); }
    }
}
