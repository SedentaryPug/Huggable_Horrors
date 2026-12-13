using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorrorFPS.Validation
{
    /// <summary>
    /// Tools &gt; Horror FPS &gt; Project &gt; Validar Projeto. Escolhe o que conferir, roda e lista os problemas com um botão "Ir"
    /// que seleciona o asset ou abre a cena e seleciona o objeto. "Copiar relatório" põe tudo em texto na área de transferência.
    /// A lógica está em <see cref="ProjectChecks"/>.
    /// </summary>
    public class ProjectValidatorWindow : EditorWindow
    {
        static readonly string[] ScopeLabels = { "Nenhuma cena", "Cenas abertas", "Cenas do Build", "Todas as cenas do projeto" };
        const int MaxShown = 400;

        ValidationOptions options = new ValidationOptions();
        List<Issue> issues = new List<Issue>();
        bool hasRun;
        double lastSeconds;
        bool showErrors = true, showWarnings = true, showInfo = false;
        string search = "";
        Vector2 scroll;
        GUIStyle wrap;

        [MenuItem(HorrorFPSMenu.Project + "Validar Projeto", false, HorrorFPSMenu.ProjectOrder)]
        static void Open()
        {
            ProjectValidatorWindow w = GetWindow<ProjectValidatorWindow>("Validar Projeto");
            w.minSize = new Vector2(520f, 320f);
            w.Show();
        }

        void OnGUI()
        {
            if (wrap == null)
            {
                wrap = new GUIStyle(EditorStyles.label);
                wrap.wordWrap = true;
                wrap.richText = false;
            }

            DrawOptions();
            DrawResults();
        }

        // ------------------------------------------------------------------ opções

        void DrawOptions()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("O que conferir", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            options.items = GUILayout.Toggle(options.items, "Itens", GUILayout.Width(70f));
            options.journal = GUILayout.Toggle(options.journal, "Diário", GUILayout.Width(70f));
            options.prefabs = GUILayout.Toggle(options.prefabs, "Prefabs (scripts faltando)");
            EditorGUILayout.EndHorizontal();
            int scope = EditorGUILayout.Popup("Cenas", (int)options.scenes, ScopeLabels);
            options.scenes = (SceneScope)scope;
            if (options.scenes == SceneScope.BuildScenes || options.scenes == SceneScope.AllScenes)
                EditorGUILayout.HelpBox("As cenas fechadas são abertas só para a leitura e fechadas de novo; nada é salvo nem alterado.", MessageType.None);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Validar", GUILayout.Height(26f))) Run();
            using (new EditorGUI.DisabledScope(!hasRun || issues.Count == 0))
            {
                if (GUILayout.Button("Copiar relatório", GUILayout.Height(26f), GUILayout.Width(130f)))
                {
                    EditorGUIUtility.systemCopyBuffer = ProjectChecks.ToText(issues);
                    ShowNotification(new GUIContent("Relatório copiado"));
                }
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        void Run()
        {
            if (options.scenes == SceneScope.BuildScenes || options.scenes == SceneScope.AllScenes)
            {
                // as cenas abertas e alteradas não são tocadas; só pedimos para salvar se o usuário quiser (cena aberta continua aberta)
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            }

            double start = EditorApplication.timeSinceStartup;
            bool cancelled = false;
            try
            {
                issues = ProjectChecks.Run(options, delegate(string text, float t)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Validar Projeto", text, Mathf.Clamp01(t)))
                    {
                        cancelled = true;
                        return false;
                    }
                    return true;
                });
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            lastSeconds = EditorApplication.timeSinceStartup - start;
            hasRun = true;
            if (cancelled) ShowNotification(new GUIContent("Cancelado: lista parcial"));
            Repaint();
        }

        // ------------------------------------------------------------------ resultados

        void DrawResults()
        {
            if (!hasRun)
            {
                EditorGUILayout.HelpBox("Escolha o que conferir e aperte Validar. O validador só lê: não muda nenhum asset ou cena.", MessageType.Info);
                return;
            }

            int errors = 0, warnings = 0, infos = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].level == IssueLevel.Error) errors++;
                else if (issues[i].level == IssueLevel.Warning) warnings++;
                else infos++;
            }

            EditorGUILayout.BeginHorizontal();
            showErrors = GUILayout.Toggle(showErrors, new GUIContent(" " + errors + " erro(s)", Icon("console.erroricon.sml").image), "Button", GUILayout.Height(20f));
            showWarnings = GUILayout.Toggle(showWarnings, new GUIContent(" " + warnings + " aviso(s)", Icon("console.warnicon.sml").image), "Button", GUILayout.Height(20f));
            showInfo = GUILayout.Toggle(showInfo, new GUIContent(" " + infos + " info", Icon("console.infoicon.sml").image), "Button", GUILayout.Height(20f));
            GUILayout.Label(lastSeconds.ToString("0.0") + " s", GUILayout.Width(50f));
            EditorGUILayout.EndHorizontal();
            search = EditorGUILayout.TextField("Filtrar", search);

            if (issues.Count == 0)
            {
                EditorGUILayout.HelpBox("Nenhum problema encontrado nas conferências escolhidas.", MessageType.Info);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            string lastArea = null;
            int shown = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                Issue it = issues[i];
                if (it.level == IssueLevel.Error && !showErrors) continue;
                if (it.level == IssueLevel.Warning && !showWarnings) continue;
                if (it.level == IssueLevel.Info && !showInfo) continue;
                if (!string.IsNullOrEmpty(search) && !Matches(it, search)) continue;
                if (shown >= MaxShown)
                {
                    EditorGUILayout.HelpBox("Mostrando só os primeiros " + MaxShown + ". Use o filtro ou \"Copiar relatório\" para ver o resto.", MessageType.None);
                    break;
                }
                shown++;

                if (it.area != lastArea)
                {
                    lastArea = it.area;
                    GUILayout.Space(4f);
                    EditorGUILayout.LabelField(it.area, EditorStyles.boldLabel);
                }
                DrawIssue(it);
            }
            EditorGUILayout.EndScrollView();
        }

        void DrawIssue(Issue it)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            string iconName = it.level == IssueLevel.Error ? "console.erroricon.sml" : it.level == IssueLevel.Warning ? "console.warnicon.sml" : "console.infoicon.sml";
            GUILayout.Label(Icon(iconName), GUILayout.Width(20f), GUILayout.Height(20f));
            EditorGUILayout.BeginVertical();
            GUILayout.Label(it.message, wrap);
            if (!string.IsNullOrEmpty(it.objectPath))
                GUILayout.Label(it.objectPath, EditorStyles.miniLabel);
            if (!string.IsNullOrEmpty(it.hint))
                GUILayout.Label("Como corrigir: " + it.hint, EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
            bool canGo = it.IsSceneObject || !string.IsNullOrEmpty(it.assetPath);
            using (new EditorGUI.DisabledScope(!canGo))
            {
                if (GUILayout.Button("Ir", GUILayout.Width(40f), GUILayout.Height(20f))) GoTo(it);
            }
            EditorGUILayout.EndHorizontal();
        }

        static bool Matches(Issue it, string text)
        {
            string t = text.ToLowerInvariant();
            return it.message.ToLowerInvariant().Contains(t)
                || it.area.ToLowerInvariant().Contains(t)
                || (it.objectPath != null && it.objectPath.ToLowerInvariant().Contains(t))
                || (it.assetPath != null && it.assetPath.ToLowerInvariant().Contains(t));
        }

        static GUIContent Icon(string name)
        {
            return EditorGUIUtility.IconContent(name);
        }

        // ------------------------------------------------------------------ ir até o problema

        static void GoTo(Issue it)
        {
            if (it.IsSceneObject)
            {
                Scene scene = SceneManager.GetSceneByPath(it.scenePath);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                    scene = EditorSceneManager.OpenScene(it.scenePath, OpenSceneMode.Single);
                }
                GameObject go = ProjectChecks.Resolve(scene, it);
                if (go == null)
                {
                    Debug.LogWarning("[Validar Projeto] Não achei mais o objeto '" + it.objectPath + "': a cena mudou desde a validação. Valide de novo.");
                    return;
                }
                Selection.activeGameObject = go;
                EditorGUIUtility.PingObject(go);
                return;
            }

            if (!string.IsNullOrEmpty(it.assetPath))
            {
                Object asset = AssetDatabase.LoadAssetAtPath<Object>(it.assetPath);
                if (asset == null) return;
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }
    }
}
