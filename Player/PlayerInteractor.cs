using System;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Descobre o que o jogador está olhando (raio do centro da câmera), dispara a interação com o botão certo
    /// (apertar, segurar, ou os dois com ações diferentes) e publica os dados da dica visual (PromptData) que o PlayerHUD desenha.
    /// Também gera as dicas de escalada e de objeto agarrado, para o HUD ter uma única fonte de verdade.
    /// </summary>
    [RequireComponent(typeof(PlayerContext))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] float probeDistance = 3f;
        [SerializeField] float probeRadius = 0.06f;
        [SerializeField] LayerMask mask = ~0;

        static readonly RaycastHit[] hits = new RaycastHit[24];

        PlayerContext ctx;
        PlayerInputHandler input;
        Interactable focus;
        float holdTimer;
        bool requireRelease;
        Interactable pressTarget;           // aperto em andamento num objeto com duas ações (toque ou segurar)
        string pressAction;
        TapOrHold press;
        string waitRelease;                 // depois de segurar até o fim: o botão não vale mais nada até ser solto
        PromptData prompt;

        public Interactable Focus { get { return focus; } }
        public PromptData Prompt { get { return prompt; } }
        /// <summary>Desliga a interação (cutscene, inventário aberto...).</summary>
        public bool Suspended { get; set; }
        /// <summary>Mira alternativa (cursor sobre um teclado em foco). Nulo = centro da câmera.</summary>
        public Ray? AimRay { get; set; }

        /// <summary>Disparado quando algo na dica muda (texto, botão, ícone...). O progresso de "segurar" não dispara: leia Prompt.progress.</summary>
        public event Action<PromptData> PromptChanged;
        public event Action<Interactable, Interactable> FocusChanged;

        void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            input = GetComponent<PlayerInputHandler>();
        }

        void Update()
        {
            if (ctx.Camera == null || input == null) return;

            if (ctx.IsDead || Suspended || PauseManager.IsPaused)
            {
                CancelPress();
                SetFocus(null);
                Publish(default(PromptData));
                return;
            }

            if (ctx.Climber != null && ctx.Climber.IsClimbing)
            {
                CancelPress();
                SetFocus(null);
                Publish(BuildClimbPrompt());
                return;
            }

            if (ctx.Dragger != null && ctx.Dragger.IsDragging)
            {
                CancelPress();
                SetFocus(null);
                Publish(ctx.Dragger.BuildHeldPrompt());
                return;
            }

            SetFocus(Probe());
            HandleInput();

            if (focus == null)
            {
                Publish(default(PromptData));
                return;
            }

            PromptData p = focus.BuildPrompt(ctx);
            if (pressTarget == focus) p.progress = press.Progress(focus.AlternateHoldSeconds(ctx));
            else p.progress = focus.HoldDuration > 0f && !p.blocked ? Mathf.Clamp01(holdTimer / focus.HoldDuration) : -1f;
            Publish(p);
        }

        Interactable Probe()
        {
            Transform t = ctx.Camera.transform;
            Ray ray = AimRay.HasValue ? AimRay.Value : new Ray(t.position, t.forward);
            float radius = AimRay.HasValue ? 0.002f : probeRadius;       // com cursor a mira é fina: as teclas são pequenas e juntas
            int n = Physics.SphereCastNonAlloc(ray.origin, radius, ray.direction, hits, probeDistance, mask,
                QueryTriggerInteraction.Collide);

            float bestDistance = float.MaxValue;
            Interactable best = null;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = hits[i];
                Collider c = h.collider;
                if (c == null || c.transform.IsChildOf(transform)) continue; // ignora o próprio corpo

                Interactable it = c.GetComponentInParent<Interactable>();
                if (it == null && c.isTrigger) continue;                      // zonas/triggers não bloqueiam a visão
                if (h.distance >= bestDistance) continue;

                bestDistance = h.distance;
                best = it; // null quando o objeto mais próximo é uma parede/obstáculo
            }

            if (best == null || bestDistance > best.MaxDistance || !best.IsFocusable(ctx)) return null;
            return best;
        }

        void HandleInput()
        {
            if (pressTarget != null) { TickPress(Time.deltaTime); return; }

            // vale mesmo que o foco mude (o item sumiu e atrás dele há uma porta de "segurar")
            if (waitRelease != null)
            {
                if (!input.IsHeld(waitRelease)) waitRelease = null;
                else if (focus == null || focus.ActionName == waitRelease) { holdTimer = 0f; return; }
            }

            if (focus == null)
            {
                holdTimer = 0f;
                requireRelease = false;
                return;
            }

            string action = focus.ActionName;
            bool held = input.IsHeld(action);

            if (requireRelease)
            {
                if (!held) requireRelease = false;
                return;
            }

            bool can = focus.CanInteract(ctx);
            if (focus.HoldDuration <= 0f)
            {
                if (input.WasPressed(action))
                {
                    if (!can) focus.OnInteractBlocked(ctx);
                    else if (focus.AlternateHoldSeconds(ctx) > 0f) StartPress(focus, action);
                    else focus.Interact(ctx);
                }
                return;
            }

            if (held && can)
            {
                holdTimer += Time.deltaTime;
                if (holdTimer >= focus.HoldDuration)
                {
                    holdTimer = 0f;
                    requireRelease = true;
                    focus.Interact(ctx);
                }
            }
            else
            {
                holdTimer = 0f;
            }
        }

        // ------------------------------------------------------------------ toque ou segurar
        void StartPress(Interactable target, string action)
        {
            pressTarget = target;
            pressAction = action;
            press.Restart();
            TickPress(0f);                  // apertou e soltou no mesmo quadro: já é um toque
        }

        /// <summary>Soltar antes do tempo = Interact; segurar até o fim = InteractAlternate.</summary>
        void TickPress(float deltaTime)
        {
            Interactable target = pressTarget;
            // sumiu (outro jogador pegou), desligou ou os controles foram travados: o aperto não conta
            if (target == null || !target.IsFocusable(ctx) || !input.IsActive) { CancelPress(); return; }

            PressOutcome outcome = press.Tick(deltaTime, input.IsHeld(pressAction), focus == target, target.AlternateHoldSeconds(ctx));
            if (outcome == PressOutcome.Waiting) return;

            string action = pressAction;
            CancelPress();                  // antes de agir: a ação pode destruir o objeto ou abrir uma tela
            if (outcome == PressOutcome.Cancelled) return;
            if (outcome == PressOutcome.Hold) waitRelease = action;
            if (!target.CanInteract(ctx)) target.OnInteractBlocked(ctx);
            else if (outcome == PressOutcome.Hold) target.InteractAlternate(ctx);
            else target.Interact(ctx);
        }

        void CancelPress()
        {
            pressTarget = null;
            pressAction = null;
        }

        void SetFocus(Interactable next)
        {
            if (next == focus) return;
            Interactable previous = focus;
            focus = next;
            holdTimer = 0f;
            requireRelease = false;
            if (previous != null) previous.OnFocusExit(ctx);
            if (next != null) next.OnFocusEnter(ctx);
            if (FocusChanged != null) FocusChanged(previous, next);
        }

        PromptData BuildClimbPrompt()
        {
            PlayerClimber climber = ctx.Climber;
            PromptData p = new PromptData();
            p.progress = -1f;
            p.iconKind = IconKind.Climb;

            Ladder ladder = climber.Current;
            if (ladder != null && ladder.mode == LadderMode.Fixed && !climber.IsLookingAtLadder)
            {
                p.visible = true;
                p.hintOnly = true;
                p.label = UIText.LookAtLadder;
            }
            else if (climber.TimeClimbing < 3f)
            {
                p.visible = true;
                p.label = UIText.LetGo;
                p.actionName = InputNames.Interact;
            }
            return p;
        }

        void Publish(PromptData next)
        {
            bool changed = next.visible != prompt.visible || next.label != prompt.label
                           || next.actionName != prompt.actionName || next.icon != prompt.icon
                           || next.iconKind != prompt.iconKind || next.mode != prompt.mode
                           || next.blocked != prompt.blocked || next.hintOnly != prompt.hintOnly || next.holdHint != prompt.holdHint;
            prompt = next;
            if (changed && PromptChanged != null) PromptChanged(next);
        }
    }
}
