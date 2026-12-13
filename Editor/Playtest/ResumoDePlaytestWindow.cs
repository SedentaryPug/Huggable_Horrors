using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS.PlaytestTools
{
    /// <summary>
    /// Tools &gt; Horror FPS &gt; Project &gt; Resumo de Playtest. Lê os arquivos que o <see cref="RegistroDePlaytest"/> grava, mostra
    /// um resumo (mortes por jogador e por zona, onde ficam parados, barulhos, tempo em cada fase do Diretor de Tensão) e desenha
    /// os pontos na Scene View: rastro, mortes, paradas e barulhos. Escolha uma sessão ou some todas.
    /// </summary>
    public class ResumoDePlaytestWindow : EditorWindow
    {
        class Evento
        {
            public float t;
            public string tipo;
            public string nivel;
            public int jogador;
            public Vector3 pos;
            public string detalhe;
        }

        class Zona
        {
            public Vector3 centro;
            public float valor;
        }

        const float Celula = 4f;

        List<string> arquivos = new List<string>();
        List<Evento> eventos = new List<Evento>();
        string[] nomes = new string[0];
        int escolhido;
        bool somarTudo;
        int filtroNivel;
        string[] niveis = new string[] { "(todos)" };
        bool desenhar = true;
        bool verRastro = true, verMortes = true, verParadas = true, verBarulhos = true;
        Vector2 rolagem;
        string resumo = "Nenhuma sessão gravada ainda. Jogue com o registro ligado e volte aqui.";
        List<Zona> zonasMortais = new List<Zona>();

        [MenuItem(HorrorFPSMenu.Project + "Resumo de Playtest", false, HorrorFPSMenu.ProjectOrder + 1)]
        static void Abrir()
        {
            ResumoDePlaytestWindow w = GetWindow<ResumoDePlaytestWindow>("Resumo de Playtest");
            w.minSize = new Vector2(460f, 360f);
            w.Show();
            w.Recarregar();
        }

        void OnEnable()
        {
            SceneView.duringSceneGui += AoDesenharNaCena;
            Recarregar();
        }

        void OnDisable() { SceneView.duringSceneGui -= AoDesenharNaCena; }

        // ------------------------------------------------------------------ dados
        void Recarregar()
        {
            arquivos.Clear();
            string pasta = RegistroDePlaytest.Pasta;
            if (Directory.Exists(pasta))
            {
                string[] achados = Directory.GetFiles(pasta, "sessao_*.tsv");
                Array.Sort(achados, StringComparer.Ordinal);
                Array.Reverse(achados);
                arquivos.AddRange(achados);
            }
            nomes = new string[arquivos.Count];
            for (int i = 0; i < arquivos.Count; i++) nomes[i] = Path.GetFileNameWithoutExtension(arquivos[i]);
            if (escolhido >= arquivos.Count) escolhido = 0;
            Carregar();
        }

        void Carregar()
        {
            eventos.Clear();
            if (arquivos.Count > 0)
            {
                if (somarTudo) { for (int i = 0; i < arquivos.Count; i++) Ler(arquivos[i]); }
                else Ler(arquivos[escolhido]);
            }

            List<string> lista = new List<string>();
            lista.Add("(todos)");
            for (int i = 0; i < eventos.Count; i++)
                if (!string.IsNullOrEmpty(eventos[i].nivel) && !lista.Contains(eventos[i].nivel)) lista.Add(eventos[i].nivel);
            niveis = lista.ToArray();
            if (filtroNivel >= niveis.Length) filtroNivel = 0;
            Resumir();
            SceneView.RepaintAll();
        }

        void Ler(string caminho)
        {
            string[] linhas;
            try { linhas = File.ReadAllLines(caminho); }
            catch (Exception e) { Debug.LogWarning("[HorrorFPS] Não consegui ler " + caminho + ": " + e.Message); return; }
            for (int i = 1; i < linhas.Length; i++)
            {
                string[] c = linhas[i].Split('\t');
                if (c.Length < 7) continue;
                Evento e = new Evento();
                float.TryParse(c[0], NumberStyles.Float, CultureInfo.InvariantCulture, out e.t);
                e.tipo = c[1];
                e.nivel = c[2];
                int.TryParse(c[3], out e.jogador);
                float x, y, z;
                float.TryParse(c[4], NumberStyles.Float, CultureInfo.InvariantCulture, out x);
                float.TryParse(c[5], NumberStyles.Float, CultureInfo.InvariantCulture, out y);
                float.TryParse(c[6], NumberStyles.Float, CultureInfo.InvariantCulture, out z);
                e.pos = new Vector3(x, y, z);
                e.detalhe = c.Length > 7 ? c[7] : "";
                eventos.Add(e);
            }
        }

        bool Passa(Evento e)
        {
            return filtroNivel <= 0 || filtroNivel >= niveis.Length || e.nivel == niveis[filtroNivel];
        }

        static string Chave(Vector3 p)
        {
            return Mathf.FloorToInt(p.x / Celula) + "," + Mathf.FloorToInt(p.z / Celula);
        }

        static Vector3 CentroDaChave(string chave)
        {
            string[] c = chave.Split(',');
            int cx = int.Parse(c[0]);
            int cz = int.Parse(c[1]);
            return new Vector3((cx + 0.5f) * Celula, 0f, (cz + 0.5f) * Celula);
        }

        void Resumir()
        {
            zonasMortais.Clear();
            if (eventos.Count == 0)
            {
                resumo = arquivos.Count == 0 ? "Nenhuma sessão gravada ainda. Jogue com o registro ligado e volte aqui." : "A sessão está vazia.";
                return;
            }

            Dictionary<string, int> porTipo = new Dictionary<string, int>();
            int[] mortesPorJogador = new int[5];
            Dictionary<string, float> mortes = new Dictionary<string, float>();
            Dictionary<string, float> paradas = new Dictionary<string, float>();
            Dictionary<string, int> barulhos = new Dictionary<string, int>();
            Dictionary<string, float> tempoFase = new Dictionary<string, float>();
            string faseAtual = null;
            float inicioFase = 0f;
            float fim = 0f;

            for (int i = 0; i < eventos.Count; i++)
            {
                Evento e = eventos[i];
                if (e.t > fim) fim = e.t;
                if (!Passa(e)) continue;
                int n;
                porTipo.TryGetValue(e.tipo, out n);
                porTipo[e.tipo] = n + 1;

                if (e.tipo == "morte")
                {
                    mortesPorJogador[Mathf.Clamp(e.jogador, 0, 4)]++;
                    Soma(mortes, Chave(e.pos), 1f);
                }
                else if (e.tipo == "parado")
                {
                    float seg;
                    float.TryParse(e.detalhe, NumberStyles.Float, CultureInfo.InvariantCulture, out seg);
                    Soma(paradas, Chave(e.pos), Mathf.Max(1f, seg));
                }
                else if (e.tipo == "barulho")
                {
                    string[] partes = e.detalhe.Split(':');
                    string tipoDoBarulho = partes.Length > 0 ? partes[0] : "?";
                    int b;
                    barulhos.TryGetValue(tipoDoBarulho, out b);
                    barulhos[tipoDoBarulho] = b + 1;
                }
                else if (e.tipo == "fase")
                {
                    string[] partes = e.detalhe.Split(':');
                    string[] troca = partes[0].Split('>');
                    if (troca.Length == 2)
                    {
                        if (faseAtual != null) Soma(tempoFase, faseAtual, e.t - inicioFase);
                        faseAtual = troca[1];
                        inicioFase = e.t;
                    }
                }
            }
            if (faseAtual != null) Soma(tempoFase, faseAtual, Mathf.Max(0f, fim - inicioFase));

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Sessões lidas: " + (somarTudo ? arquivos.Count : 1) + "    Duração (última): " + Formatar(fim));
            sb.AppendLine();
            sb.Append("Eventos: ");
            foreach (KeyValuePair<string, int> kv in porTipo) sb.Append(kv.Key + " " + kv.Value + "   ");
            sb.AppendLine();
            sb.AppendLine();
            sb.Append("Mortes por jogador: ");
            for (int j = 1; j <= 4; j++) if (mortesPorJogador[j] > 0) sb.Append("J" + j + " " + mortesPorJogador[j] + "   ");
            if (mortesPorJogador[0] > 0) sb.Append("(sem jogador) " + mortesPorJogador[0]);
            sb.AppendLine();
            sb.AppendLine();

            sb.AppendLine("Zonas mais mortais (quadrados de " + Celula + " m):");
            List<KeyValuePair<string, float>> top = Maiores(mortes, 5);
            for (int i = 0; i < top.Count; i++)
            {
                Vector3 c = CentroDaChave(top[i].Key);
                sb.AppendLine("  " + (i + 1) + ". x " + c.x.ToString("0") + "  z " + c.z.ToString("0") + "  —  " + top[i].Value.ToString("0") + " morte(s)");
                Zona z = new Zona();
                z.centro = c;
                z.valor = top[i].Value;
                zonasMortais.Add(z);
            }
            if (top.Count == 0) sb.AppendLine("  nenhuma morte registrada");
            sb.AppendLine();

            sb.AppendLine("Onde ficam parados (segundos somados):");
            top = Maiores(paradas, 5);
            for (int i = 0; i < top.Count; i++)
            {
                Vector3 c = CentroDaChave(top[i].Key);
                sb.AppendLine("  " + (i + 1) + ". x " + c.x.ToString("0") + "  z " + c.z.ToString("0") + "  —  " + Formatar(top[i].Value));
            }
            if (top.Count == 0) sb.AppendLine("  ninguém ficou parado por muito tempo");
            sb.AppendLine();

            sb.Append("Barulhos grandes por tipo: ");
            foreach (KeyValuePair<string, int> kv in barulhos) sb.Append(kv.Key + " " + kv.Value + "   ");
            sb.AppendLine();
            sb.AppendLine();

            sb.Append("Tempo em cada fase do diretor: ");
            foreach (KeyValuePair<string, float> kv in tempoFase) sb.Append(kv.Key + " " + Formatar(kv.Value) + "   ");
            resumo = sb.ToString();
        }

        static void Soma(Dictionary<string, float> d, string chave, float v)
        {
            float atual;
            d.TryGetValue(chave, out atual);
            d[chave] = atual + v;
        }

        static List<KeyValuePair<string, float>> Maiores(Dictionary<string, float> d, int quantos)
        {
            List<KeyValuePair<string, float>> lista = new List<KeyValuePair<string, float>>(d);
            lista.Sort(delegate (KeyValuePair<string, float> a, KeyValuePair<string, float> b) { return b.Value.CompareTo(a.Value); });
            if (lista.Count > quantos) lista.RemoveRange(quantos, lista.Count - quantos);
            return lista;
        }

        static string Formatar(float segundos)
        {
            int s = Mathf.RoundToInt(segundos);
            return (s / 60) + " min " + (s % 60).ToString("00") + " s";
        }

        // ------------------------------------------------------------------ janela
        void OnGUI()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            bool ligado = EditorGUILayout.ToggleLeft("Registro ligado (vale na próxima vez que jogar)", RegistroDePlaytest.Ligado);
            if (ligado != RegistroDePlaytest.Ligado) { RegistroDePlaytest.Ligado = ligado; PlayerPrefs.Save(); }
            if (GUILayout.Button("Abrir pasta", GUILayout.Width(100f)))
            {
                Directory.CreateDirectory(RegistroDePlaytest.Pasta);
                EditorUtility.RevealInFinder(RegistroDePlaytest.Pasta);
            }
            if (GUILayout.Button("Recarregar", GUILayout.Width(100f))) Recarregar();
            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            somarTudo = EditorGUILayout.ToggleLeft("Somar todas as sessões", somarTudo);
            if (!somarTudo && nomes.Length > 0) escolhido = EditorGUILayout.Popup("Sessão", escolhido, nomes);
            if (EditorGUI.EndChangeCheck()) Carregar();

            EditorGUI.BeginChangeCheck();
            filtroNivel = EditorGUILayout.Popup("Nível", filtroNivel, niveis);
            if (EditorGUI.EndChangeCheck()) { Resumir(); SceneView.RepaintAll(); }
            EditorGUILayout.EndVertical();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            desenhar = GUILayout.Toggle(desenhar, "Desenhar na Scene View", GUILayout.Width(170f));
            verRastro = GUILayout.Toggle(verRastro, "Rastro", GUILayout.Width(70f));
            verMortes = GUILayout.Toggle(verMortes, "Mortes", GUILayout.Width(70f));
            verParadas = GUILayout.Toggle(verParadas, "Paradas", GUILayout.Width(75f));
            verBarulhos = GUILayout.Toggle(verBarulhos, "Barulhos");
            EditorGUILayout.EndHorizontal();
            if (GUI.changed) SceneView.RepaintAll();
            using (new EditorGUI.DisabledScope(zonasMortais.Count == 0 || SceneView.lastActiveSceneView == null))
            {
                if (GUILayout.Button("Ir para a zona mais mortal na Scene View"))
                    SceneView.lastActiveSceneView.LookAt(zonasMortais[0].centro, SceneView.lastActiveSceneView.rotation, 25f);
            }
            EditorGUILayout.EndVertical();

            rolagem = EditorGUILayout.BeginScrollView(rolagem);
            EditorGUILayout.SelectableLabel(resumo, EditorStyles.textArea, GUILayout.MinHeight(300f));
            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ Scene View
        void AoDesenharNaCena(SceneView view)
        {
            if (!desenhar || eventos.Count == 0) return;

            int total = 0;
            for (int i = 0; i < eventos.Count; i++) if (eventos[i].tipo == "rastro") total++;
            int passo = Mathf.Max(1, total / 4000);
            int visto = 0;
            int barulhosDesenhados = 0;

            for (int i = 0; i < eventos.Count; i++)
            {
                Evento e = eventos[i];
                if (!Passa(e)) continue;

                if (e.tipo == "rastro" && verRastro)
                {
                    visto++;
                    if (visto % passo != 0) continue;
                    Handles.color = CorDoJogador(e.jogador, 0.35f);
                    Handles.DrawSolidDisc(e.pos + Vector3.up * 0.05f, Vector3.up, 0.25f);
                }
                else if (e.tipo == "morte" && verMortes)
                {
                    Handles.color = new Color(0.9f, 0.1f, 0.1f, 0.85f);
                    Handles.DrawSolidDisc(e.pos + Vector3.up * 0.1f, Vector3.up, 0.7f);
                    Handles.Label(e.pos + Vector3.up * 1.6f, "morte J" + e.jogador);
                }
                else if (e.tipo == "parado" && verParadas)
                {
                    Handles.color = new Color(1f, 0.85f, 0.1f, 0.7f);
                    Handles.DrawSolidDisc(e.pos + Vector3.up * 0.08f, Vector3.up, 0.5f);
                }
                else if (e.tipo == "barulho" && verBarulhos && barulhosDesenhados < 300)
                {
                    string[] partes = e.detalhe.Split(':');
                    float raio = 8f;
                    if (partes.Length > 1) float.TryParse(partes[1], NumberStyles.Float, CultureInfo.InvariantCulture, out raio);
                    Handles.color = new Color(0.2f, 0.8f, 1f, 0.25f);
                    Handles.DrawWireDisc(e.pos + Vector3.up * 0.1f, Vector3.up, Mathf.Max(1f, raio));
                    barulhosDesenhados++;
                }
            }
        }

        static Color CorDoJogador(int jogador, float alfa)
        {
            Color c;
            switch (jogador)
            {
                case 1: c = new Color(0.4f, 0.8f, 1f); break;
                case 2: c = new Color(0.5f, 1f, 0.5f); break;
                case 3: c = new Color(1f, 0.6f, 1f); break;
                case 4: c = new Color(1f, 0.7f, 0.4f); break;
                default: c = Color.white; break;
            }
            c.a = alfa;
            return c;
        }
    }
}
