using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Co-op local: quem morreu de vez (o jogo continua porque um colega está vivo) passa a ASSISTIR o colega, em vez de ficar olhando o chão.
    /// Alguns segundos depois do corpo cair a câmera do morto voa para trás do colega e o segue; as setas (D-pad esquerda / direita,
    /// A / D no teclado) trocam de colega. A tela escura de morte se abre (DamageHUD) e uma dica diz quem está sendo observado.
    /// Quando o morto é reanimado, ou todos morrem (game over), a câmera volta como estava.
    ///
    /// Um por jogador, criado sozinho. Não depende de Cinemachine: só move a câmera do próprio jogador morto e devolve no fim.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Cameras/Espectador De Colega")]
    [PlayerModule("Câmera", 6)]
    [DefaultExecutionOrder(300)]
    public class EspectadorDeColega : MonoBehaviour
    {
        [Tooltip("Desligado: o jogador morto continua vendo só a cena de morte.")]
        [SerializeField] bool ligado = true;
        [Tooltip("Segundos depois do corpo bater no chão até a câmera sair para assistir o colega.")]
        [SerializeField] float esperaDepoisDeCair = 1.8f;
        [Tooltip("Distância (m) atrás do colega.")]
        [SerializeField] float distancia = 2.6f;
        [Tooltip("Altura (m) acima da cabeça do colega.")]
        [SerializeField] float altura = 0.5f;
        [Tooltip("Quanto maior, mais rápido a câmera alcança o colega (a transição inicial também usa isto).")]
        [SerializeField] float suavidade = 6f;
        [SerializeField] float campoDeVisao = 70f;

        PlayerContext player;
        DeathSequence death;
        ItemInput input;
        Camera cam;
        PlayerContext alvo;
        bool ativo, temPose;
        Vector3 localPos, posAtual;
        Quaternion localRot, rotAtual;
        float fovSalvo;
        float proximaBusca;

        static readonly System.Collections.Generic.List<PlayerContext> candidatos = new System.Collections.Generic.List<PlayerContext>();
        static readonly RaycastHit[] hits = new RaycastHit[8];

        /// <summary>Está assistindo um colega agora.</summary>
        public bool Assistindo { get { return ativo; } }
        public PlayerContext Alvo { get { return alvo; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            PlayerContext.PlayerSpawned -= Instalar;
            PlayerContext.PlayerSpawned += Instalar;
        }

        static void Instalar(PlayerContext p)
        {
            if (p != null && p.GetComponentInChildren<EspectadorDeColega>(true) == null) p.gameObject.AddComponent<EspectadorDeColega>();
        }

        void OnDisable() { if (ativo) Parar(); }

        bool Resolver()
        {
            if (player != null && death != null && cam != null) return true;
            if (Time.unscaledTime < proximaBusca) return false;
            proximaBusca = Time.unscaledTime + 0.5f;
            if (player == null) player = PlayerRef.ContextOf(this);
            if (player == null) return false;
            if (death == null) death = PlayerRef.Find<DeathSequence>(this);
            if (input == null) input = PlayerRef.Find<ItemInput>(this);
            if (cam == null) cam = player.Camera;
            return player != null && death != null && cam != null;
        }

        void Update()
        {
            if (!Resolver()) return;

            bool podeAssistir = ligado && player.IsDead && death.IsActive && death.Elapsed >= death.FallSeconds + esperaDepoisDeCair;
            if (!podeAssistir)
            {
                if (ativo) Parar();
                return;
            }

            if (!ativo)
            {
                if (Escolher(null, 0)) Iniciar();
                return;
            }

            if (!Valido(alvo) && !Escolher(null, 0)) { Parar(); return; }
            if (input != null)
            {
                if (ItemInput.Pressed(input.NavRight)) Escolher(alvo, 1);
                else if (ItemInput.Pressed(input.NavLeft)) Escolher(alvo, -1);
            }

            death.SpectatorBlend = Mathf.MoveTowards(death.SpectatorBlend, 1f, Time.unscaledDeltaTime * 1.1f);
            death.SpectatorHint = "Observando J" + (alvo.PlayerIndex + 1) + (Quantos() > 1 ? "   (setas: trocar de colega)" : "");
        }

        bool Valido(PlayerContext p)
        {
            return p != null && p != player && !p.IsDead && p.Camera != null && p.isActiveAndEnabled;
        }

        int Quantos()
        {
            int n = 0;
            for (int i = 0; i < PlayerContext.All.Count; i++) if (Valido(PlayerContext.All[i])) n++;
            return n;
        }

        /// <summary>Escolhe o alvo: atual + passo (-1, 0, 1) entre os colegas vivos. Falso se não há nenhum.</summary>
        bool Escolher(PlayerContext atual, int passo)
        {
            candidatos.Clear();
            for (int i = 0; i < PlayerContext.All.Count; i++)
                if (Valido(PlayerContext.All[i])) candidatos.Add(PlayerContext.All[i]);
            if (candidatos.Count == 0) { alvo = null; return false; }

            int index = atual != null ? candidatos.IndexOf(atual) : -1;
            if (index < 0) index = 0;
            else if (passo != 0) index = (index + passo + candidatos.Count) % candidatos.Count;
            alvo = candidatos[index];
            return true;
        }

        void Iniciar()
        {
            ativo = true;
            temPose = false;
            localPos = cam.transform.localPosition;
            localRot = cam.transform.localRotation;
            fovSalvo = cam.fieldOfView;
            posAtual = cam.transform.position;
            rotAtual = cam.transform.rotation;
            temPose = true;
        }

        void Parar()
        {
            ativo = false;
            temPose = false;
            alvo = null;
            if (cam != null)
            {
                cam.transform.localPosition = localPos;
                cam.transform.localRotation = localRot;
                cam.fieldOfView = fovSalvo;
            }
            if (death != null) { death.SpectatorBlend = 0f; death.SpectatorHint = string.Empty; }
        }

        void LateUpdate()
        {
            if (!ativo || cam == null || !Valido(alvo) || !temPose) return;

            Transform head = alvo.Camera.transform;
            Vector3 foco = head.position;
            Quaternion yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            Vector3 desejada = foco - yaw * Vector3.forward * distancia + Vector3.up * altura;
            desejada = SemParede(foco, desejada, alvo.transform);

            Vector3 olhar = (foco - Vector3.up * 0.1f) - desejada;
            Quaternion rotDesejada = olhar.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(olhar) : rotAtual;

            float k = 1f - Mathf.Exp(-suavidade * Time.unscaledDeltaTime);
            posAtual = Vector3.Lerp(posAtual, desejada, k);
            rotAtual = Quaternion.Slerp(rotAtual, rotDesejada, k);
            cam.transform.SetPositionAndRotation(posAtual, rotAtual);
            cam.fieldOfView = campoDeVisao;
        }

        /// <summary>Puxa a câmera para perto do colega se houver parede entre eles.</summary>
        Vector3 SemParede(Vector3 from, Vector3 to, Transform ignorar)
        {
            Vector3 d = to - from;
            float length = d.magnitude;
            if (length < 0.01f) return to;
            d /= length;
            int n = Physics.SphereCastNonAlloc(from, 0.2f, d, hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = length;
            for (int i = 0; i < n; i++)
            {
                Collider c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(ignorar) || c.transform.IsChildOf(transform) || hits[i].distance <= 0f) continue;
                if (hits[i].distance < best) best = hits[i].distance;
            }
            return from + d * Mathf.Max(0.3f, best - 0.1f);
        }
    }
}
