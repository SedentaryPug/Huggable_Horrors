using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Faz o jogador sentir as superfícies (SurfaceProperties) em que pisa e encosta:
    /// - chão molhado: correndo, chance de escorregar a cada passo;
    /// - chão escorregadio: pouca aderência (desliza ao arrancar, frear e virar) e chance de cair correndo, andando e ao pousar;
    /// - velocidade do piso (lama, água funda, teia);
    /// - contato com chão ou parede: dano por segundo, empurrão, perda de sanidade e barulho ao esbarrar.
    ///
    /// O escorregão derruba o jogador por 'Slip Seconds': ele desliza um pouco com o embalo, a câmera vai ao chão, solta o que
    /// estava arrastando, faz barulho (o monstro ouve) e pode tirar um pouco de vida. Agachado nunca escorrega.
    ///
    /// Instalado sozinho em cada jogador (PlayerModules). Precisa ficar no MESMO objeto do CharacterController (a raiz do
    /// jogador) para receber os esbarrões em paredes (OnControllerColliderHit) e os Triggers.
    /// Botas antiderrapantes, um item, um nível: SetSlipModifier(chave, multiplicador) (0 = nunca escorrega).
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Body/Player Surface Reactor")]
    [PlayerModule("Corpo", 7)]
    public class PlayerSurfaceReactor : MonoBehaviour, ICameraModifier
    {
        static readonly object LockKey = new object();
        const string TutorialId = "slippery";

        [Header("Escorregão")]
        [Tooltip("Quanto tempo o jogador fica no chão depois de escorregar (s), contando a queda e o levantar.")]
        [SerializeField, Range(0.6f, 4f)] float slipSeconds = 1.6f;
        [Tooltip("Depois de levantar, quanto tempo sem poder escorregar de novo (s).")]
        [SerializeField, Range(0f, 5f)] float slipCooldown = 1.2f;
        [Tooltip("Quanto do embalo continua deslizando na queda (0 = para na hora, 1 = todo).")]
        [SerializeField, Range(0f, 1f)] float slideCarry = 0.85f;
        [Tooltip("Dano da queda (0 = nenhum).")]
        [SerializeField, Min(0f)] float slipDamage = 2f;
        [Tooltip("Barulho da queda para a IA (raio em m).")]
        [SerializeField, Min(0f)] float slipNoiseRadius = 9f;
        [Tooltip("Som da queda (vazio = baque gerado por código).")]
        [SerializeField] AudioClip slipSound;
        [Tooltip("Solta o objeto que estava arrastando ao cair.")]
        [SerializeField] bool releaseDraggedOnSlip = true;

        [Header("Câmera na queda")]
        [Tooltip("Quanto a câmera desce (m).")]
        [SerializeField, Range(0f, 1.6f)] float cameraDrop = 1.15f;
        [Tooltip("Inclinação lateral máxima (graus).")]
        [SerializeField, Range(0f, 45f)] float cameraRoll = 18f;
        [Tooltip("Quanto olha para cima ao cair de costas (graus).")]
        [SerializeField, Range(0f, 60f)] float cameraPitchUp = 25f;

        [Header("Leitura do chão")]
        [Tooltip("Camadas lidas como chão. Vazio = as do PlayerMotionProbe (ou todas).")]
        [SerializeField] LayerMask groundMask = 0;
        [Tooltip("De quanto em quanto tempo o chão sob os pés é lido (s).")]
        [SerializeField, Range(0.02f, 0.5f)] float floorCheckInterval = 0.1f;

        sealed class Contact
        {
            public SurfaceProperties surface;
            public float lastSeen = -100f, nextTick, nextPush, lastNoise = -100f;
            public bool active;
            public Vector3 normal = Vector3.up;
        }

        PlayerContext ctx;
        FirstPersonController controller;
        CharacterController cc;
        PlayerMotionProbe probe;
        PlayerAnimDriver anim;
        Camera cam;

        SurfaceProperties floor;
        float floorTimer;
        readonly List<Contact> contacts = new List<Contact>();
        readonly HashSet<SurfaceProperties> hinted = new HashSet<SurfaceProperties>();
        readonly Dictionary<object, float> slipModifiers = new Dictionary<object, float>();
        float slipModifier = 1f;

        bool slipping;
        float slipStart, slipEnd, nextSlipAllowed, rollSign = 1f;
        Vector3 slideVelocity;

        /// <summary>A superfície sob os pés agora (nula se é um piso comum).</summary>
        public SurfaceProperties Floor { get { return floor; } }
        /// <summary>Caído por um escorregão.</summary>
        public bool IsSlipping { get { return slipping; } }
        /// <summary>Produto dos multiplicadores de SetSlipModifier (1 = normal, 0 = nunca escorrega).</summary>
        public float SlipModifier { get { return slipModifier; } }

        /// <summary>Quando o jogador escorrega (a superfície pode ser nula se foi por Slip() sem superfície).</summary>
        public event Action<SurfaceProperties> Slipped;
        /// <summary>Quando ele se levanta.</summary>
        public event Action GotUp;

        // ------------------------------------------------------------------ ciclo de vida

        void OnEnable()
        {
            CameraFx.Register(this);
            Bind();
        }

        void Start()
        {
            Bind();
        }

        void OnDisable()
        {
            CameraFx.Unregister(this);
            if (slipping) EndSlip();
            SetFloor(null);                                             // antes do Unbind: devolve velocidade e aderência ao controlador
            Unbind();
            contacts.Clear();
        }

        void Bind()
        {
            if (ctx == null) ctx = PlayerRef.ContextOf(this);
            if (ctx == null) return;
            if (controller == null)
            {
                controller = ctx.Controller;
                if (controller != null)
                {
                    controller.Footstep += OnFootstep;
                    controller.Landed += OnLanded;
                }
            }
            if (cc == null) cc = controller != null ? controller.Body : ctx.GetComponent<CharacterController>();
            if (probe == null) probe = PlayerRef.Find<PlayerMotionProbe>(this);
            if (anim == null) anim = PlayerRef.Find<PlayerAnimDriver>(this);
            if (cam == null) cam = PlayerRef.CameraOf(this);
            if (cc != null && cc.gameObject != gameObject)
                Debug.LogWarning("[HorrorFPS] PlayerSurfaceReactor precisa ficar no objeto do CharacterController ('" + cc.name
                    + "') para sentir as paredes. O chão funciona mesmo assim.", this);
        }

        void Unbind()
        {
            if (controller != null)
            {
                controller.Footstep -= OnFootstep;
                controller.Landed -= OnLanded;
            }
            controller = null;
        }

        // ------------------------------------------------------------------ API

        /// <summary>Multiplicador nomeado da chance de escorregar (botas: 0,3; sem sapato: 1,5). 1 remove.</summary>
        public void SetSlipModifier(object key, float multiplier)
        {
            if (key == null) return;
            if (Mathf.Approximately(multiplier, 1f)) slipModifiers.Remove(key);
            else slipModifiers[key] = Mathf.Max(0f, multiplier);
            slipModifier = 1f;
            foreach (float m in slipModifiers.Values) slipModifier *= m;
        }

        /// <summary>Derruba o jogador agora (roteiro, armadilha). Ignora a chance e o tempo de espera; não derruba quem já está caído.</summary>
        public bool Slip(SurfaceProperties surface = null)
        {
            if (slipping || !CanBeKnockedDown()) return false;
            BeginSlip(surface);
            return true;
        }

        // ------------------------------------------------------------------ chão

        void Update()
        {
            if (controller == null || cc == null) { Bind(); if (controller == null || cc == null) return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            floorTimer -= dt;
            if (floorTimer <= 0f)
            {
                floorTimer = floorCheckInterval;
                if (controller.IsGrounded) SetFloor(SurfaceProperties.Under(transform.position, Mask));
                else if (floor != null && !floor.isActiveAndEnabled) SetFloor(null);
            }
            if (floor != null && controller.IsGrounded)
            {
                ApplyFloorModifiers(floor);
                if (floor.HasContactEffect) Touch(floor, Vector3.up);
            }

            if (slipping) UpdateSlip(dt);
            UpdateContacts();
        }

        int Mask
        {
            get
            {
                if (groundMask.value != 0) return groundMask.value;
                return probe != null ? probe.GroundMask : ~0;
            }
        }

        void SetFloor(SurfaceProperties s)
        {
            if (s == floor) return;
            floor = s;
            if (controller != null)
            {
                controller.SetSpeedModifier(this, 1f);
                controller.SetTractionModifier(this, 1f);
            }
            if (s == null || ctx == null) return;

            if (s.Wet || s.Slippery) Tutorials.Show(ctx, TutorialId);
            if (!string.IsNullOrEmpty(s.HintText) && hinted.Add(s)) PropsBridge.Hint(ctx, s.HintText, 4f);
        }

        void ApplyFloorModifiers(SurfaceProperties s)
        {
            // valores podem mudar em jogo (a poça seca): reaplica sempre, é barato
            controller.SetSpeedModifier(this, s.SpeedMultiplier);
            controller.SetTractionModifier(this, s.Traction);
        }

        void OnFootstep(float intensity)
        {
            if (floor == null || slipping || Time.time < nextSlipAllowed || controller.IsCrouching) return;
            float chance = 0f;
            bool running = controller.IsSprinting;
            if (floor.Wet && running) chance = floor.WetSlipChance;
            if (floor.Slippery) chance = Combine(chance, running ? floor.SlipChanceRunning : floor.SlipChanceWalking);
            TryRoll(chance);
        }

        void OnLanded(float impactSpeed)
        {
            if (slipping || Time.time < nextSlipAllowed || impactSpeed < 2f) return;
            SurfaceProperties s = SurfaceProperties.Under(transform.position, Mask);
            if (s == null || !s.Slippery) return;
            SetFloor(s);
            TryRoll(s.SlipChanceLanding);
        }

        static float Combine(float a, float b) { return 1f - (1f - a) * (1f - b); }

        void TryRoll(float chance)
        {
            chance = Mathf.Clamp01(chance * slipModifier);
            if (chance <= 0f || UnityEngine.Random.value > chance) return;
            if (!CanBeKnockedDown()) return;
            BeginSlip(floor);
        }

        bool CanBeKnockedDown()
        {
            if (ctx == null || controller == null || cc == null || !cc.enabled) return false;
            if (ctx.IsDead || ctx.IsControlLocked) return false;            // caído, escondido, cutscene, diálogo...
            if (ctx.Climber != null && ctx.Climber.IsClimbing) return false;
            return true;
        }

        // ------------------------------------------------------------------ escorregão

        void BeginSlip(SurfaceProperties surface)
        {
            slipping = true;
            slipStart = Time.time;
            slipEnd = Time.time + slipSeconds;
            rollSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;

            Vector3 v = controller.Velocity;
            slideVelocity = new Vector3(v.x, 0f, v.z) * slideCarry;

            if (releaseDraggedOnSlip && ctx.Dragger != null && ctx.Dragger.IsDragging) ctx.Dragger.Release();
            ctx.AddControlLock(LockKey);

            Vector3 pos = transform.position;
            if (slipNoiseRadius > 0f) NoiseSystem.Emit(pos, slipNoiseRadius * (probe != null ? probe.NoiseModifier : 1f), NoiseKind.Impact, gameObject);
            PropsBridge.Sfx(slipSound, PropSfx.Kind.Thump, pos, 0.8f);
            if (slipDamage > 0f && ctx.Stats != null)
                ctx.Stats.ApplyDamage(new DamageInfo(slipDamage, DamageType.Physical, surface != null ? surface.gameObject : null, pos, Vector3.down));
            if (anim != null) anim.Raise(PlayerAnimEvent.Hit, 0.8f, -transform.forward);
            Tutorials.Show(ctx, TutorialId);

            if (Slipped != null) Slipped(surface);
        }

        void UpdateSlip(float dt)
        {
            // o controlador está travado (não se move): quem empurra o corpo neste intervalo é este módulo
            float traction = floor != null ? floor.Traction : 1f;
            float decel = Mathf.Lerp(1.5f, 9f, traction);
            slideVelocity = Vector3.MoveTowards(slideVelocity, Vector3.zero, decel * dt);
            if (cc.enabled) cc.Move((slideVelocity + Vector3.down * 4f) * dt);

            if (Time.time >= slipEnd || ctx.IsDead) EndSlip();
        }

        void EndSlip()
        {
            slipping = false;
            slideVelocity = Vector3.zero;
            nextSlipAllowed = Time.time + slipCooldown;
            if (ctx != null) ctx.RemoveControlLock(LockKey);
            if (GotUp != null) GotUp();
        }

        /// <summary>0..1: quanto o jogador está no chão agora (sobe rápido na queda, desce no levantar).</summary>
        float FallAmount
        {
            get
            {
                if (!slipping) return 0f;
                float t = Time.time - slipStart;
                float left = slipEnd - Time.time;
                float down = Mathf.Clamp01(t / 0.22f);
                float rise = Mathf.Clamp01(left / Mathf.Min(0.6f, slipSeconds * 0.4f));
                float k = Mathf.Min(down, rise);
                return k * k * (3f - 2f * k);
            }
        }

        public void Contribute(Camera c, ref CameraDelta delta)
        {
            if (!slipping || c == null) return;
            if (cam == null) cam = PlayerRef.CameraOf(this);
            if (c != cam) return;
            float k = FallAmount;
            delta.position.y -= cameraDrop * k;
            delta.euler.x -= cameraPitchUp * k;
            delta.euler.z += cameraRoll * rollSign * k;
        }

        // ------------------------------------------------------------------ contato (paredes, Triggers, chão)

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            SurfaceProperties s = SurfaceProperties.Of(hit.collider);
            if (s != null && s.HasContactEffect) Touch(s, hit.normal);
        }

        void OnTriggerStay(Collider other)
        {
            SurfaceProperties s = SurfaceProperties.Of(other);
            if (s == null || !s.HasContactEffect) return;
            Vector3 away = transform.position + Vector3.up * 0.9f - other.ClosestPoint(transform.position + Vector3.up * 0.9f);
            Touch(s, away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.up);
        }

        void Touch(SurfaceProperties s, Vector3 normal)
        {
            Contact c = null;
            for (int i = 0; i < contacts.Count; i++) if (contacts[i].surface == s) { c = contacts[i]; break; }
            if (c == null)
            {
                c = new Contact();
                c.surface = s;
                contacts.Add(c);
            }
            c.lastSeen = Time.time;
            c.normal = normal;
        }

        void UpdateContacts()
        {
            float now = Time.time;
            for (int i = contacts.Count - 1; i >= 0; i--)
            {
                Contact c = contacts[i];
                if (c.surface == null || now - c.lastSeen > 5f) { contacts.RemoveAt(i); continue; }

                bool touching = now - c.lastSeen <= 0.25f && c.surface.isActiveAndEnabled;
                if (!touching) { c.active = false; continue; }

                if (!c.active)
                {
                    c.active = true;
                    c.nextTick = now;                                   // o primeiro toque já conta
                    OnContactBegin(c);
                }
                if (now >= c.nextTick)
                {
                    c.nextTick = now + c.surface.ContactTick;
                    ContactTick(c.surface, c.surface.ContactTick);
                }
                if (c.surface.PushForce > 0f && now >= c.nextPush)
                {
                    c.nextPush = now + 0.75f;
                    Push(c);
                }
            }
        }

        void OnContactBegin(Contact c)
        {
            SurfaceProperties s = c.surface;
            if (!string.IsNullOrEmpty(s.HintText) && hinted.Add(s)) PropsBridge.Hint(ctx, s.HintText, 4f);
            if (s.ContactNoiseRadius <= 0f || Time.time - c.lastNoise < 1f) return;

            float speed = controller != null ? new Vector2(controller.Velocity.x, controller.Velocity.z).magnitude : 0f;
            if (speed < 0.3f && !slipping) return;                       // encostar parado não faz barulho
            float k = slipping ? 1f : controller.IsCrouching ? 0.25f : controller.IsSprinting ? 1f : 0.6f;
            float mod = probe != null ? probe.NoiseModifier : 1f;
            c.lastNoise = Time.time;
            NoiseSystem.Emit(transform.position, s.ContactNoiseRadius * k * mod, NoiseKind.Impact, gameObject);
            PropsBridge.Sfx(null, PropSfx.Kind.Click, transform.position + Vector3.up, 0.5f * k);
        }

        void ContactTick(SurfaceProperties s, float seconds)
        {
            if (ctx == null || ctx.IsDead) return;
            if (s.DamagePerSecond > 0f && ctx.Stats != null)
                ctx.Stats.ApplyDamage(new DamageInfo(s.DamagePerSecond * seconds, s.DamageKind, s.gameObject, transform.position, Vector3.zero));
            if (s.SanityLossPerSecond > 0f)
            {
                SanityComponent sanity = SanityComponent.Of(ctx);
                if (sanity != null) sanity.Add(-s.SanityLossPerSecond * seconds, "superficie");
            }
        }

        void Push(Contact c)
        {
            if (controller == null || slipping || ctx.IsControlLocked) return;
            Vector3 dir = new Vector3(c.normal.x, 0f, c.normal.z);
            if (dir.sqrMagnitude < 0.01f) dir = -transform.forward;      // pisou em cima: joga para trás
            dir.Normalize();
            float f = c.surface.PushForce;
            controller.Launch(dir * f + Vector3.up * f * 0.35f);
        }
    }
}
