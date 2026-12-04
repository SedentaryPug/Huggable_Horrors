using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Pagamento com um contador do jogo (almas, favores, fichas...). O saldo é a variável numérica: dê com uma recompensa
    /// Add Counter, com a ação de diálogo Add Number ou por código (GameSession.AddInt).
    /// </summary>
    [CreateAssetMenu(menuName = "HorrorFPS/Shop Payment/Counter", fileName = "NewCounterPayment")]
    public class CounterPayment : ShopPayment
    {
        [Tooltip("Nome da variável numérica que serve de saldo.")]
        public string variable = "almas";
        [Tooltip("A tela pede um segundo aperto antes de pagar.")]
        public bool confirmTwice;

        public override int Balance(PlayerContext payer)
        {
            return string.IsNullOrEmpty(variable) ? 0 : Mathf.Max(0, GameSession.GetInt(variable));
        }

        public override bool Pay(PlayerContext payer, int amount)
        {
            if (string.IsNullOrEmpty(variable) || !CanPay(payer, amount)) return false;
            if (amount > 0) GameSession.AddInt(variable, -amount);
            return true;
        }

        public override void Refund(PlayerContext payer, int amount)
        {
            if (!string.IsNullOrEmpty(variable) && amount > 0) GameSession.AddInt(variable, amount);
        }

        public override bool NeedsConfirmation { get { return confirmTwice; } }
    }
}
