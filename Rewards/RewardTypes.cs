using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    public enum RewardKind
    {
        /// <summary>Item(ns) para o inventário (o que não couber cai no chão).</summary>
        Item,
        /// <summary>Moedas na carteira do grupo (quantidade negativa tira).</summary>
        Coins,
        /// <summary>Sanidade de quem recebe.</summary>
        Sanity,
        /// <summary>Sanidade de todos os jogadores.</summary>
        SanityAll,
        /// <summary>Recupera vida de quem recebe.</summary>
        Heal,
        /// <summary>Libera uma entrada do diário.</summary>
        JournalEntry,
        /// <summary>Liga uma variável do jogo (quantidade negativa desliga).</summary>
        SetVariable,
        /// <summary>Soma num contador do jogo.</summary>
        AddCounter,
        /// <summary>Um NPC passa a lembrar de uma ação de quem recebe.</summary>
        Memory,
        /// <summary>Começa outra missão.</summary>
        StartQuest
    }

    /// <summary>Uma recompensa (ou punição). Os campos usados dependem do tipo.</summary>
    [Serializable]
    public class Reward
    {
        public RewardKind kind = RewardKind.Item;
        [Tooltip("Item: qual item.")]
        public ItemData item;
        [Tooltip("Coins: moeda (vazio = moedas). Journal Entry: id da entrada. Variável / contador: nome. Memory: id da ação. Start Quest: id da missão.")]
        public string key = "";
        [Tooltip("Memory: id do NPC que vai lembrar. Vazio = o NPC da missão.")]
        public string npc = "";
        [Tooltip("Quantidade. Negativa tira moedas ou sanidade e desliga a variável.")]
        public int amount = 1;
    }

    /// <summary>Um pacote de recompensas entregue junto.</summary>
    [Serializable]
    public class RewardBundle
    {
        [Tooltip("Nome do pacote, só para você se organizar (útil nas escolhas).")]
        public string label = "";
        public List<Reward> rewards = new List<Reward>();

        public bool IsEmpty { get { return rewards == null || rewards.Count == 0; } }
    }
}
