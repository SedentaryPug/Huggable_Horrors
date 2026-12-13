using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Posto sozinho pelo PlayerDragger num objeto arremessado. Na primeira batida forte causa dano no que acertou
    /// (massa x velocidade), faz barulho e some. Quebrar o PRÓPRIO objeto é com o Breakable dele (batida forte = quebra).
    /// Também devolve a colisão com o corpo de quem jogou depois de um instante (para não bater no próprio jogador ao sair da mão).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public class ThrownObject : MonoBehaviour
    {
        [Tooltip("Velocidade mínima (m/s) da batida para causar dano.")]
        public float minHitSpeed = 3f;
        [Tooltip("Dano por (kg x m/s).")]
        public float damagePerMomentum = 0.6f;
        public float maxDamage = 60f;
        [Tooltip("Barulho (m) por m/s de batida.")]
        public float noisePerSpeed = 1.5f;
        public float lifetime = 4f;

        Rigidbody body;
        GameObject thrower;
        InventoryOwner attacker;
        ItemInstance weapon;
        Collider throwerBody;
        Collider[] ownColliders;
        float restoreAt;
        float dieAt;
        bool hit;

        /// <summary>Marca o objeto como arremessado. 'ignoredBody' volta a colidir com o objeto depois de 0,3 s.</summary>
        public static ThrownObject Mark(Rigidbody rb, GameObject thrower, Collider ignoredBody, Collider[] ownColliders)
        {
            if (rb == null) return null;
            ThrownObject t = rb.GetComponent<ThrownObject>();
            if (t == null) t = rb.gameObject.AddComponent<ThrownObject>();
            t.body = rb;
            t.thrower = thrower;
            t.attacker = thrower != null ? PlayerRef.Find<InventoryOwner>(thrower.transform) : null;
            WorldItem wi = rb.GetComponent<WorldItem>();
            t.weapon = wi != null ? wi.Instance : null;
            t.throwerBody = ignoredBody;
            t.ownColliders = ownColliders;
            t.restoreAt = Time.time + 0.3f;
            t.dieAt = Time.time + t.lifetime;
            t.hit = false;
            t.enabled = true;
            if (rb.collisionDetectionMode == CollisionDetectionMode.Discrete)
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return t;
        }

        void Update()
        {
            if (throwerBody != null && Time.time >= restoreAt) RestoreCollision();
            if (Time.time >= dieAt || (hit && throwerBody == null)) Finish();
        }

        void OnDestroy() { RestoreCollision(); }

        void RestoreCollision()
        {
            if (throwerBody != null && ownColliders != null)
                for (int i = 0; i < ownColliders.Length; i++)
                    if (ownColliders[i] != null) Physics.IgnoreCollision(throwerBody, ownColliders[i], false);
            throwerBody = null;
        }

        void Finish()
        {
            RestoreCollision();
            Destroy(this);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (hit) return;
            Collider other = collision.collider;
            if (other == null) return;
            if (thrower != null && other.transform.IsChildOf(thrower.transform)) return;

            float speed = collision.relativeVelocity.magnitude;
            if (speed < minHitSpeed) return;
            hit = true;

            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Vector3 dir = collision.relativeVelocity.sqrMagnitude > 0.0001f ? -collision.relativeVelocity.normalized : transform.forward;
            float mass = body != null ? body.mass : 1f;
            float damage = Mathf.Min(maxDamage, mass * speed * damagePerMomentum);

            if (damage >= 1f) ItemHitUtil.Apply(other, damage, point, dir, attacker, weapon, thrower, damage >= maxDamage * 0.5f);
            if (noisePerSpeed > 0f) NoiseSystem.Emit(point, speed * noisePerSpeed, NoiseKind.Impact, thrower != null ? thrower : gameObject);
        }
    }

    /// <summary>Acerto de arma "de fora" do EquipmentController (objeto arremessado, item lançado): IItemHittable + IDamageable.</summary>
    public static class ItemHitUtil
    {
        static readonly List<IItemHittable> buffer = new List<IItemHittable>();

        /// <summary>Devolve true se algo levou o golpe (parede comum: false, sem efeito).</summary>
        public static bool Apply(Collider c, float damage, Vector3 point, Vector3 dir, InventoryOwner attacker,
            ItemInstance weapon, GameObject source, bool heavy)
        {
            if (c == null || damage <= 0f) return false;
            ItemHit info = new ItemHit { attacker = attacker, weapon = weapon, damage = damage, point = point, direction = dir, ranged = true, heavy = heavy };
            buffer.Clear();
            c.GetComponentsInParent(false, buffer);
            bool any = buffer.Count > 0;
            for (int i = 0; i < buffer.Count; i++) buffer[i].OnItemHit(info);
            buffer.Clear();

            IDamageable dmg = c.GetComponentInParent<IDamageable>();
            if (dmg != null) { dmg.ApplyDamage(new DamageInfo(damage, DamageType.Physical, source, point, dir)); any = true; }
            if (any) ItemFx.Impact(c, point, -dir, false, heavy);
            return any;
        }
    }
}
