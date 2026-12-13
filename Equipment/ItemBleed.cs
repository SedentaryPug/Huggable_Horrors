using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Sangramento: dano por segundo durante alguns segundos em quem tem IDamageable (jogador, monstro com StatsComponent).
    /// Adicionado sozinho pelo golpe do cano enferrujado (ItemEquip.bleedChance); um novo corte renova o tempo.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public class ItemBleed : MonoBehaviour
    {
        const float Tick = 0.5f;

        IDamageable target;
        GameObject source;
        float dps;
        float until;
        float nextTick;

        public bool IsBleeding { get { return enabled && Time.time < until; } }

        /// <summary>Faz quem foi acertado sangrar. Devolve falso se o alvo não leva dano (parede, prop).</summary>
        public static bool Apply(Collider c, float damagePerSecond, float seconds, GameObject from)
        {
            if (c == null || damagePerSecond <= 0f || seconds <= 0f) return false;
            IDamageable t = c.GetComponentInParent<IDamageable>();
            Component comp = t as Component;
            if (comp == null || !t.IsAlive) return false;
            if (from != null && comp.transform.IsChildOf(from.transform)) return false;   // não sangra a si mesmo

            ItemBleed b = comp.GetComponent<ItemBleed>();
            if (b == null) b = comp.gameObject.AddComponent<ItemBleed>();
            bool wasActive = b.IsBleeding;
            b.target = t;
            b.source = from;
            b.dps = wasActive ? Mathf.Max(b.dps, damagePerSecond) : damagePerSecond;
            b.until = Mathf.Max(b.until, Time.time + seconds);
            if (!wasActive) b.nextTick = Time.time + Tick;
            b.enabled = true;
            return true;
        }

        void Update()
        {
            if (target == null || Time.time >= until || !target.IsAlive)
            {
                dps = 0f;
                enabled = false;
                return;
            }
            if (Time.time < nextTick) return;
            nextTick += Tick;
            target.ApplyDamage(new DamageInfo(dps * Tick, DamageType.Physical, source, transform.position + Vector3.up, Vector3.down));
        }
    }
}
