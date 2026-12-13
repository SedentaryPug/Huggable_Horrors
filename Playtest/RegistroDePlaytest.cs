using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// REGISTRO DE PLAYTEST: grava num arquivo de texto (uma linha por fato, separado por TAB) o que acontece numa sessão de teste,
    /// para você ver depois ONDE as pessoas morrem, ficam paradas, fazem barulho e como o ritmo do diretor se comportou.
    /// Linhas: rastro (posição de cada jogador a cada 3 s), parado (jogador quase sem se mexer por 6 s), morte, barulho (raio 8 m ou mais),
    /// fase (mudança do Diretor de Tensão), save e nivel.
    /// Fica LIGADO no Editor e em builds de desenvolvimento; num build normal fica desligado, a não ser que você ligue
    /// (RegistroDePlaytest.Ligado = true, ou a opção do menu Tools). Os arquivos ficam em
    /// Application.persistentDataPath/HorrorFPS/Playtest. Veja o resumo em Tools > Horror FPS > Project > Resumo de Playtest.
    /// Nasce sozinho. Não grava nada de pessoal: só posição no mundo, jogador (J1..J4) e tipo do evento.
    /// </summary>
    public class RegistroDePlaytest : MonoBehaviour
    {
        public const string PrefKey = "HorrorFPS.Playtest.On";
        public const string Cabecalho = "t\ttipo\tnivel\tjogador\tx\ty\tz\tdetalhe";

        static RegistroDePlaytest instance;

        /// <summary>Liga e desliga o registro (guardado no PlayerPrefs; o padrão é ligado só no Editor e em build de desenvolvimento).</summary>
        public static bool Ligado
        {
            get { return PlayerPrefs.GetInt(PrefKey, (Application.isEditor || Debug.isDebugBuild) ? 1 : 0) == 1; }
            set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); }
        }

        public static string Pasta
        {
            get { return Path.Combine(Path.Combine(Application.persistentDataPath, "HorrorFPS"), "Playtest"); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null || !Ligado) return;
            GameObject go = new GameObject("[HorrorFPS] Registro de Playtest");
            go.AddComponent<RegistroDePlaytest>();
            DontDestroyOnLoad(go);
        }

        /// <summary>Anota um fato seu (ex.: "boss_acordou") para aparecer no resumo e no mapa.</summary>
        public static void Anotar(string tipo, Vector3 posicao, int jogador, string detalhe)
        {
            if (instance != null) instance.Escrever(tipo, jogador, posicao, detalhe);
        }

        StreamWriter arquivo;
        float proximoRastro;
        float proximaDescarga;
        readonly Dictionary<PlayerContext, Vector3> ultimaPosicao = new Dictionary<PlayerContext, Vector3>();
        readonly Dictionary<PlayerContext, float> paradoDesde = new Dictionary<PlayerContext, float>();
        readonly HashSet<PlayerContext> assinados = new HashSet<PlayerContext>();
        readonly StringBuilder linha = new StringBuilder();
        string ultimoNivel = "";

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            try
            {
                Directory.CreateDirectory(Pasta);
                string nome = "sessao_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".tsv";
                arquivo = new StreamWriter(Path.Combine(Pasta, nome), false, new UTF8Encoding(false));
                arquivo.WriteLine(Cabecalho);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[HorrorFPS] Registro de playtest desligado: " + e.Message);
                arquivo = null;
            }
        }

        void OnEnable()
        {
            NoiseSystem.Emitted += AoBarulho;
            DiretorDeTensao.FaseMudou += AoMudarDeFase;
            SaveSystem.Saved += AoSalvar;
            PlayerContext.PlayerSpawned += Assinar;
            PlayerContext.PlayerRemoved += Desassinar;
            for (int i = 0; i < PlayerContext.All.Count; i++) Assinar(PlayerContext.All[i]);
        }

        void OnDisable()
        {
            NoiseSystem.Emitted -= AoBarulho;
            DiretorDeTensao.FaseMudou -= AoMudarDeFase;
            SaveSystem.Saved -= AoSalvar;
            PlayerContext.PlayerSpawned -= Assinar;
            PlayerContext.PlayerRemoved -= Desassinar;
        }

        void OnDestroy()
        {
            if (arquivo != null) { try { arquivo.Flush(); arquivo.Close(); } catch (Exception) { } arquivo = null; }
            if (instance == this) instance = null;
        }

        void OnApplicationPause(bool pausado) { if (pausado) Descarregar(); }
        void OnApplicationQuit() { Descarregar(); }

        void Descarregar()
        {
            if (arquivo != null) { try { arquivo.Flush(); } catch (Exception) { } }
        }

        void Assinar(PlayerContext p)
        {
            if (p == null || !assinados.Add(p)) return;
            p.Died += AoMorrer;
        }

        void Desassinar(PlayerContext p)
        {
            if (p == null) return;
            if (assinados.Remove(p)) p.Died -= AoMorrer;
            ultimaPosicao.Remove(p);
            paradoDesde.Remove(p);
        }

        // ------------------------------------------------------------------ eventos
        void AoMorrer(PlayerContext p)
        {
            if (p == null) return;
            Escrever("morte", p.PlayerIndex + 1, p.transform.position, Dificuldade.Nome);
        }

        void AoBarulho(NoiseEvent e)
        {
            if (e.radius < 8f) return;
            int jogador = 0;
            string origem = "";
            if (e.source != null)
            {
                origem = e.source.name;
                PlayerContext p = e.source.GetComponentInParent<PlayerContext>();
                if (p != null) jogador = p.PlayerIndex + 1;
            }
            Escrever("barulho", jogador, e.position, e.kind + ":" + e.radius.ToString("0", CultureInfo.InvariantCulture) + ":" + origem);
        }

        void AoMudarDeFase(FaseDeTensao antiga, FaseDeTensao nova)
        {
            Escrever("fase", 0, Vector3.zero, antiga + ">" + nova + ":" + DiretorDeTensao.Intensidade.ToString("0.00", CultureInfo.InvariantCulture));
        }

        void AoSalvar(int slot)
        {
            Escrever("save", 0, Vector3.zero, "slot" + slot);
        }

        // ------------------------------------------------------------------ amostragem
        void Update()
        {
            if (arquivo == null) return;
            string nivel = GameSession.CurrentLevelId ?? "";
            if (nivel != ultimoNivel)
            {
                ultimoNivel = nivel;
                Escrever("nivel", 0, Vector3.zero, nivel);
            }

            if (Time.time >= proximaDescarga)
            {
                proximaDescarga = Time.time + 10f;
                Descarregar();
            }

            if (!GameSession.IsActive || Time.timeScale <= 0f || Time.time < proximoRastro) return;
            proximoRastro = Time.time + 3f;

            for (int i = 0; i < PlayerContext.All.Count; i++)
            {
                PlayerContext p = PlayerContext.All[i];
                if (p == null || p.IsDead) continue;
                Vector3 pos = p.transform.position;
                Escrever("rastro", p.PlayerIndex + 1, pos, "");

                Vector3 antes;
                if (ultimaPosicao.TryGetValue(p, out antes) && (pos - antes).sqrMagnitude < 0.25f)
                {
                    float desde;
                    if (!paradoDesde.TryGetValue(p, out desde)) { desde = Time.time - 3f; paradoDesde[p] = desde; }
                    if (Time.time - desde >= 6f)
                    {
                        Escrever("parado", p.PlayerIndex + 1, pos, (Time.time - desde).ToString("0", CultureInfo.InvariantCulture));
                        paradoDesde[p] = Time.time;
                    }
                }
                else
                {
                    paradoDesde.Remove(p);
                    ultimaPosicao[p] = pos;
                }
            }
        }

        void Escrever(string tipo, int jogador, Vector3 pos, string detalhe)
        {
            if (arquivo == null) return;
            linha.Length = 0;
            linha.Append(Time.realtimeSinceStartup.ToString("0.0", CultureInfo.InvariantCulture)).Append('\t');
            linha.Append(tipo).Append('\t');
            linha.Append(Limpar(GameSession.CurrentLevelId ?? "")).Append('\t');
            linha.Append(jogador).Append('\t');
            linha.Append(pos.x.ToString("0.0", CultureInfo.InvariantCulture)).Append('\t');
            linha.Append(pos.y.ToString("0.0", CultureInfo.InvariantCulture)).Append('\t');
            linha.Append(pos.z.ToString("0.0", CultureInfo.InvariantCulture)).Append('\t');
            linha.Append(Limpar(detalhe));
            try { arquivo.WriteLine(linha.ToString()); }
            catch (Exception) { arquivo = null; }
        }

        static string Limpar(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
        }
    }
}
