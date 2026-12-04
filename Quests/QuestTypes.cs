using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    public enum QuestState
    {
        NotStarted = 0,
        Active = 1,
        /// <summary>Etapas cumpridas: falta voltar e receber a recompensa.</summary>
        ReadyToTurnIn = 2,
        Completed = 3,
        Failed = 4
    }

    public enum QuestGoalKind
    {
        /// <summary>Uma variável do jogo fica verdadeira (ou, com quantidade maior que 1, um contador chega nela).</summary>
        Variable,
        /// <summary>Um sinal é enviado (Quests.Signal / Quest Actions / ação de diálogo) 'Quantidade' vezes com a etapa ativa.</summary>
        Signal,
        /// <summary>O grupo junta 'Quantidade' do item nos inventários.</summary>
        HaveItem,
        /// <summary>O item é entregue numa conversa (ação Deliver Quest).</summary>
        DeliverItem,
        /// <summary>Pelo menos um jogador sobrevive 'Segundos' com a etapa ativa.</summary>
        Survive
    }

    /// <summary>Uma coisa a fazer numa etapa de missão.</summary>
    [Serializable]
    public class QuestGoal
    {
        [Tooltip("Texto mostrado na lista de objetivos.")]
        public string text = "Novo objetivo";
        public QuestGoalKind kind = QuestGoalKind.Signal;
        [Tooltip("Variable: nome da variável. Signal: nome do sinal.")]
        public string key = "";
        [Tooltip("HaveItem / DeliverItem: qual item.")]
        public ItemData item;
        [Tooltip("Quantas vezes / quantas unidades.")]
        public int count = 1;
        [Tooltip("Survive: quantos segundos.")]
        public float seconds = 60f;
        [Tooltip("Extra: não é preciso cumprir para a missão avançar.")]
        public bool optional;
        [Tooltip("Recompensa extra dada ao cumprir este objetivo (normalmente nos extras).")]
        public RewardBundle bonus = new RewardBundle();

        /// <summary>Valor que completa o objetivo (nunca menor que 1).</summary>
        public int TargetCount
        {
            get { return kind == QuestGoalKind.Survive ? Mathf.Max(1, Mathf.CeilToInt(seconds)) : Mathf.Max(1, count); }
        }
    }

    /// <summary>Uma etapa: todos os objetivos obrigatórios dela precisam ser cumpridos para ir à próxima.</summary>
    [Serializable]
    public class QuestStage
    {
        [Tooltip("Texto que explica esta etapa (aparece na lista de objetivos). Opcional.")]
        public string description = "";
        public List<QuestGoal> goals = new List<QuestGoal>();
    }
}
