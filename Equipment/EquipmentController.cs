using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Faz o que o item EQUIPADO faz de verdade (ItemData.equip): mostra o modelo na mão, liga a lanterna, golpeia, atira, recarrega.
    /// Um por jogador. O jogador tem DUAS mãos (esquerda e direita), cada uma com o seu item; a lanterna é um item de mão como os outros
    /// (escolhe-se a mão ao equipar, e o botão daquela mão liga e desliga a luz).
    ///
    /// Controles (só com o inventário fechado):
    ///  • botão ESQUERDO do mouse / LT usa o item da mão esquerda; botão DIREITO / RT usa o da mão direita (golpeia, atira, joga ou liga a lanterna);
    ///    arremessável (garrafa, sinalizador, rádio): segurar o botão carrega a força, soltar joga UMA unidade (ver ThrownDistraction);
    ///  • G com um item só (toque ou segurar) passa esse item para as duas mãos; com um item em cada mão, toque = o da direita e
    ///    segurar = o da esquerda. O item da outra mão fica guardado até voltar para uma mão só (apertar G de novo);
    ///  • nas duas mãos, arma de fogo: SEGURAR o botão direito / LT foca (zoom, menos dispersão, arma no centro) e o esquerdo / RT atira.
    ///    Arma branca e arremessável nas duas mãos: qualquer um dos dois botões usa o item. Numa mão só não há mira;
    ///    a dispersão abre andando/correndo e atirando em sequência (a mira na tela, EquipmentHUD, mostra a abertura); com as duas mãos fica menor;
    ///    arma PESADA com uma mão só: dispersão e coice bem maiores e a arma pode escapar da mão (vira item no chão);
    ///  • R / X (controle) recarrega (arma pesada, como espingarda, só recarrega com as duas mãos);
    ///  • V (ou segurar R / X) muda o estilo de uso (tiro <-> coronhada). Com dois itens que têm estilos, o botão da mão indica qual.
    ///    Golpear com a arma carregada pode fazê-la disparar, e o tiro pode acertar quem a segura;
    ///  • lanterna: equipe numa mão (atalho + clique esquerdo/direito) e use o botão dessa mão para ligar e desligar. O feixe de luz
    ///    pode denunciar o jogador a perseguidores com StalkerProfile.detectsFlashlightBeam (ver TryGetBeam).
    /// Quem está em qual mão é decidido pelo InventoryOwner (EquipToHand): este componente só mostra e executa.
    /// Dano: vai para quem tiver IDamageable (StatsComponent do framework) e/ou IItemHittable (HitTarget, seus scripts).
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Equipment/Equipment Controller")]
    [PlayerModule("Equipamento", 0)]
    [RequireComponent(typeof(ItemInput))]
    public partial class EquipmentController : MonoBehaviour, IItemUseHandler, ICameraModifier
    {
        [Tooltip("Camadas que golpes e tiros acertam.")]
        [SerializeField] LayerMask hitMask = ~0;
        [SerializeField] float muzzleFlashSeconds = 0.05f;
        [Tooltip("Empurrão (impulso) que um acerto dá em objetos com Rigidbody, por ponto de dano.")]
        [SerializeField] float hitImpulsePerDamage = 0.12f;
        [Tooltip("As mãos tremem com o batimento (ItemTremor): a mira deriva, o golpe desvia, a lanterna balança, recarregar demora mais.")]
        [SerializeField] bool heartTremor = true;

        [Header("Duas mãos (tecla G)")]
        [Tooltip("Com um item em CADA mão: segundos segurando G para escolher a mão ESQUERDA (um toque rápido escolhe a direita). Com um item só não há espera.")]
        [SerializeField] float twoHandHoldSeconds = 0.3f;
        [Tooltip("Com as duas mãos, o item vai para perto do centro da tela: esta fração do afastamento lateral normal (0 = no meio).")]
        [SerializeField, Range(0f, 1f)] float twoHandSideFactor = 0.25f;

        [Header("Precisão e coice")]
        [Tooltip("Com as duas mãos numa arma de fogo (G), a dispersão fica nesta fração (0,7 = 30% menor).")]
        [SerializeField, Range(0.1f, 1f)] float twoHandSpreadFactor = 0.7f;
        [Tooltip("Com as duas mãos numa arma de fogo, o coice fica nesta fração.")]
        [SerializeField, Range(0.1f, 1f)] float twoHandRecoilFactor = 0.8f;
        [Tooltip("Velocidade (por segundo) com que a abertura da mira acompanha o movimento: sobe ao andar e correr, fecha ao parar.")]
        [SerializeField] float moveSpreadFollow = 5f;
        [Tooltip("Aviso 'segure com as duas mãos' ao atirar com arma pesada numa mão só: no máximo de tantos em tantos segundos (0 = nunca avisa).")]
        [SerializeField] float oneHandHintSeconds = 25f;

        [Header("Estilos de uso (V) e itens carregados")]
        [Tooltip("Segundos segurando Recarregar (R / X) para trocar o estilo de uso do item, quando ele tem outro estilo. O toque continua recarregando. (A tecla V troca direto.)")]
        [SerializeField] float styleHoldSeconds = 0.45f;
        [Tooltip("Sanidade perdida quando a arma dispara sozinha no meio de um golpe (0 = nada).")]
        [SerializeField] float misfireSanityLoss = 4f;

        /// <summary>Uma mão: o item que ela segura, o modelo e o estado das animações (golpe, recarga, coice).</summary>
        class HandState
        {
            public HandSide side;
            public ItemInstance item;
            public Transform root;
            public Light muzzle;
            public float muzzleOffAt;
            public bool busy, reloading;
            public float nextAttack;
            public float swingT = -1f, reloadT = -1f, kick;
            public float bloom;            // dispersão somada pelos tiros seguidos (graus); fecha sozinha quando para de atirar
            public bool charging;          // segurando o botão para o golpe forte (arma branca)
            public float chargeT;          // há quanto tempo segura
            public bool heavyReady;        // já segurou o bastante: soltar dá o golpe forte
            public float amp = 1f;         // exagero da pose de armar/golpear (1 = fraco, 1,35 = forte)
            public float windT;            // 0..1: o braço indo para trás enquanto carrega o arremesso
            public float releaseT = -1f;   // 0..1: o braço indo para a frente depois de soltar (-1 = parado)
            public Coroutine action;
            public Light beam;             // lanterna: a luz do feixe (filha de 'root')
            public float batteryAcc;       // lanterna: fração de segundo ainda não descontada da bateria
            public float seed;             // lanterna: semente da falha da luz com a bateria no fim
            public Transform model;        // o modelo dentro de 'root' (a rotação dele muda com o estilo de uso)
            public GameObject bodyModel;   // cópia só visual do item presa à mão do CORPO (o que os outros jogadores veem)
            public float styleT = -1f;     // 0..1: animação de troca de estilo (-1 = parada)
            public ParticleSystem spray;   // jato (extintor): partículas presas a 'root'
            public bool spraying;
            public float sprayAcc, nextSprayTick, nextSprayNoise;
            public ParticleSystem flameFx; // isqueiro: partículas da chama
            public Transform lid;          // isqueiro: a tampa (filho do modelo) e o giro dela fechada
            public Quaternion lidClosed = Quaternion.identity;
            public float lidT;             // 0 = fechada, 1 = aberta
        }

        PlayerContext player;
        bool wasDead;
        InventoryOwner owner;
        ItemInput input;
        InventoryScreen screen;
        HotbarHUD hud;
        ItemTremor tremor;
        PlayerMotionProbe motion;
        Camera cam;
        AudioSource audioSrc;
        bool ready;

        readonly HandState right = new HandState { side = HandSide.Right };
        readonly HandState left = new HandState { side = HandSide.Left };

        float aimT;                 // 0 = arma baixa, 1 = mirando
        bool aimToggled;            // mira no modo "alternar" (Opções > Mirar)
        float moveT;                // 0..1: quanto o movimento está abrindo a mira (parado 0, andando ~0,5, correndo/no ar 1)
        float nextHint;
        float nextSync;
        float twoDown = -1f;        // instante em que G foi apertado (-1 = solto)
        bool twoHoldDone;
        float dropPickUntil = -1f;  // enquanto no futuro: com itens nas duas mãos, esperando o jogador escolher qual largar
        int dropPickFrame = -1;     // quadro em que a escolha foi resolvida (esse clique não é ataque)
        float stylePickUntil = -1f; // enquanto no futuro: dois itens com estilos nas mãos, esperando o jogador indicar qual muda
        int stylePickFrame = -1;    // quadro em que essa escolha foi resolvida
        readonly List<ItemInstance> buffer = new List<ItemInstance>();
        float reloadDown = -1f;     // instante em que Recarregar foi apertado, quando segurar troca o estilo (-1 = solto)
        bool reloadHoldDone;
        float carrySpeed = 1f;      // multiplicador de velocidade aplicado agora por itens carregados (1 = nenhum)
        static readonly object CarrySpeedKey = new object();

        /// <summary>O item principal: o que está nas duas mãos, senão o da mão direita, senão o da esquerda.</summary>
        public ItemInstance Hand { get { HandState m = Main(); return m != null ? m.item : null; } }
        public ItemInstance RightHand { get { return right.item; } }
        public ItemInstance LeftHand { get { return left.item; } }
        /// <summary>A lanterna que está em uma das mãos e pode agir (não guardada, jogador vivo). A acesa tem prioridade. Null se não há.</summary>
        public ItemInstance Lamp { get { HandState h = LampHand(); return h != null ? h.item : null; } }
        /// <summary>True se há uma lanterna acesa e emitindo luz agora.</summary>
        public bool FlashlightOn { get { HandState h = LampHand(); return h != null && h.beam != null && h.beam.enabled; } }
        /// <summary>Qual mão segura o item com as duas mãos (None = cada mão segura o seu).</summary>
        public HandSide TwoHandSide { get { return TwoSide; } }
        public bool IsReloading { get { return right.reloading || left.reloading; } }
        /// <summary>0..1: quanto o jogador já está mirando (arma de fogo). Use para HUD, mira, sons...</summary>
        public float AimAmount { get { return aimT; } }
        public bool IsAiming { get { return aimT > 0.5f; } }
        public float ReloadProgress { get { return Mathf.Max(Mathf.Max(0f, right.reloadT), Mathf.Max(0f, left.reloadT)); } }
        /// <summary>O controlador cuida dos botões de usar (o jeito antigo — ação principal do item — fica desligado).</summary>
        public bool OwnsPrimary { get { return right.item != null || left.item != null; } }

        HandSide TwoSide { get { return owner != null ? owner.TwoHandSide : HandSide.None; } }

        /// <summary>O que a mira na tela precisa saber (ver GetCrosshair).</summary>
        public struct CrosshairInfo
        {
            /// <summary>Meio ângulo do cone onde os tiros caem agora, em graus (o mesmo valor que o tiro usa).</summary>
            public float spreadDegrees;
            /// <summary>Para onde a arma realmente aponta em relação ao centro da câmera (tangentes: x direita, y cima). Zero sem tremor.</summary>
            public Vector2 driftTan;
            /// <summary>0..1: quanto o jogador já está mirando (arma nas duas mãos, segurando o botão de focar).</summary>
            public float aim;
            public bool empty, reloading;
        }

        /// <summary>
        /// Dados da mira na tela. False quando não há arma de fogo para mirar na mão (arma branca, mãos vazias, ou o outro item está nas duas mãos).
        /// A abertura já soma movimento, tiros seguidos, mira, pegada (uma ou duas mãos) e tremor: é exatamente o cone do próximo tiro.
        /// </summary>
        public bool GetCrosshair(out CrosshairInfo info)
        {
            info = new CrosshairInfo();
            if (!ready) return false;
            HandState h = FirearmHand();
            if (h == null) return false;
            ItemEquip eq = Eq(h);
            info.aim = AimFor(h);
            info.spreadDegrees = CurrentSpread(h, eq);
            if (tremor != null)
            {
                Vector3 f = tremor.FirearmOffset(aimT, eq.pellets) * Vector3.forward;
                if (f.z > 0.05f) info.driftTan = new Vector2(f.x / f.z, f.y / f.z);
            }
            info.empty = EquipState.AmmoOf(h.item) <= 0;
            info.reloading = h.reloading;
            return true;
        }

        HandState Main()
        {
            HandSide two = TwoSide;
            if (two == HandSide.Right && right.item != null) return right;
            if (two == HandSide.Left && left.item != null) return left;
            return right.item != null ? right : (left.item != null ? left : null);
        }

        /// <summary>A mão pode agir: tem item e não está guardada (o item da outra mão está nas duas mãos).</summary>
        bool Usable(HandState h)
        {
            if (h.item == null) return false;
            if (player != null && player.IsDead) return false;          // morto: as mãos somem da tela
            HandSide two = TwoSide;
            return two == HandSide.None || two == h.side;
        }

        bool TwoHanded(HandState h) { return h.item != null && TwoSide == h.side; }

        // ------------------------------------------------------------------ ciclo de vida
        bool Init()
        {
            if (ready) return true;
            player = PlayerRef.ContextOf(this);
            owner = PlayerRef.Find<InventoryOwner>(this);
            input = PlayerRef.Find<ItemInput>(this);
            if (player == null || owner == null || input == null) return false;
            screen = PlayerRef.Find<InventoryScreen>(this);
            hud = PlayerRef.Find<HotbarHUD>(this);
            motion = PlayerRef.Find<PlayerMotionProbe>(this);
            right.seed = Random.value * 50f;
            left.seed = Random.value * 50f;
            if (heartTremor)
            {
                tremor = PlayerRef.Find<ItemTremor>(this);
                if (tremor == null) tremor = gameObject.AddComponent<ItemTremor>();
            }
            owner.Equipped += OnEquipped;
            owner.Unequipped += OnUnequipped;
            owner.HandsChanged += OnHandsChanged;
            CameraFx.Register(this);
            if (!all.Contains(this)) all.Add(this);
            ready = true;
            Sync();
            return true;
        }

        void OnDestroy()
        {
            all.Remove(this);
            CameraFx.Unregister(this);
            if (owner != null) { owner.Equipped -= OnEquipped; owner.Unequipped -= OnUnequipped; owner.HandsChanged -= OnHandsChanged; }
        }

        void OnDisable()
        {
            StopAction(right);
            StopAction(left);
            SetCarrySpeed(1f);
            reloadDown = -1f;
        }

        void OnEquipped(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return;
            SyncHands();
        }

        void OnUnequipped(ItemInstance it)
        {
            if (it == null) return;
            SyncHands();
        }

        void OnHandsChanged() { ApplyStow(); }

        /// <summary>Confere o que está equipado (restauração de save, item jogado fora, item quebrado) e ajusta as mãos.</summary>
        void Sync()
        {
            if (motion == null) motion = PlayerRef.Find<PlayerMotionProbe>(this);
            SyncHands();
        }

        void SyncHands()
        {
            SyncHand(right);
            SyncHand(left);
            ApplyStow();
        }

        static bool IsHandKind(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return false;
            EquipKind k = it.data.equip.kind;
            return k == EquipKind.Melee || k == EquipKind.Firearm || k == EquipKind.Throwable || k == EquipKind.Flashlight || k == EquipKind.Spray;
        }

        void SyncHand(HandState h)
        {
            ItemInstance want = owner.GetHandItem(h.side);
            // item da mochila: precisa estar num contêiner e ter comportamento de mão. Item CARREGADO (sem mochila): vale sempre,
            // mesmo sem comportamento próprio (uma caixa, um corpo...): aparece na mão e o botão usa a ação principal dele, se tiver
            bool carried = want != null && owner.IsCarried(want);
            if (want != null && !carried && (want.container == null || !IsHandKind(want))) want = null;
            if (h.item == want) return;
            if (h.item != null) DetachHand(h);
            if (want != null) AttachHand(h, want);
        }

        /// <summary>Esconde o modelo da mão cujo item está guardado (a outra mão segura o dela com as duas) e cancela o que ela fazia.</summary>
        void ApplyStow()
        {
            ApplyStow(right);
            ApplyStow(left);
        }

        void ApplyStow(HandState h)
        {
            if (h.root == null) return;
            bool show = Usable(h);
            if (h.root.gameObject.activeSelf != show) h.root.gameObject.SetActive(show);
            if (h.bodyModel != null && h.bodyModel.activeSelf != show) h.bodyModel.SetActive(show);
            if (!show) StopAction(h);
        }

        // ------------------------------------------------------------------ laço principal
        void Update()
        {
            if (!Init()) return;
            float dt = Time.deltaTime;
            if (Time.unscaledTime >= nextSync) { nextSync = Time.unscaledTime + 0.4f; Sync(); }

            bool dead = player.IsDead;
            if (dead != wasDead)
            {
                wasDead = dead;
                ApplyStow();                    // esconde (ou volta a mostrar) o modelo das mãos
                if (dead) { CancelCharge(right); CancelCharge(left); }
            }

            TickLamp(right, dt);
            TickLamp(left, dt);
            TickAim(dt);
            TickPrecision(dt);
            TickViewModel(right, dt);
            TickViewModel(left, dt);
            TickMuzzle(right);
            TickMuzzle(left);
            TickCarrySpeed();

            if (dead || !Allowed()) { twoDown = -1f; dropPickUntil = -1f; stylePickUntil = -1f; reloadDown = -1f; CancelCharge(right); CancelCharge(left); return; }

            TickTwoHandKey();
            bool dropBusy = TickDropKey();          // escolhendo qual item largar: o clique é a escolha, não um ataque
            bool styleBusy = TickStylePick();       // escolhendo qual item muda de estilo: idem

            bool dragging = player.Dragger != null && player.Dragger.IsDragging;     // arrastando um objeto: o botão direito carrega o arremesso dele
            if (!dropBusy && !styleBusy && !dragging)
            {
                UpdateHand(right);
                UpdateHand(left);
            }
            else if (dragging) { StopSpray(right); StopSpray(left); }
            TickReloadAndStyleKeys();
        }

        void TickMuzzle(HandState h)
        {
            if (h.muzzle != null && h.muzzle.enabled && Time.time >= h.muzzleOffAt) h.muzzle.enabled = false;
        }

        void UpdateHand(HandState h)
        {
            if (!Usable(h)) return;
            ItemEquip eq = Eq(h);
            if (eq == null || h.styleT >= 0f) return;           // trocando de estilo: a mão está ocupada
            if (eq.kind == EquipKind.Melee) UpdateMelee(h, eq);
            else if (eq.kind == EquipKind.Throwable) UpdateThrowable(h, eq);
            else if (eq.kind == EquipKind.Spray) UpdateSpray(h, eq);
            else if (eq.kind == EquipKind.Flashlight) { if (UsePressed(h)) ToggleLamp(h); }
            else if (eq.kind == EquipKind.Firearm)
            {
                bool fire = eq.automatic ? FireHeld(h) : FirePressed(h);
                if (fire) TryFire(h);
            }
            else if (eq.kind == EquipKind.None && UsePressed(h)) UseCarried(h);
        }

        /// <summary>Botão da mão: esquerdo do mouse / LT = mão esquerda, direito / RT = mão direita. Com as duas mãos, qualquer um dos dois (arma de fogo usa FirePressed).</summary>
        bool UsePressed(HandState h)
        {
            if (TwoHanded(h)) return ItemInput.Pressed(input.UseLeft) || ItemInput.Pressed(input.UseRight);
            return ItemInput.Pressed(h.side == HandSide.Left ? input.UseLeft : input.UseRight);
        }

        bool UseHeld(HandState h)
        {
            if (TwoHanded(h)) return ItemInput.Held(input.UseLeft) || ItemInput.Held(input.UseRight);
            return ItemInput.Held(h.side == HandSide.Left ? input.UseLeft : input.UseRight);
        }

        /// <summary>Gatilho da arma de fogo: nas duas mãos é o botão de atirar (esquerdo do mouse / RT); numa mão só, o botão daquela mão.</summary>
        bool FirePressed(HandState h) { return TwoHanded(h) ? ItemInput.Pressed(input.Fire) : UsePressed(h); }

        bool FireHeld(HandState h) { return TwoHanded(h) ? ItemInput.Held(input.Fire) : UseHeld(h); }

        /// <summary>
        /// G: com um item só, toque ou segurar passa esse item para as duas mãos, esteja ele na mão que for. Com um item em cada mão,
        /// toque = o da direita; segurar um tempinho = o da esquerda (como no Dark Souls). De novo volta para uma mão.
        /// </summary>
        void TickTwoHandKey()
        {
            if (ItemInput.Pressed(input.TwoHand))
            {
                // um item só nas mãos: não há o que escolher, toque ou botão segurado vale para ele (na hora, uma vez por aperto)
                HandSide only = OnlyHand();
                if (only != HandSide.None) { twoDown = -1f; ToggleTwoHands(only); return; }
                twoDown = Time.unscaledTime;
                twoHoldDone = false;
            }
            if (twoDown < 0f) return;

            if (!ItemInput.Held(input.TwoHand))
            {
                if (!twoHoldDone) ToggleTwoHands(HandSide.Right);
                twoDown = -1f;
                return;
            }
            if (!twoHoldDone && Time.unscaledTime - twoDown >= Mathf.Max(0.1f, twoHandHoldSeconds))
            {
                twoHoldDone = true;
                ToggleTwoHands(HandSide.Left);
            }
        }

        /// <summary>A mão do único item equipado. None com as mãos vazias ou com um item em cada uma.</summary>
        HandSide OnlyHand()
        {
            bool r = owner.GetHandItem(HandSide.Right) != null, l = owner.GetHandItem(HandSide.Left) != null;
            if (r == l) return HandSide.None;
            return r ? HandSide.Right : HandSide.Left;
        }

        /// <summary>
        /// Q / D-pad cima: larga o item equipado no chão, com o estado dele (lanterna acesa, munição, bateria, durabilidade).
        /// Com um item só (ou um item nas duas mãos), larga esse. Com um item em CADA mão, pergunta qual: clique esquerdo (LT) larga o da mão
        /// esquerda, clique direito (RT) o da direita; Q de novo ou Voltar cancela. Devolve true enquanto a escolha está aberta (e no quadro
        /// em que foi feita): quem chama não deve tratar o clique como ataque.
        /// </summary>
        bool TickDropKey()
        {
            if (Time.unscaledTime < dropPickUntil)
            {
                HandSide side = HandSide.None;
                if (ItemInput.Pressed(input.UseLeft)) side = HandSide.Left;
                else if (ItemInput.Pressed(input.UseRight)) side = HandSide.Right;
                if (side != HandSide.None)
                {
                    dropPickUntil = -1f;
                    dropPickFrame = Time.frameCount;
                    DropFromHand(side);
                    return true;
                }
                if (ItemInput.Pressed(input.Cancel) || ItemInput.Pressed(input.DropEquipped))
                {
                    dropPickUntil = -1f;
                    dropPickFrame = Time.frameCount;
                    Say("Escolha cancelada.");
                }
                return true;
            }
            if (dropPickFrame == Time.frameCount) return true;

            if (!ItemInput.Pressed(input.DropEquipped)) return false;

            HandSide two = TwoSide;
            if (two != HandSide.None) { DropFromHand(two); return false; }
            if (right.item != null && left.item != null)
            {
                dropPickUntil = Time.unscaledTime + 5f;
                stylePickUntil = -1f;               // uma pergunta de cada vez
                string l = InvUI.Truncate(left.item.GetName(this), 18), r = InvUI.Truncate(right.item.GetName(this), 18);
                string msg = input.UsesMouse
                    ? "Largar qual?  clique ESQUERDO: " + l + "  •  DIREITO: " + r
                    : "Largar qual?  LT: " + l + "  •  RT: " + r;
                if (hud != null) hud.Notify(msg, 5f);
                return true;
            }
            DropFromHand(right.item != null ? HandSide.Right : (left.item != null ? HandSide.Left : HandSide.Right));
            return false;
        }

        /// <summary>Larga o item da mão 'side' no chão à frente do jogador. O mesmo ItemInstance vira o item do chão: nada do estado dele se perde.</summary>
        public void DropFromHand(HandSide side)
        {
            if (!ready || side == HandSide.None) return;
            HandState h = side == HandSide.Left ? left : right;
            ItemInstance it = h.item;
            if (it == null) { Say(side == HandSide.Left ? "Mão esquerda vazia." : "Mão direita vazia."); return; }
            if (!it.data.canDrop && !owner.IsCarried(it)) { Say("Não dá para largar isto."); return; }      // item carregado sempre pode ser largado (não tem mochila para voltar)

            string itemName = it.GetName(this);
            WorldItem w = owner.Drop(it);
            if (w == null) { Say("Não há onde largar isto."); return; }
            Say("Largou: " + itemName);
            Play(ProceduralAudio.Thud(), 0.5f);
            Emit(6f, NoiseKind.Item);
        }

        void ToggleTwoHands(HandSide side)
        {
            stylePickUntil = -1f;                   // mudou a pegada: a pergunta do estilo não vale mais
            Say(owner.ToggleTwoHanded(side));
            Play(ProceduralAudio.DryClick(), 0.35f);
        }

        /// <summary>A mão que PODE mirar (zoom, dispersão menor): só a arma de fogo segurada com as duas mãos. Uma mão só nunca mira.</summary>
        HandState AimHand()
        {
            HandSide two = TwoSide;
            if (two == HandSide.None) return null;
            HandState t = two == HandSide.Left ? left : right;
            return IsFirearm(t) ? t : null;
        }

        /// <summary>A arma de fogo na mão (uma ou duas mãos, a direita primeiro): é a que a mira na tela acompanha.</summary>
        HandState FirearmHand()
        {
            HandSide two = TwoSide;
            if (two != HandSide.None)
            {
                HandState t = two == HandSide.Left ? left : right;
                return IsFirearm(t) ? t : null;
            }
            if (IsFirearm(right)) return right;
            if (IsFirearm(left)) return left;
            return null;
        }

        /// <summary>A mão usa o item como arma de fogo AGORA (no estilo atual: na coronhada a espingarda não mira nem mostra a mira).</summary>
        static bool IsFirearm(HandState h)
        {
            ItemEquip e = Eq(h);
            return e != null && e.kind == EquipKind.Firearm;
        }

        /// <summary>O item da mão É uma arma de fogo (carregador, munição, recarga), em qualquer estilo.</summary>
        static bool IsBaseFirearm(HandState h)
        {
            return h.item != null && h.item.data != null && h.item.data.equip != null && h.item.data.equip.kind == EquipKind.Firearm;
        }

        /// <summary>O equipamento da mão como ele se comporta agora (estilo atual). Nulo sem item.</summary>
        static ItemEquip Eq(HandState h)
        {
            return h != null ? EquipState.Effective(h.item) : null;
        }

        float AimFor(HandState h) { return h == AimHand() ? aimT : 0f; }

        /// <summary>Arma de fogo nas duas mãos (G): mira só enquanto o botão de focar está segurado (direito do mouse / LT). Entra e sai suavemente.</summary>
        void TickAim(float dt)
        {
            float target = 0f;
            float seconds = 0.15f;
            HandState a = AimHand();
            if (a != null)
            {
                seconds = Mathf.Max(0.01f, Eq(a).aimSeconds);
                bool pode = !a.reloading && Allowed() && Usable(a);
                bool querMirar;
                if (GameSettings.AimMode == HoldMode.Toggle)
                {
                    if (pode && ItemInput.Pressed(input.Aim)) aimToggled = !aimToggled;
                    if (!pode) aimToggled = false;
                    querMirar = aimToggled;
                }
                else
                {
                    aimToggled = false;
                    querMirar = ItemInput.Held(input.Aim);
                }
                if (pode && querMirar) target = 1f;
            }
            else aimToggled = false;
            aimT = Mathf.MoveTowards(aimT, target, dt / seconds);
        }

        /// <summary>Movimento abre a mira (suave) e os tiros seguidos fecham devagar quando o jogador para de atirar.</summary>
        void TickPrecision(float dt)
        {
            float want = 0f;
            if (motion != null)
            {
                want = Mathf.Clamp01(motion.Exertion * 1.5f);       // andando ~0,5, agachado ~0,2, correndo 1
                if (!motion.Grounded) want = 1f;
            }
            moveT = Mathf.MoveTowards(moveT, want, Mathf.Max(0.1f, moveSpreadFollow) * dt);
            TickBloom(right, dt);
            TickBloom(left, dt);
        }

        void TickBloom(HandState h, float dt)
        {
            if (h.bloom <= 0f) return;
            if (h.item == null || !IsFirearm(h)) { h.bloom = 0f; return; }
            if (Time.time < h.nextAttack) return;                  // ainda dentro do intervalo do tiro: a automática continua abrindo
            float speed = Mathf.Max(0f, Eq(h).bloomRecover);
            if (tremor != null) speed = tremor.KickRecoverSpeed(speed);      // mão tremendo firma mais devagar
            h.bloom = Mathf.MoveTowards(h.bloom, 0f, speed * dt);
        }

        /// <summary>Pegada: duas mãos firmam a arma de fogo; arma pesada com uma mão só abre muito a dispersão.</summary>
        float GripSpread(HandState h, ItemEquip eq)
        {
            if (TwoHanded(h)) return twoHandSpreadFactor;
            return eq.IsHeavy ? Mathf.Max(1f, eq.oneHandSpreadMultiplier) : 1f;
        }

        /// <summary>
        /// Meio ângulo (graus) do cone onde o tiro da mão 'h' cai agora. É a base da arma, mais o movimento, mais os tiros seguidos;
        /// mirar (arma nas duas mãos) reduz tudo isso (aimSpreadMultiplier), a pegada multiplica, e a mão tremendo soma um pouco nas armas de um projétil.
        /// Fire usa este valor e a mira na tela (GetCrosshair) mostra o mesmo.
        /// </summary>
        float CurrentSpread(HandState h, ItemEquip eq)
        {
            float aim = AimFor(h);
            float steady = Mathf.Lerp(1f, eq.aimSpreadMultiplier, aim);
            float spread = (eq.spread + Mathf.Max(0f, eq.moveSpread) * moveT + h.bloom) * steady * GripSpread(h, eq);
            if (tremor != null && eq.pellets <= 1) spread += tremor.ExtraSpreadDegrees(aim);
            return spread;
        }

        /// <summary>Zoom da mira: só na imagem da câmera deste jogador (a lógica do jogo continua vendo a câmera normal).</summary>
        public void Contribute(Camera c, ref CameraDelta delta)
        {
            HandState a = AimHand();
            if (c == null || c != cam || aimT <= 0f || a == null) return;
            float fov = Eq(a).aimFov;
            if (fov > 1f) delta.fov += (fov - c.fieldOfView) * aimT;
        }

        bool Allowed()
        {
            if (input.Paused || Time.timeScale <= 0f) return false;
            if (screen != null && screen.IsOpen) return false;
            if (KeypadFocusInput.IsTyping(player)) return false;      // o clique aperta tecla, não usa o item da mão
            if (owner.HandPickBlocksInput) return false;        // o clique está escolhendo a mão de um item novo: não é ataque
            return !FrameworkBridge.IsLockedByOthers(player);
        }

        void Say(string text)
        {
            if (hud != null && !string.IsNullOrEmpty(text)) hud.Notify(text);
        }

        // ------------------------------------------------------------------ câmera, áudio e modelos na mão
        bool EnsureCamera()
        {
            if (cam == null) cam = PlayerRef.CameraOf(this);
            return cam != null;
        }

        void Play(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            if (audioSrc == null)
            {
                audioSrc = PlayerAudio.Create(transform, "EquipmentAudio", 45f);
                audioSrc.spatialBlend = PlayerAudio.SpatialBlend(AudioMode.Auto);
            }
            audioSrc.PlayOneShot(clip, volume);
        }

        /// <summary>Instancia o modelo na mão (só visual: sem colisores, scripts nem sombras) como filho de 'root'.</summary>
        Transform SpawnModel(ItemInstance it, Transform root)
        {
            ItemData d = it.data;
            ItemEquip eq = EquipState.Effective(it);
            if (eq == null) eq = new ItemEquip();
            GameObject prefab = eq.heldPrefab != null ? eq.heldPrefab : (d.inspectPrefab != null ? d.inspectPrefab : d.worldPrefab);
            GameObject go;
            if (prefab != null) go = Instantiate(prefab);
            else
            {
                // sem modelo: um bloco simples na cor do item, só para ver que está equipado
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Vector3 size = eq.kind == EquipKind.Melee ? new Vector3(0.05f, 0.5f, 0.05f)
                             : eq.kind == EquipKind.Flashlight ? new Vector3(0.18f, 0.045f, 0.045f)
                             : eq.kind == EquipKind.Throwable ? new Vector3(0.07f, 0.16f, 0.07f)
                             : eq.kind == EquipKind.None ? (d.carry == CarryMode.TwoHands ? new Vector3(0.4f, 0.3f, 0.3f) : new Vector3(0.14f, 0.14f, 0.14f))
                             : new Vector3(0.22f, 0.07f, 0.04f);
                go.transform.localScale = size;
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) r.material.color = d.color;
            }
            go.name = "Held_" + d.name;
            go.hideFlags = HideFlags.DontSave;

            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) { cols[i].enabled = false; Destroy(cols[i]); }
            Rigidbody[] rbs = go.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++) Destroy(rbs[i]);
            MonoBehaviour[] mbs = go.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < mbs.Length; i++) if (!(mbs[i] is BodyPart)) Destroy(mbs[i]);        // BodyPart fica: vira a região FirstPerson abaixo
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rs[i].receiveShadows = false;
                // o modelo na frente da câmera é só do dono: os outros jogadores veem a cópia na mão do corpo (AttachBodyModel)
                BodyPart bp = rs[i].GetComponent<BodyPart>();
                if (bp == null) bp = rs[i].gameObject.AddComponent<BodyPart>();
                bp.region = BodyRegion.FirstPerson;
            }

            Transform t = go.transform;
            t.SetParent(root, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.Euler(eq.heldEuler);
            t.localScale = t.localScale * Mathf.Max(0.01f, eq.heldScale);
            return t;
        }

        Transform NewRoot(string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            return go.transform;
        }

        // ------------------------------------------------------------------ o item visto pelos outros jogadores (na mão do corpo)
        PlayerBodyPresenter BodyPresenter()
        {
            PlayerBodyPresenter[] bodies = player != null ? player.GetComponentsInChildren<PlayerBodyPresenter>(false) : null;
            if (bodies == null) return null;
            for (int i = 0; i < bodies.Length; i++) if (bodies[i].isActiveAndEnabled) return bodies[i];
            return null;
        }

        /// <summary>
        /// Cópia só visual do modelo da mão presa ao osso da mão do CORPO (região Held): é o que os outros jogadores veem (o modelo da câmera
        /// é só do dono). Sem corpo animado, não faz nada.
        /// </summary>
        void AttachBodyModel(HandState h)
        {
            DetachBodyModel(h);
            if (h.model == null) return;
            PlayerBodyPresenter body = BodyPresenter();
            if (body == null) return;
            ItemEquip eq = Eq(h);
            if (eq == null) return;
            bool leftHand = h.side == HandSide.Left;
            if (body.HandSocket(!leftHand) == null) return;             // corpo sem osso da mão (boneco de teste sem 'Hand'): fica só o da câmera
            GameObject go = body.AttachHeld(h.model.gameObject, leftHand, eq.bodyHeldPosition, Vector3.zero);
            if (go == null) return;
            go.name = "BodyHeld_" + h.item.data.name;
            go.hideFlags = HideFlags.DontSave;
            go.transform.localRotation = BodyModelRotation(h, eq);
            // a cópia na mão do corpo projeta sombra como o resto do corpo
            Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++) { rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; rs[i].receiveShadows = true; }
            h.bodyModel = go;
            if (!Usable(h)) go.SetActive(false);
        }

        void DetachBodyModel(HandState h)
        {
            if (h.bodyModel == null) return;
            PlayerBodyPresenter body = BodyPresenter();
            if (body != null) body.ClearHeld(h.side == HandSide.Left);          // destrói a cópia e atualiza a visibilidade
            else Destroy(h.bodyModel);
            h.bodyModel = null;
        }

        /// <summary>Rotação do item na mão do corpo: a do ItemEquip, mais o giro do estilo de uso (a coronhada vira a arma também no corpo).</summary>
        static Quaternion BodyModelRotation(HandState h, ItemEquip eq)
        {
            return Quaternion.Euler(eq.bodyHeldEuler) * StyleRotation(h);
        }

        /// <summary>Quanto o modelo está girado além da rotação normal do item (o estilo de uso). Identidade sem estilo.</summary>
        static Quaternion StyleRotation(HandState h)
        {
            if (h.model == null || h.item == null || h.item.data == null || h.item.data.equip == null) return Quaternion.identity;
            return h.model.localRotation * Quaternion.Inverse(Quaternion.Euler(h.item.data.equip.heldEuler));
        }

        // ------------------------------------------------------------------ braços de primeira pessoa (FirstPersonArms)
        /// <summary>
        /// Onde a mão <paramref name="side"/> dos braços de primeira pessoa deve estar agora: a palma no ponto de empunhadura do item da
        /// mão (ItemEquip.handGrip*), ou no ponto de apoio do item que a OUTRA mão segura com as duas (ItemEquip.supportGrip*).
        /// A rotação devolvida segue a convenção do FirstPersonArms: dedos = forward; costas da mão = right (mão direita) ou -right (esquerda).
        /// False = a mão está livre (sem item, item guardado, jogador morto).
        /// </summary>
        public bool TryGetHandGrip(HandSide side, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (!ready || side == HandSide.None) return false;
            if (player != null && player.IsDead) return false;

            HandSide two = TwoSide;
            HandState holder;
            bool support;
            if (two != HandSide.None) { holder = two == HandSide.Left ? left : right; support = two != side; }
            else { holder = side == HandSide.Left ? left : right; support = false; }
            if (holder.item == null || holder.root == null || !holder.root.gameObject.activeInHierarchy) return false;
            ItemEquip eq = Eq(holder);
            if (eq == null) return false;
            if (support && IsFlashlight(holder)) return false;          // lanterna não vai nas duas mãos (por garantia)

            Vector3 gp = support ? eq.supportGripPosition : eq.handGripPosition;
            Vector3 ge = support ? eq.supportGripEuler : eq.handGripEuler;
            // os valores são escritos para o item na mão DIREITA; com o item na esquerda, tudo é espelhado no eixo X
            if (holder.side == HandSide.Left) { gp.x = -gp.x; ge.y = -ge.y; ge.z = -ge.z; }
            Quaternion frame = holder.root.rotation * StyleRotation(holder);
            position = holder.root.position + frame * gp;
            rotation = frame * Quaternion.Euler(ge);
            return true;
        }

        // ------------------------------------------------------------------ mãos (arma branca / arma de fogo)
        void AttachHand(HandState h, ItemInstance it)
        {
            DetachHand(h);
            if (!EnsureCamera()) return;
            EquipState.Ensure(it);
            h.item = it;
            ItemEquip eq = Eq(h);
            h.root = NewRoot(h.side == HandSide.Left ? "HeldHandLeft" : "HeldHandRight", eq != null ? eq.heldPosition : Vector3.zero);
            h.model = SpawnModel(it, h.root);
            AttachBodyModel(h);
            BodyVisibility vis = PlayerRef.Find<BodyVisibility>(this);
            if (vis != null) vis.Refresh();         // o modelo da câmera é região FirstPerson: só o dono o vê

            if (it.data.equip != null && it.data.equip.kind == EquipKind.Firearm)       // o clarão existe em qualquer estilo: a coronhada pode disparar
            {
                GameObject mz = new GameObject("MuzzleFlash");
                mz.transform.SetParent(h.root, false);
                mz.transform.localPosition = new Vector3(0f, 0.03f, 0.2f);
                h.muzzle = mz.AddComponent<Light>();
                h.muzzle.type = LightType.Point;
                h.muzzle.range = 7f;
                h.muzzle.intensity = 4.5f;
                h.muzzle.color = new Color(1f, 0.78f, 0.45f, 1f);
                h.muzzle.shadows = LightShadows.None;
                h.muzzle.enabled = false;
            }
            else if (it.data.equip != null && it.data.equip.kind == EquipKind.Flashlight)
            {
                if (it.data.equip.flame) AttachFlame(h, it);
                else AttachBeam(h, it);
            }
            h.nextAttack = Time.time + 0.25f;      // pequena pausa ao sacar
            h.kick = 0f; h.swingT = -1f; h.reloadT = -1f;
        }

        void DetachHand(HandState h)
        {
            StopAction(h);
            // guardada na mochila, a lanterna apaga; JOGADA no chão ela continua acesa (e com a bateria que tinha)
            if (h.item != null && IsFlashlight(h) && h.item.HasFlag(EquipState.Lit) && h.item.container != null && (owner == null || owner.DroppingItem != h.item))
                h.item.SetFlag(EquipState.Lit, false);
            if (h.root != null) Destroy(h.root.gameObject);
            DetachBodyModel(h);
            h.root = null; h.muzzle = null; h.beam = null; h.item = null; h.model = null;
            h.spray = null; h.spraying = false; h.flameFx = null; h.lid = null; h.lidT = 0f;
            h.swingT = -1f; h.reloadT = -1f; h.kick = 0f; h.bloom = 0f; h.batteryAcc = 0f;
        }

        void StopAction(HandState h)
        {
            if (h.action != null) { StopCoroutine(h.action); h.action = null; }
            h.busy = false; h.reloading = false;
            h.swingT = -1f; h.reloadT = -1f;
            h.charging = false; h.heavyReady = false; h.chargeT = 0f; h.amp = 1f;
            h.windT = 0f; h.releaseT = -1f;
            h.styleT = -1f;
            StopSpray(h);
        }

        // ------------------------------------------------------------------ lanterna (item de mão)
        static bool IsFlashlight(HandState h)
        {
            return h != null && h.item != null && h.item.data != null && h.item.data.equip != null && h.item.data.equip.kind == EquipKind.Flashlight;
        }

        /// <summary>A mão cuja lanterna pode agir agora (a acesa primeiro). Null se nenhuma mão tem lanterna utilizável.</summary>
        HandState LampHand()
        {
            HandState a = IsFlashlight(right) && Usable(right) ? right : null;
            HandState b = IsFlashlight(left) && Usable(left) ? left : null;
            if (a != null && b != null) return (b.beam != null && b.beam.enabled && !(a.beam != null && a.beam.enabled)) ? b : a;
            return a != null ? a : b;
        }

        /// <summary>Cria a luz do feixe presa ao modelo da lanterna na mão. Ela herda a pose da mão (balanço e tremor): aponta para onde a mão aponta.</summary>
        void AttachBeam(HandState h, ItemInstance it)
        {
            ItemEquip eq = it.data.equip;
            GameObject lg = new GameObject("Flashlight");
            lg.transform.SetParent(h.root, false);
            lg.transform.localPosition = new Vector3(0f, 0f, 0.1f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = eq.lightRange;
            l.spotAngle = eq.lightAngle;
            l.innerSpotAngle = eq.lightAngle * 0.55f;
            l.intensity = eq.lightIntensity;
            l.color = eq.lightColor;
            l.shadows = LightShadows.Soft;
            l.enabled = it.HasFlag(EquipState.Lit) && (eq.batterySeconds <= 0 || EquipState.BatteryOf(it) > 0);
            lg.AddComponent<SanityLight>();      // com a sanidade baixa, a luz falha para quem olha (só a imagem)
            h.beam = l;
        }

        /// <summary>Liga/desliga a lanterna da mão 'h' (o botão daquela mão).</summary>
        void ToggleLamp(HandState h)
        {
            if (h == null || h.item == null || h.beam == null) return;
            SetLight(h, !h.item.HasFlag(EquipState.Lit));
        }

        void SetLight(HandState h, bool on)
        {
            if (h == null || h.item == null || h.beam == null) return;
            ItemEquip eq = h.item.data.equip;
            if (on && eq.batterySeconds > 0 && EquipState.BatteryOf(h.item) <= 0)
            {
                Say(eq.flame ? "Sem fluido." : "Sem pilhas.");
                Play(ProceduralAudio.DryClick(), 0.7f);
                return;
            }
            h.item.SetFlag(EquipState.Lit, on);
            h.beam.enabled = on;
            Play(eq.useSound != null ? eq.useSound : ProceduralAudio.DryClick(), 0.8f);
        }

        ItemInstance FindFlashlight()
        {
            buffer.Clear();
            owner.GetAllItems(buffer);
            for (int i = 0; i < buffer.Count; i++)
                if (buffer[i].data != null && EquipState.Has(buffer[i].data, EquipKind.Flashlight)) return buffer[i];
            return null;
        }

        /// <summary>Bateria e falha da luz. Só corre com a lanterna utilizável (guardada ou jogador morto = luz apagada e bateria parada).</summary>
        void TickLamp(HandState h, float dt)
        {
            if (!IsFlashlight(h) || h.beam == null) return;
            ItemInstance lamp = h.item;
            bool on = lamp.HasFlag(EquipState.Lit) && Usable(h);
            if (h.beam.enabled != on) h.beam.enabled = on;
            if (lamp.data.equip.flame) TickFlame(h, on, dt);
            if (!on) return;

            ItemEquip eq = lamp.data.equip;
            float frac = 1f;
            if (eq.batterySeconds > 0)
            {
                h.batteryAcc += dt;
                if (h.batteryAcc >= 1f)
                {
                    int sec = Mathf.FloorToInt(h.batteryAcc);
                    h.batteryAcc -= sec;
                    int batteryLeft = lamp.AddCounter(EquipState.Battery, -sec);
                    if (batteryLeft <= 0)
                    {
                        lamp.SetCounter(EquipState.Battery, 0);
                        lamp.SetFlag(EquipState.Lit, false);
                        h.beam.enabled = false;
                        Say(eq.flame ? "O isqueiro ficou sem fluido." : "A lanterna ficou sem pilhas.");
                        Play(ProceduralAudio.DryClick(), 0.7f);
                        return;
                    }
                }
                frac = Mathf.Clamp01(lamp.GetCounter(EquipState.Battery) / (float)eq.batterySeconds);
            }

            float k = Mathf.InverseLerp(0.2f, 0f, frac);               // 0 = bateria boa, 1 = acabando
            float intensity = eq.lightIntensity * Mathf.Lerp(1f, 0.55f, k);
            if (k > 0f)
            {
                float n = Mathf.PerlinNoise(Time.time * 15f, h.seed);
                if (n < 0.15f + 0.45f * k) intensity *= 0.12f;         // falha cada vez mais
            }
            if (eq.flame) intensity *= Mathf.Lerp(0.72f, 1.12f, Mathf.PerlinNoise(Time.time * 9f, h.seed + 7f));   // chama tremendo
            h.beam.intensity = intensity;
        }

        // ------------------------------------------------------------------ o feixe como pista para o perseguidor
        /// <summary>Onde está a lanterna acesa de um jogador e para onde ela aponta (lido pela visão de perseguidores com detectsFlashlightBeam).</summary>
        public struct BeamInfo
        {
            /// <summary>Posição da luz no mundo (perto da mão do jogador: onde o jogador está).</summary>
            public Vector3 origin;
            /// <summary>Direção do feixe.</summary>
            public Vector3 direction;
            public float range;
            /// <summary>Abertura total do cone, em graus.</summary>
            public float spotAngle;
            /// <summary>Intensidade atual em relação à normal (0..1): a luz falhando quase não denuncia.</summary>
            public float strength;
        }

        static readonly List<EquipmentController> all = new List<EquipmentController>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); }

        /// <summary>O feixe da lanterna acesa deste jogador. False se ele não tem lanterna acesa (apagada, guardada, sem pilhas, morto).</summary>
        public static bool TryGetBeam(PlayerContext p, out BeamInfo info)
        {
            info = new BeamInfo();
            if (p == null) return false;
            for (int i = 0; i < all.Count; i++)
            {
                EquipmentController c = all[i];
                if (c == null || c.player != p) continue;
                return c.GetBeam(out info);
            }
            return false;
        }

        bool GetBeam(out BeamInfo info)
        {
            info = new BeamInfo();
            HandState h = LampHand();
            if (h == null || h.beam == null || !h.beam.enabled) return false;
            if (h.item.data.equip.flame) return false;          // a chama do isqueiro não é um feixe que aponta
            float normal = Mathf.Max(0.01f, h.item.data.equip.lightIntensity);
            info.strength = Mathf.Clamp01(h.beam.intensity / normal);
            info.origin = h.beam.transform.position;
            info.direction = h.beam.transform.forward;
            info.range = h.beam.range;
            info.spotAngle = h.beam.spotAngle;
            return true;
        }

        // ------------------------------------------------------------------ pose do modelo na mão (balanço, golpe, coice, recarga)
        void TickViewModel(HandState h, float dt)
        {
            h.kick = Mathf.MoveTowards(h.kick, 0f, dt * (tremor != null ? tremor.KickRecoverSpeed(7f) : 7f));      // com a mão tremendo, o coice assenta mais devagar

            if (h.root == null || h.item == null || !h.root.gameObject.activeSelf) return;
            ItemEquip eq = Eq(h);
            if (eq == null) return;
            float aim = AimFor(h);
            float mirror = h.side == HandSide.Left ? -1f : 1f;      // a mão esquerda é o espelho da direita
            bool two = TwoHanded(h);

            if (eq.kind == EquipKind.Flashlight)
            {
                // lanterna: parada na mão (espelhada na esquerda), só com o tremor do batimento; o feixe acompanha a mão
                Vector3 lampPos = eq.heldPosition;
                lampPos.x *= mirror;
                if (tremor == null) { h.root.localPosition = lampPos; h.root.localRotation = Quaternion.identity; return; }
                Quaternion lq = tremor.Offset(ItemTremor.Channel.Lamp);
                h.root.localPosition = lq * lampPos;
                h.root.localRotation = lq;
                return;
            }

            Vector3 rest = eq.heldPosition;
            rest.x *= mirror * (two ? twoHandSideFactor : 1f);      // com as duas mãos o item vai para perto do centro
            if (two) rest.z += 0.03f;
            Vector3 aimPos = eq.aimPosition;
            aimPos.x *= mirror;
            Vector3 pos = Vector3.Lerp(rest, aimPos, aim);
            Quaternion rot = Quaternion.identity;

            float t = Time.time;
            float sway = 1f - 0.8f * aim;      // mirando, a arma balança menos
            pos += new Vector3(Mathf.Sin(t * 1.3f + (mirror < 0f ? 1.7f : 0f)) * 0.003f, Mathf.Sin(t * 2.1f + (mirror < 0f ? 0.9f : 0f)) * 0.003f, 0f) * sway;     // respiração

            if (h.swingT >= 0f)
            {
                // armar (0..0.3) -> golpear (0.3..0.55) -> voltar
                float s = h.swingT;
                float wind = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s / 0.3f));
                float strike = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - 0.3f) / 0.25f));
                float back = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((s - 0.55f) / 0.45f));
                float a = h.amp;       // golpe forte: arma mais para trás e arco maior
                float pitch = (Mathf.Lerp(0f, -50f, wind) + (95f * strike) - (45f * back)) * a;
                float yaw = (Mathf.Lerp(0f, 28f, wind) - (60f * strike) + (32f * back)) * mirror * a;
                rot = Quaternion.Euler(pitch, yaw, 0f);
                pos += new Vector3(-0.08f * strike * (1f - back) * mirror, -0.05f * strike * (1f - back), 0.18f * strike * (1f - back)) * a;
                pos += new Vector3(0.05f * mirror * wind * (1f - strike), 0.03f * wind * (1f - strike), -0.07f * wind * (1f - strike)) * (a - 1f);
            }
            if (h.reloadT >= 0f)
            {
                float d = Mathf.Sin(Mathf.Clamp01(h.reloadT) * Mathf.PI);
                pos += new Vector3(0f, -0.22f * d, -0.04f * d);
                rot = rot * Quaternion.Euler(38f * d, 0f, 12f * d * mirror);
            }
            if (h.styleT >= 0f)
            {
                // troca de estilo: a arma desce, gira de lado (é aí, no meio, que a pegada muda) e volta na pegada nova
                float d = Mathf.Sin(Mathf.Clamp01(h.styleT) * Mathf.PI);
                pos += new Vector3(-0.04f * d * mirror, -0.26f * d, -0.08f * d);
                rot = rot * Quaternion.Euler(50f * d, -35f * d * mirror, 65f * d * mirror);
            }
            pos += new Vector3(0f, 0.012f * h.kick, -0.07f * h.kick);
            rot = rot * Quaternion.Euler(-9f * h.kick, 0f, 0f);

            if (eq.kind == EquipKind.Throwable)
            {
                // braço para trás e para cima enquanto carrega; ao soltar, vai para a frente e volta
                if (!h.charging) h.windT = Mathf.MoveTowards(h.windT, 0f, dt * 5f);
                float rel = 0f;
                if (h.releaseT >= 0f)
                {
                    h.releaseT += dt / 0.28f;
                    if (h.releaseT >= 1f) h.releaseT = -1f;
                    else rel = Mathf.Sin(h.releaseT * Mathf.PI);
                }
                float w = Mathf.SmoothStep(0f, 1f, h.windT);
                pos += new Vector3(0.05f * mirror * w, 0.12f * w - 0.05f * rel, -0.14f * w + 0.28f * rel);
                rot = rot * Quaternion.Euler(-35f * w + 70f * rel, 0f, -10f * w * mirror);
            }

            if (tremor != null)
            {
                // o modelo inteiro gira em torno do olho: é por onde ele aponta que o tiro sai (ver Fire)
                Quaternion q = eq.kind == EquipKind.Firearm ? tremor.FirearmOffset(aim, eq.pellets) : tremor.Offset(ItemTremor.Channel.Melee);
                pos = q * pos;
                rot = q * rot;
            }

            h.root.localPosition = pos;
            h.root.localRotation = rot;
        }

        // ------------------------------------------------------------------ acertos
        bool IsOwn(Collider c)
        {
            if (c == null) return true;
            Transform t = c.transform;
            if (player != null && t.IsChildOf(player.transform)) return true;
            if (right.root != null && t.IsChildOf(right.root)) return true;
            if (left.root != null && t.IsChildOf(left.root)) return true;
            return false;
        }

        static readonly System.Comparison<RaycastHit> ByDistance = (a, b) => a.distance.CompareTo(b.distance);

        bool FirstHit(RaycastHit[] hits, out RaycastHit best)
        {
            System.Array.Sort(hits, ByDistance);
            for (int i = 0; i < hits.Length; i++)
            {
                if (IsOwn(hits[i].collider)) continue;
                best = hits[i];
                return true;
            }
            best = default(RaycastHit);
            return false;
        }

        void ApplyHit(RaycastHit hit, Vector3 dir, float damage, ItemInstance weapon, bool ranged, bool heavy = false)
        {
            Collider c = hit.collider;
            Vector3 point = hit.distance <= 0f ? cam.transform.position + dir * 0.6f : hit.point;

            ItemHit info = new ItemHit { attacker = owner, weapon = weapon, damage = damage, point = point, direction = dir, ranged = ranged, heavy = heavy };
            IItemHittable[] hittables = c.GetComponentsInParent<IItemHittable>();
            for (int i = 0; i < hittables.Length; i++) hittables[i].OnItemHit(info);

            IDamageable dmg = c.GetComponentInParent<IDamageable>();
            if (dmg != null) dmg.ApplyDamage(new DamageInfo(damage, DamageType.Physical, player.gameObject));

            Rigidbody rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) rb.AddForceAtPosition(dir * damage * hitImpulsePerDamage, point, ForceMode.Impulse);

            ItemFx.Impact(c, point, hit.distance <= 0f ? -dir : hit.normal, ranged, heavy);
        }

        void Emit(float radius, NoiseKind kind)
        {
            if (radius > 0f) NoiseSystem.Emit(transform.position, radius, kind, player.gameObject);
        }

        // ------------------------------------------------------------------ arma branca (toque = golpe fraco, segurar e soltar = golpe forte)
        bool CanSwing(HandState h, ItemEquip eq)
        {
            if (h.busy || Time.time < h.nextAttack || !EnsureCamera()) return false;
            if (eq.durability > 0 && EquipState.DurabilityOf(h.item) <= 0) { Say("Está quebrado."); return false; }
            return true;
        }

        void UpdateMelee(HandState h, ItemEquip eq)
        {
            if (!eq.heavyAttack)
            {
                // sem golpe forte: sai assim que aperta (o jeito antigo)
                if (UsePressed(h) && CanSwing(h, eq)) h.action = StartCoroutine(MeleeRoutine(h, h.item, eq, false, 0f));
                return;
            }

            if (h.charging)
            {
                h.chargeT += Time.deltaTime;
                TickCharge(h, eq);
                if (!UseHeld(h)) ReleaseCharge(h, eq);
                return;
            }
            if (UsePressed(h) && CanSwing(h, eq))
            {
                h.charging = true;
                h.chargeT = 0f;
                h.heavyReady = false;
            }
        }

        /// <summary>
        /// Segurando o botão: a arma vai para trás. Até 'heavyHoldSeconds' ela chega na metade do caminho (soltar agora dá o golpe fraco);
        /// passando disso ela termina de armar, a pose aumenta e um aviso sonoro marca que o golpe forte está pronto.
        /// </summary>
        void TickCharge(HandState h, ItemEquip eq)
        {
            float hold = Mathf.Max(0.05f, eq.heavyHoldSeconds);
            float ready = Mathf.Clamp01((h.chargeT - hold) / 0.25f);
            float p = Mathf.Clamp01(h.chargeT / hold);
            h.swingT = 0.3f * (0.5f * p + 0.5f * ready);       // 0..0.3 é a fase de armar da pose
            h.amp = 1f + 0.35f * ready;
            if (!h.heavyReady && h.chargeT >= hold)
            {
                h.heavyReady = true;
                Play(ProceduralAudio.Swing(), 0.3f);
                CameraImpulse.Recoil(this, 0.08f, 0.05f);
            }
        }

        void ReleaseCharge(HandState h, ItemEquip eq)
        {
            bool heavy = h.heavyReady;
            float start = Mathf.Max(0f, h.swingT);
            h.charging = false; h.heavyReady = false; h.chargeT = 0f;
            h.action = StartCoroutine(MeleeRoutine(h, h.item, eq, heavy, start));
        }

        void CancelCharge(HandState h)
        {
            if (!h.charging) return;
            h.charging = false; h.heavyReady = false; h.chargeT = 0f;
            h.swingT = -1f; h.amp = 1f;
        }

        IEnumerator MeleeRoutine(HandState h, ItemInstance weapon, ItemEquip eq, bool heavy, float startT)
        {
            h.busy = true;
            h.amp = heavy ? 1.35f : 1f;
            Play(ProceduralAudio.Swing(), heavy ? 0.95f : 0.7f);
            float dur = Mathf.Max(0.15f, eq.swingSeconds) * (heavy ? Mathf.Max(1f, eq.heavySwingMultiplier) : 1f);
            float t = Mathf.Clamp01(startT) * dur;
            bool struck = false, hit = false;
            while (t < dur)
            {
                t += Time.deltaTime;
                h.swingT = Mathf.Clamp01(t / dur);
                if (!struck && h.swingT >= 0.45f)
                {
                    struck = true;
                    hit = DoMeleeHit(weapon, eq, heavy);
                    if (h.item != weapon) break;       // o item quebrou ou saiu da mão
                    TryMisfire(h, weapon, heavy, hit); // coronhada com arma carregada: às vezes ela dispara
                }
                yield return null;
            }
            h.swingT = -1f;
            h.amp = 1f;
            h.busy = false;
            h.action = null;
            // errar um golpe forte deixa a mão aberta por mais tempo
            h.nextAttack = Time.time + (heavy ? (hit ? 0.25f : 0.5f) : 0.1f);
        }

        /// <summary>Devolve true se o golpe acertou alguma coisa.</summary>
        bool DoMeleeHit(ItemInstance weapon, ItemEquip eq, bool heavy)
        {
            Transform ct = cam.transform;
            Vector3 dir = ct.forward;
            if (tremor != null) dir = ct.rotation * (tremor.MeleeStrike() * Vector3.forward);      // a mão tremendo desvia o golpe
            Emit(eq.noise * (heavy ? Mathf.Max(1f, eq.heavyNoiseMultiplier) : 1f), NoiseKind.Impact);
            CameraImpulse.Recoil(this, heavy ? 0.45f : 0.25f, heavy ? 0.25f : 0.15f);

            float radius = Mathf.Max(0.05f, eq.hitRadius) * (heavy ? 1.3f : 1f);
            RaycastHit[] hits = Physics.SphereCastAll(ct.position, radius, dir, Mathf.Max(0.3f, eq.range), hitMask, QueryTriggerInteraction.Ignore);
            RaycastHit best;
            if (!FirstHit(hits, out best)) return false;                    // acertou o ar

            float damage = eq.damage * (heavy ? Mathf.Max(1f, eq.heavyDamageMultiplier) : 1f);
            damage *= WoodFactor(best.collider, eq);                        // machado contra madeira
            ApplyHit(best, dir, damage, weapon, false, heavy);
            TryBleed(best.collider, eq);                                    // cano enferrujado
            Play(eq.useSound != null ? eq.useSound : ProceduralAudio.Thud(), heavy ? 1f : 0.9f);
            DynamicHeadBob bob = PlayerRef.Find<DynamicHeadBob>(this);
            if (bob != null) bob.AddTrauma(heavy ? 0.3f : 0.18f);

            if (eq.durability > 0)
            {
                EquipState.Ensure(weapon);
                int cost = heavy ? Mathf.Max(1, eq.heavyDurabilityCost) : 1;
                int remaining = weapon.AddCounter(EquipState.Durability, -cost);
                if (remaining <= 0)
                {
                    Say(weapon.GetName(this) + " quebrou!");
                    owner.ConsumeHeld(weapon);          // tira da mão (o evento desliga o modelo) e some da mochila; item carregado só some
                    BreakCut(eq, dir);                  // o caco de vidro corta quem segura (por último: pode matar)
                }
                else if (remaining <= Mathf.Max(1, eq.durability / 5)) Say(weapon.GetName(this) + " está quase quebrando.");
            }
            return true;
        }

        // ------------------------------------------------------------------ arremessável (garrafa, sinalizador, rádio)
        static float ThrowFull(ItemEquip eq) { return Mathf.Max(0.05f, eq.throwChargeSeconds); }

        /// <summary>Força do arremesso agora (0..1): o toque rápido vale 'throwMinPower' e segurar o botão sobe até 1.</summary>
        float ThrowPower(HandState h, ItemEquip eq)
        {
            return Mathf.Lerp(Mathf.Clamp01(eq.throwMinPower), 1f, Mathf.Clamp01(h.chargeT / ThrowFull(eq)));
        }

        /// <summary>Tocar o botão joga fraco (perto); segurar carrega a força e soltar joga. Cada arremesso gasta uma unidade da pilha.</summary>
        void UpdateThrowable(HandState h, ItemEquip eq)
        {
            if (h.charging)
            {
                h.chargeT += Time.deltaTime;
                h.windT = Mathf.Clamp01(h.chargeT / ThrowFull(eq));
                if (!h.heavyReady && h.chargeT >= ThrowFull(eq))
                {
                    h.heavyReady = true;                      // força cheia: um estalinho de aviso
                    Play(ProceduralAudio.DryClick(), 0.25f);
                }
                if (!UseHeld(h)) ReleaseThrow(h, eq);
                return;
            }
            if (h.busy || Time.time < h.nextAttack || !EnsureCamera() || !UsePressed(h)) return;
            h.charging = true;
            h.chargeT = 0f;
            h.heavyReady = false;
        }

        void ReleaseThrow(HandState h, ItemEquip eq)
        {
            float power = ThrowPower(h, eq);
            h.charging = false; h.heavyReady = false; h.chargeT = 0f;
            h.releaseT = 0f;
            h.nextAttack = Time.time + 0.45f;
            DoThrow(h, eq, power);
        }

        void DoThrow(HandState h, ItemEquip eq, float power)
        {
            ItemInstance it = h.item;
            if (it == null || it.data == null) return;
            Transform ct = cam.transform;
            Vector3 dir = ct.forward;
            if (tremor != null) dir = ct.rotation * (tremor.MeleeStrike() * Vector3.forward);     // a mão tremendo desvia o arremesso
            dir = (dir + Vector3.up * Mathf.Max(0f, eq.throwArc)).normalized;

            // sai da frente do corpo, do lado da mão; com parede colada, sai logo antes dela (não nasce dentro)
            float side = h.side == HandSide.Left ? -1f : 1f;
            Vector3 origin = ct.position + ct.forward * 0.5f + ct.right * (0.12f * side) - ct.up * 0.1f;
            RaycastHit wall;
            if (Physics.SphereCast(ct.position, 0.1f, ct.forward, out wall, 0.55f, hitMask, QueryTriggerInteraction.Ignore) && !IsOwn(wall.collider))
                origin = ct.position + ct.forward * Mathf.Max(0.05f, wall.distance - 0.1f);

            float speed = Mathf.Max(1f, eq.throwSpeed) * power;
            ThrownDistraction.Launch(it.data, origin, dir * speed, player.transform);

            Play(ProceduralAudio.Swing(), 0.35f + 0.3f * power);
            CameraImpulse.Recoil(this, 0.08f + 0.1f * power, 0.1f);
            ConsumeThrown(it);              // por último: com a pilha acabada a mão fica sem item
        }

        /// <summary>Gasta uma unidade do que foi jogado. Acabou a pilha: a mão fica vazia e o item sai da mochila.</summary>
        void ConsumeThrown(ItemInstance it)
        {
            string itemName = it.GetName(this);
            if (it.stack > 1)
            {
                it.stack--;
                it.NotifyModified();
                return;
            }
            owner.ConsumeHeld(it);          // o evento tira o modelo da mão; sai da mochila (ou, se era carregado, só some)
            Say(itemName + ": acabou.");
        }

        // ------------------------------------------------------------------ arma de fogo
        void TryFire(HandState h)
        {
            if (h.busy || Time.time < h.nextAttack || !EnsureCamera()) return;
            ItemEquip eq = Eq(h);
            EquipState.Ensure(h.item);

            int ammo = h.item.GetCounter(EquipState.Ammo);
            if (ammo <= 0)
            {
                h.nextAttack = Time.time + 0.35f;
                Play(eq.emptySound != null ? eq.emptySound : ProceduralAudio.DryClick(), 0.8f);
                int reserve = ReserveOf(eq);
                Say(reserve > 0 ? "Sem balas no carregador — R para recarregar." : "Sem munição.");
                return;
            }

            h.item.SetCounter(EquipState.Ammo, ammo - 1);
            h.nextAttack = Time.time + 1f / Mathf.Max(0.2f, eq.shotsPerSecond);
            Fire(h, h.item, eq);
        }

        void Fire(HandState h, ItemInstance weapon, ItemEquip eq)
        {
            Transform ct = cam.transform;
            int pellets = Mathf.Max(1, eq.pellets);
            float aim = AimFor(h);
            bool two = TwoHanded(h);
            bool oneHandHeavy = eq.IsHeavy && !two;

            // para onde a arma realmente aponta: a câmera + a deriva da mão (a mesma que o modelo mostra em TickViewModel)
            Quaternion aimQ = ct.rotation;
            if (tremor != null) aimQ = ct.rotation * tremor.FirearmOffset(aim, pellets);
            Vector3 baseDir = aimQ * Vector3.forward;
            Vector3 baseUp = aimQ * Vector3.up;
            float spread = CurrentSpread(h, eq);        // movimento, tiros seguidos, mira, pegada e tremor: o mesmo cone que a mira na tela mostra

            for (int i = 0; i < pellets; i++)
            {
                Vector3 dir = baseDir;
                if (spread > 0.001f)
                {
                    Quaternion cone = Quaternion.AngleAxis(Random.Range(0f, 360f), baseDir) * Quaternion.AngleAxis(Random.Range(0f, spread), baseUp);
                    dir = cone * baseDir;
                }
                RaycastHit[] hits = Physics.RaycastAll(ct.position, dir, Mathf.Max(1f, eq.range), hitMask, QueryTriggerInteraction.Ignore);
                RaycastHit best;
                if (FirstHit(hits, out best)) ApplyHit(best, dir, eq.damage, weapon, true);
            }

            // cada tiro abre a mira para o próximo (o primeiro tiro depois de parar é o mais certeiro)
            h.bloom = Mathf.Min(Mathf.Max(0f, eq.bloomMax), h.bloom + Mathf.Max(0f, eq.bloomPerShot));

            bool heavy = pellets > 1;
            Play(eq.useSound != null ? eq.useSound : (heavy ? ProceduralAudio.ShotgunShot() : ProceduralAudio.Gunshot()), 1f);
            if (h.muzzle != null) { h.muzzle.enabled = true; h.muzzleOffAt = Time.time + muzzleFlashSeconds; ItemFx.Muzzle(h.muzzle.transform.position, baseDir, pellets > 1); }

            // coice: duas mãos seguram melhor; arma pesada com uma mão só tem o coice exagerado (passa de 1, a câmera e o modelo sobem mais)
            float recoilMul = two ? twoHandRecoilFactor : (oneHandHeavy ? Mathf.Max(1f, eq.oneHandRecoilMultiplier) : 1f);
            h.kick = Mathf.Clamp(recoilMul, 0.7f, 2.2f);
            CameraImpulse.Recoil(this, eq.recoil * recoilMul, oneHandHeavy ? 0.7f : 0.35f);
            DynamicHeadBob bob = PlayerRef.Find<DynamicHeadBob>(this);
            if (bob != null) bob.AddTrauma(Mathf.Clamp01(0.12f + eq.recoil * recoilMul * 0.2f));
            HeartbeatComponent heart = PlayerRef.Find<HeartbeatComponent>(this);
            if (heart != null) heart.Boost(6f, 3f);
            Emit(eq.noise, NoiseKind.Gunshot);

            if (oneHandHeavy) OneHandAftermath(h, weapon, eq);      // por último: a arma pode sair da mão e 'h' deixa de ter item
        }

        /// <summary>Tiro com arma pesada numa mão só: às vezes o coice arranca a arma da mão; senão, de tempos em tempos, lembra do G.</summary>
        void OneHandAftermath(HandState h, ItemInstance weapon, ItemEquip eq)
        {
            float chance = Mathf.Clamp01(eq.oneHandDropChance * (1f + 0.5f * (tremor != null ? tremor.Tremor01 : 0f)));     // mão tremendo segura pior
            if (chance > 0f && Random.value < chance) { FlingFromHand(h, weapon); return; }
            if (oneHandHintSeconds > 0f && Time.unscaledTime >= nextHint)
            {
                nextHint = Time.unscaledTime + oneHandHintSeconds;
                Say("Coice forte com uma mão só: segure com as duas (G).");
            }
        }

        /// <summary>A arma escapa da mão: sai pelo lado e para cima, cai no chão perto do jogador (e pode ser pega de novo) e o barulho atrai quem estiver por perto.</summary>
        void FlingFromHand(HandState h, ItemInstance weapon)
        {
            string weaponName = weapon.GetName(this);
            float side = h.side == HandSide.Left ? -1f : 1f;
            Transform ct = cam.transform;
            Vector3 ahead = Vector3.ProjectOnPlane(ct.forward, Vector3.up);
            ahead = ahead.sqrMagnitude > 0.001f ? ahead.normalized : Vector3.forward;

            WorldItem dropped = owner.Drop(weapon);
            if (dropped != null)
                dropped.Throw(Vector3.up * 3.4f + ct.right * side * 2.2f + ahead * 0.6f, Random.onUnitSphere * 9f);
            else
                owner.Unequip(weapon);          // item que não pode ficar no cenário: só sai da mão e continua na mochila

            Say(weaponName + " escapou da sua mão!");
            Play(ProceduralAudio.Thud(), 0.9f);
            Emit(12f, NoiseKind.Item);
        }

        int ReserveOf(ItemEquip eq)
        {
            return eq.ammoItem == null ? int.MaxValue : owner.CountOf(eq.ammoItem.Id);
        }

        /// <summary>R: recarrega a arma da mão direita; se ela não precisa (ou não é de fogo), a da esquerda.</summary>
        void TryReloadAny()
        {
            string msg = null;
            HandState[] order = { right, left };
            for (int i = 0; i < order.Length; i++)
            {
                HandState h = order[i];
                if (!Usable(h) || !IsBaseFirearm(h)) continue;       // recarrega em qualquer estilo (dá para municiar a espingarda no modo coronhada)
                string why = ReloadBlockedReason(h);
                if (why == null)
                {
                    h.action = StartCoroutine(ReloadRoutine(h, h.item, h.item.data.equip));
                    return;
                }
                if (msg == null) msg = why;
            }
            if (msg != null) Say(msg);
        }

        /// <summary>Nulo = pode recarregar. Senão, o motivo (vazio = sem aviso).</summary>
        string ReloadBlockedReason(HandState h)
        {
            if (h.busy) return "";
            ItemEquip eq = h.item.data.equip;
            EquipState.Ensure(h.item);
            if (h.item.GetCounter(EquipState.Ammo) >= eq.magazineSize) return "O carregador já está cheio.";
            if (eq.IsHeavy && !TwoHanded(h)) return "Precisa das duas mãos para recarregar (G).";
            if (ReserveOf(eq) <= 0) return "Sem munição na mochila.";
            return null;
        }

        IEnumerator ReloadRoutine(HandState h, ItemInstance weapon, ItemEquip eq)
        {
            h.busy = true; h.reloading = true;
            Play(eq.reloadSound != null ? eq.reloadSound : ProceduralAudio.ReloadClack(), 0.9f);
            Emit(Mathf.Min(8f, eq.noise * 0.15f), NoiseKind.Item);
            float dur = Mathf.Max(0.3f, eq.reloadSeconds) * (tremor != null ? tremor.ReloadMultiplier : 1f);      // mãos trêmulas encaixam o carregador mais devagar
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                h.reloadT = Mathf.Clamp01(t / dur);
                // guardou a arma, a outra mão passou a segurar com as duas, ou soltou uma arma pesada: cancela
                if (h.item != weapon || !owner.IsEquipped(weapon) || !Usable(h) || (eq.IsHeavy && !TwoHanded(h))) { StopAction(h); yield break; }
                yield return null;
            }

            int need = eq.magazineSize - weapon.GetCounter(EquipState.Ammo);
            int take = eq.ammoItem == null ? need : Mathf.Min(need, owner.CountOf(eq.ammoItem.Id));
            if (take > 0)
            {
                if (eq.ammoItem != null) take = owner.RemoveItem(eq.ammoItem.Id, take);
                weapon.AddCounter(EquipState.Ammo, take);
            }
            h.reloadT = -1f; h.reloading = false; h.busy = false; h.action = null;
            h.nextAttack = Time.time + 0.15f;
        }

        // ------------------------------------------------------------------ estilos de uso (V): tiro <-> coronhada
        /// <summary>
        /// R / X (controle) e V. Sem item com estilos na mão, R recarrega na hora (como sempre). Com estilos: o toque recarrega ao soltar e
        /// SEGURAR troca o estilo (no controle também dá pelo Switch mode). V troca direto.
        /// </summary>
        void TickReloadAndStyleKeys()
        {
            if (ItemInput.Pressed(input.SwitchStyle)) BeginStyleSwitch();

            if (ItemInput.Pressed(input.Reload) && !YieldsToInteract())
            {
                if (StyledHand() == null) { TryReloadAny(); reloadDown = -1f; }
                else { reloadDown = Time.unscaledTime; reloadHoldDone = false; }
            }
            if (reloadDown < 0f) return;
            if (!ItemInput.Held(input.Reload))
            {
                if (!reloadHoldDone) TryReloadAny();
                reloadDown = -1f;
                return;
            }
            if (!reloadHoldDone && Time.unscaledTime - reloadDown >= Mathf.Max(0.15f, styleHoldSeconds))
            {
                reloadHoldDone = true;
                BeginStyleSwitch();
            }
        }

        /// <summary>
        /// No controle X é Interagir e Recarregar ao mesmo tempo: se há algo na mira que usa o Interagir (pegar, abrir...), ele tem prioridade
        /// e o recarregar não acontece neste aperto. A decisão vale no aperto (quem segura depois não muda de ideia).
        /// </summary>
        bool YieldsToInteract()
        {
            if (player == null || player.Input == null || player.Interactor == null) return false;
            return player.Input.InteractPressed && player.Interactor.HasInteractFocus;
        }

        /// <summary>O item da mão 'side' tem outro estilo de uso e a mão está livre para trocar (usado pelo Switch mode).</summary>
        public bool CanSwitchStyleOf(HandSide side)
        {
            if (!ready || side == HandSide.None) return false;
            HandState h = side == HandSide.Left ? left : right;
            return CanStyle(h) && !h.busy && h.styleT < 0f;
        }

        /// <summary>Troca o estilo de uso do item da mão 'side' (tiro &lt;-&gt; coronhada...). False se não dá agora.</summary>
        public bool SwitchStyleOf(HandSide side)
        {
            if (!CanSwitchStyleOf(side)) return false;
            return StartStyle(side == HandSide.Left ? left : right);
        }

        /// <summary>Nome do estilo para o qual o item da mão 'side' passa na próxima troca (vazio se não tem estilos).</summary>
        public string NextStyleLabelOf(HandSide side)
        {
            ItemInstance it = side == HandSide.Left ? left.item : right.item;
            if (it == null || it.data == null || it.data.equip == null || !it.data.equip.HasStyles) return "";
            int next = (EquipState.StyleOf(it) + 1) % Mathf.Max(1, it.data.equip.StyleCount);
            return it.data.equip.StyleLabel(next);
        }

        /// <summary>A primeira mão utilizável cujo item tem outro estilo de uso (nas duas mãos, a que segura). Null se nenhuma.</summary>
        HandState StyledHand()
        {
            if (Usable(right) && HasStyles(right)) return right;
            if (Usable(left) && HasStyles(left)) return left;
            return null;
        }

        static bool HasStyles(HandState h)
        {
            return h.item != null && h.item.data != null && h.item.data.equip != null && h.item.data.equip.HasStyles;
        }

        /// <summary>A mão pode trocar de estilo: o item dela tem outro estilo e ela não está guardada.</summary>
        bool CanStyle(HandState h) { return Usable(h) && HasStyles(h); }

        /// <summary>
        /// V (ou segurar Recarregar). Só um item pode trocar de estilo (um item só, um item nas duas mãos, ou o outro não tem estilos):
        /// troca na hora. Os dois podem: o jogador indica qual, com o botão da mão (esquerdo / LT ou direito / RT). V de novo ou Voltar cancela.
        /// </summary>
        public void BeginStyleSwitch()
        {
            if (!ready) return;
            if (Time.unscaledTime < stylePickUntil) { CancelStylePick(); return; }
            bool r = CanStyle(right), l = CanStyle(left);
            if (r && l) { OpenStylePick(); return; }
            if (r || l) { StartStyle(r ? right : left); return; }       // mão ocupada: nada acontece, o jogador aperta de novo
            if (right.item != null || left.item != null) Say("Não há outro jeito de usar isto.");
        }

        void OpenStylePick()
        {
            stylePickUntil = Time.unscaledTime + 5f;
            dropPickUntil = -1f;                    // uma pergunta de cada vez
            CancelCharge(right); CancelCharge(left);
            string l = InvUI.Truncate(left.item.GetName(this), 18), r = InvUI.Truncate(right.item.GetName(this), 18);
            string msg = input.UsesMouse
                ? "Mudar o estilo de qual?  clique ESQUERDO: " + l + "  •  DIREITO: " + r
                : "Mudar o estilo de qual?  LT: " + l + "  •  RT: " + r;
            if (hud != null) hud.Notify(msg, 5f);
        }

        void CancelStylePick()
        {
            stylePickUntil = -1f;
            stylePickFrame = Time.frameCount;
            Say("Escolha cancelada.");
        }

        /// <summary>
        /// Espera o jogador indicar qual item muda de estilo. Devolve true enquanto a pergunta está aberta (e no quadro em que foi
        /// respondida): quem chama não deve tratar o clique como ataque.
        /// </summary>
        bool TickStylePick()
        {
            if (Time.unscaledTime >= stylePickUntil) return stylePickFrame == Time.frameCount;
            if (!CanStyle(right) || !CanStyle(left)) { stylePickUntil = -1f; return false; }       // um dos itens saiu da mão
            HandState chosen = null;
            if (ItemInput.Pressed(input.UseLeft)) chosen = left;
            else if (ItemInput.Pressed(input.UseRight)) chosen = right;
            if (chosen != null)
            {
                stylePickUntil = -1f;
                stylePickFrame = Time.frameCount;
                if (!StartStyle(chosen)) Say("Essa mão está ocupada.");
            }
            else if (ItemInput.Pressed(input.Cancel)) CancelStylePick();
            return true;
        }

        /// <summary>Começa a troca de estilo na mão 'h'. False se ela está golpeando, recarregando ou já trocando.</summary>
        bool StartStyle(HandState h)
        {
            if (h.busy || h.styleT >= 0f) return false;
            CancelCharge(h);
            h.releaseT = -1f; h.windT = 0f;
            h.action = StartCoroutine(StyleRoutine(h, h.item));
            return true;
        }

        IEnumerator StyleRoutine(HandState h, ItemInstance weapon)
        {
            ItemEquip b = weapon.data.equip;
            int to = (EquipState.StyleOf(weapon) + 1) % Mathf.Max(1, b.StyleCount);
            float dur = Mathf.Max(0.2f, b.styleSwitchSeconds) * (tremor != null ? tremor.ReloadMultiplier : 1f);      // mãos trêmulas demoram mais
            h.busy = true;
            h.styleT = 0f;
            Play(ProceduralAudio.DryClick(), 0.45f);
            CameraImpulse.Recoil(this, 0.06f, 0.08f);
            bool applied = false;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                h.styleT = Mathf.Clamp01(t / dur);
                // o item saiu da mão, ficou guardado (a outra mão pegou com as duas) ou o jogador morreu: para (o estilo só muda se já passou do meio)
                if (h.item != weapon || !Usable(h)) { if (h.item == weapon) StopAction(h); yield break; }
                if (!applied && h.styleT >= 0.5f)
                {
                    applied = true;
                    weapon.SetCounter(EquipState.Style, to);
                    weapon.NotifyModified();
                    ApplyStyleModel(h);
                    Play(ProceduralAudio.ReloadClack(), 0.55f);
                    Emit(3f, NoiseKind.Item);
                }
                yield return null;
            }
            h.styleT = -1f;
            h.busy = false;
            h.action = null;
            h.nextAttack = Time.time + 0.1f;
            Say(weapon.GetName(this) + ": " + EquipState.StyleLabel(weapon));
        }

        /// <summary>Gira o modelo da mão para a pegada do estilo atual (a posição já vem de Eq(h) a cada quadro). Zera a abertura da mira.</summary>
        void ApplyStyleModel(HandState h)
        {
            ItemEquip eq = Eq(h);
            if (eq == null) return;
            if (h.model != null) h.model.localRotation = Quaternion.Euler(eq.heldEuler);
            if (h.bodyModel != null) h.bodyModel.transform.localRotation = BodyModelRotation(h, eq);
            h.bloom = 0f;
            CancelCharge(h);
        }

        /// <summary>Depois de um golpe no estilo arma branca de uma arma de FOGO carregada: chance de ela disparar sozinha (EquipStyle.misfireChance).</summary>
        void TryMisfire(HandState h, ItemInstance weapon, bool heavy, bool hit)
        {
            if (weapon == null || weapon.data == null || weapon.data.equip == null || weapon.data.equip.kind != EquipKind.Firearm) return;
            EquipStyle s = weapon.data.equip.GetStyle(EquipState.StyleOf(weapon));
            if (s == null || s.misfireChance <= 0f) return;
            if (s.misfireOnlyOnHit && !hit) return;
            if (EquipState.AmmoOf(weapon) <= 0) return;                     // descarregada: nunca dispara
            float chance = s.misfireChance * (heavy ? Mathf.Max(1f, s.heavyMisfireMultiplier) : 1f);
            if (tremor != null) chance *= 1f + 0.5f * tremor.Tremor01;     // mão tremendo aperta o gatilho sem querer com mais facilidade
            if (Random.value < Mathf.Clamp01(chance)) Misfire(h, weapon, s);
        }

        /// <summary>
        /// O tiro acidental: gasta uma bala do carregador. Pode acertar QUEM SEGURA a arma (EquipStyle.selfHitChance); senão sai com o dano e
        /// os projéteis da arma para TRÁS (o cano aponta para trás na coronhada) ou para a frente, num cone bem aberto, e acerta o que estiver
        /// no caminho, inclusive outros jogadores. Barulho e coice de um tiro de verdade.
        /// </summary>
        void Misfire(HandState h, ItemInstance weapon, EquipStyle s)
        {
            if (!EnsureCamera()) return;
            ItemEquip b = weapon.data.equip;
            EquipState.Ensure(weapon);
            int ammo = weapon.GetCounter(EquipState.Ammo);
            if (ammo <= 0) return;
            weapon.SetCounter(EquipState.Ammo, ammo - 1);
            weapon.NotifyModified();

            Transform ct = cam.transform;
            Vector3 flat = Vector3.ProjectOnPlane(ct.forward, Vector3.up);
            flat = flat.sqrMagnitude > 0.001f ? flat.normalized : Vector3.forward;
            Vector3 aim = s.misfireBackward ? -flat : ct.forward;
            // para onde o cano apontava no meio do golpe: um cone bem aberto em volta da direção escolhida
            aim = Quaternion.AngleAxis(Random.Range(-45f, 45f), Vector3.up) * aim;
            aim = Quaternion.AngleAxis(Random.Range(-25f, 15f), Vector3.Cross(Vector3.up, aim).normalized) * aim;
            Vector3 up = Vector3.Cross(aim, Vector3.Cross(Vector3.up, aim)).normalized;
            if (up.sqrMagnitude < 0.001f) up = Vector3.up;

            int pellets = Mathf.Max(1, b.pellets);
            float spread = Mathf.Max(1f, b.spread * 1.5f);
            Vector3 from = ct.position - ct.up * 0.15f;
            bool selfHit = Random.value < Mathf.Clamp01(s.selfHitChance);
            for (int i = 0; i < pellets && !selfHit; i++)
            {
                Quaternion cone = Quaternion.AngleAxis(Random.Range(0f, 360f), aim) * Quaternion.AngleAxis(Random.Range(0f, spread), up);
                Vector3 dir = cone * aim;
                RaycastHit[] hits = Physics.RaycastAll(from, dir, Mathf.Max(1f, b.range), hitMask, QueryTriggerInteraction.Ignore);
                RaycastHit best;
                if (FirstHit(hits, out best)) ApplyHit(best, dir, b.damage, weapon, true);
            }

            Play(b.useSound != null ? b.useSound : (pellets > 1 ? ProceduralAudio.ShotgunShot() : ProceduralAudio.Gunshot()), 1f);
            if (h.muzzle != null) { h.muzzle.enabled = true; h.muzzleOffAt = Time.time + muzzleFlashSeconds; ItemFx.Muzzle(h.muzzle.transform.position, aim, pellets > 1); }
            h.kick = 1.6f;
            CameraImpulse.Recoil(this, Mathf.Clamp(b.recoil * 1.5f, 0.3f, 2f), 0.8f);
            DynamicHeadBob bob = PlayerRef.Find<DynamicHeadBob>(this);
            if (bob != null) bob.AddTrauma(0.4f);
            HeartbeatComponent heart = PlayerRef.Find<HeartbeatComponent>(this);
            if (heart != null) heart.Boost(14f, 6f);
            if (misfireSanityLoss > 0f)
            {
                SanityComponent san = SanityComponent.Of(this);
                if (san != null) san.Add(-misfireSanityLoss, "misfire");
            }
            Emit(b.noise, NoiseKind.Gunshot);
            Say(weapon.GetName(this) + (selfHit ? " disparou e acertou você!" : " disparou sozinha!"));
            if (selfHit) HurtSelf(b.damage * pellets * Mathf.Max(0f, s.selfDamageMultiplier), s.misfireBackward ? aim : -aim);      // por último: pode matar
        }

        /// <summary>Dano do disparo acidental em quem segura a arma. Vale armadura, invulnerabilidade e o modo deus, como qualquer dano.</summary>
        void HurtSelf(float amount, Vector3 shotDirection)
        {
            if (amount <= 0f) return;
            IDamageable me = player.Stats != null ? player.Stats : PlayerRef.Find<StatsComponent>(this);
            if (me == null || !me.IsAlive) return;
            // sem 'source': não há atacante; a direção do tiro serve para a reação do corpo e a tela de morte
            me.ApplyDamage(new DamageInfo(amount, DamageType.Physical, null, cam.transform.position, shotDirection));
        }

        // ------------------------------------------------------------------ itens carregados (sem mochila)
        /// <summary>Botão da mão com um item carregado sem comportamento próprio: usa a ação principal dele (se tiver).</summary>
        void UseCarried(HandState h)
        {
            if (h.busy || Time.time < h.nextAttack) return;
            ItemInstance it = h.item;
            if (it == null || it.data == null || it.data.PrimaryAction == null) return;
            h.nextAttack = Time.time + 0.3f;
            InventoryOwner.UseResult r = owner.UseItem(it, it.data.PrimaryAction);
            if (!string.IsNullOrEmpty(r.message)) Say(r.message);
        }

        /// <summary>Itens carregados pesados deixam o jogador mais lento (ItemData.carrySpeed): vale o mais lento das duas mãos.</summary>
        void TickCarrySpeed()
        {
            float want = 1f;
            if (right.item != null && owner.IsCarried(right.item)) want = Mathf.Min(want, Mathf.Clamp(right.item.data.carrySpeed, 0.1f, 1f));
            if (left.item != null && owner.IsCarried(left.item)) want = Mathf.Min(want, Mathf.Clamp(left.item.data.carrySpeed, 0.1f, 1f));
            if (player != null && player.IsDead) want = 1f;
            SetCarrySpeed(want);
        }

        void SetCarrySpeed(float mul)
        {
            if (Mathf.Approximately(mul, carrySpeed)) return;
            carrySpeed = mul;
            if (player != null && player.Controller != null) player.Controller.SetSpeedModifier(CarrySpeedKey, mul);
        }

        // ------------------------------------------------------------------ pilhas (IItemUseHandler)
        static bool IsRecharge(ItemUseContext ctx)
        {
            if (ctx == null || ctx.action == null || ctx.action.effects == null) return false;
            for (int i = 0; i < ctx.action.effects.Length; i++)
            {
                ItemEffect e = ctx.action.effects[i];
                if (e != null && e.kind == ItemEffectKind.Message && e.key == "flashlight_recharge") return true;
            }
            return false;
        }

        public bool OnBeforeUse(ItemUseContext ctx)
        {
            if (!IsRecharge(ctx)) return false;
            ItemInstance f = TargetFlashlight();
            if (f == null) { Say("Você não tem uma lanterna."); return true; }
            ItemEquip eq = f.data.equip;
            if (eq.batterySeconds <= 0 || EquipState.BatteryOf(f) >= eq.batterySeconds) { Say("A lanterna já está carregada."); return true; }
            return false;
        }

        public void OnItemMessage(ItemUseContext ctx, string key)
        {
            if (key != "flashlight_recharge") return;
            ItemInstance f = TargetFlashlight();
            if (f == null) return;
            EquipState.Ensure(f);
            f.SetCounter(EquipState.Battery, f.data.equip.batterySeconds);
            Say("Pilhas trocadas.");
            Play(ProceduralAudio.ReloadClack(), 0.5f);
        }

        ItemInstance TargetFlashlight() { ItemInstance l = Lamp; return l != null ? l : FindFlashlight(); }
    }
}
