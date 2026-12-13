using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Legendas de som (acessibilidade): escreve na tela o que está sendo OUVIDO por perto e de que lado veio ("Passos — à esquerda",
    /// "Monstro · Impacto — atrás"). Usa o mesmo ruído do jogo (NoiseSystem): só aparece o que chega até o jogador, dentro do raio do som.
    /// Liga em Opções > Jogo e acessibilidade > Legendas de som. Um por jogador, criado sozinho; no split-screen cada um vê a sua.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/UI/Legendas De Som")]
    [PlayerModule("Interface", 8)]
    public class LegendasDeSom : MonoBehaviour
    {
        const int MaxLinhas = 4;
        const float Vida = 2.8f;
        const float Esmaecer = 0.7f;
        const float Junta = 0.8f;         // o mesmo som, do mesmo lado, dentro deste tempo só renova a linha

        class Linha
        {
            public string texto;
            public string chave;
            public float nasceu;
        }

        readonly List<Linha> linhas = new List<Linha>();
        PlayerContext player;
        PlayerOverlay overlay;
        RectTransform layer;
        Text[] textos;
        Image[] fundos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            PlayerContext.PlayerSpawned -= Instalar;
            PlayerContext.PlayerSpawned += Instalar;
        }

        static void Instalar(PlayerContext p)
        {
            if (p != null && p.GetComponentInChildren<LegendasDeSom>(true) == null) p.gameObject.AddComponent<LegendasDeSom>();
        }

        void OnEnable() { NoiseSystem.Emitted += AoOuvir; }

        void OnDisable()
        {
            NoiseSystem.Emitted -= AoOuvir;
            linhas.Clear();
        }

        // ------------------------------------------------------------------ o que foi ouvido
        void AoOuvir(NoiseEvent e)
        {
            if (!GameSettings.SoundSubtitles) return;
            if (player == null) player = PlayerRef.ContextOf(this);
            if (player == null || player.IsDead || player.Camera == null) return;
            if (e.kind == NoiseKind.Heartbeat || e.kind == NoiseKind.Breath) return;
            if (e.source != null && e.source.transform.IsChildOf(player.transform)) return;       // o seu próprio barulho não precisa de legenda

            Transform cam = player.Camera.transform;
            Vector3 para = e.position - cam.position;
            if (para.magnitude > e.radius) return;                                                 // não chega até aqui

            string nome = NomeDoSom(e.kind);
            string quem = Quem(e.source);
            string lado = Lado(cam, para);
            string chave = quem + nome + lado;
            float agora = Time.unscaledTime;

            for (int i = 0; i < linhas.Count; i++)
                if (linhas[i].chave == chave && agora - linhas[i].nasceu < Junta + Vida) { linhas[i].nasceu = agora; return; }

            Linha l = new Linha();
            l.chave = chave;
            l.texto = quem + nome + " — " + lado;
            l.nasceu = agora;
            linhas.Add(l);
            if (linhas.Count > MaxLinhas) linhas.RemoveAt(0);
        }

        static string NomeDoSom(NoiseKind k)
        {
            switch (k)
            {
                case NoiseKind.Footstep: return "Passos";
                case NoiseKind.Land: return "Queda";
                case NoiseKind.Gasp: return "Respiração ofegante";
                case NoiseKind.Item: return "Objeto";
                case NoiseKind.Impact: return "Impacto";
                case NoiseKind.Explosion: return "Explosão";
                case NoiseKind.Voice: return "Voz";
                case NoiseKind.Gunshot: return "Tiro";
                case NoiseKind.Distraction: return "Barulho";
                default: return "Barulho";
            }
        }

        static string Quem(GameObject source)
        {
            if (source == null) return string.Empty;
            PlayerContext p = source.GetComponentInParent<PlayerContext>();
            if (p != null) return "J" + (p.PlayerIndex + 1) + " · ";
            if (source.GetComponentInParent<StalkerBrain>() != null) return "Monstro · ";
            return string.Empty;
        }

        /// <summary>Em que direção, em relação para onde o jogador olha.</summary>
        static string Lado(Transform cam, Vector3 para)
        {
            Vector3 frente = cam.forward; frente.y = 0f;
            para.y = 0f;
            if (para.sqrMagnitude < 0.25f) return "aqui perto";
            if (frente.sqrMagnitude < 0.0001f) return "perto";
            float a = Vector3.SignedAngle(frente, para, Vector3.up);       // + = direita
            float abs = Mathf.Abs(a);
            if (abs < 35f) return "à frente";
            if (abs > 145f) return "atrás";
            return a > 0f ? "à direita" : "à esquerda";
        }

        // ------------------------------------------------------------------ tela
        void Update()
        {
            if (!GameSettings.SoundSubtitles || linhas.Count == 0)
            {
                if (layer != null && layer.gameObject.activeSelf) layer.gameObject.SetActive(false);
                if (!GameSettings.SoundSubtitles) linhas.Clear();
                return;
            }
            if (overlay == null) overlay = PlayerRef.Find<PlayerOverlay>(this);
            if (overlay == null) return;
            if (layer == null) Construir();
            if (!layer.gameObject.activeSelf) layer.gameObject.SetActive(true);

            float agora = Time.unscaledTime;
            for (int i = linhas.Count - 1; i >= 0; i--)
                if (agora - linhas[i].nasceu > Vida) linhas.RemoveAt(i);

            for (int i = 0; i < MaxLinhas; i++)
            {
                bool tem = i < linhas.Count;
                textos[i].gameObject.SetActive(tem);
                fundos[i].gameObject.SetActive(tem);
                if (!tem) continue;
                float idade = agora - linhas[i].nasceu;
                float a = Mathf.Clamp01((Vida - idade) / Esmaecer);
                textos[i].text = linhas[i].texto;
                Color c = textos[i].color; c.a = a; textos[i].color = c;
                Color f = fundos[i].color; f.a = 0.55f * a; fundos[i].color = f;
            }
        }

        void Construir()
        {
            layer = overlay.NewLayer("LegendasDeSom");
            textos = new Text[MaxLinhas];
            fundos = new Image[MaxLinhas];
            for (int i = 0; i < MaxLinhas; i++)
            {
                // a linha mais nova fica embaixo
                RectTransform fila = InvUI.Rect(layer, "linha" + i);
                InvUI.BottomCenter(fila, 360f, 26f, 128f + (MaxLinhas - 1 - i) * 28f);
                fundos[i] = InvUI.Img(fila, "fundo", new Color(0f, 0f, 0f, 0.55f));
                InvUI.Stretch(fundos[i].rectTransform);
                textos[i] = InvUI.Label(fila, "texto", "", 16, TextAnchor.MiddleCenter, Color.white);
                InvUI.Stretch(textos[i].rectTransform);
            }
        }
    }
}
