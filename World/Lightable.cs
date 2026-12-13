using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Vela, tocha, lampião, pavio de bomba, fogueira: acende com o isqueiro ACESO na mão (EquipmentController.HasFlame).
    /// Liga a luz e os objetos da lista, cria uma chama de partículas no ponto escolhido e dispara 'On Lit'.
    /// Com 'Burn Seconds' maior que 0 apaga sozinho (e dispara 'On Out'). 'Save Variable' guarda no save que está aceso.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/World/Lightable")]
    public class Lightable : Interactable
    {
        [Header("Fogo")]
        [SerializeField] bool startLit;
        [Tooltip("Segundos queimando. 0 = queima para sempre.")]
        [SerializeField] float burnSeconds = 0f;
        [Tooltip("Pode apagar (soprar) interagindo de novo.")]
        [SerializeField] bool canExtinguish = true;
        [Tooltip("Variável do jogo ligada quando acende (ex.: 'velas_altar_1'). Também restaura o estado ao carregar.")]
        [SerializeField] string saveVariable = "";

        [Header("Visual")]
        [Tooltip("Luz ligada quando aceso. Vazio = cria uma luz laranja no ponto da chama.")]
        [SerializeField] Light lightSource;
        [SerializeField] float lightRange = 4f;
        [SerializeField] float lightIntensity = 1.6f;
        [SerializeField] Color lightColor = new Color(1f, 0.62f, 0.25f);
        [Range(0f, 0.5f)] [SerializeField] float flicker = 0.18f;
        [Tooltip("Onde fica a chama (ponta do pavio). Vazio = topo do objeto.")]
        [SerializeField] Transform flamePoint;
        [Tooltip("1 = vela/isqueiro; 3 a 5 = tocha.")]
        [SerializeField] float flameScale = 1f;
        [SerializeField] bool particleFlame = true;
        [Tooltip("Objetos ligados só enquanto aceso (chama feita à mão, brasas...).")]
        [SerializeField] GameObject[] litObjects;
        [SerializeField] string needFireHint = "Precisa de fogo";
        [SerializeField] string lightVerb = "Acender";
        [SerializeField] string extinguishVerb = "Apagar";

        [Header("Eventos")]
        public UnityEvent onLit = new UnityEvent();
        public UnityEvent onOut = new UnityEvent();

        bool lit;
        float outAt;
        float baseIntensity;
        float seed;
        ParticleSystem flame;
        bool createdLight;

        public bool IsLit { get { return lit; } }

        protected override string DefaultVerb { get { return lit ? extinguishVerb : lightVerb; } }

        void Start()
        {
            seed = Random.value * 100f;
            bool on = startLit || (!string.IsNullOrEmpty(saveVariable) && PropsBridge.GetBool(saveVariable));
            Apply(on, false);
        }

        public override bool IsFocusable(PlayerContext player)
        {
            return base.IsFocusable(player) && (!lit || canExtinguish);
        }

        public override bool CanInteract(PlayerContext player)
        {
            return lit || EquipmentController.HasFlame(player);
        }

        public override string GetBlockedReason(PlayerContext player) { return needFireHint; }

        public override void Interact(PlayerContext player)
        {
            if (lit) { if (canExtinguish) Extinguish(); }
            else Ignite();
        }

        /// <summary>Acende (também por UnityEvent, ex.: fogo que se espalha).</summary>
        public void Ignite() { if (!lit) Apply(true, true); }

        public void Extinguish() { if (lit) Apply(false, true); }

        void Apply(bool on, bool events)
        {
            lit = on;
            if (on) outAt = burnSeconds > 0f ? Time.time + burnSeconds : -1f;
            if (!string.IsNullOrEmpty(saveVariable) && events) PropsBridge.SetBool(saveVariable, on);

            Transform point = flamePoint != null ? flamePoint : transform;
            if (on && lightSource == null)
            {
                GameObject lg = new GameObject("LightableLight");
                lg.transform.SetParent(point, false);
                lg.transform.localPosition = flamePoint != null ? Vector3.zero : Vector3.up * TopOffset();
                lightSource = lg.AddComponent<Light>();
                lightSource.type = LightType.Point;
                lightSource.color = lightColor;
                lightSource.range = lightRange;
                lightSource.intensity = lightIntensity;
                lightSource.shadows = LightShadows.None;
                createdLight = true;
            }
            if (lightSource != null)
            {
                if (baseIntensity <= 0f) baseIntensity = createdLight ? lightIntensity : Mathf.Max(0.01f, lightSource.intensity);
                lightSource.enabled = on;
            }
            if (on && particleFlame && flame == null)
            {
                flame = ItemFx.Flame(point, flameScale);
                if (flame != null && flamePoint == null) flame.transform.localPosition = Vector3.up * TopOffset();
            }
            if (flame != null)
            {
                if (on) flame.Play();
                else flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (litObjects != null)
                for (int i = 0; i < litObjects.Length; i++)
                    if (litObjects[i] != null) litObjects[i].SetActive(on);

            if (events)
            {
                if (on) onLit.Invoke();
                else onOut.Invoke();
            }
        }

        float TopOffset()
        {
            Renderer r = GetComponentInChildren<Renderer>();
            if (r == null) return 0.1f;
            return Mathf.Max(0f, r.bounds.max.y - transform.position.y) / Mathf.Max(0.0001f, transform.lossyScale.y);
        }

        void Update()
        {
            if (!lit) return;
            if (outAt > 0f && Time.time >= outAt) { Apply(false, true); return; }
            if (lightSource != null && flicker > 0f)
            {
                float n = Mathf.PerlinNoise(seed, Time.time * 9f);
                lightSource.intensity = baseIntensity * (1f - flicker + n * flicker * 2f);
            }
        }
    }
}
