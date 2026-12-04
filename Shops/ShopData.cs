using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Uma loja (asset). Crie em Create > HorrorFPS > Shop e arraste para um Shop Interactable no NPC, ou abra por uma ação de
    /// diálogo (Open Shop). O estoque usado fica no save ("shop.&lt;loja&gt;.&lt;oferta&gt;.n").
    /// </summary>
    [CreateAssetMenu(menuName = "HorrorFPS/Shop", fileName = "NewShop")]
    public class ShopData : ScriptableObject
    {
        [Tooltip("Id estável e único (vai para o save). Vazio = nome do asset.")]
        public string id = "";
        public string merchantName = "Mercador";
        public ShopMode mode = ShopMode.Buy;
        [Tooltip("Fala mostrada no topo da tela.")]
        [TextArea(1, 3)] public string greeting = "";
        [Tooltip("Id do NPC na memória. Vazio = o Dialogue Actor do objeto da loja.")]
        public string npcId = "";

        [Header("Pagamento com o corpo")]
        [Tooltip("Compra com vida: quanto de vida precisa sobrar. Comprar nunca mata.")]
        [Min(1)] public int minHealthLeft = 10;
        [Tooltip("Compra com sanidade: quanto de sanidade precisa sobrar.")]
        [Min(0)] public int minSanityLeft = 10;

        [Header("Como o NPC trata o jogador (memória)")]
        public List<ShopAttitude> attitudes = new List<ShopAttitude>();

        [Header("Ofertas")]
        public List<ShopOffer> offers = new List<ShopOffer>();

        public string Id { get { return string.IsNullOrEmpty(id) ? name : id; } }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = name.Trim().ToLowerInvariant().Replace(' ', '_');
            EnsureOfferIds();
        }

        /// <summary>Dá um id a cada oferta e troca ids repetidos (duplicar um elemento no Inspector copia o id).</summary>
        public void EnsureOfferIds()
        {
            if (offers == null) return;
            HashSet<string> used = new HashSet<string>();
            for (int i = 0; i < offers.Count; i++)
            {
                ShopOffer o = offers[i];
                if (o == null) continue;
                if (string.IsNullOrEmpty(o.id) || used.Contains(o.id)) o.id = HorrorUtil.NewId();
                used.Add(o.id);
            }
        }
    }
}
