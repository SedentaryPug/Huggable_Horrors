using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace HorrorFPS
{
    /// <summary>Como o dummy se comporta sozinho.</summary>
    public enum DummyMode
    {
        /// <summary>Fica parado (você muda a postura pelo Inspector ou pelas teclas).</summary>
        Idle,
        /// <summary>Anda entre os Waypoints em loop (ou vai e volta).</summary>
        Patrol,
        /// <summary>Você move com as setas do teclado (relativo à câmera principal).</summary>
        Keyboard,
        /// <summary>Foge do inimigo mais próximo quando ele chega perto.</summary>
        Flee
    }

    /// <summary>
    /// Jogador de mentira para testar a IA do inimigo sem usar o player de verdade.
    /// Para o inimigo ele é um jogador como outro qualquer: é visto, é ouvido (passos), pode se esconder, agachar, levar dano e morrer.
    /// Para o resto do jogo ele não existe: não entra em PlayerContext.All, não abre game over, não divide a tela, não troca o AudioListener
    /// e não mexe no save. Com "Only Target" ligado, o inimigo ignora o player real enquanto este dummy estiver na cena
    /// (nem enxerga, nem ouve, nem ataca, nem assusta), então você pode andar à vontade pelo mapa sem estragar o teste.
    /// Teclas (com Hotkeys ligado): setas = andar (modo Keyboard) · Right Shift = correr · Right Ctrl = agachar · H = esconder ·
    /// Backspace = reviver · Home = trazer o dummy para a frente do player real · End = liga/desliga Only Target · PageUp/PageDown = trocar o modo.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerContext))]
    [DefaultExecutionOrder(-95)]
    [AddComponentMenu("Huggable Horrors/Enemy/AI Test Dummy")]
    public class AiTestDummy : MonoBehaviour, IDamageable
    {
        // ------------------------------------------------------------------ alvo do inimigo
        [Header("Alvo do inimigo")]
        [Tooltip("Ligado: enquanto este dummy estiver ativo, o inimigo ignora os jogadores de verdade (visão, audição, ataque e susto). Desligado: o dummy é só mais um jogador.")]
        [SerializeField] bool onlyTarget = true;

        // ------------------------------------------------------------------ comportamento
        [Header("Comportamento")]
        [SerializeField] DummyMode mode = DummyMode.Idle;
        [Tooltip("Mostra um painel no canto da tela com o estado do dummy e as teclas.")]
        [SerializeField] bool showOverlay = true;
        [Tooltip("Liga as teclas de teste (H esconder, Right Ctrl agachar, Backspace reviver...). Elas ficam de fora do WASD do player real.")]
        [SerializeField] bool hotkeys = true;

        [Header("Movimento")]
        [SerializeField] float walkSpeed = 2.5f;
        [SerializeField] float runSpeed = 5f;
        [SerializeField] float crouchSpeed = 1.2f;
        [SerializeField] float turnSpeed = 540f;

        [Header("Postura (também dá para mudar jogando)")]
        [SerializeField] bool running;
        [SerializeField] bool crouching;
        [Tooltip("Escondido: o inimigo não enxerga nem ataca, e o dummy fica parado. Aqui não precisa de esconderijo; é para testar como o inimigo reage a quem sumiu.")]
        [SerializeField] bool hidden;
        [Tooltip("Multiplica o quanto o inimigo enxerga o dummy (0,5 = no escuro, 1,5 = com lanterna ligada).")]
        [SerializeField, Range(0.1f, 2.5f)] float visibility = 1f;
        [Tooltip("Fator extra de visibilidade enquanto agachado.")]
        [SerializeField, Range(0.1f, 1f)] float crouchVisibility = 0.55f;

        [Header("Ronda (modo Patrol)")]
        [SerializeField] Transform[] waypoints = new Transform[0];
        [SerializeField] float waitAtPoint = 1f;
        [SerializeField] bool pingPong;

        [Header("Fuga (modo Flee)")]
        [SerializeField] float fleeRadius = 14f;
        [Tooltip("Corre quando o inimigo está perto, anda quando está longe.")]
        [SerializeField] bool fleeRuns = true;

        [Header("Barulho de passos")]
        [SerializeField] bool makeNoise = true;
        [SerializeField] float walkNoiseRadius = 6f;
        [SerializeField] float runNoiseRadius = 12f;
        [SerializeField] float crouchNoiseRadius = 2f;
        [Tooltip("Distância (m) entre um passo e outro.")]
        [SerializeField] float stride = 1.5f;

        [Header("Vida")]
        [Tooltip("Desligado: o dummy conta os golpes mas nunca morre (o inimigo bate para sempre, bom para testar a animação de ataque). Ligado: morre como um jogador.")]
        [SerializeField] bool mortal;
        [SerializeField] float maxHealth = 100f;
        [Tooltip("Segundos até reviver sozinho no ponto inicial. 0 = só revive com Backspace.")]
        [SerializeField] float respawnDelay = 3f;
        [SerializeField] bool logHits = true;

        [Header("Visual (opcional)")]
        [Tooltip("Filho que tomba quando o dummy morre. Se vazio, ele só muda de cor.")]
        [SerializeField] Transform visual;
        [SerializeField] Renderer[] tint = new Renderer[0];

        [Header("Eventos")]
        public UnityEvent<float> onHit = new UnityEvent<float>();
        public UnityEvent onDied = new UnityEvent();
        public UnityEvent onRespawned = new UnityEvent();

        // ------------------------------------------------------------------ estado
        static readonly List<AiTestDummy> all = new List<AiTestDummy>();
        static readonly Dictionary<PlayerContext, AiTestDummy> byContext = new Dictionary<PlayerContext, AiTestDummy>();

        CharacterController cc;
        PlayerContext context;
        Vector3 spawnPos;
        Quaternion spawnRot;
        Vector3 visualPos;
        Quaternion visualRot;
        float health;
        bool alive = true;
        float deadSince;
        float verticalSpeed;
        float stepAcc;
        int wpIndex, wpDir = 1;
        float waitUntil;
        float nextEnemyScan;
        StalkerBrain nearestEnemy;
        MaterialPropertyBlock block;
        Color lastColor = new Color(-1f, 0f, 0f, 0f);
        GUIStyle boxStyle;

        public bool IsAlive { get { return alive; } }
        public bool IsHiddenNow { get { return hidden; } }
        public bool IsCrouching { get { return crouching; } }
        public bool IsRunning { get { return running; } }
        public float Health { get { return health; } }
        public int Hits { get; private set; }
        public float DamageTaken { get; private set; }
        public GameObject LastAttacker { get; private set; }
        public float SecondsSinceHit { get { return Hits == 0 ? float.PositiveInfinity : Time.time - lastHitTime; } }
        public DummyMode Mode { get { return mode; } set { mode = value; } }
        public bool OnlyTarget { get { return onlyTarget; } set { onlyTarget = value; } }
        public float VisibilityFactor { get { return visibility * (crouching ? crouchVisibility : 1f); } }

        float lastHitTime = -999f;

        // ------------------------------------------------------------------ consulta estática (usada pelo StalkerBridge)
        /// <summary>Há algum dummy ativo pedindo para ser o único alvo do inimigo.</summary>
        public static bool AnyExclusive
        {
            get
            {
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].isActiveAndEnabled && all[i].onlyTarget) return true;
                return false;
            }
        }

        public static AiTestDummy Of(PlayerContext p)
        {
            AiTestDummy d;
            return p != null && byContext.TryGetValue(p, out d) && d != null ? d : null;
        }

        public static bool IsHiddenDummy(PlayerContext p)
        {
            AiTestDummy d = Of(p);
            return d != null && d.hidden;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); byContext.Clear(); }

        // ------------------------------------------------------------------ ciclo de vida
        void Reset()
        {
            CharacterController c = GetComponent<CharacterController>();
            if (c != null) { c.height = 1.8f; c.radius = 0.3f; c.center = new Vector3(0f, 0.9f, 0f); }
        }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            context = GetComponent<PlayerContext>();
            spawnPos = transform.position;
            spawnRot = transform.rotation;
            health = Mathf.Max(1f, maxHealth);
            if (visual != null) { visualPos = visual.localPosition; visualRot = visual.localRotation; }
            if (tint == null || tint.Length == 0) tint = GetComponentsInChildren<Renderer>(true);
            block = new MaterialPropertyBlock();
            if (context != null) byContext[context] = this;
        }

        void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
            if (context != null) byContext[context] = this;
        }

        void OnDisable() { all.Remove(this); }

        void OnDestroy()
        {
            all.Remove(this);
            if (context != null && byContext.ContainsKey(context) && byContext[context] == this) byContext.Remove(context);
        }

        void Update()
        {
            if (hotkeys) HandleHotkeys();

            if (!alive)
            {
                if (respawnDelay > 0f && Time.time - deadSince >= respawnDelay) Respawn();
                RefreshTint();
                return;
            }

            Vector3 dir = Vector3.zero;
            bool wantRun = running;
            switch (mode)
            {
                case DummyMode.Keyboard: dir = KeyboardDirection(ref wantRun); break;
                case DummyMode.Patrol: dir = PatrolDirection(); break;
                case DummyMode.Flee: dir = FleeDirection(ref wantRun); break;
            }
            if (hidden) dir = Vector3.zero;

            Move(dir, wantRun);
            RefreshTint();
        }

        // ------------------------------------------------------------------ movimento
        void Move(Vector3 dir, bool wantRun)
        {
            bool isRunning = wantRun && !crouching && dir.sqrMagnitude > 0.001f;
            float speed = crouching ? crouchSpeed : (isRunning ? runSpeed : walkSpeed);

            if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed += Physics.gravity.y * Time.deltaTime;

            Vector3 before = transform.position;
            Vector3 flat = dir.sqrMagnitude > 1f ? dir.normalized : dir;
            cc.Move((flat * speed + Vector3.up * verticalSpeed) * Time.deltaTime);

            if (flat.sqrMagnitude > 0.001f)
            {
                Quaternion want = Quaternion.LookRotation(flat, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * Time.deltaTime);
            }

            Vector3 d = transform.position - before; d.y = 0f;
            if (makeNoise && !hidden && d.sqrMagnitude > 0.00001f)
            {
                stepAcc += d.magnitude;
                if (stepAcc >= Mathf.Max(0.3f, stride))
                {
                    stepAcc = 0f;
                    float radius = crouching ? crouchNoiseRadius : (isRunning ? runNoiseRadius : walkNoiseRadius);
                    NoiseSystem.Emit(transform.position, radius, NoiseKind.Footstep, gameObject);
                }
            }
            else if (d.sqrMagnitude <= 0.00001f) stepAcc = 0f;
        }

        Vector3 KeyboardDirection(ref bool wantRun)
        {
            Keyboard k = Keyboard.current;
            if (k == null) return Vector3.zero;
            float x = (k.rightArrowKey.isPressed ? 1f : 0f) - (k.leftArrowKey.isPressed ? 1f : 0f);
            float z = (k.upArrowKey.isPressed ? 1f : 0f) - (k.downArrowKey.isPressed ? 1f : 0f);
            if (k.rightShiftKey.isPressed) wantRun = true;

            Transform cam = Camera.main != null ? Camera.main.transform : null;
            Vector3 fwd = cam != null ? cam.forward : Vector3.forward;
            Vector3 right = cam != null ? cam.right : Vector3.right;
            fwd.y = 0f; right.y = 0f;
            fwd.Normalize(); right.Normalize();
            return fwd * z + right * x;
        }

        Vector3 PatrolDirection()
        {
            if (waypoints == null || waypoints.Length == 0) return Vector3.zero;
            if (Time.time < waitUntil) return Vector3.zero;
            wpIndex = Mathf.Clamp(wpIndex, 0, waypoints.Length - 1);
            Transform wp = waypoints[wpIndex];
            if (wp == null) { NextWaypoint(); return Vector3.zero; }

            Vector3 to = wp.position - transform.position; to.y = 0f;
            if (to.magnitude < 0.4f)
            {
                waitUntil = Time.time + Mathf.Max(0f, waitAtPoint);
                NextWaypoint();
                return Vector3.zero;
            }
            return to.normalized;
        }

        void NextWaypoint()
        {
            if (waypoints.Length <= 1) return;
            if (pingPong)
            {
                if (wpIndex + wpDir >= waypoints.Length || wpIndex + wpDir < 0) wpDir = -wpDir;
                wpIndex += wpDir;
            }
            else wpIndex = (wpIndex + 1) % waypoints.Length;
        }

        Vector3 FleeDirection(ref bool wantRun)
        {
            if (Time.time >= nextEnemyScan)
            {
                nextEnemyScan = Time.time + 0.4f;
                nearestEnemy = null;
                StalkerBrain[] brains = FindObjectsByType<StalkerBrain>(FindObjectsSortMode.None);
                float best = float.MaxValue;
                for (int i = 0; i < brains.Length; i++)
                {
                    if (brains[i] == null || !brains[i].isActiveAndEnabled) continue;
                    float d = (brains[i].transform.position - transform.position).sqrMagnitude;
                    if (d < best) { best = d; nearestEnemy = brains[i]; }
                }
            }
            if (nearestEnemy == null) return Vector3.zero;
            Vector3 away = transform.position - nearestEnemy.transform.position; away.y = 0f;
            float dist = away.magnitude;
            if (dist > fleeRadius) return Vector3.zero;
            wantRun = fleeRuns && dist < fleeRadius * 0.7f;
            return away.normalized;
        }

        // ------------------------------------------------------------------ teclas
        void HandleHotkeys()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.hKey.wasPressedThisFrame) SetHidden(!hidden);
            if (k.rightCtrlKey.wasPressedThisFrame) crouching = !crouching;
            if (k.backspaceKey.wasPressedThisFrame) Respawn();
            if (k.homeKey.wasPressedThisFrame) BringToRealPlayer();
            if (k.endKey.wasPressedThisFrame) onlyTarget = !onlyTarget;
            if (k.pageUpKey.wasPressedThisFrame) CycleMode(1);
            if (k.pageDownKey.wasPressedThisFrame) CycleMode(-1);
        }

        void CycleMode(int step)
        {
            int n = System.Enum.GetValues(typeof(DummyMode)).Length;
            mode = (DummyMode)(((int)mode + step + n) % n);
        }

        // ------------------------------------------------------------------ ações públicas
        public void SetHidden(bool value) { hidden = value; }
        public void SetCrouching(bool value) { crouching = value; }

        /// <summary>Leva o dummy para um ponto (sem arrastar pelo CharacterController).</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = wasEnabled;
            Physics.SyncTransforms();
            verticalSpeed = 0f;
            stepAcc = 0f;
        }

        /// <summary>Coloca o dummy 3 m à frente do primeiro player de verdade.</summary>
        public void BringToRealPlayer()
        {
            PlayerContext[] list = FindObjectsByType<PlayerContext>(FindObjectsSortMode.None);
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null || list[i].IsAiTestDummy) continue;
                Transform p = list[i].Camera != null ? list[i].Camera.transform : list[i].transform;
                Vector3 f = p.forward; f.y = 0f;
                if (f.sqrMagnitude < 0.01f) f = list[i].transform.forward;
                f.Normalize();
                Teleport(list[i].transform.position + f * 3f, Quaternion.LookRotation(-f).eulerAngles.y);
                return;
            }
        }

        public void Respawn()
        {
            alive = true;
            health = Mathf.Max(1f, maxHealth);
            hidden = false;
            if (context != null) context.SetDummyDead(false);
            Teleport(spawnPos, spawnRot.eulerAngles.y);
            if (visual != null) { visual.localPosition = visualPos; visual.localRotation = visualRot; }
            onRespawned.Invoke();
        }

        void Die(DamageInfo info)
        {
            if (!alive) return;
            alive = false;
            deadSince = Time.time;
            if (context != null) context.SetDummyDead(true);
            if (visual != null)
            {
                visual.localRotation = Quaternion.Euler(90f, 0f, 0f) * visualRot;
                visual.localPosition = visualPos + new Vector3(0f, -0.5f, 0f);
            }
            if (logHits) Debug.Log("[AI Test Dummy] '" + name + "' morreu (" + (info.source != null ? info.source.name : "?") + ").", this);
            onDied.Invoke();
        }

        // ------------------------------------------------------------------ IDamageable
        public float ApplyDamage(DamageInfo info)
        {
            if (!alive) return 0f;
            float amount = Mathf.Max(0f, info.amount);
            Hits++;
            DamageTaken += amount;
            LastAttacker = info.source;
            lastHitTime = Time.time;
            if (logHits)
                Debug.Log("[AI Test Dummy] '" + name + "' levou golpe #" + Hits + " ("
                    + (amount >= 9999f ? "golpe final" : amount.ToString("0.#") + " de dano") + ") de '"
                    + (info.source != null ? info.source.name : "?") + "'.", this);
            onHit.Invoke(amount);

            if (!mortal) return amount;
            float applied = Mathf.Min(health, amount);
            health -= amount;
            if (health <= 0f) { health = 0f; Die(info); }
            return applied;
        }

        public float Heal(float amount)
        {
            if (!alive) return 0f;
            float before = health;
            health = Mathf.Min(Mathf.Max(1f, maxHealth), health + Mathf.Max(0f, amount));
            return health - before;
        }

        // ------------------------------------------------------------------ visual
        void RefreshTint()
        {
            Color c = !alive ? new Color(0.8f, 0.1f, 0.1f)
                    : hidden ? new Color(0.35f, 0.35f, 0.4f)
                    : crouching ? new Color(0.9f, 0.8f, 0.2f)
                    : (Time.time - lastHitTime < 0.25f ? new Color(1f, 0.4f, 0.1f) : new Color(0.2f, 0.8f, 0.3f));
            if (c == lastColor || tint == null) return;
            lastColor = c;
            for (int i = 0; i < tint.Length; i++)
            {
                Renderer r = tint[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                r.SetPropertyBlock(block);
            }
        }

        void OnGUI()
        {
            if (!showOverlay) return;
            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 12, richText = true };
                boxStyle.normal.textColor = Color.white;
            }
            int index = Mathf.Max(0, all.IndexOf(this));
            string state = !alive ? "<color=#ff5050>MORTO</color>"
                : hidden ? "escondido" : crouching ? "agachado" : (running || (mode == DummyMode.Keyboard && Keyboard.current != null && Keyboard.current.rightShiftKey.isPressed)) ? "correndo" : "em pé";
            string hp = mortal ? health.ToString("0") + "/" + maxHealth.ToString("0") : "imortal";
            string text = "<b>AI TEST DUMMY</b> · " + name + "\n"
                + "modo: " + mode + " (PgUp/PgDn) · " + state + "\n"
                + "vida: " + hp + " · golpes: " + Hits + "\n"
                + "alvo exclusivo: " + (onlyTarget ? "SIM" : "não") + " (End)\n"
                + "<size=10>setas andar · R-Shift correr · R-Ctrl agachar · H esconder\nBackspace reviver · Home trazer ao player</size>";
            GUI.Box(new Rect(10f, 10f + index * 118f, 300f, 108f), text, boxStyle);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            if (mode == DummyMode.Flee) Gizmos.DrawWireSphere(transform.position, fleeRadius);
            if (waypoints == null) return;
            Gizmos.color = Color.cyan;
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                Gizmos.DrawWireSphere(waypoints[i].position, 0.25f);
                Transform next = waypoints[(i + 1) % waypoints.Length];
                if (next != null && (pingPong ? i + 1 < waypoints.Length : true)) Gizmos.DrawLine(waypoints[i].position, next.position);
            }
        }
    }
}
