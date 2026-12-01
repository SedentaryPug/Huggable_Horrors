using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>UnityEvent que entrega o jogador cuja sanidade mexeu (para ligar no Inspector a um método com PlayerContext).</summary>
    [Serializable]
    public class SanityPlayerEvent : UnityEvent<PlayerContext> { }

    /// <summary>
    /// Gatilho de sanidade: dispara eventos (e liga uma variável da partida) quando a sanidade de UM jogador específico
    /// cai abaixo de um valor, sobe acima dele, diminui ou aumenta de uma vez, ou muda de faixa. Qualquer script, luz, porta,
    /// cutscene ou monstro pode ouvir sem código: ligue os UnityEvents, leia a variável (GameSession) ou ouça
    /// SanityTrigger.Triggered / SanityEvents.Lowered / SanityEvents.Raised por código.
    ///
    /// Cada jogador tem a sanidade própria, então o gatilho também é por jogador: com "Player Index" = -1 vale para qualquer um
    /// e os eventos dizem QUEM foi (o PlayerContext vai como argumento); com 0, 1, 2... só aquele jogador.
    /// Níveis (cai abaixo / sobe acima / faixa) disparam UMA vez e só rearmam quando a sanidade passa do outro lado do valor
    /// com folga ('Hysteresis'), então não piscam quando ela oscila em cima do limite. 'Lowered' e 'Raised' disparam a cada
    /// variação de pelo menos 'Min Change' de uma só vez (um susto de -10%, um remédio de +20%).
    ///
    /// Como usar: GameObject vazio, este componente, escolha a condição e ligue os eventos. Vale em qualquer cena (o gatilho não
    /// depende de posição). Tools > Horror FPS > Player > Create Sanity Trigger cria um pronto.
    /// </summary>
    [AddComponentMenu("HorrorFPS/Sanity/Sanity Trigger")]
    public class SanityTrigger : SanityAware
    {
        public enum Condition
        {
            FallsBelow,     // a sanidade cai abaixo de 'Threshold'
            RisesAbove,     // a sanidade sobe acima de 'Threshold'
            Lowered,        // uma perda de pelo menos 'Min Change' de uma vez
            Raised,         // um ganho de pelo menos 'Min Change' de uma vez
            StageAtLeast,   // entra na faixa 'Stage' ou numa pior
            StageBelow      // fica melhor que a faixa 'Stage' (sai dela para uma faixa mais lúcida)
        }

        [Header("Quem")]
        [Tooltip("-1 = qualquer jogador (os eventos dizem quem foi). 0, 1, 2... = só o jogador com esse índice (0 = primeiro).")]
        [SerializeField] int playerIndex = -1;

        [Header("Quando")]
        [SerializeField] Condition condition = Condition.FallsBelow;
        [Tooltip("Sanidade de 0 (louco) a 1 (lúcido). Vale para 'Falls Below' e 'Rises Above'.")]
        [SerializeField, Range(0f, 1f)] float threshold = 0.3f;
        [Tooltip("Folga para rearmar: depois de disparar, a sanidade precisa passar do outro lado do valor por esta margem para poder disparar de novo.")]
        [SerializeField, Range(0f, 0.3f)] float hysteresis = 0.05f;
        [Tooltip("Quanto precisa variar de uma só vez (0 a 1) para 'Lowered' e 'Raised'.")]
        [SerializeField, Range(0.005f, 1f)] float minChange = 0.05f;
        [Tooltip("Faixa para 'Stage At Least' e 'Stage Below'.")]
        [SerializeField] SanityStage stage = SanityStage.Fractured;
        [Tooltip("Se não vazio, só vale quando o motivo da mudança contém este texto (ex.: 'zone', 'shock', 'item', 'hiding'). Não diferencia maiúsculas.")]
        [SerializeField] string reasonContains = "";
        [Tooltip("Ligado: se já estiver na condição quando o gatilho acorda (ou quando o jogador entra), dispara na hora. Desligado: só dispara quando CRUZAR.")]
        [SerializeField] bool fireIfAlreadyMet;

        [Header("Limites")]
        [Tooltip("Dispara só uma vez no total (por este componente, para todos os jogadores).")]
        [SerializeField] bool once;
        [Tooltip("Segundos mínimos entre dois disparos para o MESMO jogador.")]
        [SerializeField, Min(0f)] float cooldown;

        [Header("O que acontece")]
        [Tooltip("Recebe o jogador cuja sanidade mexeu.")]
        [SerializeField] SanityPlayerEvent onTriggered = new SanityPlayerEvent();
        [Tooltip("Mesmo disparo, sem argumento (para métodos simples e cutscenes).")]
        [SerializeField] UnityEvent onTriggeredSimple = new UnityEvent();
        [Tooltip("Níveis: quando a sanidade volta do outro lado e o gatilho rearma (a variável é desligada se marcada abaixo).")]
        [SerializeField] SanityPlayerEvent onRearmed = new SanityPlayerEvent();
        [Tooltip("Variável da partida (GameSession) ligada ao disparar. Outros scripts leem com GameSession.GetBool. Vazio = não grava.")]
        [SerializeField] string setVariable = "";
        [Tooltip("Grava uma variável por jogador: o nome vira 'nome_p0', 'nome_p1'... (senão é uma só, ligada pelo último que disparou).")]
        [SerializeField] bool variablePerPlayer = true;
        [Tooltip("Níveis: desliga a variável quando o gatilho rearma.")]
        [SerializeField] bool clearVariableOnRearm = true;

        /// <summary>Qualquer SanityTrigger disparou: o gatilho, de quem é a sanidade (e o jogador dele).</summary>
        public static event Action<SanityTrigger, SanityComponent, PlayerContext> Triggered;

        readonly Dictionary<SanityComponent, bool> armed = new Dictionary<SanityComponent, bool>();
        readonly Dictionary<SanityComponent, float> lastFire = new Dictionary<SanityComponent, float>();
        bool fired;
        bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Triggered = null; }

        public Condition Kind { get { return condition; } }
        public float Threshold { get { return threshold; } }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (started) InitAll();
        }

        void Start()
        {
            started = true;
            InitAll();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            armed.Clear();
            lastFire.Clear();
        }

        // ------------------------------------------------------------------ estado por jogador

        bool IsLevelCondition { get { return condition != Condition.Lowered && condition != Condition.Raised; } }

        bool Matches(SanityComponent s) { return s != null && (playerIndex < 0 || s.PlayerIndex == playerIndex); }

        void InitAll()
        {
            if (!IsLevelCondition) return;
            IReadOnlyList<SanityComponent> all = SanityComponent.All;
            for (int i = 0; i < all.Count; i++) Init(all[i], s => s.Normalized, s => s.Stage, true);
        }

        /// <summary>Primeira vez que vemos este jogador: já está na condição? Então só arma se pediram para disparar já.</summary>
        void Init(SanityComponent s, Func<SanityComponent, float> value, Func<SanityComponent, SanityStage> stageOf, bool allowFire)
        {
            if (!Matches(s) || armed.ContainsKey(s)) return;
            bool met = Met(value(s), stageOf(s));
            armed[s] = !met || fireIfAlreadyMet;
            if (met && fireIfAlreadyMet && allowFire) Fire(s, "init");
        }

        bool Met(float n, SanityStage st)
        {
            switch (condition)
            {
                case Condition.FallsBelow: return n < threshold;
                case Condition.RisesAbove: return n > threshold;
                case Condition.StageAtLeast: return st >= stage;
                case Condition.StageBelow: return st < stage;
                default: return false;
            }
        }

        bool Recovered(float n, SanityStage st)
        {
            switch (condition)
            {
                case Condition.FallsBelow: return n >= threshold + hysteresis;
                case Condition.RisesAbove: return n <= threshold - hysteresis;
                case Condition.StageAtLeast: return st < stage;
                case Condition.StageBelow: return st >= stage;
                default: return false;
            }
        }

        bool ReasonOk(string reason)
        {
            if (string.IsNullOrEmpty(reasonContains)) return true;
            return !string.IsNullOrEmpty(reason) && reason.IndexOf(reasonContains, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ------------------------------------------------------------------ ouvir a sanidade

        public override void OnSanityChanged(SanityChange c)
        {
            SanityComponent s = c.who;
            if (!Matches(s)) return;

            if (!IsLevelCondition)
            {
                bool hit = condition == Condition.Lowered ? c.delta <= -minChange : c.delta >= minChange;
                if (hit && ReasonOk(c.reason)) Fire(s, c.reason);
                return;
            }

            if (!armed.ContainsKey(s))
            {
                // jogador novo: o que valia ANTES desta mudança decide se ela cruzou o limite
                float before = c.normalized - c.delta;
                bool wasMet = Met(before, c.stage);
                armed[s] = !wasMet || fireIfAlreadyMet;
            }

            bool met = Met(c.normalized, c.stage);
            if (!armed[s])
            {
                if (Recovered(c.normalized, c.stage)) Rearm(s);
                return;
            }
            if (met && ReasonOk(c.reason))
            {
                armed[s] = false;
                Fire(s, c.reason);
            }
        }

        public override void OnSanityStageChanged(SanityComponent who, SanityStage from, SanityStage to)
        {
            // as faixas chegam também por OnSanityChanged (que traz a faixa nova); nada a fazer aqui
        }

        void Rearm(SanityComponent s)
        {
            armed[s] = true;
            PlayerContext p = SanityEvents.PlayerOf(s);
            if (!string.IsNullOrEmpty(setVariable) && clearVariableOnRearm) GameSession.SetBool(VariableFor(s), false);
            if (onRearmed != null) onRearmed.Invoke(p);
        }

        string VariableFor(SanityComponent s)
        {
            return variablePerPlayer ? setVariable + "_p" + s.PlayerIndex : setVariable;
        }

        // ------------------------------------------------------------------ disparo

        void Fire(SanityComponent s, string reason)
        {
            if (once && fired) return;
            float last;
            if (cooldown > 0f && lastFire.TryGetValue(s, out last) && Time.time - last < cooldown) return;
            fired = true;
            lastFire[s] = Time.time;

            PlayerContext p = SanityEvents.PlayerOf(s);
            if (!string.IsNullOrEmpty(setVariable)) GameSession.SetBool(VariableFor(s), true);
            if (onTriggered != null) onTriggered.Invoke(p);
            if (onTriggeredSimple != null) onTriggeredSimple.Invoke();
            Action<SanityTrigger, SanityComponent, PlayerContext> h = Triggered;
            if (h != null) h(this, s, p);
        }

        /// <summary>Dispara agora para o jogador dado (teste, roteiro).</summary>
        public void FireFor(PlayerContext player)
        {
            SanityComponent s = player != null ? SanityComponent.Of(player) : null;
            if (s != null) Fire(s, "manual");
        }
    }
}
