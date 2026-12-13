using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Enquadra quem fala numa conversa (diálogo completo) para cada jogador que assiste, com o PlayerFocusCamera (Cinemachine).
    /// Quando o orador muda, a câmera passa de um para o outro; na fala do jogador ou do narrador ela fica onde estava.
    /// Orador longe demais ou atrás de uma parede (rádio, voz de outra sala) não puxa a câmera. Quem leva dano volta para a
    /// primeira pessoa e fica assim até o fim da conversa. Criado e encerrado pelo DialogueManager.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Cameras/Dialogue Focus")]
    public sealed class DialogueFocus : MonoBehaviour
    {
        const float MaxSpeakerDistance = 6f;
        const float Recenter = 0.35f;           // o orador andou mais que isto (m): enquadra de novo
        const float AimBelow = 0.12f;           // mira um pouco abaixo da cabeça: o rosto fica acima da caixa de texto

        static readonly RaycastHit[] hits = new RaycastHit[24];

        class Viewer
        {
            public PlayerContext player;
            public PlayerFocusCamera camera;
            public StatsComponent stats;
            public System.Action<StatsComponent, DamageInfo, float> onDamaged;
            public DialogueActor shown;
            public Vector3 anchor;
            public bool hurt;
        }

        readonly List<Viewer> viewers = new List<Viewer>();
        DialogueActor owner, speaker;

        /// <summary>Nulo se não há Cinemachine ou o dono da conversa não quer foco: quem chama usa o olhar de relance antigo.</summary>
        public static DialogueFocus Create(Transform parent, List<PlayerContext> players, DialogueActor actor)
        {
            if (!PlayerFocusCamera.Available || actor == null || !actor.cinematicFocus) return null;
            GameObject go = new GameObject("DialogueFocus");
            go.transform.SetParent(parent, false);
            DialogueFocus f = go.AddComponent<DialogueFocus>();
            f.owner = f.speaker = actor;
            for (int i = 0; i < players.Count; i++) f.Add(players[i]);
            f.Refresh();
            return f;
        }

        public void SetActor(DialogueActor actor)
        {
            if (actor != null) speaker = actor;
        }

        public void Release()
        {
            for (int i = 0; i < viewers.Count; i++)
            {
                Viewer v = viewers[i];
                if (v.stats != null) v.stats.Damaged -= v.onDamaged;
                if (v.camera != null) v.camera.Release(this);
            }
            viewers.Clear();
            Destroy(gameObject);
        }

        void Add(PlayerContext player)
        {
            PlayerFocusCamera cam = PlayerFocusCamera.For(player);
            if (cam == null) return;
            Viewer v = new Viewer { player = player, camera = cam, stats = player.Stats };
            v.onDamaged = (s, info, applied) =>
            {
                if (applied <= 0f) return;
                v.hurt = true;
                if (v.camera != null) v.camera.Release(this);
            };
            if (v.stats != null) v.stats.Damaged += v.onDamaged;
            viewers.Add(v);
        }

        void Update() { Refresh(); }

        void Refresh()
        {
            if (CutsceneDirector.IsPlaying || SceneDirector.IsBusy) return;
            for (int i = 0; i < viewers.Count; i++)
            {
                Viewer v = viewers[i];
                if (v.hurt || v.player == null || v.camera == null || v.player.IsDead) continue;

                DialogueActor wanted = speaker != null ? speaker : owner;
                bool current = wanted != null && wanted == v.shown && v.camera.Has(this)
                               && (wanted.LookPosition - v.anchor).sqrMagnitude < Recenter * Recenter;
                if (current) continue;
                if (wanted == null || !wanted.cinematicFocus) continue;
                if (Frame(v, wanted)) continue;
                // não dá para ver este orador: fica no que já estava; sem nada (corte de cutscene), volta ao dono da conversa
                if (!v.camera.Has(this) && owner != null && owner != wanted) Frame(v, owner);
            }
        }

        bool Frame(Viewer v, DialogueActor actor)
        {
            Camera cam = v.player.Camera;
            if (cam == null || cam.transform.parent == null) return false;
            Vector3 eyes = cam.transform.parent.position;       // o pivô: o Cinemachine não mexe nele
            Vector3 head = actor.LookPosition;
            Vector3 d = head - eyes;
            float distance = d.magnitude;
            if (distance < 0.2f || distance > MaxSpeakerDistance || Hidden(eyes, d / distance, distance, actor)) return false;

            // só aproxima (no caminho já conferido); nunca recua, para não atravessar a parede atrás do jogador
            Vector3 position = head - d / distance * Mathf.Min(distance, actor.focusDistance);
            Quaternion rotation = Quaternion.LookRotation(head + Vector3.down * AimBelow - position);
            if (!v.camera.Focus(this, position, rotation, actor.focusFov, actor.focusBlend)) return false;
            v.shown = actor;
            v.anchor = head;
            return true;
        }

        static bool Hidden(Vector3 from, Vector3 direction, float distance, DialogueActor actor)
        {
            Transform body = actor.faceRoot != null ? actor.faceRoot : actor.transform;
            int n = Physics.RaycastNonAlloc(from, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Transform t = hits[i].collider.transform;
                if (t.IsChildOf(body) || t.IsChildOf(actor.transform) || t.GetComponentInParent<PlayerContext>() != null) continue;
                return true;
            }
            return false;
        }
    }
}
