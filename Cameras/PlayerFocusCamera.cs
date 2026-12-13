using System;
using System.Collections.Generic;
using UnityEngine;
#if HORRORFPS_CINEMACHINE
using Unity.Cinemachine;
#endif

namespace HorrorFPS
{
    /// <summary>Enquadramento relativo ao jogador (inventário, registros...).</summary>
    [Serializable]
    public struct ViewShot
    {
        [Tooltip("Deslocamento a partir dos olhos, no espaço do corpo (X direita, Y cima, Z frente), em metros.")]
        public Vector3 offset;
        [Tooltip("Inclinação para baixo (graus).")]
        public float pitch;
        public float fov;
        [Tooltip("Segundos da transição.")]
        public float blend;

        public ViewShot(Vector3 offset, float pitch, float fov, float blend)
        {
            this.offset = offset;
            this.pitch = pitch;
            this.fov = fov;
            this.blend = blend;
        }
    }

    /// <summary>
    /// Câmeras cinematográficas (Cinemachine 3) de UM jogador. Quem quer enquadrar algo chama Focus / ShowView com uma chave própria
    /// e depois Release com a mesma chave; o pedido mais recente vence. Fora do foco o CinemachineBrain fica DESLIGADO, então o
    /// movimento e a câmera em primeira pessoa continuam exatamente como antes. No split-screen cada jogador usa um canal próprio.
    /// Sem o pacote Cinemachine (símbolo HORRORFPS_CINEMACHINE) tudo aqui vira "não faz nada" e Focus devolve falso.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Cameras/Player Focus Camera")]
    [PlayerModule("Câmera", 1)]
    public class PlayerFocusCamera : MonoBehaviour
    {
        [Header("Inventário")]
        [SerializeField] bool focusOnInventory = true;
        [SerializeField] ViewShot inventoryShot = new ViewShot(new Vector3(0.12f, -0.06f, 0.02f), 30f, 62f, 0.35f);

        [Header("Diário e registros")]
        [SerializeField] bool focusOnRecords = true;
        [SerializeField] ViewShot recordsShot = new ViewShot(new Vector3(0f, -0.1f, 0.08f), 42f, 52f, 0.45f);

        public static PlayerFocusCamera For(PlayerContext player)
        {
            return player != null ? player.GetComponentInChildren<PlayerFocusCamera>(true) : null;
        }

#if HORRORFPS_CINEMACHINE
        public static bool Available { get { return true; } }
#else
        public static bool Available { get { return false; } }
#endif

        public void ShowInventory(object key)
        {
            if (focusOnInventory) ShowView(key, inventoryShot);
            else Release(key);
        }

        public void ShowRecords(object key)
        {
            if (focusOnRecords) ShowView(key, recordsShot);
            else Release(key);
        }

#if HORRORFPS_CINEMACHINE
        class Request
        {
            public object key;
            public Vector3 position;
            public Quaternion rotation;
            public float fov, blend;
        }

        const int OriginPriority = 10;
        const int FocusPriority = 20;
        const float ProbeRadius = 0.12f;

        static readonly RaycastHit[] hits = new RaycastHit[16];

        readonly List<Request> requests = new List<Request>();
        PlayerContext player;
        Camera cam;
        CinemachineBrain brain;
        CinemachineCamera origin;
        readonly CinemachineCamera[] shots = new CinemachineCamera[2];
        int slot;
        bool engaged, dirty;
        int engagedFrame;
        float returnAt, lastBlend = 0.35f;
        Vector3 savedPosition;
        Quaternion savedRotation;
        float savedFov;

        /// <summary>Verdadeiro enquanto o Cinemachine controla a câmera (inclui a volta para a primeira pessoa).</summary>
        public bool IsEngaged { get { return engaged; } }

        /// <summary>Enquadra uma pose no mundo. Falso se o jogador não tem câmera utilizável.</summary>
        public bool Focus(object key, Vector3 position, Quaternion rotation, float fov, float blend)
        {
            if (key == null || !isActiveAndEnabled || !Engage()) return false;
            Request r = Find(key);
            if (r != null)
            {
                bool same = (r.position - position).sqrMagnitude < 0.0001f && Quaternion.Angle(r.rotation, rotation) < 0.5f
                            && Mathf.Approximately(r.fov, fov);
                if (same) return true;
                requests.Remove(r);
            }
            requests.Add(new Request { key = key, position = position, rotation = rotation, fov = fov, blend = Mathf.Max(0f, blend) });
            dirty = true;
            return true;
        }

        public bool ShowView(object key, ViewShot shot)
        {
            if (!Engage()) return false;
            Transform pivot = cam.transform.parent;
            Vector3 eyes = pivot.TransformPoint(savedPosition);
            Quaternion yaw = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            Vector3 target = Unblocked(eyes, eyes + yaw * shot.offset);
            return Focus(key, target, yaw * Quaternion.Euler(shot.pitch, 0f, 0f), shot.fov, shot.blend);
        }

        /// <summary>O pedido desta chave ainda vale? (um corte por morte ou cutscene limpa todos)</summary>
        public bool Has(object key) { return Find(key) != null; }

        public void Release(object key)
        {
            Request r = Find(key);
            if (r == null) return;
            lastBlend = r.blend;
            requests.Remove(r);
            dirty = true;
        }

        /// <summary>Volta para a primeira pessoa na hora, sem transição (morte, cutscene, troca de nível).</summary>
        public void CutToPlayer()
        {
            requests.Clear();
            Disengage();
        }

        void OnEnable() { FrameworkBridge.LevelChanging += CutToPlayer; }

        void OnDisable()
        {
            FrameworkBridge.LevelChanging -= CutToPlayer;
            CutToPlayer();
        }

        void OnDestroy()
        {
            if (origin != null) Destroy(origin.gameObject);
            for (int i = 0; i < shots.Length; i++) if (shots[i] != null) Destroy(shots[i].gameObject);
        }

        void Update()
        {
            if (!engaged) return;
            if (cam == null || player.IsDead || SceneDirector.IsBusy || CutsceneDirector.IsPlaying)
            {
                CutToPlayer();
                return;
            }
            // o brain precisa de um quadro na câmera de origem; sem isso o primeiro enquadramento seria um corte seco
            if (dirty && Time.frameCount > engagedFrame) Apply();
            else if (!dirty && requests.Count == 0 && Time.time >= returnAt && !brain.IsBlending) Disengage();
        }

        bool Engage()
        {
            if (engaged) return true;
            if (player == null) player = PlayerRef.ContextOf(this);
            if (player == null || player.IsDead) return false;
            cam = player.Camera;
            if (cam == null || cam.transform.parent == null) return false;

            savedPosition = cam.transform.localPosition;
            savedRotation = cam.transform.localRotation;
            savedFov = cam.fieldOfView;

            OutputChannels channel = (OutputChannels)((int)OutputChannels.Channel01 << Mathf.Clamp(player.PlayerIndex, 0, 14));
            if (origin == null) origin = NewCamera("[FocusCam origem]", cam.transform.parent, OriginPriority);
            for (int i = 0; i < shots.Length; i++)
                if (shots[i] == null) shots[i] = NewCamera("[FocusCam " + i + "]", player.transform, FocusPriority);

            origin.transform.SetParent(cam.transform.parent, false);
            origin.transform.localPosition = savedPosition;
            origin.transform.localRotation = savedRotation;
            origin.Lens = LensSettings.FromCamera(cam);
            origin.OutputChannel = channel;
            for (int i = 0; i < shots.Length; i++) shots[i].OutputChannel = channel;

            brain = cam.GetComponent<CinemachineBrain>();
            if (brain == null) brain = cam.gameObject.AddComponent<CinemachineBrain>();
            brain.ChannelMask = channel;
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;

            origin.gameObject.SetActive(true);
            brain.enabled = true;
            engaged = true;
            engagedFrame = Time.frameCount;
            return true;
        }

        void Apply()
        {
            dirty = false;
            if (requests.Count == 0)
            {
                brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, lastBlend);
                for (int i = 0; i < shots.Length; i++) shots[i].gameObject.SetActive(false);
                returnAt = Time.time + lastBlend + 0.05f;
                return;
            }
            Request r = requests[requests.Count - 1];
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, r.blend);
            int previous = slot;
            slot = 1 - slot;
            CinemachineCamera next = shots[slot];
            next.transform.SetPositionAndRotation(r.position, r.rotation);
            LensSettings lens = LensSettings.FromCamera(cam);
            lens.FieldOfView = Mathf.Clamp(r.fov, 20f, 110f);
            next.Lens = lens;
            next.gameObject.SetActive(true);
            shots[previous].gameObject.SetActive(false);
        }

        void Disengage()
        {
            if (!engaged) return;
            engaged = false;
            dirty = false;
            if (brain != null) brain.enabled = false;
            for (int i = 0; i < shots.Length; i++) if (shots[i] != null) shots[i].gameObject.SetActive(false);
            if (origin != null) origin.gameObject.SetActive(false);
            if (cam != null)
            {
                cam.transform.localPosition = savedPosition;
                cam.transform.localRotation = savedRotation;
                cam.fieldOfView = savedFov;
            }
        }

        static CinemachineCamera NewCamera(string name, Transform parent, int priority)
        {
            GameObject go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            CinemachineCamera c = go.AddComponent<CinemachineCamera>();
            c.Priority = priority;
            return c;
        }

        /// <summary>Puxa o ponto de volta se houver parede entre os olhos e ele.</summary>
        Vector3 Unblocked(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.001f) return to;
            d /= length;
            int n = Physics.SphereCastNonAlloc(from, ProbeRadius, d, hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = length;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(player.transform) || hits[i].distance <= 0f) continue;
                if (hits[i].distance < best) best = hits[i].distance;
            }
            return from + d * best;
        }

        Request Find(object key)
        {
            for (int i = 0; i < requests.Count; i++) if (ReferenceEquals(requests[i].key, key)) return requests[i];
            return null;
        }
#else
        public bool IsEngaged { get { return false; } }
        public bool Focus(object key, Vector3 position, Quaternion rotation, float fov, float blend) { return false; }
        public bool ShowView(object key, ViewShot shot) { return false; }
        public bool Has(object key) { return false; }
        public void Release(object key) { }
        public void CutToPlayer() { }
#endif
    }
}
