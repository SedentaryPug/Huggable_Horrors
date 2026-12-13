using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Faz um NPC perceber o que os jogadores fazem: ele vê (alcance, ângulo e linha de visão) e ouve (ações barulhentas) o
    /// que um Memory Reporter registra, e lembra sozinho quando um jogador o acerta com um item ou arma (precisa de colisor).
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Memory/Npc Witness")]
    public class NpcWitness : MonoBehaviour, IItemHittable
    {
        [Header("Quem")]
        [Tooltip("Id do NPC na memória. Vazio = o actorId do Dialogue Actor deste objeto.")]
        [SerializeField] string npcId = "";

        [Header("Visão")]
        [Tooltip("De onde ele olha. Vazio = este objeto + 'Eye Height'.")]
        [SerializeField] Transform eyes;
        [SerializeField] float eyeHeight = 1.6f;
        [SerializeField] float sightRange = 12f;
        [SerializeField, Range(10f, 360f)] float sightAngle = 140f;
        [Tooltip("O que bloqueia a visão.")]
        [SerializeField] LayerMask sightMask = ~0;

        [Header("Audição (ações barulhentas)")]
        [SerializeField] float hearingRange = 6f;

        [Header("Agressão")]
        [Tooltip("Ação lembrada quando um jogador acerta este NPC com um item ou arma. Vazio = não lembra.")]
        [SerializeField] string hitDeed = "me_agrediu";

        [Header("Reações")]
        [SerializeField] List<MemoryReaction> reactions = new List<MemoryReaction>();

        static readonly List<NpcWitness> all = new List<NpcWitness>();
        static readonly RaycastHit[] hits = new RaycastHit[24];
        DialogueActor actor;
        float lastHit = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { all.Clear(); }

        /// <summary>Testemunhas ativas na cena.</summary>
        public static IList<NpcWitness> All { get { return all; } }

        public string NpcId
        {
            get
            {
                if (!string.IsNullOrEmpty(npcId)) return npcId;
                if (actor == null) actor = GetComponent<DialogueActor>();
                return actor != null ? actor.actorId : string.Empty;
            }
            set { npcId = value; }
        }

        public Vector3 EyePosition { get { return eyes != null ? eyes.position : transform.position + Vector3.up * eyeHeight; } }

        void OnEnable()
        {
            if (!all.Contains(this)) all.Add(this);
            NpcMemory.Remembered += OnRemembered;
        }

        void OnDisable()
        {
            all.Remove(this);
            NpcMemory.Remembered -= OnRemembered;
        }

        /// <summary>O NPC percebe algo neste ponto? 'source' é o objeto da ação (os colisores dele não tampam a visão).</summary>
        public bool CanPerceive(Vector3 point, bool loud, Transform source = null)
        {
            Vector3 eye = EyePosition;
            Vector3 to = point - eye;
            float distance = to.magnitude;
            if (loud && distance <= hearingRange) return true;
            if (distance > sightRange) return false;
            if (distance < 0.1f) return true;

            Vector3 flat = new Vector3(to.x, 0f, to.z);
            Vector3 forward = eyes != null ? eyes.forward : transform.forward;
            forward.y = 0f;
            if (flat.sqrMagnitude > 0.01f && Vector3.Angle(forward, flat) > sightAngle * 0.5f) return false;

            int count = Physics.RaycastNonAlloc(eye, to / distance, hits, distance - 0.05f, sightMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Transform t = hits[i].collider.transform;
                if (t.IsChildOf(transform)) continue;
                if (source != null && t.IsChildOf(source)) continue;
                if (hits[i].collider.GetComponentInParent<PlayerContext>() != null) continue;     // outro jogador na frente não esconde
                return false;
            }
            return true;
        }

        public void OnItemHit(ItemHit hit)
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(hitDeed) || hit.attacker == null) return;
            if (Time.time - lastHit < 0.5f) return;
            PlayerContext player = PlayerRef.ContextOf(hit.attacker);
            if (player == null) return;             // só o que os jogadores fazem
            lastHit = Time.time;
            NpcMemory.Remember(NpcId, hitDeed, player);
        }

        void OnRemembered(string npc, string deed, PlayerContext by)
        {
            if (npc != NpcId) return;
            for (int i = 0; i < reactions.Count; i++)
                if (reactions[i] != null && reactions[i].deed == deed && reactions[i].onRemember != null) reactions[i].onRemember.Invoke();
        }
    }
}
