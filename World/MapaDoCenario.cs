using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Diz qual é o MAPA deste cenário, para o mapa rápido (tecla M fora da mochila). Ponha um na cena do nível (um objeto vazio
    /// basta) e arraste o item de mapa. Para ter mapas diferentes dentro do mesmo nível (porão, segundo andar), ponha outros com
    /// um colisor em 'Area' (pode ser Trigger): quem estiver dentro da área vê aquele mapa; fora de todas as áreas vale o sem área.
    /// Sem nenhum MapaDoCenario na cena, o mapa rápido usa o mapa do jogador cuja área (World Min/Max) contém a posição dele.
    /// </summary>
    [AddComponentMenu("HorrorFPS/Mapa do Cenário")]
    public class MapaDoCenario : MonoBehaviour
    {
        [Tooltip("Item de mapa deste cenário (categoria Mapa, com a imagem e World Min/Max preenchidos).")]
        [SerializeField] ItemData mapa;
        [Tooltip("Vazio = vale para o nível inteiro. Com colisor = só para quem está dentro dele (sub-áreas: porão, andares).")]
        [SerializeField] Collider area;
        [Tooltip("Quando duas áreas se sobrepõem, vale a de prioridade maior.")]
        [SerializeField] int prioridade;
        [Tooltip("O jogador só abre o mapa rápido se já tiver pego este mapa. Desligado = o mapa do cenário está sempre disponível.")]
        [SerializeField] bool exigirItem = true;
        [Tooltip("Mensagem quando o jogador ainda não tem o mapa.")]
        [SerializeField] string textoSemMapa = "Você ainda não tem o mapa deste lugar.";

        static readonly List<MapaDoCenario> ativos = new List<MapaDoCenario>();

        public ItemData Mapa { get { return mapa; } }
        public bool ExigirItem { get { return exigirItem; } }
        public string TextoSemMapa { get { return textoSemMapa; } }

        void OnEnable() { if (!ativos.Contains(this)) ativos.Add(this); }
        void OnDisable() { ativos.Remove(this); }

        bool Contem(Vector3 pos)
        {
            if (area == null) return true;
            if (!area.enabled || !area.gameObject.activeInHierarchy) return false;
            if (!area.bounds.Contains(pos)) return false;
            return (area.ClosestPoint(pos) - pos).sqrMagnitude < 0.0001f;
        }

        /// <summary>O MapaDoCenario que vale para esta posição (nulo = nenhum na cena).</summary>
        public static MapaDoCenario Para(Vector3 pos)
        {
            MapaDoCenario melhor = null;
            int melhorNivel = int.MinValue, melhorPrio = int.MinValue;
            for (int i = 0; i < ativos.Count; i++)
            {
                MapaDoCenario m = ativos[i];
                if (m == null || m.mapa == null || !m.Contem(pos)) continue;
                int nivel = m.area != null ? 1 : 0;                 // uma área que contém o jogador vence o mapa do nível inteiro
                if (nivel > melhorNivel || (nivel == melhorNivel && m.prioridade > melhorPrio))
                {
                    melhor = m; melhorNivel = nivel; melhorPrio = m.prioridade;
                }
            }
            return melhor;
        }

        void OnDrawGizmosSelected()
        {
            if (area == null) return;
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.35f);
            Bounds b = area.bounds;
            Gizmos.DrawWireCube(b.center, b.size);
        }
    }
}
