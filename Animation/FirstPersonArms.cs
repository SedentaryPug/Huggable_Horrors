using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorFPS
{
    /// <summary>
    /// Braços de PRIMEIRA PESSOA: um modelo só de braços (rig Humanoid, ou Generic com nomes do Mixamo) preso à câmera do jogador.
    /// Só o dono os enxerga (os renderers são região <see cref="BodyRegion.FirstPerson"/>; ver BodyVisibility); os outros jogadores
    /// veem o corpo inteiro, com o item na mão do corpo.
    ///
    /// Não precisa de clipes nem de Animator Controller: um IK de dois ossos (braço + antebraço) próprio, rodado no LateUpdate, leva
    /// cada mão até onde o EquipmentController diz que ela segura o item (<see cref="EquipmentController.TryGetHandGrip"/>). Como o
    /// modelo do item já se mexe por código (balanço, golpe forte, coice, recarga, troca de estilo, arremesso, tremor do batimento),
    /// os braços acompanham tudo isso sem nenhuma animação nova. A outra mão apoia o item no modo duas mãos (G) e no item carregado
    /// com as duas mãos. Mão livre: desce para fora da tela. Teclado numérico: a mão aponta o dedo (lê o <see cref="PokeHandIK"/>).
    ///
    /// Com Animator Controller (menu Animation > Create First Person Arms Animator Controller): o Animator dos braços recebe os
    /// MESMOS parâmetros e gatilhos do corpo, no mesmo quadro (vira seguidor do <see cref="PlayerBodyRig"/>; sem corpo, os braços
    /// leem o <see cref="PlayerAnimDriver"/> sozinhos). O IK continua mandando nas mãos que seguram item; estados marcados com a tag
    /// "ArmsClip" (os dois braços), "RightArmClip" ou "LeftArmClip" tiram o IK e deixam o clipe mandar. A mão livre segue o clipe.
    ///
    /// Fica no objeto raiz do modelo dos braços, filho da câmera do jogador. Instale com
    /// Tools > Horror FPS > Animation > Setup Selected Model As First Person Arms.
    /// </summary>
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Huggable Horrors/Animation/First Person Arms")]
    public class FirstPersonArms : MonoBehaviour
    {
        [Header("Modelo")]
        [Tooltip("Animator do modelo (Humanoid: os ossos são achados pelo avatar). Vazio = procura neste objeto. Sem Humanoid (ex.: Generic), os ossos, inclusive dedos, são achados pelo nome (padrão do Mixamo).")]
        public Animator animator;

        [Header("Posição na câmera")]
        [Tooltip("No Start, move o modelo para o ponto entre os ombros ficar em 'Shoulder Offset' (em relação à câmera). Desligue para posicionar à mão.")]
        public bool autoAlign = true;
        [Tooltip("Onde fica o ponto entre os ombros, em relação à câmera (X direita, Y cima, Z frente), em metros. Mais para a frente = braços mais dobrados.")]
        public Vector3 shoulderOffset = new Vector3(0f, -0.24f, -0.06f);

        [Header("Mãos")]
        [Tooltip("Segundos para a mão subir até o item (ou descer quando ele sai da mão).")]
        public float blendTime = 0.18f;
        [Tooltip("Mão livre: onde fica o punho da mão DIREITA, em relação à câmera (a esquerda é o espelho). O padrão é fora da tela, embaixo.")]
        public Vector3 restPosition = new Vector3(0.2f, -0.6f, -0.02f);
        [Tooltip("Mão livre: giro da mão direita (graus, a partir do 'aperto de mão'). (90, 0, 0) = dedos para baixo.")]
        public Vector3 restEuler = new Vector3(90f, 0f, 0f);
        [Tooltip("Giro extra da mão DIREITA (graus), somado a todas as poses. Use se a mão ficar torcida em todos os itens.")]
        public Vector3 rightHandEuler = Vector3.zero;
        [Tooltip("Giro extra da mão ESQUERDA (graus).")]
        public Vector3 leftHandEuler = Vector3.zero;
        [Tooltip("Folga (m) entre a palma e o ponto de empunhadura, para o lado das costas da mão (a palma encosta no cabo em vez de atravessá-lo).")]
        public float palmDepth = 0.02f;

        [Header("Cotovelos")]
        [Tooltip("Para onde o cotovelo aponta, em relação ao meio do braço: para fora (m).")]
        public float elbowOut = 0.3f;
        [Tooltip("Para baixo (m).")]
        public float elbowDown = 0.35f;
        [Tooltip("Para trás (m).")]
        public float elbowBack = 0.05f;

        [Header("Dedos")]
        [Tooltip("Quanto cada falange fecha segurando um item (graus).")]
        public float gripCurl = 62f;
        [Tooltip("Quanto o polegar fecha segurando um item (graus).")]
        public float thumbGripCurl = 28f;
        [Tooltip("Dedos da mão livre, levemente dobrados (graus).")]
        public float restCurl = 14f;
        [Tooltip("Marque se os dedos dobram para o lado errado (para trás) no seu modelo.")]
        public bool invertCurl;

        [Header("Animator Controller (clipes)")]
        [Tooltip("Copia os parâmetros e gatilhos do Animator do corpo (PlayerBodyRig) no mesmo quadro: os dois tocam juntos. " +
                 "Sem corpo (ou com o corpo sem controller), os braços leem o PlayerAnimDriver sozinhos.")]
        public bool followBodyAnimator = true;
        [Tooltip("Quando o estado da layer Base é o mesmo nos dois Animators (controller copiado do corpo), acerta o tempo do clipe dos braços pelo do corpo (o balanço do passo bate).")]
        public bool syncBaseLayerTime = true;
        [Tooltip("Com clipes de corpo inteiro (agachar, correr) o quadril sobe e desce e levaria os braços para fora da tela: mantém o ponto entre os ombros fixo em relação à câmera a cada quadro.")]
        public bool lockShoulders = true;
        [Tooltip("Mão LIVRE: 1 = o clipe manda (idle, ações); 0 = o IK baixa a mão para fora da tela como sem controller.")]
        [Range(0f, 1f)] public float emptyHandAnimation = 1f;
        [Tooltip("Segundos para passar do IK para o clipe (e de volta) quando um estado com tag de braço começa ou termina.")]
        public float clipBlendTime = 0.15f;
        [Tooltip("Layers cujo estado atual tem tag de braço sobem para peso 1 enquanto ele toca (ex.: 'Interact' na layer Upper Body, que fica com peso 0 de mão vazia).")]
        public bool boostTaggedLayers = true;

        /// <summary>Tag de estado: o clipe manda nos DOIS braços (o IK sai).</summary>
        public const string TagArms = "ArmsClip";
        /// <summary>Tag de estado: o clipe manda só no braço direito.</summary>
        public const string TagRightArm = "RightArmClip";
        /// <summary>Tag de estado: o clipe manda só no braço esquerdo.</summary>
        public const string TagLeftArm = "LeftArmClip";

        [Header("Outros")]
        [Tooltip("Esconde os braços com o jogador morto.")]
        public bool hideWhenDead = true;
        [Tooltip("Mostra (Gizmos, com o objeto selecionado) os alvos das mãos e dos cotovelos.")]
        public bool debugGizmos;

        // ------------------------------------------------------------------ ossos
        class Arm
        {
            public bool right;
            public Transform upper, lower, hand;
            public Quaternion upperBase, lowerBase, handBase;
            public Vector3 fingersLocal = Vector3.forward, backLocal = Vector3.up;   // eixos da mão no espaço do osso da mão
            public float palmLength = 0.08f, wristToTip = 0.17f;
            public Finger[] fingers;
            public Finger thumb;
            public Finger index;
            // estado
            public float hold;                  // 0 = mão livre, 1 = no item
            public bool hasGrip;
            public Vector3 gripLocal;           // último ponto de empunhadura (espaço da câmera): a mão desce a partir dele
            public Quaternion gripRotLocal = Quaternion.identity;
            public float ik = 1f;               // 1 = IK manda; 0 = o clipe manda (só com Animator Controller)
            public Transform[] chain;           // braço, antebraço, mão e falanges (para misturar com o clipe)
            public Quaternion[] snap;
            public Vector3 dbgWrist, dbgPole;
        }

        class Finger
        {
            public Transform[] bones;           // proximal, intermediária, distal (as que existirem)
            public Quaternion[] bases;
            public Vector3[] axes;              // eixo de fechar, no espaço local de cada falange
        }

        readonly Arm rightArm = new Arm { right = true };
        readonly Arm leftArm = new Arm { right = false };

        // cópia SÓ VISUAL para outra câmera (a mochila 3D): sem jogador, item, corpo nem Animator. Ver CreateDetachedCopy.
        bool detached;
        class Offer { public float weight, curl; public Vector3 palm; public Quaternion rot = Quaternion.identity; }
        readonly Offer rightOffer = new Offer(), leftOffer = new Offer();
        Camera cam;
        Transform camT;
        EquipmentController equipment;
        PokeHandIK poke;
        PlayerContext player;
        Renderer[] renderers;
        bool ready, hidden;
        float nextLookup;
        Vector3 lockOffset;

        // Animator Controller
        PlayerAnimDriver driver;
        PlayerBodyRig bodyRig;
        bool hooked, following;
        RuntimeAnimatorController cachedController;
        readonly HashSet<int> ownHas = new HashSet<int>();
        int[] layerMap;                         // layer dos braços -> layer do corpo com o mesmo nome (-1 = nenhuma)
        float[] layerBase, layerBoost;
        int upperLayer = -1, lightLayer = -1;
        bool movingBack;

        /// <summary>Os parâmetros vêm do Animator do corpo (seguidor do PlayerBodyRig) neste quadro.</summary>
        public bool FollowingBody { get { return following; } }

        public bool IsReady { get { return ready; } }

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>(true);
            if (animator != null) { animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; }

            // tudo do modelo é só da visão do dono, e não projeta sombra (a sombra que o dono vê é a do corpo inteiro)
            renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                BodyPart bp = r.GetComponent<BodyPart>();
                if (bp == null) bp = r.gameObject.AddComponent<BodyPart>();
                bp.region = BodyRegion.FirstPerson;
                if (r is SkinnedMeshRenderer) ((SkinnedMeshRenderer)r).updateWhenOffscreen = true;     // perto da câmera o volume calculado engana
            }
        }

        void Start()
        {
            cam = GetComponentInParent<Camera>();
            if (cam == null) cam = PlayerRef.CameraOf(this);
            camT = cam != null ? cam.transform : transform.parent;
            player = detached ? null : PlayerRef.ContextOf(this);
            if (cam == null || !transform.IsChildOf(cam.transform))
                Debug.LogWarning("[Anim] Os braços de primeira pessoa '" + name + "' não são filhos da câmera do jogador: eles não vão acompanhar o olhar. Arraste-os para dentro da câmera.", this);

            bool okR = Bind(rightArm), okL = Bind(leftArm);
            if (!okR && !okL)
            {
                Debug.LogWarning("[Anim] '" + name + "': não achei os ossos dos braços (Humanoid: Upper Arm, Lower Arm, Hand; ou nomes do Mixamo). Os braços ficam parados.", this);
                return;
            }
            if (!okR || !okL) Debug.LogWarning("[Anim] '" + name + "': só achei os ossos de " + (okR ? "um braço (direito)" : "um braço (esquerdo)") + ".", this);

            if (autoAlign) Align();
            lockOffset = autoAlign ? shoulderOffset : camT.InverseTransformPoint(ShoulderMid());
            Lookup();
            ready = true;
            Hook();
            if (!detached) CheckAvatar();

            float reach = ArmLength(okR ? rightArm : leftArm);
            if (reach < 0.3f || reach > 1.2f)
                Debug.LogWarning("[Anim] '" + name + "': o braço tem " + reach.ToString("0.00") + " m (ombro até o punho). A escala do modelo parece errada: ajuste o Scale Factor na importação (um braço de adulto tem ~0,55 m).", this);

            BodyVisibility vis = PlayerRef.Find<BodyVisibility>(this);
            if (vis != null) vis.Refresh();
        }

        void OnValidate()
        {
            if (Application.isPlaying && ready && autoAlign) Align();
        }

        void OnEnable() { if (ready) Hook(); }
        void OnDisable() { Unhook(); }

        void Hook()
        {
            if (hooked || detached) return;
            if (driver == null) driver = PlayerRef.Find<PlayerAnimDriver>(this);
            if (bodyRig == null) bodyRig = PlayerRef.Find<PlayerBodyRig>(this);
            if (followBodyAnimator && bodyRig != null && animator != null) bodyRig.AddFollower(animator);
            if (driver != null) driver.Raised += OnRaised;
            hooked = true;
        }

        void Unhook()
        {
            if (!hooked) return;
            if (bodyRig != null && animator != null) bodyRig.RemoveFollower(animator);
            if (driver != null) driver.Raised -= OnRaised;
            hooked = false;
        }

        /// <summary>Liga o IK de toque (teclado numérico) a estes braços. Chamado por PokeHandIK.For.</summary>
        public void SetPoke(PokeHandIK ik) { if (ik != null) poke = ik; }

        void Lookup()
        {
            if (detached) { nextLookup = float.PositiveInfinity; return; }
            if (equipment == null) equipment = PlayerRef.Find<EquipmentController>(this);
            if (poke == null && player != null) poke = player.GetComponentInChildren<PokeHandIK>(true);
            if (ready && (driver == null || bodyRig == null)) { Unhook(); Hook(); }     // corpo/driver criados depois
            nextLookup = Time.unscaledTime + 1f;
        }

        // ------------------------------------------------------------------ ossos e medidas (uma vez, na pose de referência)
        bool Bind(Arm a)
        {
            bool human = animator != null && animator.isHuman;
            if (human)
            {
                a.upper = animator.GetBoneTransform(a.right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
                a.lower = animator.GetBoneTransform(a.right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
                a.hand = animator.GetBoneTransform(a.right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            }
            if (a.upper == null || a.lower == null || a.hand == null)
            {
                string side = a.right ? "Right" : "Left";
                a.upper = FindBone(side + "Arm", side + "UpperArm", (a.right ? "upperarm_r" : "upperarm_l"));
                a.lower = FindBone(side + "ForeArm", side + "LowerArm", (a.right ? "lowerarm_r" : "lowerarm_l"));
                a.hand = FindBone(side + "Hand", (a.right ? "hand_r" : "hand_l"), null);
            }
            if (a.upper == null || a.lower == null || a.hand == null) return false;

            a.upperBase = a.upper.localRotation;
            a.lowerBase = a.lower.localRotation;
            a.handBase = a.hand.localRotation;

            string s = a.right ? "Right" : "Left";
            Transform idx = Bone(s + "IndexProximal"), mid = Bone(s + "MiddleProximal"), lit = Bone(s + "LittleProximal");
            Transform idxTip = Bone(s + "IndexDistal");

            // dedos para a frente: do punho até a base do dedo médio (sem dedos, continua a linha do antebraço)
            Vector3 fingersW = mid != null ? mid.position - a.hand.position : a.hand.position - a.lower.position;
            if (fingersW.sqrMagnitude < 1e-8f) fingersW = a.hand.position - a.lower.position;
            fingersW.Normalize();
            // costas da mão: pelo lado do polegar (indicador - mindinho); sem dedos, assume a pose T (costas para cima)
            Vector3 backW;
            if (idx != null && lit != null)
            {
                Vector3 thumbSide = idx.position - lit.position;
                backW = a.right ? Vector3.Cross(thumbSide, fingersW) : Vector3.Cross(fingersW, thumbSide);
                // checagem: na pose T de frente (+Z) as costas ficam para cima; se o rig tiver a mão espelhada, o produto vetorial inverte
                if (Vector3.Dot(backW, transform.up) < -0.3f) backW = -backW;
            }
            else backW = transform.up;
            backW = Vector3.ProjectOnPlane(backW, fingersW);
            if (backW.sqrMagnitude < 1e-8f) backW = Vector3.ProjectOnPlane(Vector3.up, fingersW);
            backW.Normalize();

            a.fingersLocal = a.hand.InverseTransformDirection(fingersW);
            a.backLocal = a.hand.InverseTransformDirection(backW);
            a.palmLength = mid != null ? Vector3.Distance(a.hand.position, mid.position) : 0.08f;
            a.wristToTip = idxTip != null ? Vector3.Distance(a.hand.position, idxTip.position) + 0.012f : a.palmLength + 0.09f;

            // dedos: o eixo de fechar é perpendicular aos dedos e à palma
            Vector3 palmW = -backW;
            a.index = MakeFinger(s + "Index", Vector3.Cross(fingersW, palmW));
            a.fingers = new Finger[]
            {
                a.index,
                MakeFinger(s + "Middle", Vector3.Cross(fingersW, palmW)),
                MakeFinger(s + "Ring", Vector3.Cross(fingersW, palmW)),
                MakeFinger(s + "Little", Vector3.Cross(fingersW, palmW)),
            };
            Transform th = Bone(s + "ThumbProximal");
            Transform thEnd = Bone(s + "ThumbDistal");
            Vector3 thumbDir = th != null && thEnd != null ? (thEnd.position - th.position) : fingersW;
            a.thumb = MakeFinger(s + "Thumb", Vector3.Cross(thumbDir.normalized, palmW));

            List<Transform> chain = new List<Transform> { a.upper, a.lower, a.hand };
            AddChain(chain, a.thumb);
            for (int i = 0; i < a.fingers.Length; i++) AddChain(chain, a.fingers[i]);
            a.chain = chain.ToArray();
            a.snap = new Quaternion[a.chain.Length];
            return true;
        }

        static void AddChain(List<Transform> chain, Finger f)
        {
            if (f == null) return;
            for (int i = 0; i < f.bones.Length; i++) if (!chain.Contains(f.bones[i])) chain.Add(f.bones[i]);
        }

        Finger MakeFinger(string prefix, Vector3 axisWorld)
        {
            if (axisWorld.sqrMagnitude < 1e-8f) return null;
            if (invertCurl) axisWorld = -axisWorld;
            axisWorld.Normalize();
            string[] parts = { "Proximal", "Intermediate", "Distal" };
            int n = 0;
            Transform[] bones = new Transform[3];
            for (int i = 0; i < 3; i++) { bones[n] = Bone(prefix + parts[i]); if (bones[n] != null) n++; }
            if (n == 0) return null;
            Finger f = new Finger { bones = new Transform[n], bases = new Quaternion[n], axes = new Vector3[n] };
            for (int i = 0; i < n; i++)
            {
                f.bones[i] = bones[i];
                f.bases[i] = bones[i].localRotation;
                f.axes[i] = bones[i].InverseTransformDirection(axisWorld);
            }
            return f;
        }

        Transform Bone(string humanName)
        {
            if (animator != null && animator.isHuman)
            {
                HumanBodyBones b;
                if (!System.Enum.TryParse(humanName, out b)) return null;
                return animator.GetBoneTransform(b);
            }
            // sem Humanoid (braços Generic): dedos pelo nome do Mixamo, ex.: RightIndexProximal -> RightHandIndex1
            string side = humanName.StartsWith("Left") ? "Left" : humanName.StartsWith("Right") ? "Right" : null;
            if (side == null) return null;
            string rest = humanName.Substring(side.Length);
            string[] fingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] parts = { "Proximal", "Intermediate", "Distal" };
            for (int f = 0; f < fingers.Length; f++)
            {
                if (!rest.StartsWith(fingers[f])) continue;
                for (int p = 0; p < parts.Length; p++)
                {
                    if (rest != fingers[f] + parts[p]) continue;
                    string mixamoFinger = fingers[f] == "Little" ? "Pinky" : fingers[f];
                    return FindBone(side + "Hand" + mixamoFinger + (p + 1), null, null);
                }
            }
            return null;
        }

        /// <summary>Procura um osso pelo nome (sem diferenciar maiúsculas, ignorando prefixos como 'mixamorig:'). Primeiro nome exato, depois terminando com o nome.</summary>
        Transform FindBone(string a, string b, string c)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            string[] names = { a, b, c };
            for (int n = 0; n < names.Length; n++)
            {
                if (string.IsNullOrEmpty(names[n])) continue;
                string want = names[n].ToLowerInvariant();
                for (int i = 0; i < all.Length; i++)
                {
                    string nm = all[i].name.ToLowerInvariant();
                    int colon = nm.LastIndexOf(':');
                    if (colon >= 0) nm = nm.Substring(colon + 1);
                    if (nm == want) return all[i];
                }
            }
            return null;
        }

        static float ArmLength(Arm a)
        {
            if (a.upper == null) return 0f;
            return Vector3.Distance(a.upper.position, a.lower.position) + Vector3.Distance(a.lower.position, a.hand.position);
        }

        /// <summary>Move o modelo para o ponto entre os ombros ficar em <see cref="shoulderOffset"/> (espaço da câmera).</summary>
        public void Align() { Align(shoulderOffset); }

        void Align(Vector3 offset)
        {
            if (camT == null || (rightArm.upper == null && leftArm.upper == null)) return;
            Vector3 want = camT.TransformPoint(offset);
            transform.position += want - ShoulderMid();
        }

        Vector3 ShoulderMid()
        {
            if (rightArm.upper != null && leftArm.upper != null) return (rightArm.upper.position + leftArm.upper.position) * 0.5f;
            Transform ct = camT != null ? camT : transform;
            if (rightArm.upper != null) return rightArm.upper.position - ct.right * 0.18f;
            if (leftArm.upper != null) return leftArm.upper.position + ct.right * 0.18f;
            return transform.position;
        }

        // ------------------------------------------------------------------ Animator Controller: parâmetros e layers
        /// <summary>
        /// O Animator realmente mexe nos ossos: tem controller E um avatar válido (Humanoid ou Generic). Sem avatar válido os clipes
        /// não fazem nada e os braços ficariam na pose T: nesse caso vale só o IK, como sem controller.
        /// Com braços Generic só tocam clipes Generic feitos neste esqueleto; clipes Humanoid (corpo inteiro) não afetam os ossos.
        /// </summary>
        bool Animated
        {
            get { return !detached && humanOk && animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null; }
        }

        bool humanOk;      // "rig ok": avatar válido (Humanoid ou Generic)

        void CheckAvatar()
        {
            bool valid = animator != null && animator.avatar != null && animator.avatar.isValid;
            humanOk = valid;
            bool hasController = animator != null && animator.runtimeAnimatorController != null;
            string avatarInfo = animator == null ? "sem Animator" : animator.avatar == null ? "sem avatar" :
                !animator.avatar.isValid ? "avatar INVÁLIDO" : animator.avatar.isHuman ? "Humanoid" : "Generic";
            if (hasController && !humanOk)
                Debug.LogWarning("[Anim] Braços '" + name + "': o Animator tem controller mas o avatar é " + avatarInfo +
                                 ". Sem avatar válido o controller não anima estes ossos (os braços ficariam na pose T): usando só o IK. " +
                                 "Monte de novo pelo Player Builder (ele converte o FBX dos braços para Generic) ou confira o FBX em Rig.", this);
            Debug.Log("[Anim] Braços '" + name + "': avatar " + avatarInfo + ", controller " + (hasController ? animator.runtimeAnimatorController.name : "nenhum") +
                      ", modo " + (Animated ? "clipe + IK" : "só IK") + (valid && !animator.avatar.isHuman ? " (Generic: só clipes Generic deste esqueleto tocam)" : "") +
                      ", corpo para seguir: " + (bodyRig != null ? bodyRig.name : "nenhum") + ".", this);
        }

        void CacheController()
        {
            if (cachedController == animator.runtimeAnimatorController) return;
            cachedController = animator.runtimeAnimatorController;
            ownHas.Clear();
            AnimatorControllerParameter[] ps = animator.parameters;
            for (int i = 0; i < ps.Length; i++) ownHas.Add(ps[i].nameHash);

            int n = animator.layerCount;
            layerMap = new int[n];
            layerBase = new float[n];
            layerBoost = new float[n];
            for (int i = 0; i < n; i++)
            {
                layerBase[i] = i == 0 ? 1f : animator.GetLayerWeight(i);     // peso padrão do controller
                layerMap[i] = -1;
            }
            upperLayer = animator.GetLayerIndex(PlayerAnimParams.LayerUpperBody);
            lightLayer = animator.GetLayerIndex(PlayerAnimParams.LayerFlashlight);
            bodyLayersFor = null;
        }

        Animator bodyLayersFor;

        void MapBodyLayers(Animator body)
        {
            if (bodyLayersFor == body) return;
            bodyLayersFor = body;
            for (int i = 1; i < layerMap.Length; i++) layerMap[i] = body.GetLayerIndex(animator.GetLayerName(i));
        }

        void Update()
        {
            if (!ready || !Animated) return;
            CacheController();
            float dt = Time.deltaTime;

            Animator body = bodyRig != null ? bodyRig.animator : null;
            following = followBodyAnimator && bodyRig != null && bodyRig.isActiveAndEnabled && bodyRig.HasController && body != animator;
            if (!following && driver != null) DriveStandalone(driver.State, dt);
            if (following) MapBodyLayers(body);

            // pesos das layers: os do corpo (mesmo nome), ou os próprios; uma layer tocando um estado com tag de braço sobe para 1
            for (int i = 1; i < layerMap.Length; i++)
            {
                float w;
                if (following && layerMap[i] >= 0) w = body.GetLayerWeight(layerMap[i]);
                else if (!following && driver != null && (i == upperLayer || i == lightLayer))
                {
                    PlayerAnimState st = driver.State;
                    bool on = !st.dead && (i == upperLayer ? st.handItem != HandItem.None : st.hasFlashlight);
                    w = layerBase[i] = Mathf.MoveTowards(layerBase[i], on ? 1f : 0f, dt * 6f);
                }
                else w = layerBase[i];

                if (boostTaggedLayers)
                {
                    bool tagged = LayerTagged(i, true) || LayerTagged(i, false);
                    layerBoost[i] = Mathf.MoveTowards(layerBoost[i], tagged ? 1f : 0f, dt / Mathf.Max(0.01f, clipBlendTime));
                    w = Mathf.Max(w, layerBoost[i]);
                }
                animator.SetLayerWeight(i, w);
            }

            if (following && syncBaseLayerTime) SyncBaseTime(body);
        }

        /// <summary>Mesmo estado na layer Base dos dois Animators: os braços tocam o clipe no mesmo ponto que o corpo.</summary>
        void SyncBaseTime(Animator body)
        {
            if (animator.IsInTransition(0) || body.IsInTransition(0)) return;
            AnimatorStateInfo mine = animator.GetCurrentAnimatorStateInfo(0);
            AnimatorStateInfo theirs = body.GetCurrentAnimatorStateInfo(0);
            if (mine.fullPathHash != theirs.fullPathHash) return;
            float diff = Mathf.Repeat(mine.normalizedTime - theirs.normalizedTime + 0.5f, 1f) - 0.5f;
            if (Mathf.Abs(diff) > 0.02f) animator.Play(theirs.fullPathHash, 0, theirs.normalizedTime);
        }

        // sem corpo (ou corpo sem controller): os braços leem o estado do jogador sozinhos, como o PlayerBodyRig faria
        void OwnF(int h, float v, float damp, float dt) { if (ownHas.Contains(h)) animator.SetFloat(h, v, damp, dt); }
        void OwnF(int h, float v) { if (ownHas.Contains(h)) animator.SetFloat(h, v); }
        void OwnB(int h, bool v) { if (ownHas.Contains(h)) animator.SetBool(h, v); }
        void OwnI(int h, int v) { if (ownHas.Contains(h)) animator.SetInteger(h, v); }
        void OwnT(int h) { if (ownHas.Contains(h)) animator.SetTrigger(h); }

        void DriveStandalone(PlayerAnimState s, float dt)
        {
            Vector3 v = s.velocityLocal;
            float zFrac = s.speed > 0.01f ? v.z / s.speed : 1f;
            if (s.speed < 0.25f) movingBack = false;
            else if (!movingBack && zFrac < -0.35f) movingBack = true;
            else if (movingBack && zFrac > -0.15f) movingBack = false;
            Vector3 va = movingBack ? -v : v;

            const float damp = 0.07f;
            OwnF(PlayerAnimParams.HSpeed, s.speed, damp, dt);
            OwnF(PlayerAnimParams.HMoveX, va.x, damp, dt);
            OwnF(PlayerAnimParams.HMoveY, va.z, damp, dt);
            OwnF(PlayerAnimParams.HDir, movingBack ? -1f : 1f, 0.08f, dt);
            OwnF(PlayerAnimParams.HCrouch, s.crouch);
            OwnF(PlayerAnimParams.HVerticalSpeed, s.verticalSpeed, 0.05f, dt);
            OwnF(PlayerAnimParams.HPitch, s.pitch, 0.05f, dt);
            OwnF(PlayerAnimParams.HExertion, s.exertion);
            OwnF(PlayerAnimParams.HSanity, s.sanity01);
            OwnF(PlayerAnimParams.HTurnRate, s.turnRate, 0.1f, dt);
            OwnF(PlayerAnimParams.HClimbX, s.climbMove.x, damp, dt);
            OwnF(PlayerAnimParams.HClimbY, s.climbMove.y, damp, dt);
            OwnB(PlayerAnimParams.HGrounded, s.grounded);
            OwnB(PlayerAnimParams.HSprint, s.sprinting);
            OwnB(PlayerAnimParams.HClimbing, s.climbing);
            OwnB(PlayerAnimParams.HDragging, s.dragging);
            OwnB(PlayerAnimParams.HHoldingBreath, s.holdingBreath);
            OwnB(PlayerAnimParams.HDead, s.dead);
            OwnB(PlayerAnimParams.HHasFlashlight, s.hasFlashlight);
            OwnB(PlayerAnimParams.HFlashlightOn, s.flashlightOn);
            OwnI(PlayerAnimParams.HHandItem, (int)s.handItem);
            OwnI(PlayerAnimParams.HSanityStage, s.sanityStage);
        }

        void OnRaised(PlayerAnimEvent kind, float magnitude, Vector3 worldDirection)
        {
            if (following || !ready || !Animated) return;     // seguindo o corpo, o PlayerBodyRig já repassa os gatilhos
            CacheController();
            switch (kind)
            {
                case PlayerAnimEvent.Jump: OwnT(PlayerAnimParams.HJump); break;
                case PlayerAnimEvent.Land: if (magnitude >= 0.5f) OwnT(PlayerAnimParams.HLand); break;
                case PlayerAnimEvent.Attack: OwnT(PlayerAnimParams.HAttack); break;
                case PlayerAnimEvent.Fire: OwnT(PlayerAnimParams.HFire); break;
                case PlayerAnimEvent.Reload: OwnT(PlayerAnimParams.HReload); break;
                case PlayerAnimEvent.Equip: OwnT(PlayerAnimParams.HEquip); break;
                case PlayerAnimEvent.Interact: OwnT(PlayerAnimParams.HInteract); break;
                case PlayerAnimEvent.Gasp: OwnT(PlayerAnimParams.HGasp); break;
                case PlayerAnimEvent.Hit:
                    {
                        Vector3 fwd = camT != null ? Vector3.ProjectOnPlane(camT.forward, Vector3.up) : transform.forward;
                        float angle = worldDirection.sqrMagnitude > 0.0001f ? Vector3.SignedAngle(fwd, worldDirection, Vector3.up) : 0f;
                        OwnF(PlayerAnimParams.HHitDir, angle);
                        OwnT(PlayerAnimParams.HHit);
                        break;
                    }
            }
        }

        /// <summary>O estado atual (ou o próximo, numa transição) da layer tem a tag de braço do lado pedido.</summary>
        bool LayerTagged(int layer, bool right)
        {
            AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(layer);
            if (st.IsTag(TagArms) || st.IsTag(right ? TagRightArm : TagLeftArm)) return true;
            if (!animator.IsInTransition(layer)) return false;
            st = animator.GetNextAnimatorStateInfo(layer);
            return st.IsTag(TagArms) || st.IsTag(right ? TagRightArm : TagLeftArm);
        }

        /// <summary>Algum estado tocando (em layer com peso) pede o braço para o clipe.</summary>
        bool ClipOwns(bool right)
        {
            int n = animator.layerCount;
            for (int i = 0; i < n; i++)
            {
                if (i > 0 && animator.GetLayerWeight(i) < 0.05f) continue;
                if (LayerTagged(i, right)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ laço
        void LateUpdate()
        {
            if (!ready || camT == null) return;
            if (Time.unscaledTime >= nextLookup) Lookup();

            bool dead = player != null && player.IsDead;
            SetHidden(hideWhenDead && dead);
            if (hidden) return;

            float dt = Time.deltaTime;
            // sem Animator Controller ninguém reescreve os ossos a cada quadro: parte sempre da pose de referência (o IK não acumula)
            bool animated = Animated;
            if (!animated)
            {
                ResetPose(rightArm); ResetPose(leftArm);
                if (lockShoulders) Align(lockOffset);
            }
            else
            {
                if (lockShoulders) Align(lockOffset);           // o clipe mexe o quadril; os ombros ficam no lugar diante da câmera
                Snapshot(rightArm);
                Snapshot(leftArm);
            }

            bool needR = Solve(rightArm, dt);
            bool needL = Solve(leftArm, dt);
            if (animated)
            {
                Blend(rightArm, needR, dt);
                Blend(leftArm, needL, dt);
            }
        }

        static void Snapshot(Arm a)
        {
            if (a.chain == null) return;
            for (int i = 0; i < a.chain.Length; i++) a.snap[i] = a.chain[i].localRotation;
        }

        /// <summary>Mistura a pose do clipe (guardada antes do IK) com a do IK, pelo peso do braço.</summary>
        void Blend(Arm a, bool needsIK, float dt)
        {
            if (a.chain == null) return;
            float target = 1f;
            if (ClipOwns(a.right)) target = 0f;                       // estado com tag de braço: o clipe manda
            else if (!needsIK) target = 1f - emptyHandAnimation;      // mão livre: o clipe manda (padrão)
            a.ik = Mathf.MoveTowards(a.ik, target, dt / Mathf.Max(0.01f, clipBlendTime));
            if (a.ik >= 0.999f) return;
            for (int i = 0; i < a.chain.Length; i++)
                a.chain[i].localRotation = Quaternion.Slerp(a.snap[i], a.chain[i].localRotation, a.ik);
        }

        void SetHidden(bool h)
        {
            if (h == hidden) return;
            hidden = h;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].enabled = !h;
        }

        static void ResetPose(Arm a)
        {
            if (a.upper == null) return;
            a.upper.localRotation = a.upperBase;
            a.lower.localRotation = a.lowerBase;
            a.hand.localRotation = a.handBase;
            ResetFinger(a.thumb);
            if (a.fingers != null) for (int i = 0; i < a.fingers.Length; i++) ResetFinger(a.fingers[i]);
        }

        static void ResetFinger(Finger f)
        {
            if (f == null) return;
            for (int i = 0; i < f.bones.Length; i++) f.bones[i].localRotation = f.bases[i];
        }

        /// <summary>Põe o braço na pose do IK. Devolve true se a mão tem o que fazer (segura item ou aperta tecla).</summary>
        bool Solve(Arm a, float dt)
        {
            if (a.upper == null) return false;
            HandSide side = a.right ? HandSide.Right : HandSide.Left;
            float mirror = a.right ? 1f : -1f;

            // 1. onde a palma deveria estar: no item, ou parada embaixo (mão livre)
            Vector3 gp = Vector3.zero; Quaternion gr = Quaternion.identity;
            bool grip = equipment != null && equipment.TryGetHandGrip(side, out gp, out gr);
            if (grip)
            {
                a.gripLocal = camT.InverseTransformPoint(gp);
                a.gripRotLocal = Quaternion.Inverse(camT.rotation) * gr;
                a.hasGrip = true;
            }
            a.hold = Mathf.MoveTowards(a.hold, grip ? 1f : 0f, dt / Mathf.Max(0.01f, blendTime));
            if (a.hold <= 0f) a.hasGrip = false;

            Vector3 rp = restPosition; rp.x *= mirror;
            Vector3 re = restEuler; re.y *= mirror; re.z *= mirror;
            Quaternion restRot = Quaternion.Euler(re);
            float k = Mathf.SmoothStep(0f, 1f, a.hold);
            Vector3 palmLocal;
            Quaternion rotLocal;
            if (a.hasGrip)
            {
                // a palma vai do ponto de descanso (do punho) ao ponto de empunhadura; a rotação acompanha
                Vector3 restPalm = rp + restRot * Vector3.forward * (a.palmLength * 0.5f);
                palmLocal = Vector3.Lerp(restPalm, a.gripLocal, k);
                rotLocal = Quaternion.Slerp(restRot, a.gripRotLocal, k);
            }
            else
            {
                palmLocal = rp + restRot * Vector3.forward * (a.palmLength * 0.5f);
                rotLocal = restRot;
            }
            // cópia desligada: quem a criou pode pedir uma pose (palma e giro no espaço da câmera, dedos abertos), misturada por peso
            Offer offer = a.right ? rightOffer : leftOffer;
            float offerW = detached ? Mathf.SmoothStep(0f, 1f, offer.weight) : 0f;
            if (offerW > 0.001f)
            {
                palmLocal = Vector3.Lerp(palmLocal, offer.palm, offerW);
                rotLocal = Quaternion.Slerp(rotLocal, offer.rot, offerW);
            }
            Vector3 fingersW = camT.rotation * (rotLocal * Vector3.forward);
            Vector3 backW = camT.rotation * (rotLocal * (a.right ? Vector3.right : Vector3.left));
            Vector3 palmW = camT.TransformPoint(palmLocal);
            Vector3 wrist = palmW - fingersW * (a.palmLength * 0.5f) + backW * palmDepth;
            float curl = Mathf.Lerp(restCurl, gripCurl, k);
            float thumbCurl = Mathf.Lerp(restCurl * 0.5f, thumbGripCurl, k);
            if (offerW > 0.001f)
            {
                curl = Mathf.Lerp(curl, offer.curl, offerW);
                thumbCurl = Mathf.Lerp(thumbCurl, offer.curl * 0.4f, offerW);
            }
            bool pointing = false;

            // 2. toque com o dedo (teclado numérico): mistura por cima
            float pw = 0f;
            Vector3 tip = Vector3.zero, into = Vector3.forward;
            if (poke != null && poke.TryGetPoke(a.right, out tip, out into, out pw) && pw > 0.001f)
            {
                Vector3 pf = (into + Vector3.down * poke.Tilt).normalized;
                Vector3 pb = Vector3.ProjectOnPlane(Vector3.up, pf);
                if (pb.sqrMagnitude < 1e-6f) pb = Vector3.ProjectOnPlane(camT.up, pf);
                pb.Normalize();
                Vector3 pwrist = tip - pf * a.wristToTip;
                wrist = Vector3.Lerp(wrist, pwrist, pw);
                fingersW = Vector3.Slerp(fingersW, pf, pw).normalized;
                backW = Vector3.Slerp(backW, pb, pw);
                curl = Mathf.Lerp(curl, gripCurl, pw);
                thumbCurl = Mathf.Lerp(thumbCurl, thumbGripCurl, pw);
                pointing = pw > 0.5f;
            }

            // 3. braço: IK de dois ossos com o cotovelo para fora e para baixo
            Vector3 shoulder = a.upper.position;
            Vector3 midArm = (shoulder + wrist) * 0.5f;
            Vector3 pole = midArm + camT.right * (elbowOut * mirror) - camT.up * elbowDown - camT.forward * elbowBack;
            a.dbgWrist = wrist; a.dbgPole = pole;
            TwoBone(a.upper, a.lower, a.hand, wrist, pole);

            // 4. mão: dedos e costas da mão para onde a pose pede (rotação medida no próprio rig)
            Quaternion extra = Quaternion.Euler(a.right ? rightHandEuler : leftHandEuler);
            backW = Vector3.ProjectOnPlane(backW, fingersW);
            if (backW.sqrMagnitude > 1e-8f)
            {
                Quaternion want = Quaternion.LookRotation(fingersW, backW.normalized);
                Quaternion local = Quaternion.LookRotation(a.fingersLocal, Vector3.ProjectOnPlane(a.backLocal, a.fingersLocal).normalized);
                a.hand.rotation = want * Quaternion.Inverse(local) * extra;
            }

            // 5. dedos (a partir da pose de referência: com clipe, a dobra do clipe não soma com a do IK)
            if (a.fingers != null)
                for (int i = 0; i < a.fingers.Length; i++)
                {
                    ResetFinger(a.fingers[i]);
                    Curl(a.fingers[i], pointing && a.fingers[i] == a.index ? 0f : curl);
                }
            ResetFinger(a.thumb);
            Curl(a.thumb, thumbCurl);
            return grip || pw > 0.001f;
        }

        static void Curl(Finger f, float angle)
        {
            if (f == null) return;
            for (int i = 0; i < f.bones.Length; i++)
            {
                float m = i == 0 ? 1f : i == 1 ? 1.1f : 0.75f;          // a ponta dobra menos
                f.bones[i].localRotation = f.bones[i].localRotation * Quaternion.AngleAxis(angle * m, f.axes[i]);
            }
        }

        /// <summary>IK analítico de dois ossos: leva 'c' (punho) até 'target', com o cotovelo ('b') no plano de 'pole'.</summary>
        static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole)
        {
            Vector3 pa = a.position, pb = b.position, pc = c.position;
            float la = Vector3.Distance(pa, pb), lb = Vector3.Distance(pb, pc);
            if (la < 1e-5f || lb < 1e-5f) return;
            Vector3 toT = target - pa;
            float d = Mathf.Clamp(toT.magnitude, Mathf.Abs(la - lb) + 1e-4f, la + lb - 1e-4f);
            Vector3 dir = toT.sqrMagnitude > 1e-10f ? toT.normalized : (pc - pa).normalized;

            Vector3 bend = Vector3.ProjectOnPlane(pole - pa, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(pb - pa, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.down, dir);
            bend.Normalize();

            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 elbow = pa + dir * (la * cosA) + bend * (la * sinA);

            a.rotation = Quaternion.FromToRotation(pb - pa, elbow - pa) * a.rotation;
            pb = b.position;
            pc = c.position;
            Vector3 end = pa + dir * d;
            b.rotation = Quaternion.FromToRotation(pc - pb, end - pb) * b.rotation;
        }

        // ------------------------------------------------------------------ cópia desligada do jogador (mochila 3D)
        /// <summary>
        /// Uma cópia só visual destes braços, presa a OUTRA câmera (<paramref name="parent"/>): sem jogador, item, corpo nem Animator.
        /// Os ajustes (posição dos ombros, giro das mãos, dedos...) vêm iguais. Ela aponta o dedo pelo <see cref="PokeHandIK"/> devolvido
        /// (<c>Aim</c>/<c>Release</c>, em coordenadas do mundo da outra câmera) e pode oferecer a mão aberta com <see cref="SetOffer"/>.
        /// Mão sem pedido nenhum fica fora da tela, embaixo. Nulo se estes braços ainda não estão prontos.
        /// </summary>
        public FirstPersonArms CreateDetachedCopy(Transform parent, out PokeHandIK pointer)
        {
            pointer = null;
            if (!ready || parent == null) return null;

            GameObject holder = new GameObject("[Cópia dos braços]");
            holder.SetActive(false);            // nada acorda até estar tudo pronto
            GameObject copy = Instantiate(gameObject, holder.transform, false);
            copy.name = name + " (cópia)";
            FirstPersonArms c = copy.GetComponent<FirstPersonArms>();
            c.detached = true;

            // só o visual: sem Animator e sem os outros scripts que viessem junto (corpo, itens...)
            Animator[] anims = copy.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < anims.Length; i++) anims[i].enabled = false;
            MonoBehaviour[] scripts = copy.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < scripts.Length; i++)
            {
                MonoBehaviour mb = scripts[i];
                if (mb == null || mb == c || mb is BodyPart) continue;
                if (mb is PokeHandIK) { DestroyImmediate(mb); continue; }
                DestroyImmediate(mb);
            }
            pointer = copy.AddComponent<PokeHandIK>();
            c.SetPoke(pointer);

            // os ossos daqui estão no meio de um IK: a cópia precisa começar na pose de referência (a de quando os braços ligaram)
            CopyReferencePose(rightArm, c);
            CopyReferencePose(leftArm, c);

            copy.transform.SetParent(parent, false);        // mantém a posição local dentro da câmera
            Destroy(holder);
            return c;
        }

        /// <summary>
        /// (só em cópia desligada) Pede uma pose da mão: palma e giro no espaço da câmera (a mão segue o 'aperto de mão' desta classe:
        /// dedos para +Z, costas da mão para +X na direita e -X na esquerda), dobra dos dedos e peso 0..1 (0 = mão livre, fora da tela).
        /// </summary>
        public void SetOffer(bool right, Vector3 palmCameraLocal, Quaternion rotCameraLocal, float curl, float weight)
        {
            Offer o = right ? rightOffer : leftOffer;
            o.palm = palmCameraLocal;
            o.rot = rotCameraLocal;
            o.curl = curl;
            o.weight = Mathf.Clamp01(weight);
        }

        void CopyReferencePose(Arm a, FirstPersonArms to)
        {
            if (a.upper == null) return;
            SetMirrored(a.upper, a.upperBase, to);
            SetMirrored(a.lower, a.lowerBase, to);
            SetMirrored(a.hand, a.handBase, to);
            CopyFingerPose(a.thumb, to);
            if (a.fingers != null) for (int i = 0; i < a.fingers.Length; i++) CopyFingerPose(a.fingers[i], to);
        }

        void CopyFingerPose(Finger f, FirstPersonArms to)
        {
            if (f == null) return;
            for (int i = 0; i < f.bones.Length; i++) SetMirrored(f.bones[i], f.bases[i], to);
        }

        /// <summary>Acha em 'to' o osso que tem o mesmo caminho (índices dos filhos) que 'bone' tem aqui e dá a ele a rotação local.</summary>
        void SetMirrored(Transform bone, Quaternion localRotation, FirstPersonArms to)
        {
            if (bone == null) return;
            Stack<int> path = new Stack<int>();
            Transform t = bone;
            while (t != null && t != transform) { path.Push(t.GetSiblingIndex()); t = t.parent; }
            if (t != transform) return;
            Transform r = to.transform;
            while (path.Count > 0)
            {
                int i = path.Pop();
                if (i >= r.childCount) return;
                r = r.GetChild(i);
            }
            r.localRotation = localRotation;
        }

        void OnDrawGizmosSelected()
        {
            if (!debugGizmos || !ready) return;
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(rightArm.dbgWrist, 0.012f);
            Gizmos.DrawSphere(leftArm.dbgWrist, 0.012f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(rightArm.dbgPole, 0.02f);
            Gizmos.DrawWireSphere(leftArm.dbgPole, 0.02f);
        }
    }
}
