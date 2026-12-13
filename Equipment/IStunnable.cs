using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Quem pode ser atordoado (fumaça do extintor, por exemplo): fica parado e "cego" por alguns segundos.
    /// Fica no assembly principal para os itens não dependerem do módulo do perseguidor; o StalkerBrain implementa.
    /// </summary>
    public interface IStunnable
    {
        /// <summary>Atordoa por 'seconds' (somando com um atordoamento em andamento só se o novo terminar depois). 'from' = quem causou.</summary>
        void Stun(float seconds, GameObject from);
        bool IsStunned { get; }
    }

    public static class StunUtil
    {
        static readonly Collider[] buffer = new Collider[32];

        /// <summary>Atordoa o dono do colisor 'c' (procura IStunnable nos pais). Devolve true se achou alguém.</summary>
        public static bool Apply(Collider c, float seconds, GameObject from)
        {
            if (c == null || seconds <= 0f) return false;
            IStunnable s = c.GetComponentInParent<IStunnable>();
            if (s == null) return false;
            s.Stun(seconds, from);
            return true;
        }

        /// <summary>Atordoa todo IStunnable cujo colisor está dentro da esfera (cada um uma vez).</summary>
        public static int InSphere(Vector3 center, float radius, float seconds, GameObject from)
        {
            int n = Physics.OverlapSphereNonAlloc(center, radius, buffer, ~0, QueryTriggerInteraction.Collide);
            int count = 0;
            System.Collections.Generic.HashSet<IStunnable> done = null;
            for (int i = 0; i < n; i++)
            {
                Collider c = buffer[i];
                if (c == null) continue;
                IStunnable s = c.GetComponentInParent<IStunnable>();
                if (s == null) continue;
                if (done == null) done = new System.Collections.Generic.HashSet<IStunnable>();
                if (!done.Add(s)) continue;
                s.Stun(seconds, from);
                count++;
            }
            return count;
        }
    }
}
