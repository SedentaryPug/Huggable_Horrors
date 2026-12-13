using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Tanque sob pressão (extintor no chão, botijão pequeno): estoura com batida forte (arremessado, caindo de alto) ou com golpes/tiros.
    /// O estouro é uma explosão pequena (PropBlast) + nuvem de pó branco que atordoa o monstro (IStunnable) + barulho.
    /// Se for um item no chão (WorldItem) sem carga no jato, só solta um "puf" de pó e não explode.
    /// O WorldItem adiciona este componente sozinho quando o ItemData tem 'World Pressure Tank' marcado.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Props/Pressure Tank")]
    public class PressureTank : PropHealth
    {
        [Header("Estouro")]
        [Tooltip("Velocidade (m/s) de batida que estoura na hora.")]
        public float burstImpactSpeed = 9f;
        [Tooltip("Abaixo disso a batida não faz nada. Entre os dois, tira vida aos poucos.")]
        public float damageImpactSpeed = 5f;
        public BlastSettings blast = SmallBlast();
        public float fxScale = 0.6f;

        [Header("Nuvem")]
        public Color cloudColor = new Color(0.93f, 0.94f, 0.96f, 1f);
        public float cloudRadius = 3.5f;
        public float cloudSeconds = 6f;
        [Tooltip("Segundos que o monstro fica atordoado dentro da nuvem.")]
        public float stunSeconds = 4f;
        public AudioClip burstSound;

        [Header("Eventos")]
        public UnityEvent onBurst;

        bool burst;
        float nextImpact;

        public bool HasBurst { get { return burst; } }

        public static BlastSettings SmallBlast()
        {
            BlastSettings s = BlastSettings.Default;
            s.radius = 3f;
            s.damage = 25f;
            s.velocity = 6f;
            s.upwards = 0.6f;
            s.playerDamageMultiplier = 0.5f;
            s.noiseRadius = 30f;
            s.cameraPower = 0.5f;
            s.cameraRadius = 10f;
            s.sanityLoss = 4f;
            s.chainDelayPerMeter = 0.12f;
            return s;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (burst || Time.time < nextImpact) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < damageImpactSpeed) return;
            nextImpact = Time.time + 0.25f;
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            float amount = speed >= burstImpactSpeed ? MaxHealth * 10f
                : MaxHealth * 0.35f * Mathf.InverseLerp(damageImpactSpeed, burstImpactSpeed, speed);
            TakeDamage(amount, point, collision.relativeVelocity.normalized, null);
        }

        protected override void OnZeroHealth(Vector3 point, Vector3 direction, GameObject source)
        {
            Burst(source);
        }

        /// <summary>Estoura agora (também dá para chamar por UnityEvent).</summary>
        public void Burst() { Burst(null); }

        void Burst(GameObject source)
        {
            if (burst) return;
            burst = true;
            Vector3 center = GetCenter();
            bool full = HasCharge();

            if (full)
            {
                PropBlast.Detonate(center, blast, gameObject);
                PropFx.Explosion(center, fxScale);
                PropsBridge.Sfx(burstSound, PropSfx.Kind.Boom, center, 0.8f);
                ItemFx.SmokeCloud(center, cloudColor, cloudRadius, cloudSeconds);
                StunUtil.InSphere(center, cloudRadius, stunSeconds, source != null ? source : gameObject);
            }
            else
            {
                PropsBridge.Sfx(burstSound, PropSfx.Kind.Thump, center, 0.6f);
                ItemFx.SmokeCloud(center, cloudColor, cloudRadius * 0.4f, cloudSeconds * 0.4f);
                PropsBridge.Noise(center, 10f, NoiseKind.Impact, transform);
            }
            onBurst.Invoke();
            Destroy(gameObject);
        }

        Vector3 GetCenter()
        {
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null) return rb.worldCenterOfMass;
            Renderer r = GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : transform.position;
        }

        bool HasCharge()
        {
            WorldItem wi = GetComponent<WorldItem>();
            if (wi == null || wi.Instance == null || wi.Instance.data == null || wi.Instance.data.equip == null) return true;
            if (!wi.Instance.data.equip.HasSpray || wi.Instance.data.equip.spraySeconds <= 0f) return true;
            return EquipState.SprayOf(wi.Instance) > 0;
        }
    }
}
