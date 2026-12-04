using System;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Moedas do grupo: uma carteira só para todos os jogadores, guardada no save ("wallet.&lt;moeda&gt;"). Dá para ter mais de um
    /// tipo de moeda (o nome é livre; vazio = "moedas"). As funções recebem o jogador para que, se um dia a carteira virar
    /// individual, quem chama não precise mudar.
    /// </summary>
    public static class Wallet
    {
        public const string DefaultCurrency = "moedas";
        const string KeyPrefix = "wallet.";

        /// <summary>(moeda, saldo novo)</summary>
        public static event Action<string, int> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Changed = null; }

        public static string Normalize(string currency)
        {
            string c = currency == null ? string.Empty : currency.Trim();
            return c.Length == 0 ? DefaultCurrency : c;
        }

        public static int Get(PlayerContext player = null, string currency = null)
        {
            return Mathf.Max(0, GameSession.GetInt(KeyPrefix + Normalize(currency)));
        }

        /// <summary>Soma (ou tira, se negativo) sem deixar o saldo ficar abaixo de zero. Devolve o saldo novo.</summary>
        public static int Add(PlayerContext player, int amount, string currency = null)
        {
            string name = Normalize(currency);
            int before = Get(player, name);
            long wanted = (long)before + amount;
            int after = wanted < 0L ? 0 : (wanted > int.MaxValue ? int.MaxValue : (int)wanted);
            if (after == before) return before;
            GameSession.SetInt(KeyPrefix + name, after);
            Action<string, int> h = Changed;
            if (h != null) h(name, after);
            return after;
        }

        public static bool CanAfford(PlayerContext player, int price, string currency = null)
        {
            return price <= 0 || Get(player, currency) >= price;
        }

        /// <summary>Paga o preço se houver saldo. False (sem mexer em nada) se não houver.</summary>
        public static bool TrySpend(PlayerContext player, int price, string currency = null)
        {
            if (price <= 0) return true;
            if (!CanAfford(player, price, currency)) return false;
            Add(player, -price, currency);
            return true;
        }
    }
}
