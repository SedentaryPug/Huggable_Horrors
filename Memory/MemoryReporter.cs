using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// "Isto que acabou de acontecer pode ser lembrado": ligue o método Report em qualquer UnityEvent (abrir um armário, pegar
    /// um remédio, quebrar uma porta). Quem fez é o jogador mais perto deste objeto.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Memory/Memory Reporter")]
    public class MemoryReporter : MonoBehaviour
    {
        [Tooltip("Id da ação (Memory Catalog) que fica na memória.")]
        [SerializeField] string deedId = "";
        [Tooltip("Witnesses: só os NPCs (com NPC Witness) que virem ou ouvirem. Npc: o NPC escrito abaixo. Everyone: todo mundo fica sabendo na hora.")]
        [SerializeField] MemoryReportMode mode = MemoryReportMode.Witnesses;
        [Tooltip("Modo Npc: id do NPC.")]
        [SerializeField] string npcId = "";
        [Tooltip("Barulhento: quem está no alcance da audição percebe mesmo sem ver.")]
        [SerializeField] bool loud;
        [Tooltip("Ponto que os NPCs precisam enxergar. Vazio = este objeto.")]
        [SerializeField] Transform point;
        [Tooltip("Tempo mínimo entre dois registros, para a mesma ação não contar várias vezes.")]
        [SerializeField, Min(0f)] float cooldown = 2f;

        readonly List<NpcWitness> scratch = new List<NpcWitness>();
        float last = -1000f;

        public string DeedId { get { return deedId; } set { deedId = value; } }
        public MemoryReportMode Mode { get { return mode; } set { mode = value; } }
        public string NpcId { get { return npcId; } set { npcId = value; } }
        public bool Loud { get { return loud; } set { loud = value; } }

        Vector3 Point { get { return point != null ? point.position : transform.position; } }

        public void Report() { ReportBy(PlayerPick.Nearest(Point)); }

        /// <summary>Registra a ação feita por 'player'. Devolve quantos NPCs (ou 1, nos modos Npc/Everyone) passaram a saber.</summary>
        public int ReportBy(PlayerContext player)
        {
            if (string.IsNullOrEmpty(deedId))
            {
                Debug.LogWarning("[Memory] Memory Reporter sem 'Deed Id'.", this);
                return 0;
            }
            if (Time.time - last < cooldown) return 0;
            last = Time.time;

            if (mode == MemoryReportMode.Everyone)
            {
                NpcMemory.Remember(NpcMemory.Everyone, deedId, player);
                return 1;
            }
            if (mode == MemoryReportMode.Npc)
            {
                if (string.IsNullOrEmpty(npcId)) { Debug.LogWarning("[Memory] Memory Reporter no modo Npc sem 'Npc Id'.", this); return 0; }
                NpcMemory.Remember(npcId, deedId, player);
                return 1;
            }

            scratch.Clear();
            scratch.AddRange(NpcWitness.All);
            int seen = 0;
            for (int i = 0; i < scratch.Count; i++)
            {
                NpcWitness w = scratch[i];
                if (w == null || string.IsNullOrEmpty(w.NpcId) || !w.CanPerceive(Point, loud, transform)) continue;
                NpcMemory.Remember(w.NpcId, deedId, player);
                seen++;
            }
            return seen;
        }
    }
}
