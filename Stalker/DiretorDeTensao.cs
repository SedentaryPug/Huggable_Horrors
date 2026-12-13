using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Em que ponto do ritmo o jogo está.</summary>
    public enum FaseDeTensao
    {
        Calmaria,   // nada acontecendo; o tempo corre e a pressão volta se demorar demais
        Tensao,     // há sinais (barulho, monstro investigando, sanidade baixa) mas ninguém está sendo caçado
        Pico,       // um monstro caça ou ataca alguém
        Alivio      // acabou de passar um pico: ninguém recebe pistas de pressão por um tempo
    }

    /// <summary>
    /// DIRETOR DE TENSÃO: o ritmo do medo, uma camada acima do StalkerDirector (que cuida das pistas de cada perseguidor).
    /// Ele olha o jogo inteiro (sanidade média, barulho recente, isolamento no co-op, quem está caçando) e mantém um ciclo
    /// Calmaria → Tensão → Pico → Alívio:
    ///  • depois de um pico dá um ALÍVIO (sem pistas de pressão), mais longo quanto mais longa foi a caçada e mais fácil a dificuldade;
    ///  • se a calmaria dura demais, libera a próxima pista de pressão na hora (mais cedo com sanidade baixa, jogador isolado e dificuldade alta).
    /// Ele nunca cria monstro, nunca mexe na IA e respeita cinemáticas e trocas de nível. Nasce sozinho; ponha na cena só para ajustar
    /// os números. Para desligar: DiretorDeTensao.Ligado = false. Roteiros podem chamar Aliviar / Pressionar.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Enemy/Diretor de Tensão")]
    public class DiretorDeTensao : MonoBehaviour
    {
        [Header("Calmaria")]
        [Tooltip("Segundos de calmaria total até o diretor liberar uma pista de pressão. Encurta com sanidade baixa, jogador isolado e dificuldade alta.")]
        [SerializeField] float calmariaMaxima = 120f;

        [Header("Alívio depois do pico")]
        [SerializeField] float alivioMinimo = 25f;
        [SerializeField] float alivioMaximo = 70f;
        [Tooltip("Uma caçada com esta duração (s) ou mais rende o alívio máximo.")]
        [SerializeField] float cacadaLonga = 40f;
        [Tooltip("Segundos sem ninguém caçando para o pico acabar de verdade.")]
        [SerializeField] float segundosParaSairDoPico = 4f;

        [Header("Depuração")]
        [SerializeField] bool mostrarDepuracao;

        static DiretorDeTensao instance;
        static bool ligado = true;

        /// <summary>Desligar faz o diretor ficar parado (as pistas de pressão voltam a seguir só o StalkerDirector).</summary>
        public static bool Ligado { get { return ligado; } set { ligado = value; } }
        public static FaseDeTensao Fase { get { return instance != null ? instance.fase : FaseDeTensao.Calmaria; } }
        /// <summary>0 = tudo quieto, 1 = o pior momento. Suave: sobe rápido e desce devagar. Bom para música, luzes e HUD.</summary>
        public static float Intensidade { get { return instance != null ? instance.intensidade : 0f; } }
        /// <summary>Alguém está sendo caçado de verdade, MESMO por um monstro sem sinais (peso 0 na tensão). Use para decidir se é seguro salvar.</summary>
        public static bool CacadaReal { get { return instance != null && instance.cacadaReal; } }
        public static event System.Action<FaseDeTensao, FaseDeTensao> FaseMudou;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; ligado = true; FaseMudou = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null || FindFirstObjectByType<DiretorDeTensao>() != null) return;
            GameObject go = new GameObject("[Stalker] Diretor de Tensão");
            go.AddComponent<DiretorDeTensao>();
            DontDestroyOnLoad(go);
        }

        /// <summary>Roteiro: dá um alívio agora (ninguém recebe pistas de pressão por estes segundos).</summary>
        public static void Aliviar(float seconds)
        {
            if (instance != null) instance.IniciarAlivio(Mathf.Max(1f, seconds));
        }

        /// <summary>Roteiro: encerra a calmaria e libera a próxima pista de pressão já.</summary>
        public static void Pressionar()
        {
            if (instance != null) instance.LiberarPressao();
        }

        FaseDeTensao fase = FaseDeTensao.Calmaria;
        float intensidade;
        float entrouNaFase;
        float picoComecou;
        float semCacadaDesde = -1f;
        float fimDoAlivio;
        float proximaLeitura;
        float ultimoTique;
        float ultimaPressaoForcada = -999f;
        float proximaBusca;
        StalkerBrain[] cerebros = new StalkerBrain[0];
        readonly Queue<float> barulhos = new Queue<float>();

        // leitura mais recente (só para a depuração)
        int viva, cacando, procurando;
        float pesoCaca, pesoProcura;
        bool cacadaReal;
        float sanidadeMedia = 1f, isolamento01, ruido01;

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(this); return; }
            instance = this;
            entrouNaFase = Time.time;
            ultimoTique = Time.time;
        }

        void OnEnable() { NoiseSystem.Emitted += AoBarulho; }
        void OnDisable() { NoiseSystem.Emitted -= AoBarulho; }
        void OnDestroy() { if (instance == this) instance = null; }

        void AoBarulho(NoiseEvent e)
        {
            if (e.radius >= 6f) barulhos.Enqueue(Time.time);
            while (barulhos.Count > 60) barulhos.Dequeue();
        }

        float Escala { get { return Mathf.Max(0.5f, Dificuldade.DanoRecebido); } }

        void Update()
        {
            if (!ligado || StalkerManager.Cinematic || StalkerBridge.LevelBusy) { ultimoTique = Time.time; return; }
            if (Time.time < proximaLeitura) return;
            float dt = Time.time - ultimoTique;
            ultimoTique = Time.time;
            if (dt <= 0f || dt > 2f) dt = 0.25f;
            proximaLeitura = Time.time + 0.25f;

            if (Time.time >= proximaBusca)
            {
                proximaBusca = Time.time + 2f;
                cerebros = FindObjectsByType<StalkerBrain>(FindObjectsSortMode.None);
            }

            if (cerebros.Length == 0) { intensidade = Mathf.MoveTowards(intensidade, 0f, 0.1f * dt); return; }       // sem perseguidor em cena não há o que dirigir

            Ler();
            if (viva == 0) return;                          // todo mundo caído: nada a dirigir

            float bruto = 0.55f * Mathf.Clamp01(pesoCaca)
                        + 0.2f * Mathf.Clamp01(pesoProcura)
                        + 0.15f * (1f - sanidadeMedia)
                        + 0.1f * ruido01
                        + 0.1f * isolamento01;
            bruto = Mathf.Clamp01(bruto);
            float taxa = bruto > intensidade ? 0.5f : 0.08f;
            intensidade = Mathf.MoveTowards(intensidade, bruto, taxa * dt);

            Avancar();
        }

        void Ler()
        {
            cacando = 0;
            procurando = 0;
            pesoCaca = 0f;
            pesoProcura = 0f;
            cacadaReal = false;
            for (int i = 0; i < cerebros.Length; i++)
            {
                StalkerBrain b = cerebros[i];
                if (b == null || !b.isActiveAndEnabled || b.Frozen) continue;
                StalkerMode m = b.Mode;
                // característica "Sinais da perseguição": peso 0 = a caçada dele não conta para o ritmo nem para a música
                float peso = Mathf.Max(0f, b.Capabilities.GetFloat(StalkerSignalCap.Tension, 1f));
                if (m == StalkerMode.Chase || m == StalkerMode.Attack)
                {
                    cacadaReal = true;
                    if (peso > 0.01f) { cacando++; pesoCaca = Mathf.Max(pesoCaca, peso); }
                }
                else if (m == StalkerMode.Investigate || m == StalkerMode.Search || m == StalkerMode.CheckHiding)
                {
                    if (peso > 0.01f) { procurando++; pesoProcura = Mathf.Max(pesoProcura, peso); }
                }
            }

            viva = 0;
            float somaSanidade = 0f;
            float maiorIsolamento = 0f;
            List<StalkerTarget> jogadores = StalkerBridge.Players;
            for (int i = 0; i < jogadores.Count; i++)
            {
                StalkerTarget t = jogadores[i];
                if (!t.Valid || !StalkerBridge.IsAlive(t)) continue;
                viva++;
                somaSanidade += StalkerBridge.Sanity01(t);
                if (t.isolation > maiorIsolamento) maiorIsolamento = t.isolation;
            }
            sanidadeMedia = viva > 0 ? somaSanidade / viva : 1f;
            isolamento01 = jogadores.Count > 1 ? Mathf.Clamp01(maiorIsolamento / 30f) : 0f;

            while (barulhos.Count > 0 && Time.time - barulhos.Peek() > 15f) barulhos.Dequeue();
            ruido01 = Mathf.Clamp01(barulhos.Count / 6f);
        }

        void Avancar()
        {
            float agora = Time.time;
            switch (fase)
            {
                case FaseDeTensao.Calmaria:
                    if (cacando > 0) { Trocar(FaseDeTensao.Pico); break; }
                    if (intensidade > 0.35f || procurando > 0) { Trocar(FaseDeTensao.Tensao); break; }
                    if (agora - entrouNaFase > TempoDeCalmaria() && agora - ultimaPressaoForcada > 20f) LiberarPressao();
                    break;

                case FaseDeTensao.Tensao:
                    if (cacando > 0) { Trocar(FaseDeTensao.Pico); break; }
                    if (intensidade < 0.2f && procurando == 0 && agora - entrouNaFase > 20f) Trocar(FaseDeTensao.Calmaria);
                    break;

                case FaseDeTensao.Pico:
                    if (cacando > 0) { semCacadaDesde = -1f; break; }
                    if (semCacadaDesde < 0f) semCacadaDesde = agora;
                    if (agora - semCacadaDesde >= segundosParaSairDoPico)
                    {
                        float duracao = Mathf.Max(0f, semCacadaDesde - picoComecou);
                        float alivio = Mathf.Lerp(alivioMinimo, alivioMaximo, Mathf.Clamp01(duracao / Mathf.Max(1f, cacadaLonga))) / Escala;
                        IniciarAlivio(alivio);
                    }
                    break;

                case FaseDeTensao.Alivio:
                    if (cacando > 0) { Trocar(FaseDeTensao.Pico); break; }      // voltou a ser caçado antes de acabar: o alívio não vale
                    if (agora >= fimDoAlivio) Trocar(FaseDeTensao.Calmaria);
                    break;
            }
        }

        /// <summary>Quanto tempo de calmaria total o diretor aguenta antes de soltar uma pista.</summary>
        float TempoDeCalmaria()
        {
            float t = calmariaMaxima / Escala;
            t *= Mathf.Lerp(1f, 0.6f, 1f - sanidadeMedia);
            t *= Mathf.Lerp(1f, 0.7f, isolamento01);
            return Mathf.Max(20f, t);
        }

        void IniciarAlivio(float segundos)
        {
            fimDoAlivio = Time.time + segundos;
            if (StalkerDirector.Instance != null) StalkerDirector.Instance.GiveRelief(segundos);
            Trocar(FaseDeTensao.Alivio);
        }

        /// <summary>Faz cada perseguidor em patrulha ficar elegível para a próxima pista de pressão agora (o StalkerDirector ainda respeita o sossego e os limites).</summary>
        void LiberarPressao()
        {
            ultimaPressaoForcada = Time.time;
            for (int i = 0; i < cerebros.Length; i++)
            {
                StalkerBrain b = cerebros[i];
                if (b == null || !b.isActiveAndEnabled || b.Frozen) continue;
                if (b.dir.nextPressure > Time.time) b.dir.nextPressure = Time.time;
            }
        }

        void Trocar(FaseDeTensao nova)
        {
            if (nova == fase) return;
            FaseDeTensao antiga = fase;
            fase = nova;
            entrouNaFase = Time.time;
            if (nova == FaseDeTensao.Pico) { picoComecou = Time.time; semCacadaDesde = -1f; }
            if (FaseMudou != null) FaseMudou(antiga, nova);
        }

        void OnGUI()
        {
            if (!mostrarDepuracao || instance != this) return;
            string s = "Diretor de tensão: " + fase + "  intensidade " + intensidade.ToString("0.00")
                     + "\ncaçando " + cacando + "  procurando " + procurando + "  sanidade média " + sanidadeMedia.ToString("0.00")
                     + "  ruído " + ruido01.ToString("0.00") + "  isolamento " + isolamento01.ToString("0.00")
                     + "\nna fase há " + (Time.time - entrouNaFase).ToString("0") + " s"
                     + (fase == FaseDeTensao.Alivio ? "  (alívio acaba em " + Mathf.Max(0f, fimDoAlivio - Time.time).ToString("0") + " s)" : "")
                     + (fase == FaseDeTensao.Calmaria ? "  (solta pressão em " + Mathf.Max(0f, TempoDeCalmaria() - (Time.time - entrouNaFase)).ToString("0") + " s)" : "");
            GUI.Label(new Rect(10f, 10f, 700f, 70f), s);
        }
    }
}
