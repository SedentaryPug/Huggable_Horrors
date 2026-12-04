using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HorrorFPS.ItemsEditor;

namespace HorrorFPS
{
    /// <summary>
    /// Tools > Horror FPS > Player > Player Builder
    /// Uma janela para montar o prefab COMPLETO do jogador a partir de três coisas: o modelo do corpo, o modelo dos braços de
    /// primeira pessoa e a pasta dos clipes (Mixamo). Faz, em ordem:
    ///  1. corpo em Humanoid (e Read/Write, para separar a cabeça);
    ///  2. clipes da pasta em Humanoid, cada FBX com o próprio avatar (loop, rotação, altura por papel);
    ///  3. PlayerBody.controller com a locomoção (recriado se não existe, se está sem clipes ou se você pedir);
    ///  4. braços em Generic e FirstPersonArms.controller (cópia do controller do corpo: os dois andam juntos);
    ///  5. prefab básico do jogador (controller de movimento, câmera, input, interação, HUD, atributos) e os módulos
    ///     (inventário, sanidade, corpo);
    ///  6. corpo animado no jogador (cabeça separada, regiões, IK, procedurais) e braços na câmera (só o dono vê);
    ///  7. opcional: personagem no catálogo.
    /// Substitui os menus antigos de setup (Create Player Prefab, Add Modules, Setup Selected Model As Player Body,
    /// Mixamo window, Setup Selected Model As First Person Arms, controllers). Rodar de novo ATUALIZA o prefab sem perder ajustes,
    /// ou recria do zero se você escolher.
    /// </summary>
    public class PlayerBuilderWindow : EditorWindow
    {
        const string Pref = "HorrorFPS.PlayerBuilder.";

        GameObject bodyModel;
        GameObject armsModel;
        string clipsFolder = "";
        string prefabFolder = "";
        string prefabName = "Player";
        bool rebuildControllers;
        bool addToCatalog;
        bool advanced;
        float crouchPosePhase;

        LocoClipSet preview;
        readonly List<string> previewNotes = new List<string>();
        readonly List<string> reportOk = new List<string>();
        readonly List<string> reportWarn = new List<string>();
        Vector2 scroll;

        [MenuItem(HorrorFPSMenu.Player + "Player Builder (corpo + braços + clipes)", false, HorrorFPSMenu.PlayerOrder + 0)]
        public static void Open()
        {
            PlayerBuilderWindow w = GetWindow<PlayerBuilderWindow>(false, "Player Builder", true);
            w.minSize = new Vector2(430f, 520f);
            w.Show();
        }

        // ------------------------------------------------------------------ estado salvo entre sessões
        void OnEnable()
        {
            bodyModel = LoadByGuid<GameObject>(EditorPrefs.GetString(Pref + "body", ""));
            armsModel = LoadByGuid<GameObject>(EditorPrefs.GetString(Pref + "arms", ""));
            clipsFolder = EditorPrefs.GetString(Pref + "clips", "");
            prefabFolder = EditorPrefs.GetString(Pref + "folder", "");
            prefabName = EditorPrefs.GetString(Pref + "name", "Player");
            addToCatalog = EditorPrefs.GetBool(Pref + "catalog", false);
            crouchPosePhase = EditorPrefs.GetFloat(Pref + "posePhase", 0f);
            if (string.IsNullOrEmpty(prefabFolder))
                prefabFolder = Path.GetDirectoryName(global::HorrorFPS.EditorTools.HorrorFPSSetup.DefaultPlayerPrefabPath).Replace('\\', '/');
            if (bodyModel == null && armsModel == null) GuessModels();
            RefreshPreview();
        }

        void Save()
        {
            EditorPrefs.SetString(Pref + "body", GuidOf(bodyModel));
            EditorPrefs.SetString(Pref + "arms", GuidOf(armsModel));
            EditorPrefs.SetString(Pref + "clips", clipsFolder ?? "");
            EditorPrefs.SetString(Pref + "folder", prefabFolder ?? "");
            EditorPrefs.SetString(Pref + "name", prefabName ?? "Player");
            EditorPrefs.SetBool(Pref + "catalog", addToCatalog);
            EditorPrefs.SetFloat(Pref + "posePhase", crouchPosePhase);
        }

        static string GuidOf(UnityEngine.Object o)
        {
            if (o == null) return "";
            return AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(o));
        }

        static T LoadByGuid<T>(string guid) where T : UnityEngine.Object
        {
            if (string.IsNullOrEmpty(guid)) return null;
            string p = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(p) ? null : AssetDatabase.LoadAssetAtPath<T>(p);
        }

        string PrefabPath { get { return prefabFolder.TrimEnd('/') + "/" + prefabName.Trim() + ".prefab"; } }

        // ------------------------------------------------------------------ interface
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Monta o prefab completo do jogador", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Arraste os modelos (FBX na janela Project) e a pasta dos clipes. Rodar de novo atualiza o mesmo prefab.", MessageType.None);

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Modelos", EditorStyles.boldLabel);
            bodyModel = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Corpo (o que os outros veem)",
                "FBX humanoide do jogador inteiro (ex.: Y Bot do Mixamo). Vazio = boneco de teste de primitivas."), bodyModel, typeof(GameObject), false);
            ModelHint(bodyModel, "Sem corpo: os outros jogadores veem um boneco de teste.");
            armsModel = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Braços (o que você vê)",
                "FBX só dos braços (vira Generic). Vazio = o dono vê o próprio corpo sem a cabeça."), armsModel, typeof(GameObject), false);
            ModelHint(armsModel, "Sem braços: o dono vê o corpo sem a cabeça.", true);
            bool modelsChanged = EditorGUI.EndChangeCheck();
            if (modelsChanged && bodyModel != null && string.IsNullOrEmpty(clipsFolder)) clipsFolder = FolderOf(bodyModel);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Clipes de animação", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            clipsFolder = EditorGUILayout.TextField(new GUIContent("Pasta dos clipes", "Pasta com os FBX de animação do Mixamo (idle, walking, running, sneaking, jumping, landing, climbing...)."), clipsFolder);
            if (GUILayout.Button("…", GUILayout.Width(26f))) PickFolder(ref clipsFolder, "Pasta com os clipes do Mixamo");
            if (EditorGUI.EndChangeCheck()) RefreshPreview();
            EditorGUILayout.EndHorizontal();
            DrawPreview();

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Prefab", EditorStyles.boldLabel);
            prefabName = EditorGUILayout.TextField("Nome", prefabName);
            EditorGUILayout.BeginHorizontal();
            prefabFolder = EditorGUILayout.TextField("Pasta", prefabFolder);
            if (GUILayout.Button("…", GUILayout.Width(26f))) PickFolder(ref prefabFolder, "Pasta do prefab do jogador");
            EditorGUILayout.EndHorizontal();
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            EditorGUILayout.LabelField(" ", (exists ? "Atualiza: " : "Cria: ") + PrefabPath, EditorStyles.miniLabel);
            addToCatalog = EditorGUILayout.ToggleLeft(new GUIContent("Adicionar ao catálogo de personagens",
                "Cria um CharacterDefinition apontando para o prefab (seleção de personagem)."), addToCatalog);

            advanced = EditorGUILayout.Foldout(advanced, "Avançado", true);
            if (advanced)
            {
                EditorGUI.indentLevel++;
                rebuildControllers = EditorGUILayout.ToggleLeft(new GUIContent("Recriar os Animator Controllers",
                    "Recria PlayerBody.controller e FirstPersonArms.controller com os clipes da pasta. APAGA clipes que você pôs à mão neles. " +
                    "Desligado: só cria se não existir (ou se estiver sem clipes)."), rebuildControllers);
                crouchPosePhase = EditorGUILayout.Slider(new GUIContent("Pose de agachado parado",
                    "Sem clipe de agachado parado, usa este instante (0..1) do andar agachado. Vale ao (re)criar o controller do corpo."), crouchPosePhase, 0f, 1f);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(8f);
            bool canBuild = !string.IsNullOrEmpty(prefabName.Trim()) && prefabFolder.StartsWith("Assets", StringComparison.Ordinal);
            using (new EditorGUI.DisabledScope(!canBuild))
            {
                if (GUILayout.Button(exists ? "Atualizar prefab do jogador" : "Criar prefab do jogador", GUILayout.Height(34f)))
                {
                    Save();
                    EditorApplication.delayCall += Build;      // fora do OnGUI: importações e diálogos
                }
            }
            if (!canBuild) EditorGUILayout.HelpBox("Dê um nome ao prefab e escolha uma pasta dentro de Assets.", MessageType.Warning);

            DrawReport();
            EditorGUILayout.EndScrollView();
        }

        static void ModelHint(GameObject go, string emptyText, bool generic = false)
        {
            if (go == null) { EditorGUILayout.LabelField(" ", emptyText, EditorStyles.miniLabel); return; }
            if (go.GetComponentInChildren<PlayerContext>(true) != null)
            {
                EditorGUILayout.HelpBox("Isso é um prefab de JOGADOR. Arraste o MODELO (FBX).", MessageType.Error);
                return;
            }
            ModelImporter mi = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(go)) as ModelImporter;
            if (mi == null) EditorGUILayout.LabelField(" ", "Prefab (não FBX): uso como está, sem converter para Humanoid.", EditorStyles.miniLabel);
            else if (generic) EditorGUILayout.LabelField(" ", mi.animationType == ModelImporterAnimationType.Generic ? "Generic ✔" :
                "Está como " + mi.animationType + ": vira Generic ao montar.", EditorStyles.miniLabel);
            else EditorGUILayout.LabelField(" ", mi.animationType == ModelImporterAnimationType.Human ? "Humanoid ✔" :
                "Está como " + mi.animationType + ": vira Humanoid ao montar.", EditorStyles.miniLabel);
        }

        void DrawPreview()
        {
            if (string.IsNullOrEmpty(clipsFolder)) { EditorGUILayout.LabelField(" ", "Sem pasta: corpo e braços sem locomoção (T-pose).", EditorStyles.miniLabel); return; }
            if (!AssetDatabase.IsValidFolder(clipsFolder)) { EditorGUILayout.HelpBox("A pasta '" + clipsFolder + "' não existe no projeto.", MessageType.Warning); return; }
            if (preview == null) RefreshPreview();
            List<string> have = new List<string>(), miss = new List<string>();
            foreach (LocoRole r in Enum.GetValues(typeof(LocoRole)))
                (preview != null && preview.Has(r) ? have : miss).Add(MixamoClips.Label(r));
            EditorGUILayout.LabelField(" ", have.Count + " papel(is) com clipe: " + (have.Count > 0 ? string.Join(", ", have.ToArray()) : "nenhum"), EditorStyles.wordWrappedMiniLabel);
            if (miss.Count > 0) EditorGUILayout.LabelField(" ", "Sem clipe (estado omitido): " + string.Join(", ", miss.ToArray()), EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Reler a pasta", EditorStyles.miniButton, GUILayout.Width(100f))) RefreshPreview();
        }

        void DrawReport()
        {
            if (reportOk.Count == 0 && reportWarn.Count == 0) return;
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Resultado", EditorStyles.boldLabel);
            for (int i = 0; i < reportOk.Count; i++) EditorGUILayout.LabelField("✔ " + reportOk[i], EditorStyles.wordWrappedLabel);
            for (int i = 0; i < reportWarn.Count; i++) EditorGUILayout.HelpBox(reportWarn[i], MessageType.Warning);
        }

        void RefreshPreview()
        {
            previewNotes.Clear();
            preview = !string.IsNullOrEmpty(clipsFolder) && AssetDatabase.IsValidFolder(clipsFolder) ? MixamoClips.Collect(clipsFolder, previewNotes) : null;
            Repaint();
        }

        static void PickFolder(ref string field, string title)
        {
            string dataPath = Application.dataPath.Replace('\\', '/');
            string abs = EditorUtility.OpenFolderPanel(title, dataPath, "");
            if (string.IsNullOrEmpty(abs)) return;
            abs = abs.Replace('\\', '/');
            if (abs == dataPath) field = "Assets";
            else if (abs.StartsWith(dataPath + "/", StringComparison.Ordinal)) field = "Assets" + abs.Substring(dataPath.Length);
            else EditorUtility.DisplayDialog("Pasta fora do projeto", "Escolha uma pasta dentro de Assets.", "OK");
            GUI.FocusControl(null);
        }

        static string FolderOf(UnityEngine.Object o)
        {
            string p = AssetDatabase.GetAssetPath(o);
            return string.IsNullOrEmpty(p) ? "" : Path.GetDirectoryName(p).Replace('\\', '/');
        }

        /// <summary>Primeira abertura: tenta achar os modelos pelo nome (braço/arms; Y Bot/body/player).</summary>
        void GuessModels()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (p.StartsWith(AnimationEditorUtil.Dir, StringComparison.Ordinal)) continue;
                string n = Plain(Path.GetFileNameWithoutExtension(p));
                GameObject go = null;
                if (armsModel == null && (n.Contains("braco") || n.Contains("arms")))
                {
                    go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (go != null && go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) armsModel = go;
                }
                else if (bodyModel == null && (n == "ybot" || n == "xbot" || n.Contains("playerbody") || n.Contains("corpo")))
                {
                    go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (go != null && go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) bodyModel = go;
                }
            }
            if (bodyModel != null && string.IsNullOrEmpty(clipsFolder)) clipsFolder = FolderOf(bodyModel);
        }

        static string Plain(string s)
        {
            string d = s.Normalize(System.Text.NormalizationForm.FormD);
            System.Text.StringBuilder sb = new System.Text.StringBuilder(d.Length);
            for (int i = 0; i < d.Length; i++)
            {
                char c = d[i];
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetter(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ montagem
        void Build()
        {
            reportOk.Clear();
            reportWarn.Clear();
            if (BadModel(bodyModel, "corpo") || BadModel(armsModel, "braços")) { Repaint(); return; }

            string prefabPath = PrefabPath;
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null;
            bool fresh = !exists;
            if (exists)
            {
                int choice = EditorUtility.DisplayDialogComplex("O prefab já existe",
                    prefabPath + "\n\nAtualizar: mantém o que você ajustou no prefab e completa/troca corpo, braços e controllers.\n" +
                    "Recriar do zero: volta ao prefab básico e monta tudo de novo (perde ajustes feitos à mão no prefab).",
                    "Atualizar", "Cancelar", "Recriar do zero");
                if (choice == 1) return;
                fresh = choice == 2;
            }

            try
            {
                // 1. corpo em Humanoid
                Progress("Corpo: Humanoid", 0.05f);
                Avatar avatar = null;
                GameObject body = PrepareModel(bodyModel, "Corpo", out avatar);

                // 2. clipes
                Progress("Clipes: Humanoid", 0.15f);
                PrepareClips(avatar);
                LocoClipSet clips = !string.IsNullOrEmpty(clipsFolder) && AssetDatabase.IsValidFolder(clipsFolder)
                    ? MixamoClips.Collect(clipsFolder, null) : new LocoClipSet();
                ReportGeneric(clips);

                // 3. controller do corpo
                Progress("Animator Controller do corpo", 0.35f);
                bool bodyRebuilt;
                AnimatorController bodyCtrl = EnsureBodyController(clips, out bodyRebuilt);

                // 4. braços em GENERIC (sem avatar Humanoid: não dependem de ter peso em todos os ossos do corpo) + controller dos braços
                Progress("Braços", 0.45f);
                GameObject arms = PrepareArmsGeneric(armsModel);
                AnimatorController armsCtrl = null;
                if (arms != null)
                {
                    if ((bodyRebuilt || rebuildControllers) && AssetDatabase.LoadAssetAtPath<AnimatorController>(FirstPersonArmsControllerBuilder.ControllerPath) != null)
                        AssetDatabase.DeleteAsset(FirstPersonArmsControllerBuilder.ControllerPath);     // copia de novo o grafo do corpo
                    armsCtrl = FirstPersonArmsControllerBuilder.Create(false, false);
                    if (armsCtrl != null) reportOk.Add("FirstPersonArms.controller pronto (cópia do controller do corpo; os estados de ação ficam vazios: ponha clipes Generic feitos no esqueleto dos braços)");
                }

                // 5. prefab básico + módulos
                Progress("Prefab do jogador", 0.6f);
                if (fresh)
                {
                    if (global::HorrorFPS.EditorTools.HorrorFPSSetup.CreatePlayerPrefabAt(prefabPath) == null)
                    {
                        reportWarn.Add("Não consegui criar o prefab básico (veja o Console).");
                        return;
                    }
                    reportOk.Add("Prefab básico criado: movimento, câmera, input, interação, HUD, atributos");
                }
                if (PlayerPrefabInstaller.InstallInto(prefabPath)) reportOk.Add("Módulos instalados: inventário, sanidade, corpo");
                else reportWarn.Add("O prefab não tem PlayerContext: módulos não instalados.");

                // 6. corpo e braços dentro do prefab
                Progress("Corpo e braços no prefab", 0.75f);
                GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    PlayerContext ctx = contents.GetComponentInChildren<PlayerContext>(true);
                    if (ctx == null) { reportWarn.Add("O prefab não tem PlayerContext."); return; }
                    Configure(ctx.gameObject, body, bodyCtrl, arms, armsCtrl);
                    PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }

                // 7. catálogo
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (addToCatalog && prefab != null)
                {
                    CharacterDefinition def = CharacterCatalogUtil.AddPrefab(CharacterCatalogUtil.FindOrCreate(), prefab);
                    if (def != null) reportOk.Add("No catálogo de personagens: " + AssetDatabase.GetAssetPath(def));
                }

                // 8. liga o prefab ao gerenciador de jogadores (PlayerInputManager) das cenas
                if (prefab != null) AssignPlayerPrefab(prefab, prefabPath);

                AssetDatabase.SaveAssets();
                if (prefab != null)
                {
                    Selection.activeObject = prefab;
                    EditorGUIUtility.PingObject(prefab);
                }
                reportOk.Add("Prefab salvo: " + prefabPath + ". Ponha-o na cena (ou no spawner) e dê Play com 2 jogadores.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                reportWarn.Add("Erro no meio da montagem: " + e.Message + " (detalhes no Console).");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                LogReport();
                Repaint();
            }
        }

        bool BadModel(GameObject go, string what)
        {
            if (go == null || go.GetComponentInChildren<PlayerContext>(true) == null) return false;
            reportWarn.Add("O campo " + what + " tem um prefab de jogador. Arraste o MODELO (FBX).");
            return true;
        }

        static void Progress(string what, float t) { EditorUtility.DisplayProgressBar("Player Builder", what, t); }

        /// <summary>FBX em Humanoid + Read/Write (cortes de mesh leem os pesos). Devolve o modelo recarregado.</summary>
        GameObject PrepareModel(GameObject model, string label, out Avatar avatar)
        {
            avatar = null;
            if (model == null) return null;
            string path = AssetDatabase.GetAssetPath(model);
            if (AssetImporter.GetAtPath(path) is ModelImporter)
            {
                string problem;
                avatar = MixamoClips.PrepareModel(path, out problem);
                if (avatar == null) reportWarn.Add(label + ": " + problem);
                else reportOk.Add(label + " em Humanoid: " + Path.GetFileName(path));
                model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            if (BodyMeshSplitter.EnsureReadable(model) > 0) model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return model;
        }

        /// <summary>
        /// FBX dos braços em GENERIC (avatar próprio, Strip Bones e Optimize Game Objects desligados para todos os ossos continuarem na
        /// hierarquia) + Read/Write. Os ossos são achados pelo nome (padrão do Mixamo). Só clipes Generic (feitos neste esqueleto) tocam nele.
        /// </summary>
        GameObject PrepareArmsGeneric(GameObject model)
        {
            if (model == null) return null;
            string path = AssetDatabase.GetAssetPath(model);
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi != null)
            {
                bool dirty = false;
                if (mi.animationType != ModelImporterAnimationType.Generic) { mi.animationType = ModelImporterAnimationType.Generic; dirty = true; }
                if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
                if (mi.optimizeBones) { mi.optimizeBones = false; dirty = true; }
                if (mi.optimizeGameObjects) { mi.optimizeGameObjects = false; dirty = true; }
                if (dirty) mi.SaveAndReimport();
                reportOk.Add("Braços em Generic (avatar próprio): " + Path.GetFileName(path));
                model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            if (BodyMeshSplitter.EnsureReadable(model) > 0) model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return model;
        }

        void PrepareClips(Avatar avatar)
        {
            if (string.IsNullOrEmpty(clipsFolder)) { reportWarn.Add("Sem pasta de clipes: corpo e braços ficam sem locomoção (T-pose)."); return; }
            if (!AssetDatabase.IsValidFolder(clipsFolder)) { reportWarn.Add("A pasta de clipes '" + clipsFolder + "' não existe."); return; }
            if (avatar == null)
            {
                if (bodyModel != null) reportWarn.Add("Clipes não convertidos: o corpo não virou Humanoid.");
                return;
            }

            string bodyPath = AssetDatabase.GetAssetPath(bodyModel);
            string armsPath = armsModel != null ? AssetDatabase.GetAssetPath(armsModel) : null;
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { clipsFolder });
            int files = 0, clips = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (p == bodyPath || p == armsPath) continue;
                if (MixamoClips.CountRoleClips(p) == 0) continue;
                Progress("Clipes: " + Path.GetFileName(p), 0.15f + 0.2f * i / Mathf.Max(1, guids.Length));
                int n = MixamoClips.PrepareAnimationFbx(p, avatar);
                if (n > 0) { files++; clips += n; }
            }
            AssetDatabase.SaveAssets();
            if (files > 0) reportOk.Add(clips + " clipe(s) em " + files + " FBX ajustados (Humanoid, loop, rotação, altura)");
            else reportWarn.Add("Nenhum FBX de animação do Mixamo reconhecido em '" + clipsFolder + "' (nomes como idle, walking, running...).");
        }

        // ------------------------------------------------------------- PlayerInputManager
        /// <summary>
        /// Põe o prefab no "playerPrefab" do LocalPlayerManager (ou de um PlayerInputManager solto) nas cenas abertas e na cena Core do
        /// projeto. Só preenche se estiver vazio ou apontando para um prefab que sumiu; se já usa outro prefab, avisa e não mexe.
        /// </summary>
        void AssignPlayerPrefab(GameObject prefab, string prefabPath)
        {
            int set = 0;
            var other = new List<string>();

            // cenas abertas
            set += AssignInLoadedScenes(prefab, prefabPath, other);

            // cena Core do projeto (onde fica o LocalPlayers), se não estiver aberta
            string[] guids = AssetDatabase.FindAssets("Core t:Scene");
            for (int i = 0; i < guids.Length; i++)
            {
                string sp = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.Equals(Path.GetFileNameWithoutExtension(sp), "Core", StringComparison.OrdinalIgnoreCase)) continue;
                var scene = UnityEditor.SceneManagement.EditorSceneManager.GetSceneByPath(sp);
                if (scene.IsValid() && scene.isLoaded) continue;      // já tratada acima
                scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(sp, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                int n = AssignInScene(scene, prefab, prefabPath, other);
                if (n > 0) UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
                set += n;
            }

            if (set > 0) reportOk.Add("Prefab ligado ao gerenciador de jogadores (playerPrefab) em " + set + " lugar(es)");
            for (int i = 0; i < other.Count; i++) reportWarn.Add(other[i]);
            if (set == 0 && other.Count == 0)
                reportWarn.Add("Nenhum LocalPlayerManager/PlayerInputManager encontrado nas cenas abertas nem na cena Core: arraste o prefab em 'Player Prefab' do gerenciador de jogadores.");
        }

        static int AssignInLoadedScenes(GameObject prefab, string prefabPath, List<string> other)
        {
            int n = 0;
            for (int i = 0; i < UnityEditor.SceneManagement.EditorSceneManager.sceneCount; i++)
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.GetSceneAt(i);
                if (scene.isLoaded) n += AssignInScene(scene, prefab, prefabPath, other);
            }
            return n;
        }

        static int AssignInScene(UnityEngine.SceneManagement.Scene scene, GameObject prefab, string prefabPath, List<string> other)
        {
            int n = 0;
            var roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                var managers = roots[r].GetComponentsInChildren<UnityEngine.InputSystem.PlayerInputManager>(true);
                for (int m = 0; m < managers.Length; m++)
                {
                    var so = new SerializedObject(managers[m]);
                    SerializedProperty prop = so.FindProperty("m_PlayerPrefab");
                    if (prop == null) continue;
                    UnityEngine.Object cur = prop.objectReferenceValue;
                    // o LocalPlayerManager (no mesmo objeto) é quem repassa o prefab dele ao PlayerInputManager no Awake
                    var lpm = managers[m].GetComponent<HorrorFPS.LocalPlayerManager>();
                    SerializedObject lso = lpm != null ? new SerializedObject(lpm) : null;
                    SerializedProperty lprop = lso != null ? lso.FindProperty("playerPrefab") : null;
                    UnityEngine.Object lcur = lprop != null ? lprop.objectReferenceValue : null;

                    bool pimFree = cur == null || AssetDatabase.GetAssetPath(cur) == prefabPath;
                    bool lpmFree = lprop == null || lcur == null || AssetDatabase.GetAssetPath(lcur) == prefabPath;
                    if (!pimFree || !lpmFree)
                    {
                        UnityEngine.Object used = !lpmFree ? lcur : cur;
                        other.Add("O gerenciador de jogadores '" + managers[m].name + "' (cena " + scene.name + ") já usa outro prefab: " +
                                  AssetDatabase.GetAssetPath(used) + ". Troque por " + prefabPath + " se quiser este jogador.");
                        continue;
                    }
                    prop.objectReferenceValue = prefab;
                    so.ApplyModifiedProperties();
                    if (lprop != null) { lprop.objectReferenceValue = prefab; lso.ApplyModifiedProperties(); }
                    EditorUtility.SetDirty(managers[m]);
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                    n++;
                }
            }
            return n;
        }

        void ReportGeneric(LocoClipSet clips)
        {
            List<string> generic = new List<string>();
            foreach (LocoRole r in Enum.GetValues(typeof(LocoRole)))
            {
                AnimationClip c = clips.Get(r);
                if (c != null && !MixamoClips.IsHumanoidClip(c)) generic.Add(c.name);
            }
            if (generic.Count > 0)
                reportWarn.Add(generic.Count + " clipe(s) continuam Generic e não animam o corpo: " + string.Join(", ", generic.ToArray()) + ".");
        }

        AnimatorController EnsureBodyController(LocoClipSet clips, out bool rebuilt)
        {
            rebuilt = false;
            string path = PlayerAnimatorControllerBuilder.ControllerPath;
            AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            bool empty = c != null && c.animationClips.Length == 0;
            if (c != null && !rebuildControllers && !(empty && clips.Count > 0))
            {
                reportOk.Add("PlayerBody.controller mantido (Avançado > Recriar para montar de novo com a pasta)");
                return c;
            }
            if (c != null) AssetDatabase.DeleteAsset(path);
            AnimationEditorUtil.EnsureFolder(AnimationEditorUtil.Dir);
            c = PlayerAnimatorControllerBuilder.BuildAt(path, clips, crouchPosePhase);
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            rebuilt = true;
            if (clips.Count > 0) reportOk.Add("PlayerBody.controller montado com " + clips.Count + " clipe(s) de locomoção");
            else reportWarn.Add("PlayerBody.controller montado SEM clipes: corpo e braços em T-pose até você ter clipes na pasta.");
            return c;
        }

        void Configure(GameObject player, GameObject body, AnimatorController bodyCtrl, GameObject arms, AnimatorController armsCtrl)
        {
            AnimationEditorUtil.InstallCore(player);

            // corpo: o que os outros jogadores veem (e de onde os braços copiam os parâmetros)
            PlayerBodyPresenter keep = null;
            if (body != null)
            {
                PlayerBodyRig rig = ModelBodySetup.Setup(player, body, true);
                if (rig != null)
                {
                    keep = rig;
                    reportOk.Add("Corpo '" + body.name + "' no jogador (cabeça separada, regiões, IK, respiração, molas)");
                }
                else reportWarn.Add("Não consegui instalar o corpo (veja o Console).");
            }
            else if (player.GetComponentsInChildren<PlayerBodyPresenter>(false).Length == 0)
            {
                PlaceholderBodyBuilder.Build(player);
                reportWarn.Add("Sem modelo de corpo: os outros jogadores veem o boneco de teste.");
            }

            // um corpo ativo só: corpos de um modelo anterior saem de cena (ficam no prefab, desativados)
            if (keep != null)
            {
                PlayerBodyPresenter[] all = player.GetComponentsInChildren<PlayerBodyPresenter>(false);
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != keep && all[i].gameObject != keep.gameObject)
                    {
                        all[i].gameObject.SetActive(false);
                        reportOk.Add("Corpo anterior '" + all[i].name + "' desativado");
                    }
            }

            PlayerBodyRig[] rigs = player.GetComponentsInChildren<PlayerBodyRig>(false);
            for (int i = 0; i < rigs.Length; i++)
            {
                Animator a = rigs[i].animator != null ? rigs[i].animator : rigs[i].GetComponent<Animator>();
                if (a == null || bodyCtrl == null) continue;
                if (a.runtimeAnimatorController == null || rebuildControllers)
                {
                    a.runtimeAnimatorController = bodyCtrl;
                    EditorUtility.SetDirty(a);
                }
                if (a.runtimeAnimatorController == bodyCtrl) reportOk.Add("Animator do corpo -> PlayerBody.controller");
                else reportWarn.Add("O corpo usa '" + a.runtimeAnimatorController.name + "' (não o PlayerBody.controller): mantido.");
            }

            // braços: só o dono vê
            BodyVisibility vis = player.GetComponent<BodyVisibility>();
            if (arms != null)
            {
                FirstPersonArms fp = FirstPersonArmsSetup.Setup(player, arms, true);
                if (fp == null) { reportWarn.Add("Não consegui instalar os braços (veja o Console)."); return; }
                fp.followBodyAnimator = true;
                fp.syncBaseLayerTime = true;
                fp.lockShoulders = true;
                EditorUtility.SetDirty(fp);
                if (armsCtrl != null) FirstPersonArmsControllerBuilder.Assign(fp, armsCtrl);
                if (vis != null) vis.ownerView = OwnerBodyView.ArmsOnly;
                reportOk.Add("Braços '" + arms.name + "' na câmera, com FirstPersonArms.controller seguindo o corpo");
            }
            else if (player.GetComponentsInChildren<FirstPersonArms>(false).Length == 0)
            {
                if (vis != null) vis.ownerView = OwnerBodyView.FullBodyNoHead;
                reportOk.Add("Sem braços: o dono vê o próprio corpo sem a cabeça");
            }
            if (vis != null) EditorUtility.SetDirty(vis);
        }

        void LogReport()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder("[Player Builder]\n");
            for (int i = 0; i < reportOk.Count; i++) sb.Append("✔ ").Append(reportOk[i]).Append('\n');
            for (int i = 0; i < reportWarn.Count; i++) sb.Append("⚠ ").Append(reportWarn[i]).Append('\n');
            if (reportWarn.Count > 0) Debug.LogWarning(sb.ToString());
            else Debug.Log(sb.ToString());
        }
    }
}
