using System;
using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    public enum MemoryTone
    {
        Neutral,
        Good,
        Bad
    }

    public enum MemoryReportMode
    {
        /// <summary>Só os NPCs com NPC Witness que virem (ou ouvirem) a ação.</summary>
        Witnesses,
        /// <summary>Um NPC específico, tendo visto ou não.</summary>
        Npc,
        /// <summary>Todo mundo fica sabendo na hora.</summary>
        Everyone
    }

    /// <summary>Uma ação dos jogadores que NPCs podem lembrar. Definida no Memory Catalog.</summary>
    [Serializable]
    public class MemoryEntry
    {
        [Tooltip("Id único, sem espaços (ex.: ajudou_enfermeira).")]
        public string id = "";
        [Tooltip("Anotação para você: o que essa ação significa.")]
        [TextArea(1, 3)] public string description = "";
        [Tooltip("Boa, ruim ou neutra: entra na 'impressão' que o NPC tem dos jogadores.")]
        public MemoryTone tone = MemoryTone.Neutral;
        [Tooltip("Peso na impressão (0 conta como 1).")]
        public int weight = 1;
        [Tooltip("Minutos de jogo até o NPC esquecer. 0 = nunca esquece.")]
        public float forgetAfterMinutes;
        [Tooltip("A notícia chega aos outros NPCs, mesmo sem terem visto.")]
        public bool spreads;
        [Tooltip("Segundos de jogo até a notícia chegar aos outros.")]
        public float spreadDelaySeconds = 60f;
        [Tooltip("Não mostra o aviso 'vai se lembrar disso'.")]
        public bool silent;
        [Tooltip("Aviso próprio ({0} = nome do NPC). Vazio = texto padrão.")]
        public string announceText = "";

        public int Weight { get { return Mathf.Max(1, weight); } }
    }

    /// <summary>Algo que acontece na cena quando um NPC passa a lembrar de uma ação.</summary>
    [Serializable]
    public class MemoryReaction
    {
        [Tooltip("Id da ação lembrada.")]
        public string deed = "";
        [Tooltip("Roda quando este NPC vê, ouve ou é informado diretamente da ação.")]
        public UnityEvent onRemember = new UnityEvent();
    }
}
