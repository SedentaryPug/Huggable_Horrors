using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Ponha numa luz que nunca pode perder a sombra (luz atrás de parede fina, sombra que faz parte de um susto).
    /// Ela continua contando no orçamento do PerfDirector, então use em poucas.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [AddComponentMenu("Huggable Horrors/Performance/Perf Keep Shadows")]
    public class PerfKeepShadows : MonoBehaviour
    {
    }
}
