using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Quando a sanidade cai muito, um perseguidor vira OUTRO (ex.: o stalker comum vira a versão deformada que só existe na cabeça
    /// do jogador). Se a sanidade se recupera, pode voltar a ser o que era. A troca é feita por StalkerManager.Morph/Unmorph: o novo
    /// nasce no mesmo ponto, com a mesma atenção e a mesma pista, e o estado é salvo junto com o jogo.
    ///
    /// Quem decide a sanidade: 'Any Player' (basta UM jogador estar abaixo do limite), 'All Players' (todos precisam estar), ou
    /// 'Specific Player' (só o jogador com o índice dado). Para outros scripts reagirem à sanidade sem mexer no inimigo, use o
    /// SanityTrigger ou ouça StalkerManager.Morphed / SanityEvents.Lowered e SanityEvents.Raised.
    ///
    /// Como usar: ponha este componente em qualquer objeto (o do StalkerManager serve), preencha os ids das duas StalkerDefinition
    /// (guardadas em Resources/HorrorFPS/Stalkers). Vários componentes podem coexistir (um por par de inimigos, limites diferentes).
    /// </summary>
    [AddComponentMenu("HorrorFPS/Stalker/Stalker Sanity Morph")]
    public class StalkerSanityMorph : SanityAware
    {
        public enum Source { AnyPlayer, AllPlayers, SpecificPlayer }

        [Header("Quem vira quem")]
        [Tooltip("Id da StalkerDefinition que se transforma (a forma normal).")]
        [SerializeField] string fromId = "stalker";
        [Tooltip("Id da StalkerDefinition em que ele se transforma.")]
        [SerializeField] string toId = "";

        [Header("Qual sanidade conta")]
        [SerializeField] Source source = Source.AnyPlayer;
        [Tooltip("Só para 'Specific Player': o índice do jogador (0 = primeiro).")]
        [SerializeField, Min(0)] int playerIndex;

        [Header("Limites")]
        [Tooltip("Vira o outro quando a sanidade (de 0 a 1) fica abaixo deste valor.")]
        [SerializeField, Range(0f, 1f)] float morphBelow = 0.25f;
        [Tooltip("Pode voltar a ser o que era quando a sanidade se recupera.")]
        [SerializeField] bool canRevert = true;
        [Tooltip("Volta à forma normal quando a sanidade passa deste valor (deixe maior que 'Morph Below' para não ficar trocando).")]
        [SerializeField, Range(0f, 1f)] float revertAbove = 0.5f;

        [Header("Discrição")]
        [Tooltip("Só troca quando nenhum jogador está vendo o perseguidor (a troca não aparece na cara de ninguém).")]
        [SerializeField] bool mustBeUnseen = true;
        [Tooltip("Se ele não sair da vista de ninguém em tantos segundos, troca assim mesmo. 0 = espera para sempre.")]
        [SerializeField, Min(0f)] float maxWaitUnseen = 20f;
        [Tooltip("Segundos mínimos entre duas trocas (ida ou volta).")]
        [SerializeField, Min(0f)] float minSecondsBetween = 30f;

        [Header("Eventos")]
        [SerializeField] UnityEvent onMorphed = new UnityEvent();
        [SerializeField] UnityEvent onReverted = new UnityEvent();

        float pendingSince = -1f;
        float lastChange = -9999f;
        float nextCheck;

        protected override void OnEnable() { base.OnEnable(); nextCheck = 0f; }

        public override void OnSanityChanged(SanityChange c) { nextCheck = 0f; }

        void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.25f;
            Evaluate();
        }

        /// <summary>A sanidade que decide, ou false se não há jogador vivo que conte.</summary>
        bool Read(out float value)
        {
            value = 1f;
            bool any = false;
            float min = 1f, max = 0f;
            System.Collections.Generic.IReadOnlyList<SanityComponent> all = SanityComponent.All;
            for (int i = 0; i < all.Count; i++)
            {
                SanityComponent s = all[i];
                if (s == null || !s.isActiveAndEnabled) continue;
                if (source == Source.SpecificPlayer && s.PlayerIndex != playerIndex) continue;
                if (!IsAlive(s)) continue;
                float n = s.Normalized;
                if (n < min) min = n;
                if (n > max) max = n;
                any = true;
            }
            if (!any) return false;
            value = source == Source.AllPlayers ? max : min;
            return true;
        }

        static bool IsAlive(SanityComponent s)
        {
            PlayerContext p = SanityEvents.PlayerOf(s);
            if (p == null) return true;
            System.Collections.Generic.List<StalkerTarget> list = StalkerBridge.Players;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Valid && list[i].player == p) return StalkerBridge.IsAlive(list[i]);
            return true;
        }

        void Evaluate()
        {
            if (string.IsNullOrEmpty(fromId) || string.IsNullOrEmpty(toId) || StalkerManager.Cinematic) return;
            float v;
            if (!Read(out v)) { pendingSince = -1f; return; }

            string into = StalkerManager.MorphedInto(fromId);
            bool morphed = !string.IsNullOrEmpty(into);
            bool wantMorph = !morphed && v < morphBelow;
            bool wantRevert = morphed && into == toId && canRevert && v > revertAbove;

            if (!wantMorph && !wantRevert) { pendingSince = -1f; return; }
            if (pendingSince < 0f) pendingSince = Time.time;
            if (Time.time - lastChange < minSecondsBetween) return;

            // quem está em cena agora (a forma atual): se alguém o vê, espera
            StalkerBrain current = wantMorph ? StalkerManager.Get(fromId) : StalkerManager.Get(toId);
            if (current != null && mustBeUnseen && IsSeen(current))
            {
                bool gaveUp = maxWaitUnseen > 0f && Time.time - pendingSince >= maxWaitUnseen;
                if (!gaveUp) return;
            }

            bool ok = wantMorph ? StalkerManager.Morph(fromId, toId) : StalkerManager.Unmorph(fromId);
            pendingSince = -1f;
            if (!ok) { lastChange = Time.time - minSecondsBetween + 5f; return; }   // tenta de novo em alguns segundos
            lastChange = Time.time;
            if (wantMorph) { if (onMorphed != null) onMorphed.Invoke(); }
            else if (onReverted != null) onReverted.Invoke();
        }

        static bool IsSeen(StalkerBrain b)
        {
            LayerMask mask = b.definition != null ? b.definition.EffectiveProfile.sightMask : (LayerMask)(~0);
            return StalkerBridge.SeenByAnyPlayer(b.transform.position + Vector3.up * 1.6f, mask, 0.1f);
        }
    }
}
