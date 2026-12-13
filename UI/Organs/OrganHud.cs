using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// HUD de órgãos do jogador: coração (batimento e vida), pulmão (fôlego e estamina) e cérebro (sanidade), em 3D de verdade.
    /// Cada jogador tem um palco escondido (longe da cena, layer própria) com uma câmera que desenha os três órgãos numa
    /// RenderTexture; a tela do jogador só mostra recortes dela (RawImage), então no split-screen cada metade tem os seus.
    ///
    /// Desenho x realista: o modelo é o mesmo; o shader "Huggable Horrors/Organ" e o blend shape "Desenho" são interpolados por um
    /// número de 0 (desenho) a 1 (realista) que sobe com a INSANIDADE (e, no pulmão, também com a exaustão). Nunca troca de modelo:
    /// a forma, as cores, o contorno de tinta e os vasos finos mudam juntos e de forma contínua.
    ///
    ///   Coração  bate com HeartbeatComponent.Pulse (escala e brilho); realista só com a sanidade baixa;
    ///            SANGUE em 4 estágios pela vida (limpo, respingos, escorrendo, encharcado, ensopado) + salpico a cada dano.
    ///   Pulmão   enche e esvazia com BreathingComponent.Sway; quanto maior o esforço, mais fundo e mais rápido pulsa; segurar a
    ///            respiração mantém cheio e tremendo; estamina baixa empalidece e esforço extremo o deixa realista.
    ///   Cérebro  sanidade: lúcido = desenho limpo; perdendo, empalidece, treme e pisca; abaixo de Fractured "falha" entre os dois.
    ///
    /// Por padrão esconde o HeartbeatHUD antigo (o coração sprite). Os modelos vêm de Resources/HorrorFPS/OrganHudSet (o Editor
    /// monta sozinho a partir de Assets/_Jogo/Modelos/Orgaos). Sem o asset, o módulo fica desligado e avisa uma vez no Console.
    /// </summary>
    [AddComponentMenu("HorrorFPS/UI/Organ HUD")]
    [PlayerModule("Interface", 6)]
    [RequireComponent(typeof(PlayerOverlay))]
    public class OrganHud : MonoBehaviour
    {
        public enum HudCorner { BottomLeft, BottomRight, TopLeft, TopRight }

        [Header("Posição e tamanho")]
        [SerializeField] HudCorner corner = HudCorner.BottomLeft;
        [Tooltip("Distância da borda da tela do jogador (pixels lógicos, a tela tem 720 de altura).")]
        [SerializeField] Vector2 margin = new Vector2(24f, 24f);
        [Tooltip("Lado de cada órgão em pixels lógicos.")]
        [SerializeField] float organSize = 96f;
        [SerializeField] float spacing = 2f;
        [Tooltip("Resolução de cada órgão na textura (pixels). 256 basta; 384 deixa o contorno mais limpo.")]
        [SerializeField] int resolution = 256;
        [Tooltip("Layer usada pelo palco escondido. Não pode ser uma layer que a câmera do jogo desenhe com coisas suas (a 31 é do estúdio de inspeção).")]
        [SerializeField, Range(8, 30)] int stageLayer = 30;

        [Header("Visibilidade")]
        [SerializeField] bool heartAlways = true;
        [SerializeField] bool lungAlways = false;
        [SerializeField] bool brainAlways = false;
        [Tooltip("Transparência do órgão em repouso (calmo).")]
        [SerializeField, Range(0f, 1f)] float calmAlpha = 0.6f;
        [SerializeField] bool hideWhileInventoryOpen = true;
        [Tooltip("Desliga o coração desenhado por código (HeartbeatHUD) enquanto este módulo está ativo.")]
        [SerializeField] bool replaceHeartbeatHud = true;
        [Tooltip("Mostra os batimentos por minuto sob o coração (útil para testar).")]
        [SerializeField] bool showBpm;

        [Header("Realismo (insanidade 0 = lúcido ... 1 = quebrado)")]
        [Tooltip("Insanidade em que o coração começa a ficar realista, e em que fica totalmente realista.")]
        [SerializeField] Vector2 heartRealism = new Vector2(0.35f, 0.80f);
        [Tooltip("O cérebro mostra a sanidade direto: começa a ficar realista mais cedo.")]
        [SerializeField] Vector2 brainRealism = new Vector2(0.15f, 0.70f);
        [SerializeField] Vector2 lungRealism = new Vector2(0.35f, 0.80f);
        [Tooltip("Quanto a exaustão (0 a 1) pode deixar o pulmão realista mesmo lúcido.")]
        [SerializeField, Range(0f, 1f)] float lungExhaustRealism = 0.8f;
        [Tooltip("Velocidade da passagem (por segundo). Baixo = mais suave; a sanidade cai de repente, o órgão não.")]
        [SerializeField] float realismSpeed = 0.6f;

        [Header("Coração")]
        [SerializeField, Range(0f, 0.8f)] float heartPulseScale = 0.30f;

        [Header("Sangue (estágios pela vida)")]
        [Tooltip("Vida (fração) abaixo da qual cada estágio começa: 1 respingos, 2 escorrendo, 3 encharcado, 4 ensopado.")]
        [SerializeField] float[] stageBelow = { 0.85f, 0.65f, 0.45f, 0.25f };
        [Tooltip("Quanto do órgão fica coberto em cada estágio (0 = estágio limpo).")]
        [SerializeField] float[] bloodAtStage = { 0f, 0.20f, 0.42f, 0.66f, 0.92f };
        [SerializeField, Range(0f, 0.1f)] float stageHysteresis = 0.03f;
        [Tooltip("Cada dano joga um salpico extra (vida perdida x este valor) que depois some.")]
        [SerializeField] float damageSplash = 2.2f;
        [SerializeField] float bloodRiseSpeed = 0.35f;
        [SerializeField] float bloodFallSpeed = 0.12f;

        [Header("Cérebro")]
        [Tooltip("A partir desta insanidade o cérebro treme e pisca.")]
        [SerializeField, Range(0f, 1f)] float brainTwitchFrom = 0.35f;

        const float SlotWorld = 2.5f;       // largura de cada órgão no palco
        const float FitSize = 1.9f;         // maior lado do modelo no palco

        class Slot
        {
            public OrganView view;
            public RawImage image;
            public CanvasGroup group;
            public float shown;
            public float realism;
            public float forced, forcedLeft;
        }

        readonly Slot[] slots = new Slot[3];
        PlayerOverlay overlay;
        PlayerContext player;
        StatsComponent stats;
        SanityComponent sanity;
        HeartbeatComponent heart;
        BreathingComponent breath;
        InventoryScreen screen;

        GameObject stage;
        Camera stageCam;
        RenderTexture rt;
        Text bpmText;
        bool built, failed, hooked;
        int bpmShown = -1;

        // sangue
        int bleedStage;
        float blood, splash;

        /// <summary>0..4: o estágio de sangramento atual (0 = limpo).</summary>
        public int BleedStage { get { return bleedStage; } }
        /// <summary>0..1: cobertura de sangue no coração agora (já com o salpico do último dano).</summary>
        public float BloodLevel { get { return Mathf.Clamp01(blood + splash); } }

        public static OrganHud Of(Component c) { return PlayerRef.Find<OrganHud>(c); }

        public float RealismOf(OrganKind kind) { return slots[(int)kind] != null ? slots[(int)kind].realism : 0f; }

        /// <summary>Força o realismo de um órgão por alguns segundos (susto de roteiro). Depois volta ao valor normal, suave.</summary>
        public void ForceRealism(OrganKind kind, float realism01, float seconds)
        {
            Slot s = slots[(int)kind];
            if (s == null) return;
            s.forced = Mathf.Clamp01(realism01);
            s.forcedLeft = Mathf.Max(0f, seconds);
        }

        /// <summary>Joga sangue no coração além do que a vida pede (0..1); some sozinho.</summary>
        public void AddBlood(float amount01) { splash = Mathf.Clamp01(splash + amount01); }

        // ------------------------------------------------------------------ montagem
        void Start() { Build(); }

        bool Build()
        {
            if (built) return true;
            if (failed) return false;
            overlay = PlayerRef.Find<PlayerOverlay>(this);
            player = PlayerRef.ContextOf(this);
            if (overlay == null || overlay.Content == null || player == null) return false;

            OrganHudSet set = Resources.Load<OrganHudSet>(OrganHudSet.ResourcePath);
            if (set == null || !set.IsComplete)
            {
                failed = true;
                Debug.LogWarning("[OrganHud] Falta Resources/HorrorFPS/OrganHudSet com os três modelos e o shader. O Editor cria sozinho quando os FBX de Assets/_Jogo/Modelos/Orgaos são importados (reimporte a pasta).");
                enabled = false;
                return false;
            }

            if (!set.HasTextures)
                Debug.LogWarning("[OrganHud] O OrganHudSet está sem as texturas (Assets/_Jogo/Modelos/Orgaos/Texturas/<Órgão>_Albedo, _Normal e _Mask). Os órgãos aparecem sem cor nem relevo até elas serem importadas.");

            built = true;
            stats = player.Stats != null ? player.Stats : PlayerRef.Find<StatsComponent>(this);
            sanity = PlayerRef.Find<SanityComponent>(this);
            heart = PlayerRef.Find<HeartbeatComponent>(this);
            breath = PlayerRef.Find<BreathingComponent>(this);
            screen = PlayerRef.Find<InventoryScreen>(this);

            if (replaceHeartbeatHud)
            {
                HeartbeatHUD old = PlayerRef.Find<HeartbeatHUD>(this);
                if (old != null) old.enabled = false;
            }

            BuildStage(set);
            BuildUi();

            if (stats != null) { stats.Damaged += OnDamaged; hooked = true; }
            return true;
        }

        void BuildStage(OrganHudSet set)
        {
            int idx = Mathf.Max(0, PlayerRef.IndexOf(this));
            stage = new GameObject("[OrganHud Stage " + idx + "]");
            stage.transform.position = new Vector3(9000f + idx * 40f, 9000f, 9000f);
            stage.layer = stageLayer;

            int res = Mathf.Clamp(resolution, 96, 1024);
            rt = new RenderTexture(res * 3, res, 24, RenderTextureFormat.ARGB32);
            rt.name = "OrganHud " + idx;
            rt.antiAliasing = 4;
            rt.useMipMap = false;
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.Create();

            GameObject camGo = new GameObject("Camera");
            camGo.transform.SetParent(stage.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            camGo.transform.localRotation = Quaternion.identity;
            camGo.layer = stageLayer;
            stageCam = camGo.AddComponent<Camera>();
            stageCam.orthographic = true;
            stageCam.orthographicSize = SlotWorld * 0.5f;        // altura = 1 slot; largura = 3 slots (a RT é 3:1)
            stageCam.nearClipPlane = 0.1f;
            stageCam.farClipPlane = 30f;
            stageCam.clearFlags = CameraClearFlags.SolidColor;
            stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            stageCam.cullingMask = 1 << stageLayer;
            stageCam.allowHDR = false;
            stageCam.allowMSAA = true;
            stageCam.useOcclusionCulling = false;
            stageCam.depth = -50f;
            stageCam.targetTexture = rt;

            OrganKind[] kinds = { OrganKind.Heart, OrganKind.Lung, OrganKind.Brain };
            for (int i = 0; i < 3; i++)
            {
                Slot s = new Slot();
                Vector3 pos = new Vector3((i - 1) * SlotWorld, 0f, 0f);
                s.view = new OrganView(kinds[i], set.ModelOf(kinds[i]), set.shader, set.TexturesOf(kinds[i]), stage.transform, pos, stageLayer, FitSize);
                s.view.SetBloodSeed(3f + idx * 7f);
                slots[i] = s;
            }
        }

        void BuildUi()
        {
            RectTransform layer = overlay.NewLayer("OrganHud");
            RectTransform root = InvUI.Rect(layer, "Organs");
            float total = organSize * 3f + spacing * 2f;
            Vector2 anchor = new Vector2(
                corner == HudCorner.BottomLeft || corner == HudCorner.TopLeft ? 0f : 1f,
                corner == HudCorner.BottomLeft || corner == HudCorner.BottomRight ? 0f : 1f);
            root.anchorMin = root.anchorMax = anchor;
            root.pivot = anchor;
            root.sizeDelta = new Vector2(total, organSize);
            root.anchoredPosition = new Vector2(anchor.x > 0.5f ? -margin.x : margin.x, anchor.y > 0.5f ? -margin.y : margin.y);

            for (int i = 0; i < 3; i++)
            {
                RectTransform rtf = InvUI.Rect(root, "Organ" + i);
                rtf.anchorMin = rtf.anchorMax = new Vector2(0f, 0.5f);
                rtf.pivot = new Vector2(0f, 0.5f);
                rtf.anchoredPosition = new Vector2(i * (organSize + spacing), 0f);
                rtf.sizeDelta = new Vector2(organSize, organSize);
                RawImage ri = rtf.gameObject.AddComponent<RawImage>();
                ri.texture = rt;
                ri.uvRect = new Rect(i / 3f, 0f, 1f / 3f, 1f);
                ri.raycastTarget = false;
                CanvasGroup g = rtf.gameObject.AddComponent<CanvasGroup>();
                g.alpha = 0f;
                g.blocksRaycasts = false;
                g.interactable = false;
                slots[i].image = ri;
                slots[i].group = g;
            }

            bpmText = InvUI.Label(root, "Bpm", string.Empty, 13, TextAnchor.UpperCenter, InvUI.TextColor);
            bpmText.raycastTarget = false;
            bpmText.rectTransform.anchorMin = bpmText.rectTransform.anchorMax = new Vector2(0f, 0f);
            bpmText.rectTransform.pivot = new Vector2(0.5f, 1f);
            bpmText.rectTransform.anchoredPosition = new Vector2(organSize * 0.5f, 2f);
            bpmText.rectTransform.sizeDelta = new Vector2(organSize, 18f);
            bpmText.gameObject.SetActive(showBpm);
        }

        void OnDestroy()
        {
            if (hooked && stats != null) stats.Damaged -= OnDamaged;
            for (int i = 0; i < 3; i++) if (slots[i] != null && slots[i].view != null) slots[i].view.Destroy();
            if (stageCam != null) stageCam.targetTexture = null;
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (stage != null) Destroy(stage);
        }

        void OnDamaged(StatsComponent source, DamageInfo info, float applied)
        {
            if (applied <= 0f) return;
            float max = stats != null ? Mathf.Max(1f, stats.GetMax(StatType.Health, 100f)) : 100f;
            splash = Mathf.Min(0.5f, splash + applied / max * damageSplash);
        }

        // ------------------------------------------------------------------ por quadro
        void LateUpdate()
        {
            if (!built) { Build(); return; }
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            float sanity01 = sanity != null ? sanity.Normalized : 1f;
            float insanity = 1f - sanity01;
            float health = stats != null ? stats.GetNormalized(StatType.Health, 1f) : 1f;
            float stamina = stats != null && stats.Has(StatType.Stamina) ? stats.GetNormalized(StatType.Stamina, 1f) : 1f;
            float intensity = heart != null ? heart.Intensity : 0f;
            float effort = breath != null ? breath.Effort : 0f;
            bool holding = breath != null && breath.HoldingBreath;
            float holdStrain = breath != null ? breath.HoldStrain : 0f;
            float exhaustion = Mathf.Max(1f - stamina, holding ? holdStrain : 0f);

            UpdateBleed(health, dt);
            splash = Mathf.MoveTowards(splash, 0f, dt * 0.22f);

            // ---------------- coração
            Slot h = slots[(int)OrganKind.Heart];
            float hReal = StepRealism(h, Range01(insanity, heartRealism), dt);
            h.view.SetRealism(hReal);
            float pulse = heart != null ? heart.Pulse : 0f;
            float hs = 1f + heartPulseScale * pulse * Mathf.Lerp(0.6f, 1.2f, intensity);
            h.view.Pivot.localScale = new Vector3(hs, hs, hs);
            h.view.Pivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.6f) * 9f - 12f, Mathf.Sin(t * 0.43f) * 2.5f);
            h.view.SetPulse(pulse * Mathf.Lerp(0.55f, 1f, intensity));
            h.view.SetBlood(BloodLevel, 0.012f * bleedStage);
            h.view.SetPallor(bleedStage >= 3 ? 0.12f * (bleedStage - 2) : 0f);
            if (showBpm && heart != null)
            {
                int bpm = Mathf.RoundToInt(heart.Bpm);
                if (bpm != bpmShown) { bpmShown = bpm; bpmText.text = bpm + " bpm"; }
            }

            // ---------------- pulmão
            Slot l = slots[(int)OrganKind.Lung];
            float lSan = Range01(insanity, lungRealism);
            float lEx = Range01(exhaustion, new Vector2(0.45f, 0.95f)) * lungExhaustRealism;
            float lReal = StepRealism(l, Mathf.Max(lSan, lEx), dt);
            l.view.SetRealism(lReal);
            float sway = breath != null ? breath.Sway : 0f;                       // -1 vazio ... +1 cheio
            float depth = Mathf.Lerp(0.45f, 1f, effort);                          // esforço: respira mais fundo
            float fill = Mathf.Clamp01(0.5f + 0.5f * sway) * depth + (1f - depth) * 0.35f;
            if (holding) fill = Mathf.Lerp(fill, 1f, 0.8f) + Mathf.Sin(t * 38f) * 0.025f * holdStrain;   // cheio e tremendo
            l.view.SetInflate(Mathf.Clamp01(fill));
            float ls = 1f + 0.03f * (fill - 0.5f) * 2f * Mathf.Lerp(0.6f, 1.4f, effort);
            l.view.Pivot.localScale = new Vector3(ls, ls, ls);
            l.view.Pivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.5f + 1f) * 7f, 0f);
            l.view.SetPallor(Range01(exhaustion, new Vector2(0.2f, 1f)) * 0.8f);
            float starve = Range01(Mathf.Max(effort, exhaustion), new Vector2(0.6f, 1f));
            l.view.SetPulse(starve * (0.45f + 0.35f * Mathf.Sin(t * Mathf.Lerp(6f, 16f, effort))));

            // ---------------- cérebro
            Slot b = slots[(int)OrganKind.Brain];
            float bTarget = Range01(insanity, brainRealism);
            float glitch = 0f;
            if (insanity >= brainTwitchFrom)
            {
                float k = Range01(insanity, new Vector2(brainTwitchFrom, 1f));
                glitch = (Mathf.PerlinNoise(t * 5.3f, 11f) - 0.5f) * 0.5f * k * (k > 0.6f ? 1.6f : 1f);   // falha entre o desenho e o realista
            }
            float bReal = StepRealism(b, bTarget, dt);
            b.view.SetRealism(Mathf.Clamp01(bReal + glitch));
            float twitch = Range01(insanity, new Vector2(brainTwitchFrom, 1f));
            Vector3 jit = new Vector3(Mathf.PerlinNoise(t * 9f, 3f) - 0.5f, Mathf.PerlinNoise(t * 8f, 7f) - 0.5f, 0f) * (0.16f * twitch);
            b.view.Pivot.localPosition = new Vector3(SlotWorld, 0f, 0f) + jit;
            float bs = 1f + 0.015f * Mathf.Sin(t * 1.6f) + twitch * 0.04f * (Mathf.PerlinNoise(t * 12f, 5f) - 0.5f);
            b.view.Pivot.localScale = new Vector3(bs, bs, bs);
            b.view.Pivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.37f) * 4f, Mathf.Sin(t * 0.55f) * 14f + 25f, twitch * (Mathf.PerlinNoise(t * 6f, 1f) - 0.5f) * 12f);
            b.view.SetPallor(Range01(insanity, new Vector2(0.1f, 1f)) * 0.6f);
            float flick = twitch * Mathf.Clamp01((Mathf.PerlinNoise(t * 14f, 21f) - 0.35f) * 2.2f);
            b.view.SetPulse(flick * 0.9f);

            // ---------------- visibilidade
            bool inv = hideWhileInventoryOpen && screen != null && screen.IsOpen;
            bool dead = player != null && player.IsDead;
            bool any = false;
            bool wantHeart = !inv && !dead && (heartAlways || intensity >= 0.15f || health < 0.9f || hReal > 0.05f);
            bool wantLung = !inv && !dead && (lungAlways || effort >= 0.25f || holding || stamina < 0.8f || lReal > 0.05f);
            bool wantBrain = !inv && !dead && (brainAlways || insanity >= 0.12f || bReal > 0.05f);
            any |= Fade(h, wantHeart, Mathf.Lerp(calmAlpha, 1f, Mathf.Max(intensity, 1f - health)), dt);
            any |= Fade(l, wantLung, Mathf.Lerp(calmAlpha, 1f, Mathf.Max(effort, exhaustion)), dt);
            any |= Fade(b, wantBrain, Mathf.Lerp(calmAlpha + 0.1f, 1f, insanity), dt);
            if (stageCam != null) stageCam.enabled = any;       // ninguém visível: nem renderiza
            if (bpmText != null && bpmText.gameObject.activeSelf != (showBpm && wantHeart)) bpmText.gameObject.SetActive(showBpm && wantHeart);
        }

        // ------------------------------------------------------------------ partes
        float StepRealism(Slot s, float target, float dt)
        {
            if (s.forcedLeft > 0f)
            {
                s.forcedLeft -= dt;
                target = Mathf.Max(target, s.forced);
            }
            s.realism = Mathf.MoveTowards(s.realism, target, realismSpeed * dt);
            return s.realism;
        }

        void UpdateBleed(float health, float dt)
        {
            int target = 0;
            for (int k = 0; k < stageBelow.Length; k++) if (health < stageBelow[k]) target = k + 1;
            if (target < bleedStage)
            {
                // curando: só desce de estágio com folga (não pisca na borda)
                int keep = bleedStage;
                if (keep - 1 < stageBelow.Length && health < stageBelow[keep - 1] + stageHysteresis) target = keep;
            }
            bleedStage = Mathf.Clamp(target, 0, bloodAtStage.Length - 1);
            float goal = bloodAtStage[bleedStage];
            blood = Mathf.MoveTowards(blood, goal, (goal > blood ? bloodRiseSpeed : bloodFallSpeed) * dt);
        }

        bool Fade(Slot s, bool want, float alpha, float dt)
        {
            s.shown = Mathf.MoveTowards(s.shown, want ? 1f : 0f, dt * 3f);
            s.group.alpha = s.shown * Mathf.Clamp01(alpha);
            return s.shown > 0.001f;
        }

        static float Range01(float value, Vector2 range)
        {
            if (range.y <= range.x) return value >= range.y ? 1f : 0f;
            float x = Mathf.Clamp01((value - range.x) / (range.y - range.x));
            return x * x * (3f - 2f * x);
        }
    }
}
