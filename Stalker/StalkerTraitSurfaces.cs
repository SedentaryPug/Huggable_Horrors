using System;
using UnityEngine;
using UnityEngine.AI;

namespace HorrorFPS
{
    /// <summary>
    /// Traço que faz um perseguidor SENTIR as superfícies (SurfaceProperties): escorregar em chão molhado ou escorregadio,
    /// ficar lento na lama e levar dano de espinhos e cercas elétricas. Cada monstro escolhe o que IGNORA: um rastejador
    /// com garras ignora o escorregadio, um fantasma ignora tudo, um brutamontes cai feio no óleo.
    ///
    /// Sem este componente o monstro não é afetado por nenhuma superfície (padrão: ignora tudo).
    /// Como usar: no mesmo prefab do StalkerBrain (como qualquer traço). Marque em "O que ignora" o que não o afeta.
    ///
    /// O escorregão congela o cérebro por 'Slip Seconds' (ele para onde está), toca o trigger do Animator (se houver) e faz
    /// barulho. É uma janela para fugir: corra com ele atrás de você por cima de uma poça.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Enemy/Stalker Trait Surfaces")]
    public class StalkerTraitSurfaces : StalkerModule
    {
        [Header("O que este monstro ignora")]
        [Tooltip("Chão molhado não o faz escorregar.")]
        [SerializeField] bool ignoreWet;
        [Tooltip("Chão escorregadio (gelo, óleo) não o faz escorregar nem deslizar.")]
        [SerializeField] bool ignoreSlippery;
        [Tooltip("Lama, água funda e teia não o deixam mais lento.")]
        [SerializeField] bool ignoreSlow;
        [Tooltip("Espinhos, cerca elétrica e afins não o machucam.")]
        [SerializeField] bool ignoreHarm;

        [Header("Escorregão")]
        [Tooltip("Multiplica a chance de escorregar da superfície (2 = desastrado; 0,5 = firme).")]
        [SerializeField, Range(0f, 4f)] float slipChanceMultiplier = 1f;
        [Tooltip("Acima desta velocidade (m/s) conta como correndo (chance 'correndo' e chão molhado).")]
        [SerializeField] float runningSpeed = 2.6f;
        [Tooltip("Distância de um passo (m): a chance é sorteada a cada passo.")]
        [SerializeField, Range(0.5f, 4f)] float stepLength = 2f;
        [Tooltip("Quanto tempo fica caído (s).")]
        [SerializeField, Range(0.3f, 8f)] float slipSeconds = 2.5f;
        [Tooltip("Depois de levantar, quanto tempo sem poder escorregar de novo (s).")]
        [SerializeField, Range(0f, 10f)] float slipCooldown = 3f;
        [Tooltip("Trigger do Animator ao escorregar (vazio = nenhum; só é usado se o Animator tiver esse parâmetro).")]
        [SerializeField] string slipAnimTrigger = "";
        [Tooltip("Barulho da queda (raio em m; outros monstros ouvem).")]
        [SerializeField, Min(0f)] float slipNoiseRadius = 10f;
        [Tooltip("Som da queda (vazio = baque gerado por código).")]
        [SerializeField] AudioClip slipSound;
        [Tooltip("Dano que ele leva ao cair (0 = nenhum).")]
        [SerializeField, Min(0f)] float slipDamage;

        [Header("Leitura")]
        [SerializeField] LayerMask groundMask = ~0;
        [Tooltip("De quanto em quanto tempo o chão e as paredes em volta são lidos (s).")]
        [SerializeField, Range(0.05f, 0.5f)] float checkInterval = 0.15f;
        [Tooltip("Folga além do raio do NavMeshAgent para contar como encostando numa parede (m).")]
        [SerializeField, Range(0f, 1f)] float touchMargin = 0.2f;

        static readonly Collider[] overlap = new Collider[16];

        SurfaceProperties floor;
        float checkTimer, stepAcc, nextSlipAllowed, slipUntil, nextContactTick;
        float baseAcceleration = -1f, writtenAcceleration = -1f;
        bool frozenByMe;
        Animator animator;
        bool hasTrigger;

        /// <summary>A superfície sob os pés agora (nula se é um piso comum).</summary>
        public SurfaceProperties Floor { get { return floor; } }
        public bool IsSlipping { get { return frozenByMe; } }
        /// <summary>Quando ele escorrega.</summary>
        public event Action<StalkerTraitSurfaces> Slipped;

        /// <summary>Este monstro ignora esta categoria de superfície?</summary>
        public bool Ignores(SurfaceProperties.Trait trait)
        {
            switch (trait)
            {
                case SurfaceProperties.Trait.Wet: return ignoreWet;
                case SurfaceProperties.Trait.Slippery: return ignoreSlippery;
                case SurfaceProperties.Trait.Slow: return ignoreSlow;
                case SurfaceProperties.Trait.Harmful: return ignoreHarm;
                default: return true;                                   // sanidade e barulho de contato são só para jogadores
            }
        }

        /// <summary>Muda em jogo o que ele ignora (ex.: depois de uma transformação).</summary>
        public void SetIgnores(SurfaceProperties.Trait trait, bool ignore)
        {
            if ((trait & SurfaceProperties.Trait.Wet) != 0) ignoreWet = ignore;
            if ((trait & SurfaceProperties.Trait.Slippery) != 0) ignoreSlippery = ignore;
            if ((trait & SurfaceProperties.Trait.Slow) != 0) ignoreSlow = ignore;
            if ((trait & SurfaceProperties.Trait.Harmful) != 0) ignoreHarm = ignore;
        }

        protected override void OnAttach()
        {
            animator = GetComponentInChildren<Animator>();
            hasTrigger = false;
            if (animator != null && !string.IsNullOrEmpty(slipAnimTrigger))
            {
                AnimatorControllerParameter[] ps = animator.parameters;
                for (int i = 0; i < ps.Length; i++)
                    if (ps[i].name == slipAnimTrigger && ps[i].type == AnimatorControllerParameterType.Trigger) { hasTrigger = true; break; }
                if (!hasTrigger) Debug.LogWarning("[Stalker] '" + name + "': o Animator não tem o trigger '" + slipAnimTrigger + "' (escorregão sem animação).", this);
            }
        }

        // ------------------------------------------------------------------ ganchos do cérebro

        public override void ModifyTuning(ref AttentionTuning tuning)
        {
            if (floor == null || ignoreSlow) return;
            float m = floor.SpeedMultiplier;
            if (Mathf.Approximately(m, 1f)) return;
            tuning.walkSpeed *= m;
            tuning.runSpeed *= m;
        }

        public override void BrainTick(float dt)
        {
            NavMeshAgent agent = Brain.Agent;
            if (agent == null) return;

            checkTimer -= dt;
            if (checkTimer <= 0f)
            {
                checkTimer = checkInterval;
                floor = SurfaceProperties.Under(transform.position, groundMask.value);
                ApplyTraction(agent);
                if (!ignoreHarm && Time.time >= nextContactTick) ContactDamage(agent);
            }

            if (floor == null || Time.time < nextSlipAllowed) { stepAcc = 0f; return; }
            float speed = agent.enabled ? agent.velocity.magnitude : 0f;
            if (speed < 0.5f) return;
            stepAcc += speed * dt;
            if (stepAcc < stepLength) return;
            stepAcc = 0f;

            bool running = speed >= runningSpeed;
            float chance = 0f;
            if (floor.Wet && !ignoreWet && running) chance = floor.WetSlipChance;
            if (floor.Slippery && !ignoreSlippery)
            {
                float c = running ? floor.SlipChanceRunning : floor.SlipChanceWalking;
                chance = 1f - (1f - chance) * (1f - c);
            }
            chance = Mathf.Clamp01(chance * slipChanceMultiplier);
            if (chance > 0f && UnityEngine.Random.value <= chance) Slip();
        }

        // ------------------------------------------------------------------ escorregão

        /// <summary>Derruba o monstro agora (roteiro, armadilha). Não faz nada se ele já está parado por outra coisa.</summary>
        public bool Slip()
        {
            if (Brain == null || Brain.Frozen || frozenByMe) return false;
            Brain.Freeze(true, false);
            frozenByMe = true;
            slipUntil = Time.time + slipSeconds;

            Vector3 pos = transform.position;
            if (slipNoiseRadius > 0f) NoiseSystem.Emit(pos, slipNoiseRadius, NoiseKind.Impact, gameObject);
            PropsBridge.Sfx(slipSound, PropSfx.Kind.Thump, pos, 1f);
            if (hasTrigger) animator.SetTrigger(slipAnimTrigger);
            if (slipDamage > 0f)
            {
                IDamageable d = GetComponentInParent<IDamageable>();
                if (d != null && d.IsAlive) d.ApplyDamage(new DamageInfo(slipDamage, DamageType.Physical, floor != null ? floor.gameObject : null, pos, Vector3.down));
            }
            if (Slipped != null) Slipped(this);
            return true;
        }

        void Update()
        {
            // o cérebro congelado não chama BrainTick: o fim do escorregão é contado aqui
            if (!frozenByMe || Time.time < slipUntil) return;
            frozenByMe = false;
            nextSlipAllowed = Time.time + slipCooldown;
            IDamageable d = GetComponentInParent<IDamageable>();
            bool alive = d == null || d.IsAlive;
            if (alive && Brain != null && Brain.Frozen) Brain.Freeze(false, false);
        }

        void OnDisable()
        {
            if (frozenByMe && Brain != null && Brain.Frozen) Brain.Freeze(false, false);
            frozenByMe = false;
            NavMeshAgent agent = Brain != null ? Brain.Agent : null;
            if (agent != null && writtenAcceleration >= 0f && Mathf.Approximately(agent.acceleration, writtenAcceleration))
                agent.acceleration = baseAcceleration;
            writtenAcceleration = -1f;
        }

        // ------------------------------------------------------------------ aderência e contato

        void ApplyTraction(NavMeshAgent agent)
        {
            // alguém mudou a aceleração por fora: ela vira a nova base
            if (writtenAcceleration < 0f || !Mathf.Approximately(agent.acceleration, writtenAcceleration)) baseAcceleration = agent.acceleration;
            float traction = floor != null && floor.Slippery && !ignoreSlippery ? floor.Traction : 1f;
            float target = Mathf.Max(0.5f, baseAcceleration * traction);
            if (Mathf.Approximately(traction, 1f))
            {
                if (writtenAcceleration >= 0f) agent.acceleration = baseAcceleration;
                writtenAcceleration = -1f;
                return;
            }
            agent.acceleration = target;
            writtenAcceleration = target;
        }

        void ContactDamage(NavMeshAgent agent)
        {
            IDamageable self = GetComponentInParent<IDamageable>();
            if (self == null || !self.IsAlive) return;

            SurfaceProperties hurt = floor != null && floor.DamagePerSecond > 0f ? floor : null;
            if (hurt == null)
            {
                float h = Mathf.Max(0.5f, agent.height);
                float r = agent.radius + touchMargin;
                Vector3 a = transform.position + Vector3.up * Mathf.Min(r, h * 0.5f);
                Vector3 b = transform.position + Vector3.up * Mathf.Max(r, h - r);
                int n = Physics.OverlapCapsuleNonAlloc(a, b, r, overlap, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < n && hurt == null; i++)
                {
                    SurfaceProperties s = SurfaceProperties.Of(overlap[i]);
                    if (s != null && s.DamagePerSecond > 0f) hurt = s;
                }
            }
            if (hurt == null) return;
            nextContactTick = Time.time + hurt.ContactTick;
            self.ApplyDamage(new DamageInfo(hurt.DamagePerSecond * hurt.ContactTick, hurt.DamageKind, hurt.gameObject, transform.position, Vector3.zero));
        }
    }
}
