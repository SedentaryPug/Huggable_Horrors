using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Mantém o jogo leve sozinho (criado ao iniciar; não precisa estar em cena):
    ///  - Orçamento de sombras: só as luzes pontuais/spot mais próximas de alguma câmera ficam com sombra (ver PerfBudget).
    ///    Só 'Light.shadows' é alterado; ligar, apagar e intensidade continuam com SwitchableLights, LightFailure e SanityLight.
    ///    Luz sem sombra atravessa parede: se isso aparecer em alguma, ponha PerfKeepShadows nela.
    ///  - LOD Bias conforme a quantidade de jogadores (vale para todo LODGroup).
    /// Tudo o que ele muda é devolvido quando é desligado.
    /// </summary>
    [AddComponentMenu("")]
    public class PerfDirector : MonoBehaviour
    {
        const float EvaluateEvery = 0.25f;
        const float ScanEvery = 2f;
        /// <summary>Vantagem (m) de quem já tem sombra, para duas luzes quase empatadas não ficarem trocando.</summary>
        const float Hysteresis = 2f;
        const string OverlayKey = "HorrorFPS.Perf.Overlay";

        class Entry
        {
            public Light light;
            public LightShadows original;
            public bool keep;
            public float score;
        }

        static PerfDirector instance;

        readonly Dictionary<Light, Entry> entries = new Dictionary<Light, Entry>();
        readonly List<Entry> candidates = new List<Entry>();
        readonly List<Light> gone = new List<Light>();
        Camera[] cameras = new Camera[8];
        float nextEvaluate, nextScan;
        float originalLodBias;
        bool lodBiasSaved;
        PerfOverlay overlay;

        /// <summary>Luzes que o orçamento controla na cena.</summary>
        public int ManagedLights { get { return entries.Count; } }
        /// <summary>Quantas delas estão acesas e com sombra agora.</summary>
        public int ShadowedLights { get; private set; }

        public static PerfDirector Instance { get { return instance; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;
            GameObject go = new GameObject("[HorrorFPS] Performance");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PerfDirector>();
        }

        /// <summary>Medidor na tela (FPS e sombras). Só aparece no Editor e em Development Build.</summary>
        public static bool OverlayEnabled
        {
            get { return PlayerPrefs.GetInt(OverlayKey, 0) == 1; }
            set { PlayerPrefs.SetInt(OverlayKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        void OnEnable()
        {
            originalLodBias = QualitySettings.lodBias;
            lodBiasSaved = true;
            nextEvaluate = nextScan = 0f;
        }

        void OnDisable() { RestoreAll(); }

        // no Editor, mudança em QualitySettings continuaria no projeto depois do Play
        void OnApplicationQuit() { RestoreAll(); }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now < nextEvaluate) return;
            nextEvaluate = now + EvaluateEvery;

            if (now >= nextScan)
            {
                nextScan = now + ScanEvery;
                Scan();
            }

            int players = Mathf.Max(1, PlayerContext.All.Count);
            if (lodBiasSaved) QualitySettings.lodBias = originalLodBias * PerfBudget.LodBiasScaleFor(players);
            ApplyShadowBudget(players);
            RefreshOverlay();
        }

        void Scan()
        {
            gone.Clear();
            foreach (KeyValuePair<Light, Entry> kv in entries) if (kv.Key == null) gone.Add(kv.Key);
            for (int i = 0; i < gone.Count; i++) entries.Remove(gone[i]);

            Light[] all = HorrorUtil.FindAll<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                Light l = all[i];
                if (entries.ContainsKey(l)) continue;
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                if (l.shadows == LightShadows.None) continue;
                entries.Add(l, new Entry { light = l, original = l.shadows, keep = l.GetComponent<PerfKeepShadows>() != null });
            }
        }

        void ApplyShadowBudget(int players)
        {
            if (cameras.Length < Camera.allCamerasCount) cameras = new Camera[Camera.allCamerasCount];
            int cameraCount = Camera.GetAllCameras(cameras);

            candidates.Clear();
            int used = 0;
            foreach (KeyValuePair<Light, Entry> kv in entries)
            {
                Entry e = kv.Value;
                if (e.light == null || !e.light.isActiveAndEnabled) continue;
                if (e.keep) { used++; continue; }

                float best = float.MaxValue;
                Vector3 at = e.light.transform.position;
                for (int i = 0; i < cameraCount; i++)
                {
                    Camera c = cameras[i];
                    if (c == null || c.targetTexture != null) continue;   // espelho, estúdio de inspeção etc. não contam
                    float d = Vector3.Distance(c.transform.position, at);
                    // primeiro o quanto falta para entrar no alcance; a distância desempata quem já está dentro
                    float s = Mathf.Max(0f, d - e.light.range) + d * 0.01f;
                    if (s < best) best = s;
                }
                if (best == float.MaxValue) return;                       // nenhuma câmera na tela: não mexe em nada
                e.score = e.light.shadows != LightShadows.None ? best - Hysteresis : best;
                candidates.Add(e);
            }

            candidates.Sort(CompareScore);
            int budget = PerfBudget.ShadowLightsFor(players);
            for (int i = 0; i < candidates.Count; i++)
            {
                Entry e = candidates[i];
                bool on = used < budget && e.score <= PerfBudget.ShadowDistance;
                if (on) used++;
                LightShadows wanted = on ? e.original : LightShadows.None;
                if (e.light.shadows != wanted) e.light.shadows = wanted;
            }
            ShadowedLights = used;
        }

        static int CompareScore(Entry a, Entry b) { return a.score.CompareTo(b.score); }

        void RefreshOverlay()
        {
            bool wanted = Debug.isDebugBuild && OverlayEnabled;
            if (wanted && overlay == null) overlay = gameObject.AddComponent<PerfOverlay>();
            else if (!wanted && overlay != null) { Destroy(overlay); overlay = null; }
        }

        void RestoreAll()
        {
            foreach (KeyValuePair<Light, Entry> kv in entries)
                if (kv.Value.light != null) kv.Value.light.shadows = kv.Value.original;
            entries.Clear();
            if (lodBiasSaved) QualitySettings.lodBias = originalLodBias;
            lodBiasSaved = false;
        }
    }
}
