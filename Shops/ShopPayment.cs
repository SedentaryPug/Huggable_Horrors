using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Forma de pagamento própria, para o que não é moeda, vida ou sanidade. Para criar uma nova: herde desta classe (um arquivo
    /// com o nome da classe), dê um [CreateAssetMenu], crie o asset e escolha "Custom" no preço da oferta. Veja CounterPayment.
    /// </summary>
    public abstract class ShopPayment : ScriptableObject
    {
        [Tooltip("Nome mostrado no preço (ex.: almas).")]
        [SerializeField] string displayName = "";

        public string DisplayName
        {
            get { return string.IsNullOrEmpty(displayName) ? name : displayName; }
            set { displayName = value; }
        }

        /// <summary>Quanto o jogador tem agora.</summary>
        public abstract int Balance(PlayerContext payer);

        public virtual bool CanPay(PlayerContext payer, int amount)
        {
            return amount <= 0 || Balance(payer) >= amount;
        }

        /// <summary>Tira o valor. Tudo ou nada: false = não mexeu em nada.</summary>
        public abstract bool Pay(PlayerContext payer, int amount);

        /// <summary>Devolve o valor (outra parte do preço falhou depois desta).</summary>
        public abstract void Refund(PlayerContext payer, int amount);

        /// <summary>Texto do preço, ex.: "3 almas".</summary>
        public virtual string Describe(int amount) { return amount + " " + DisplayName; }

        /// <summary>True = a tela pede um segundo aperto antes de pagar (pagamento que dói).</summary>
        public virtual bool NeedsConfirmation { get { return false; } }
    }
}
