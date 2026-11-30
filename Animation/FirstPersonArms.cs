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
    /// Se o modelo tiver um Animator Controller (um idle, por exemplo), ele toca normalmente e o IK é aplicado por cima.
    ///
    /// Fica no objeto raiz do modelo dos braços, filho da câmera do jogador. Instale com
    /// Tools > Horror FPS > Animation > Setup Selected Model As First Person Arms.
    /// </summary>
    [DefaultExecutionOrder(300)]
    [DisallowMultipleComponent]
    [AddComponentMenu("HorrorFPS/Animation/First Person Arms")]
    public class FirstPersonArms : MonoBehaviour
    {
        [Header("Modelo")]
        [Tooltip("Animator do modelo (Humanoid: os ossos são achados pelo avatar). Vazio = procura neste objeto. Sem Humanoid, os ossos são achados pelo nome (padrão do Mixamo).")]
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
        Camera cam;
        Transform camT;
        EquipmentController equipment;
        PokeHandIK poke;
        PlayerContext player;
        Renderer[] renderers;
        bool ready, hidden;
        float nextLookup;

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
            player = PlayerRef.ContextOf(this);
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
            Lookup();
            ready = true;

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

        /// <summary>Liga o IK de toque (teclado numérico) a estes braços. Chamado por PokeHandIK.For.</summary>
        public void SetPoke(PokeHandIK ik) { if (ik != null) poke = ik; }

        void Lookup()
        {
            if (equipment == null) equipment = PlayerRef.Find<EquipmentController>(this);
            if (poke == null && player != null) poke = player.GetComponentInChildren<PokeHandIK>(true);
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
            return true;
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
            if (animator == null || !animator.isHuman) return null;
            HumanBodyBones b;
            if (!System.Enum.TryParse(humanName, out b)) return null;
            return animator.GetBoneTransform(b);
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
        public void Align()
        {
            if (camT == null) return;
            Vector3 mid;
            if (rightArm.upper != null && leftArm.upper != null) mid = (rightArm.upper.position + leftArm.upper.position) * 0.5f;
            else if (rightArm.upper != null) mid = rightArm.upper.position - camT.right * 0.18f;
            else if (leftArm.upper != null) mid = leftArm.upper.position + camT.right * 0.18f;
            else return;
            Vector3 want = camT.TransformPoint(shoulderOffset);
            transform.position += want - mid;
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
            bool animated = animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;
            if (!animated) { ResetPose(rightArm); ResetPose(leftArm); }

            Solve(rightArm, dt);
            Solve(leftArm, dt);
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

        void Solve(Arm a, float dt)
        {
            if (a.upper == null) return;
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
            Vector3 fingersW = camT.rotation * (rotLocal * Vector3.forward);
            Vector3 backW = camT.rotation * (rotLocal * (a.right ? Vector3.right : Vector3.left));
            Vector3 palmW = camT.TransformPoint(palmLocal);
            Vector3 wrist = palmW - fingersW * (a.palmLength * 0.5f) + backW * palmDepth;
            float curl = Mathf.Lerp(restCurl, gripCurl, k);
            float thumbCurl = Mathf.Lerp(restCurl * 0.5f, thumbGripCurl, k);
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

            // 5. dedos
            if (a.fingers != null)
                for (int i = 0; i < a.fingers.Length; i++)
                    Curl(a.fingers[i], pointing && a.fingers[i] == a.index ? 0f : curl);
            Curl(a.thumb, thumbCurl);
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