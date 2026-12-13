using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorrorFPS
{
    /// <summary>
    /// Arrastar objetos com física: o ponto agarrado é puxado até um alvo na frente da câmera por força
    /// (objetos pesados aceleram menos e deixam o jogador mais lento). Só agarra com a MÃO VAZIA: o botão daquela mão (esquerdo do mouse / LT = mão esquerda, direito / RT = direita).
    /// Hold (segurar o botão) ou Toggle (apertar para agarrar e apertar para soltar) — configurável em GameSettings.
    /// Arremesso: segurando o objeto, SEGURE a ação secundária (RB / LB no controle; no mouse, o botão da outra mão) para carregar e solte para jogar. Soltar o objeto
    /// durante um giro rápido da câmera também o arremessa (o "peteleco"). Objeto pesado sai mais devagar; o que bate forte quebra (Breakable)
    /// e causa dano no que acertar (ThrownObject).
    /// </summary>
    [RequireComponent(typeof(PlayerContext))]
    [AddComponentMenu("Huggable Horrors/Player/Player Dragger")]
    public class PlayerDragger : MonoBehaviour
    {
        [Header("Força")]
        [Tooltip("Massa máxima (kg) que o jogador consegue arrastar. 0 = sem limite.")]
        [SerializeField] float maxMass = 60f;
        [Tooltip("Força (N) que o jogador consegue aplicar. Aceleração = força / massa.")]
        [SerializeField] float pullForce = 900f;
        [SerializeField] float maxAcceleration = 50f;
        [Tooltip("Rigidez da mola até o alvo (1/s).")]
        [SerializeField] float pullStiffness = 12f;
        [Tooltip("0 = o objeto só translada; 1 = gira totalmente como se fosse puxado pelo ponto agarrado.")]
        [Range(0f, 1f)] [SerializeField] float torqueFactor = 0.35f;
        [Range(0.5f, 1f)] [SerializeField] float angularDamping = 0.92f;

        [Header("Soltar / ajuste")]
        [Tooltip("Se o ponto agarrado ficar mais longe que isto do alvo por tempo demais (objeto preso), solta.")]
        [SerializeField] float breakDistance = 1.6f;
        [SerializeField] float breakTime = 0.4f;

        [Header("Jogador")]
        [Tooltip("Multiplicador de velocidade ao arrastar um objeto de massa máxima.")]
        [Range(0.1f, 1f)] [SerializeField] float minSpeedMultiplier = 0.45f;

        [Header("Arremesso")]
        [SerializeField] bool canThrow = true;
        [Tooltip("Velocidade (m/s) do arremesso sem carregar e com carga cheia, para um objeto leve.")]
        [SerializeField] float throwMinSpeed = 3.5f;
        [SerializeField] float throwMaxSpeed = 13f;
        [Tooltip("Segundos segurando para a carga cheia.")]
        [SerializeField] float throwChargeSeconds = 0.8f;
        [Tooltip("Até esta massa (kg) o arremesso sai com a força toda; acima cai com a raiz da massa (20 kg com 5 aqui = metade).")]
        [SerializeField] float throwFullMass = 5f;
        [Tooltip("Inclinação para cima somada à direção da câmera.")]
        [SerializeField] float throwUpwards = 0.12f;
        [Tooltip("Velocidade (m/s) do ponto de mira ao soltar a partir da qual o giro da câmera arremessa. 0 = sem peteleco.")]
        [SerializeField] float flickThreshold = 5f;
        [Range(0f, 1.5f)] [SerializeField] float flickMultiplier = 0.9f;
        [SerializeField] float flickMaxSpeed = 10f;
        [Tooltip("Objetos 'Slide' (móveis pesados arrastados no chão) podem ser arremessados?")]
        [SerializeField] bool throwSlideObjects;

        PlayerContext ctx;
        PlayerInputHandler input;
        CharacterController body;
        bool active;
        Draggable held;
        Collider[] heldColliders;
        Vector3 localGrabPoint;
        float holdDistance;
        float strainTimer;
        int beginFrame = -1;

        ItemInput items;
        bool charging;
        float charge;
        Vector3 lastTarget;
        bool hasLastTarget;
        Vector3 targetVelocity;

        public bool IsDragging { get { return active; } }
        public Draggable Held { get { return held; } }
        /// <summary>0..1 enquanto carrega o arremesso; 0 sem carregar.</summary>
        public float ThrowCharge01 { get { return charging ? charge : 0f; } }
        public bool IsChargingThrow { get { return active && charging; } }

        public event Action<Draggable> Grabbed;
        public event Action<Draggable> Released;
        /// <summary>Objeto arremessado (e a velocidade com que saiu).</summary>
        public event Action<Draggable, Vector3> Thrown;

        void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            input = GetComponent<PlayerInputHandler>();
            body = GetComponent<CharacterController>();
        }

        void OnDisable() { Release(); }

        HandSide dragSide = HandSide.None;     // a mão que está agarrando

        /// <summary>Sem mão vazia não dá para agarrar: o botão de cada mão é do item que ela segura.</summary>
        bool GrabBlockedByEquipment { get { return input != null && !input.AnyHandFree; } }

        public bool CanDrag(Draggable d)
        {
            if (d == null || d.Body == null || d.IsHeld || active || d.Body.isKinematic) return false;
            if (GrabBlockedByEquipment) return false;
            if (ctx.Climber != null && ctx.Climber.IsClimbing) return false;
            return maxMass <= 0f || d.Body.mass <= maxMass;
        }

        public bool Begin(Draggable d)
        {
            if (!CanDrag(d)) return false;
            Transform camT = ctx.Camera.transform;
            Rigidbody rb = d.Body;

            // ponto do objeto que está sob a mira
            Vector3 grabPoint = rb.worldCenterOfMass;
            RaycastHit hit;
            if (Physics.Raycast(camT.position, camT.forward, out hit, 6f, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == rb)
                grabPoint = hit.point;

            held = d;
            active = true;
            dragSide = input != null ? input.GrabSide : HandSide.None;
            if (dragSide == HandSide.None && input != null) dragSide = input.HandIsFree(HandSide.Right) ? HandSide.Right : HandSide.Left;
            beginFrame = Time.frameCount;
            strainTimer = 0f;
            charging = false;
            charge = 0f;
            hasLastTarget = false;
            targetVelocity = Vector3.zero;
            localGrabPoint = rb.transform.InverseTransformPoint(grabPoint);
            holdDistance = Mathf.Clamp(Vector3.Distance(camT.position, grabPoint), d.MinHoldDistance, d.MaxHoldDistance);

            // o objeto não colide com o corpo de quem o segura
            heldColliders = d.GetComponentsInChildren<Collider>();
            for (int i = 0; i < heldColliders.Length; i++)
                if (heldColliders[i] != null) Physics.IgnoreCollision(body, heldColliders[i], true);

            float load = maxMass > 0f ? Mathf.Clamp01(rb.mass / maxMass) : Mathf.Clamp01(rb.mass / 50f);
            ctx.Controller.SetSpeedModifier(this, Mathf.Lerp(1f, minSpeedMultiplier, load));

            rb.WakeUp();
            d.NotifyGrabbed(ctx);
            if (Grabbed != null) Grabbed(d);
            return true;
        }

        public void Release() { ReleaseInternal(false); }

        void ReleaseInternal(bool keepIgnoringBody)
        {
            if (!active) return;
            Draggable d = held;
            active = false;
            held = null;
            charging = false;
            charge = 0f;

            // arremessado: o ThrownObject devolve a colisão com o corpo um instante depois (senão o objeto bate no próprio jogador)
            if (heldColliders != null && body != null && !keepIgnoringBody)
                for (int i = 0; i < heldColliders.Length; i++)
                    if (heldColliders[i] != null) Physics.IgnoreCollision(body, heldColliders[i], false);
            heldColliders = null;

            if (ctx != null && ctx.Controller != null) ctx.Controller.SetSpeedModifier(this, 1f);
            if (d != null)
            {
                d.NotifyReleased();
                if (Released != null) Released(d);
            }
        }

        void Update()
        {
            if (!active) return;
            if (held == null || ctx.IsDead || GrabBlockedByEquipment || (input != null && !input.HandIsFree(dragSide))) { Release(); return; }       // a mão que agarra ficou ocupada (equipou algo): solta
            if (Time.frameCount == beginFrame) return; // ignora o aperto que iniciou o arrasto

            bool throwable = CanThrowHeld();
            if (throwable)
            {
                if (items == null) items = PlayerRef.Find<ItemInput>(this);
                if (ChargeHeld())
                {
                    charging = true;
                    charge = Mathf.MoveTowards(charge, 1f, Time.deltaTime / Mathf.Max(0.05f, throwChargeSeconds));
                }
                else if (charging)
                {
                    float c = charge;
                    Throw(Mathf.Lerp(throwMinSpeed, throwMaxSpeed, c), false);
                    return;
                }
            }

            bool release = GameSettings.GrabMode == HoldMode.Hold ? !input.GrabHeld : input.GrabPressed;
            if (release)
            {
                if (throwable && charging) Throw(Mathf.Lerp(throwMinSpeed, throwMaxSpeed, charge), false);     // soltou tudo de uma vez
                else if (throwable && flickThreshold > 0f && targetVelocity.magnitude >= flickThreshold) Throw(0f, true);
                else Release();
                return;
            }

        }

        /// <summary>Segurando o botão que carrega o arremesso: controle = ação secundária (RB / LB); mouse = o botão da OUTRA mão.</summary>
        bool ChargeHeld()
        {
            if (items == null) items = PlayerRef.Find<ItemInput>(this);
            if (items == null) return false;
            if (input != null && input.IsGamepad) return ItemInput.Held(items.SecLeft) || ItemInput.Held(items.SecRight);
            return ItemInput.Held(dragSide == HandSide.Left ? items.UseRight : items.UseLeft);
        }

        void FixedUpdate()
        {
            if (!active || held == null) return;
            Rigidbody rb = held.Body;
            Transform camT = ctx.Camera.transform;
            bool slide = held.Mode == Draggable.DragMode.Slide;

            Vector3 grabWorld = rb.transform.TransformPoint(localGrabPoint);
            Vector3 target = camT.position + camT.forward * holdDistance;
            if (slide) target.y = grabWorld.y;
            Vector3 error = target - grabWorld;

            // velocidade do ponto de mira (giro da câmera + passo do jogador): base do peteleco
            if (hasLastTarget)
            {
                Vector3 v = (target - lastTarget) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
                targetVelocity = Vector3.Lerp(targetVelocity, v, 0.5f);
            }
            lastTarget = target;
            hasLastTarget = true;

            // objeto preso (atrás de uma parede, por exemplo): solta depois de um tempo
            strainTimer = error.magnitude > breakDistance ? strainTimer + Time.fixedDeltaTime : 0f;
            if (strainTimer > breakTime) { Release(); return; }

            float load = maxMass > 0f ? Mathf.Clamp01(rb.mass / maxMass) : 0f;
            float speedCap = Mathf.Lerp(held.MaxSpeed, held.MaxSpeed * 0.4f, load);
            Vector3 desiredVelocity = Vector3.ClampMagnitude(error * pullStiffness, speedCap);

            Vector3 accel = (desiredVelocity - rb.GetPointVelocity(grabWorld)) / Mathf.Max(Time.fixedDeltaTime, 0.0001f);
            if (slide) accel.y = 0f;
            float cap = Mathf.Min(maxAcceleration, pullForce / Mathf.Max(rb.mass, 0.01f));
            accel = Vector3.ClampMagnitude(accel, cap);

            Vector3 force = accel * rb.mass;
            rb.AddForce(force, ForceMode.Force);
            if (torqueFactor > 0f)
                rb.AddTorque(Vector3.Cross(grabWorld - rb.worldCenterOfMass, force) * torqueFactor, ForceMode.Force);
            rb.angularVelocity *= angularDamping;
        }

        bool CanThrowHeld()
        {
            if (!canThrow || held == null || held.Body == null || held.Body.isKinematic) return false;
            return throwSlideObjects || held.Mode != Draggable.DragMode.Slide;
        }

        /// <summary>Solta o objeto com velocidade. 'speed' = força do botão carregado; 'flick' = só o giro da câmera.</summary>
        void Throw(float speed, bool flick)
        {
            Draggable d = held;
            Rigidbody rb = d != null ? d.Body : null;
            if (rb == null) { Release(); return; }
            Transform camT = ctx.Camera.transform;

            float massK = rb.mass <= throwFullMass ? 1f : Mathf.Sqrt(throwFullMass / Mathf.Max(0.01f, rb.mass));
            Vector3 flickVel = Vector3.ClampMagnitude(targetVelocity * flickMultiplier, flickMaxSpeed);
            Vector3 vel;
            if (flick) vel = flickVel * massK;
            else
            {
                Vector3 dir = (camT.forward + Vector3.up * throwUpwards).normalized;
                vel = (dir * speed + flickVel * 0.35f) * massK;
            }
            if (body != null) vel += body.velocity * 0.5f;       // herda parte do passo do jogador

            Collider[] cols = heldColliders;
            ReleaseInternal(true);
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = vel;
#else
            rb.velocity = vel;
#endif
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * Mathf.Min(8f, vel.magnitude * 0.6f);
            rb.WakeUp();
            ThrownObject.Mark(rb, ctx.gameObject, body, cols);
            if (Thrown != null) Thrown(d, vel);
        }

        /// <summary>
        /// Dica enquanto segura o objeto: no modo Toggle, "[botão] Soltar"; no modo Hold, nada. Se dá para arremessar, segunda linha
        /// "Botão direito: arremessar" e, carregando, a barra de força.
        /// </summary>
        public PromptData BuildHeldPrompt()
        {
            PromptData p = new PromptData();
            p.progress = -1f;
            p.iconKind = IconKind.Grab;
            if (GameSettings.GrabMode == HoldMode.Toggle)
            {
                p.visible = true;
                p.label = UIText.Release;
                p.actionName = InputNames.Grab;
            }
            if (active && CanThrowHeld())
            {
                string how = (input != null && input.IsGamepad ? "RB / LB" : (dragSide == HandSide.Left ? "Botão direito" : "Botão esquerdo")) + ": segure e solte para arremessar";
                if (!p.visible) { p.visible = true; p.hintOnly = true; p.label = how; }
                else p.holdHint = how;
                if (charging) p.progress = charge;
            }
            return p;
        }
    }
}
