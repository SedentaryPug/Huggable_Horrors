using System;
using System.Reflection;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace HorrorFPS
{
    public enum LeafMotion
    {
        /// <summary>Desliza (porta de correr, grade, porta que sobe).</summary>
        Slide,
        /// <summary>Gira em torno do pivô da folha (dobradiça comum, duas folhas, basculante).</summary>
        Rotate
    }

    /// <summary>Estilos prontos (menu de contexto do <see cref="DoorMotion"/>): só preenchem os números das folhas.</summary>
    public enum DoorStyle
    {
        SlideOne,       // 1 folha corre para o lado
        SlideTwo,       // 2 folhas: abrem para os dois lados a partir do centro (loja, elevador, laboratório)
        Lift,           // 1 folha sobe (portão de garagem, grade)
        Tilt,           // 1 folha gira para cima em torno do topo (basculante, alçapão)
        HingedTwo       // 2 folhas de dobradiça, abrem em sentidos opostos (porta de salão)
    }

    [Serializable]
    public class DoorLeaf
    {
        [Tooltip("A folha que se move. Precisa ser FILHA da Door (com o colisor dela junto ou dentro), senão a mira não acha a Door.")]
        public Transform leaf;
        public LeafMotion motion = LeafMotion.Slide;

        [Header("Slide")]
        [Tooltip("Deslocamento ao abrir, no espaço local do PAI da folha. (1,2, 0, 0) corre 1,2 m para a direita; (0, 2,4, 0) sobe 2,4 m.")]
        public Vector3 slideOffset = new Vector3(1.2f, 0f, 0f);

        [Header("Rotate")]
        [Tooltip("Eixo local da folha. Y = porta comum (dobradiça vertical); X = gira para cima em torno de uma borda horizontal.")]
        public Vector3 rotateAxis = Vector3.up;
        [Tooltip("Ângulo ao abrir (graus). Negativo = para o outro lado. O pivô da folha precisa estar na dobradiça.")]
        public float rotateAngle = 90f;

        [Header("Tempo")]
        [Tooltip("Segundos de espera antes desta folha começar (escalona folhas: sanfona, persiana).")]
        public float delay;

        [NonSerialized] public Vector3 closedPos;
        [NonSerialized] public Quaternion closedRot = Quaternion.identity;
    }

    /// <summary>
    /// Move as folhas de uma <see cref="Door"/> que NÃO gira como porta comum: de correr (uma ou duas folhas), que sobe,
    /// basculante, duas folhas de dobradiça, automática com sensor. Vai no MESMO objeto da Door e <b>não altera a Door</b>:
    /// a Door continua dona do estado (aberta, trancada, chave, save, evento, monstro); este componente só segue
    /// <c>Door.IsOpen</c> e anima as folhas.
    /// <para>
    /// <b>Montagem:</b> (1) folhas como FILHAS da Door, cada uma com seu colisor; (2) <c>Door.Open Angle = 0</c> (menu de contexto
    /// "Preparar Door": senão a Door gira o objeto inteiro); (3) arraste as folhas em <c>Leaves</c> e escolha um estilo no menu de contexto.
    /// Fechaduras (<see cref="DoorLock"/>) podem ficar dentro de uma folha: acompanham o movimento.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(Door))]
    [AddComponentMenu("Huggable Horrors/World/Door Motion")]
    public class DoorMotion : MonoBehaviour
    {
        [Header("Folhas")]
        [SerializeField] DoorLeaf[] leaves = new DoorLeaf[0];

        [Header("Movimento")]
        [Tooltip("Segundos que cada folha leva para abrir.")]
        [SerializeField] float seconds = 1.2f;
        [Tooltip("Velocidade de fechar em relação à de abrir. 1 = igual; 2 = fecha na metade do tempo (a porta que bate).")]
        [SerializeField] float closeSpeed = 1f;
        [SerializeField] AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Som do movimento (ao começar a abrir ou fechar).")]
        [SerializeField] AudioClip moveSound;
        [Tooltip("Sem clipe, toca o deslize gerado por código.")]
        [SerializeField] bool defaultSlideSound = true;

        [Header("Sensor (porta automática)")]
        [Tooltip("Abre sozinha quando alguém (jogador ou monstro) chega perto, e fecha depois que sai. Trancada, não abre: use a variável de energia na Door para \"sem energia\".")]
        [SerializeField] bool sensor;
        [SerializeField] float sensorRadius = 2.2f;
        [Tooltip("Ponto do sensor (o vão). Vazio = este objeto.")]
        [SerializeField] Transform sensorPoint;
        [Tooltip("Segundos esperando o vão ficar livre antes de fechar.")]
        [SerializeField] float closeDelay = 1.5f;

        static readonly Collider[] buffer = new Collider[24];

        Door door;
        float clock, span;
        bool wasOpen, started;
        float startedAt, sensorHoldUntil;

        public bool IsMoving { get { return Mathf.Abs(clock - (wasOpen ? span : 0f)) > 0.0001f; } }

        /// <summary>0 = fechada, 1 = aberta (a posição agora).</summary>
        public float Open01 { get { return span <= 0f ? 0f : Mathf.Clamp01(clock / span); } }

        // ------------------------------------------------------------ ciclo de vida

        void Awake()
        {
            door = GetComponent<Door>();
            if (sensorPoint == null) sensorPoint = transform;
            CaptureClosedPose();
        }

        void CaptureClosedPose()
        {
            span = Mathf.Max(0.05f, seconds);
            if (leaves == null) return;
            float maxDelay = 0f;
            for (int i = 0; i < leaves.Length; i++)
            {
                DoorLeaf l = leaves[i];
                if (l == null || l.leaf == null) continue;
                l.closedPos = l.leaf.localPosition;
                l.closedRot = l.leaf.localRotation;
                if (l.delay > maxDelay) maxDelay = l.delay;
            }
            span = Mathf.Max(0.05f, seconds) + maxDelay;
        }

        void Start()
        {
            wasOpen = door.IsOpen;
            clock = wasOpen ? span : 0f;
            started = true;
            startedAt = Time.time;
            Apply();
            WarnIfDoorStillRotates();
        }

        void WarnIfDoorStillRotates()
        {
            FieldInfo f = typeof(Door).GetField("openAngle", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null) return;
            object v = f.GetValue(door);
            if (v is float && Mathf.Abs((float)v) > 0.001f)
                Debug.LogWarning("[DoorMotion] '" + name + "': a Door ainda tem Open Angle diferente de 0 e vai girar o objeto inteiro ao abrir. " +
                    "Use o menu de contexto \"Preparar Door\" (ou ponha Open Angle = 0).", this);
        }

        // ------------------------------------------------------------ por quadro

        void Update()
        {
            if (!started || leaves == null || leaves.Length == 0) return;

            if (sensor) RunSensor();

            bool open = door.IsOpen;
            if (open != wasOpen)
            {
                wasOpen = open;
                if (Time.time - startedAt < 0.75f)
                {
                    clock = open ? span : 0f;      // início de cena / load de save: sem animar
                    Apply();
                    return;
                }
                if (moveSound != null || defaultSlideSound)
                    PropsBridge.Sfx(moveSound, PropSfx.Kind.Slide, transform.position, 0.7f);
            }

            float target = open ? span : 0f;
            if (Mathf.Abs(clock - target) <= 0.0001f) return;
            float rate = open ? 1f : Mathf.Max(0.1f, closeSpeed);
            clock = Mathf.MoveTowards(clock, target, Time.deltaTime * rate);
            Apply();
        }

        void RunSensor()
        {
            // Com sensor, a dica de interação só aparece trancada (para mostrar o motivo); destrancada, abre sozinha.
            door.InteractionEnabled = door.IsLocked;
            if (door.IsLocked) return;

            if (Occupied())
            {
                sensorHoldUntil = Time.time + Mathf.Max(0f, closeDelay);
                if (!door.IsOpen) door.SetOpen(true);
            }
            else if (door.IsOpen && Time.time >= sensorHoldUntil)
            {
                door.SetOpen(false);
            }
        }

        bool Occupied()
        {
            int n = Physics.OverlapSphereNonAlloc(sensorPoint.position, sensorRadius, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = buffer[i];
                if (c != null && c.GetComponentInParent<StatsComponent>() != null) return true;
            }
            return false;
        }

        void Apply()
        {
            float secs = Mathf.Max(0.05f, seconds);
            for (int i = 0; i < leaves.Length; i++)
            {
                DoorLeaf l = leaves[i];
                if (l == null || l.leaf == null) continue;
                float p = ease.Evaluate(Mathf.Clamp01((clock - l.delay) / secs));
                if (l.motion == LeafMotion.Slide)
                    l.leaf.localPosition = l.closedPos + l.slideOffset * p;
                else
                {
                    Vector3 axis = l.rotateAxis.sqrMagnitude < 0.0001f ? Vector3.up : l.rotateAxis.normalized;
                    l.leaf.localRotation = l.closedRot * Quaternion.AngleAxis(l.rotateAngle * p, axis);
                }
            }
        }

        // ------------------------------------------------------------ estilos e preparação (editor / menu de contexto)

        [ContextMenu("Estilo: correr, 1 folha")]
        void StyleSlideOne() { ApplyStyle(DoorStyle.SlideOne); }

        [ContextMenu("Estilo: correr, 2 folhas (abrem do centro)")]
        void StyleSlideTwo() { ApplyStyle(DoorStyle.SlideTwo); }

        [ContextMenu("Estilo: sobe (garagem, grade)")]
        void StyleLift() { ApplyStyle(DoorStyle.Lift); }

        [ContextMenu("Estilo: basculante (gira para cima)")]
        void StyleTilt() { ApplyStyle(DoorStyle.Tilt); }

        [ContextMenu("Estilo: 2 folhas de dobradiça")]
        void StyleHingedTwo() { ApplyStyle(DoorStyle.HingedTwo); }

        /// <summary>
        /// Preenche os números das folhas já arrastadas (mantém os objetos). Valores de partida: ajuste o deslocamento
        /// à largura/altura da sua folha e inverta o sinal se ela for para o lado errado.
        /// </summary>
        public void ApplyStyle(DoorStyle style)
        {
            int need = (style == DoorStyle.SlideTwo || style == DoorStyle.HingedTwo) ? 2 : 1;
            if (leaves == null) leaves = new DoorLeaf[0];
            if (leaves.Length < need)
            {
                DoorLeaf[] bigger = new DoorLeaf[need];
                for (int i = 0; i < bigger.Length; i++) bigger[i] = i < leaves.Length && leaves[i] != null ? leaves[i] : new DoorLeaf();
                leaves = bigger;
            }
            for (int i = 0; i < leaves.Length; i++) if (leaves[i] == null) leaves[i] = new DoorLeaf();

            switch (style)
            {
                case DoorStyle.SlideOne:
                    Set(0, LeafMotion.Slide, new Vector3(1.2f, 0f, 0f), 0f);
                    seconds = 1.2f;
                    break;
                case DoorStyle.SlideTwo:
                    Set(0, LeafMotion.Slide, new Vector3(1f, 0f, 0f), 0f);
                    Set(1, LeafMotion.Slide, new Vector3(-1f, 0f, 0f), 0f);
                    seconds = 0.9f;
                    break;
                case DoorStyle.Lift:
                    Set(0, LeafMotion.Slide, new Vector3(0f, 2.4f, 0f), 0f);
                    seconds = 2.2f;
                    break;
                case DoorStyle.Tilt:
                    Set(0, LeafMotion.Rotate, Vector3.zero, 90f);
                    leaves[0].rotateAxis = Vector3.right;
                    seconds = 1.8f;
                    break;
                case DoorStyle.HingedTwo:
                    Set(0, LeafMotion.Rotate, Vector3.zero, 95f);
                    Set(1, LeafMotion.Rotate, Vector3.zero, -95f);
                    leaves[0].rotateAxis = Vector3.up;
                    leaves[1].rotateAxis = Vector3.up;
                    seconds = 1.3f;
                    break;
            }
#if UNITY_EDITOR
            EditorUtility.SetDirty(this);
#endif
        }

        void Set(int i, LeafMotion motion, Vector3 offset, float angle)
        {
            DoorLeaf l = leaves[i];
            l.motion = motion;
            l.slideOffset = offset;
            l.rotateAngle = angle;
            l.delay = 0f;
        }

#if UNITY_EDITOR
        [ContextMenu("Preparar Door (Open Angle = 0)")]
        void PrepareDoor()
        {
            Door d = GetComponent<Door>();
            if (d == null) return;
            SerializedObject so = new SerializedObject(d);
            SerializedProperty p = so.FindProperty("openAngle");
            if (p == null) { Debug.LogWarning("[DoorMotion] A Door não tem o campo openAngle: ponha Open Angle = 0 à mão.", this); return; }
            Undo.RecordObject(d, "Preparar Door");
            p.floatValue = 0f;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(d);
        }

        void OnDrawGizmosSelected()
        {
            if (leaves == null) return;
            Gizmos.color = new Color(0.3f, 0.9f, 1f);
            for (int i = 0; i < leaves.Length; i++)
            {
                DoorLeaf l = leaves[i];
                if (l == null || l.leaf == null || l.motion != LeafMotion.Slide) continue;
                Transform parent = l.leaf.parent;
                Vector3 from = l.leaf.position;
                Vector3 to = parent != null ? parent.TransformPoint(l.leaf.localPosition + l.slideOffset) : from + l.slideOffset;
                Gizmos.DrawLine(from, to);
                Gizmos.DrawWireSphere(to, 0.08f);
            }
            if (sensor)
            {
                Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.6f);
                Gizmos.DrawWireSphere((sensorPoint != null ? sensorPoint : transform).position, sensorRadius);
            }
        }
#endif
    }
}
