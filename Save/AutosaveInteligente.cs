using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// AUTOSAVE POR TEMPO, em momentos calmos. A cada N minutos jogados (Opções > Jogo e acessibilidade > Autosave) grava no slot
    /// automático, mas só quando é seguro: todos vivos e de pé, sem cutscene, sem troca de nível e com o Diretor de Tensão em
    /// Calmaria ou Alívio (nunca no meio de uma caçada, porque carregar aí jogaria o grupo de volta na frente do monstro). Se o
    /// momento não for bom, espera até 3 minutos e tenta de novo. Também grava logo que uma caçada longa termina (início do Alívio),
    /// se faz mais de 90 s desde o último save. Checkpoints, pontos de save e troca de nível continuam gravando como antes.
    /// Nasce sozinho. O contador só anda com o jogo rodando (pausa e menu param o relógio).
    /// </summary>
    public class AutosaveInteligente : MonoBehaviour
    {
        public const string PrefKey = "HorrorFPS.Settings.AutosaveMin";
        public static readonly int[] Opcoes = { 0, 5, 10, 15 };      // 0 = desligado

        static AutosaveInteligente instance;

        public static int Minutos
        {
            get { return PlayerPrefs.GetInt(PrefKey, 10); }
            set { PlayerPrefs.SetInt(PrefKey, Mathf.Max(0, value)); }
        }

        /// <summary>Desligado → 5 → 10 → 15 → Desligado.</summary>
        public static void Proximo()
        {
            int atual = Minutos;
            int indice = 0;
            for (int i = 0; i < Opcoes.Length; i++) if (Opcoes[i] == atual) indice = i;
            Minutos = Opcoes[(indice + 1) % Opcoes.Length];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;
            GameObject go = new GameObject("[HorrorFPS] Autosave Inteligente");
            go.AddComponent<AutosaveInteligente>();
            DontDestroyOnLoad(go);
        }

        float decorrido;
        float desdeOUltimoSave;
        float esperando;
        bool aposCacada;

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
        }

        void OnEnable()
        {
            SaveSystem.Saved += AoSalvar;
            DiretorDeTensao.FaseMudou += AoMudarDeFase;
        }

        void OnDisable()
        {
            SaveSystem.Saved -= AoSalvar;
            DiretorDeTensao.FaseMudou -= AoMudarDeFase;
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void AoSalvar(int slot)
        {
            decorrido = 0f;
            desdeOUltimoSave = 0f;
            esperando = 0f;
            aposCacada = false;
        }

        void AoMudarDeFase(FaseDeTensao antiga, FaseDeTensao nova)
        {
            if (antiga == FaseDeTensao.Pico && nova == FaseDeTensao.Alivio) aposCacada = true;
        }

        void Update()
        {
            if (!GameSession.IsActive || Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            decorrido += dt;
            desdeOUltimoSave += dt;

            bool porTempo = Minutos > 0 && decorrido >= Minutos * 60f;
            bool porCacada = aposCacada && desdeOUltimoSave >= 90f;
            if (!porTempo && !porCacada) return;

            if (esperando > 0f) { esperando -= dt; return; }
            if (!MomentoSeguro())
            {
                if (porTempo && decorrido >= Minutos * 60f + 180f) { decorrido = Minutos * 60f - 60f; }   // desistiu desta vez: tenta de novo em 1 min
                esperando = 5f;
                return;
            }
            aposCacada = false;
            SaveSystem.Autosave();
            esperando = 5f;
        }

        static bool MomentoSeguro()
        {
            if (!SaveSystem.CanSave) return false;
            if (DiretorDeTensao.CacadaReal) return false;          // inclusive caçada de monstro sem sinais
            FaseDeTensao fase = DiretorDeTensao.Fase;
            if (fase == FaseDeTensao.Pico || fase == FaseDeTensao.Tensao) return false;
            for (int i = 0; i < PlayerContext.All.Count; i++)
            {
                PlayerContext p = PlayerContext.All[i];
                if (p != null && ReviveApi.IsDowned(p)) return false;
            }
            return true;
        }
    }
}
