using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorrorFPS.Validation
{
    public enum IssueLevel { Info = 0, Warning = 1, Error = 2 }

    public enum SceneScope { None = 0, OpenScenes = 1, BuildScenes = 2, AllScenes = 3 }

    /// <summary>Um problema achado pelo validador.</summary>
    public class Issue
    {
        public IssueLevel level;
        /// <summary>Agrupamento na janela: "Itens", "Diário", "Prefabs" ou "Cena: nome".</summary>
        public string area = "";
        public string message = "";
        /// <summary>Como corrigir (opcional).</summary>
        public string hint = "";
        /// <summary>Asset a selecionar (item, catálogo, prefab). Vazio quando o problema é de um objeto de cena.</summary>
        public string assetPath = "";
        /// <summary>Cena do objeto (vazio = não é um objeto de cena, ou a cena ainda não foi salva).</summary>
        public string scenePath = "";
        /// <summary>Posição do objeto na cena: índices separados por '/' (raiz, filho, filho...). Serve para achar o objeto de novo.</summary>
        public string indexPath = "";
        /// <summary>Nome do objeto (para conferir ao achá-lo de novo).</summary>
        public string objectName = "";
        /// <summary>Caminho legível do objeto (Raiz/Filho/Neto).</summary>
        public string objectPath = "";

        public bool IsSceneObject { get { return !string.IsNullOrEmpty(scenePath) && !string.IsNullOrEmpty(indexPath); } }
    }

    public class ValidationOptions
    {
        public bool items = true;
        public bool journal = true;
        public bool prefabs = true;
        public SceneScope scenes = SceneScope.OpenScenes;
    }

    /// <summary>
    /// Lógica do validador do projeto (Tools &gt; Horror FPS &gt; Project &gt; Validar Projeto): varre itens, catálogo do diário, prefabs e cenas
    /// procurando o que costuma quebrar só em jogo. Não altera nada. Roda no Editor, fora do Play.
    ///
    /// Níveis: Erro = vai falhar em jogo; Aviso = quase certamente um engano; Info = pode ser de propósito.
    /// </summary>
    public static class ProjectChecks
    {
        // Campos de texto que guardam o id de um ItemData e que a validação confere (nome do campo serializado).
        static readonly string[] ItemIdFields = { "requiredItemId" };
        // Lista de ids de ItemData (ExigeItemChave).
        const string ItemIdListField = "itensAceitos";
        const int MaxPropertiesPerComponent = 4000;

        // ------------------------------------------------------------------ entrada

        /// <summary>Roda tudo que as opções pedem. progress(texto, 0..1) devolve false para cancelar.</summary>
        public static List<Issue> Run(ValidationOptions options, Func<string, float, bool> progress)
        {
            List<Issue> issues = new List<Issue>();
            if (Application.isPlaying)
            {
                Add(issues, IssueLevel.Error, "Geral", "Saia do modo Play antes de validar.", "", "");
                return issues;
            }

            // itens e diário são lidos sempre: as outras conferências dependem deles
            List<ItemData> items = LoadItems();
            Dictionary<string, ItemData> resourceItems = new Dictionary<string, ItemData>();
            for (int i = 0; i < items.Count; i++)
            {
                string p = AssetDatabase.GetAssetPath(items[i]);
                if (p.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0 && !resourceItems.ContainsKey(items[i].Id))
                    resourceItems[items[i].Id] = items[i];
            }

            HashSet<string> journalIds = new HashSet<string>();
            List<JournalCatalog> catalogs = LoadCatalogs();
            for (int c = 0; c < catalogs.Count; c++)
            {
                IList<JournalEntry> entries = catalogs[c].Entries;
                for (int e = 0; e < entries.Count; e++)
                    if (entries[e] != null && !string.IsNullOrEmpty(entries[e].id)) journalIds.Add(entries[e].id);
            }

            if (options.items)
            {
                if (!Report(progress, "Itens", 0.02f)) return issues;
                CheckItems(issues, items);
                CheckRecipes(issues, resourceItems);
            }
            if (options.journal)
            {
                if (!Report(progress, "Diário", 0.05f)) return issues;
                CheckJournal(issues, catalogs, resourceItems);
            }
            if (options.prefabs)
            {
                if (!CheckPrefabs(issues, progress, 0.08f, 0.35f)) return issues;
            }
            if (options.scenes != SceneScope.None)
            {
                CheckScenes(issues, options.scenes, resourceItems, journalIds, progress, 0.35f, 1f);
            }

            issues.Sort(CompareIssues);
            return issues;
        }

        static bool Report(Func<string, float, bool> progress, string text, float t)
        {
            return progress == null || progress(text, t);
        }

        static int CompareIssues(Issue a, Issue b)
        {
            int l = ((int)b.level).CompareTo((int)a.level);
            if (l != 0) return l;
            int ar = string.CompareOrdinal(a.area, b.area);
            if (ar != 0) return ar;
            return string.CompareOrdinal(a.message, b.message);
        }

        static Issue Add(List<Issue> list, IssueLevel level, string area, string message, string assetPath, string hint)
        {
            Issue issue = new Issue();
            issue.level = level;
            issue.area = area;
            issue.message = message;
            issue.assetPath = assetPath ?? "";
            issue.hint = hint ?? "";
            list.Add(issue);
            return issue;
        }

        // ------------------------------------------------------------------ carregar assets

        /// <summary>Receitas de combinar itens: ingredientes e resultado precisam existir (e estar em Resources), sem receita repetida.</summary>
        static void CheckRecipes(List<Issue> list, Dictionary<string, ItemData> resourceItems)
        {
            ReceitasDeItens tabela = Resources.Load<ReceitasDeItens>(ReceitasDeItens.ResourcePath);
            if (tabela == null) return;
            string path = AssetDatabase.GetAssetPath(tabela);
            HashSet<string> vistas = new HashSet<string>();
            for (int i = 0; i < tabela.receitas.Count; i++)
            {
                ReceitaDeItens r = tabela.receitas[i];
                string label = "Receita " + (i + 1);
                if (r == null) { Add(list, IssueLevel.Warning, "Receitas", label + ": vazia.", path, ""); continue; }
                if (string.IsNullOrEmpty(r.itemA) || string.IsNullOrEmpty(r.itemB) || string.IsNullOrEmpty(r.resultado))
                {
                    Add(list, IssueLevel.Error, "Receitas", label + ": falta ingrediente ou resultado.", path, "");
                    continue;
                }
                string[] ids = { r.itemA, r.itemB, r.resultado };
                string[] papeis = { "ingrediente A", "ingrediente B", "resultado" };
                for (int k = 0; k < ids.Length; k++)
                    if (!resourceItems.ContainsKey(ids[k]))
                        Add(list, IssueLevel.Error, "Receitas", label + ": o " + papeis[k] + " '" + ids[k] + "' não existe (ou não está em Resources).", path, "");
                string chave = string.CompareOrdinal(r.itemA, r.itemB) <= 0 ? r.itemA + "+" + r.itemB : r.itemB + "+" + r.itemA;
                if (!vistas.Add(chave))
                    Add(list, IssueLevel.Warning, "Receitas", label + ": repete a combinação " + chave + " (vale a primeira).", path, "");
                if (!r.consumirA && !r.consumirB && r.quantidade > 0)
                    Add(list, IssueLevel.Info, "Receitas", label + ": não consome nada, dá para fabricar sem limite.", path, "");
            }
        }

        static List<ItemData> LoadItems()
        {
            List<ItemData> list = new List<ItemData>();
            string[] guids = AssetDatabase.FindAssets("t:ItemData");
            for (int i = 0; i < guids.Length; i++)
            {
                ItemData d = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (d != null) list.Add(d);
            }
            return list;
        }

        static List<JournalCatalog> LoadCatalogs()
        {
            List<JournalCatalog> list = new List<JournalCatalog>();
            string[] guids = AssetDatabase.FindAssets("t:JournalCatalog");
            for (int i = 0; i < guids.Length; i++)
            {
                JournalCatalog c = AssetDatabase.LoadAssetAtPath<JournalCatalog>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (c != null) list.Add(c);
            }
            return list;
        }

        // ------------------------------------------------------------------ itens

        static void CheckItems(List<Issue> list, List<ItemData> items)
        {
            Dictionary<string, ItemData> byId = new Dictionary<string, ItemData>();
            for (int i = 0; i < items.Count; i++)
            {
                ItemData item = items[i];
                string path = AssetDatabase.GetAssetPath(item);
                string id = item.Id;
                string area = "Itens";
                string label = "Item '" + id + "'";

                ItemData other;
                if (byId.TryGetValue(id, out other))
                    Add(list, IssueLevel.Error, area, label + ": id repetido (também em " + AssetDatabase.GetAssetPath(other) + "). O save e o ItemDatabase só enxergam um deles.", path,
                        "Mude o campo Id de um dos dois.");
                else byId[id] = item;

                if (id.IndexOf(' ') >= 0 || id.IndexOf(';') >= 0)
                    Add(list, IssueLevel.Warning, area, label + ": o id tem espaço ou ';'. Isso quebra listas salvas e ids de diário.", path, "Use letras, números e _ .");

                if (path.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) < 0)
                    Add(list, IssueLevel.Error, area, label + ": está fora de uma pasta Resources. O ItemDatabase não o acha, então save, loja e itens do cenário falham.", path,
                        "Mova o asset para uma pasta Resources (ex.: Resources/HorrorFPS/Items).");

                if (item.icon == null)
                    Add(list, IssueLevel.Warning, area, label + ": sem ícone na grade.", path, "Item Studio > fotografar o modelo, ou arraste um Sprite.");

                if (item.stackable && item.maxStack < 2)
                    Add(list, IssueLevel.Warning, area, label + ": é empilhável mas a pilha máxima é " + item.maxStack + ".", path, "");

                bool hasKind = item.equip != null && item.equip.kind != EquipKind.None;
                if (hasKind && string.IsNullOrEmpty(item.equipSlot) && item.carry == CarryMode.None)
                    Add(list, IssueLevel.Warning, area, label + ": tem o script '" + item.equip.kind + "' mas nenhum Equip Slot, então o jogador não consegue equipar.", path,
                        "Item Studio > aba Item (a barra Script do item põe o slot 'mao' sozinha).");

                if (item.canDrop && item.worldPrefab == null)
                    Add(list, IssueLevel.Info, area, label + ": sem modelo no mundo (jogado fora vira uma caixinha).", path, "");

                if (item.actions != null)
                {
                    HashSet<string> ids = new HashSet<string>();
                    for (int a = 0; a < item.actions.Length; a++)
                    {
                        ItemAction act = item.actions[a];
                        if (act == null) continue;
                        if (string.IsNullOrEmpty(act.id))
                            Add(list, IssueLevel.Warning, area, label + ": ação " + (a + 1) + " sem id.", path, "");
                        else if (!ids.Add(act.id))
                            Add(list, IssueLevel.Warning, area, label + ": duas ações com o id '" + act.id + "'.", path, "");
                    }
                }
            }
        }

        // ------------------------------------------------------------------ diário

        static void CheckJournal(List<Issue> list, List<JournalCatalog> catalogs, Dictionary<string, ItemData> resourceItems)
        {
            string area = "Diário";
            if (catalogs.Count > 1)
                Add(list, IssueLevel.Warning, area, "Há " + catalogs.Count + " JournalCatalog no projeto. Só o que está em Resources/" + JournalCatalog.ResourcePath + " vale.", AssetDatabase.GetAssetPath(catalogs[1]), "");
            if (catalogs.Count > 0 && JournalCatalog.Load() == null)
                Add(list, IssueLevel.Error, area, "Existe um JournalCatalog, mas nenhum em Resources/" + JournalCatalog.ResourcePath + ": o jogo não o carrega.", AssetDatabase.GetAssetPath(catalogs[0]),
                    "Mova o asset para Resources/HorrorFPS/ com o nome JournalCatalog.");

            for (int c = 0; c < catalogs.Count; c++)
            {
                string cpath = AssetDatabase.GetAssetPath(catalogs[c]);
                IList<JournalEntry> entries = catalogs[c].Entries;
                HashSet<string> seen = new HashSet<string>();
                for (int e = 0; e < entries.Count; e++)
                {
                    JournalEntry en = entries[e];
                    if (en == null) continue;
                    string label = "Registro " + (e + 1) + (string.IsNullOrEmpty(en.id) ? "" : " ('" + en.id + "')");
                    if (string.IsNullOrEmpty(en.id))
                    {
                        Add(list, IssueLevel.Error, area, label + ": sem id.", cpath, "");
                        continue;
                    }
                    if (!seen.Add(en.id))
                        Add(list, IssueLevel.Error, area, label + ": id repetido no catálogo.", cpath, "");
                    if (en.id.IndexOf(' ') >= 0 || en.id.IndexOf(';') >= 0)
                        Add(list, IssueLevel.Error, area, label + ": o id tem espaço ou ';' (o save separa os ids com ';').", cpath, "");

                    bool hasText = !string.IsNullOrEmpty(en.text);
                    bool hasPages = en.pages != null && en.pages.Count > 0;
                    bool hasItem = !string.IsNullOrEmpty(en.itemId);
                    if (!hasText && !hasPages && !hasItem)
                        Add(list, IssueLevel.Warning, area, label + ": sem texto, páginas nem item: abriria vazio.", cpath, "");
                    if (hasItem && !resourceItems.ContainsKey(en.itemId))
                        Add(list, IssueLevel.Error, area, label + ": o Item Id '" + en.itemId + "' não existe (ou não está em Resources).", cpath, "");
                }
            }
        }

        // ------------------------------------------------------------------ prefabs

        static bool CheckPrefabs(List<Issue> list, Func<string, float, bool> progress, float from, float to)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new string[] { "Assets" });
            List<Transform> temp = new List<Transform>();
            for (int i = 0; i < guids.Length; i++)
            {
                if ((i & 15) == 0 && !Report(progress, "Prefabs " + (i + 1) + "/" + guids.Length, Mathf.Lerp(from, to, guids.Length == 0 ? 1f : (float)i / guids.Length)))
                    return false;
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (root == null) continue;
                int missing = 0;
                root.GetComponentsInChildren(true, temp);
                for (int t = 0; t < temp.Count; t++)
                    missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(temp[t].gameObject);
                if (missing > 0)
                    Add(list, IssueLevel.Error, "Prefabs", "Prefab '" + root.name + "': " + missing + " componente(s) com script faltando.", path,
                        "Abra o prefab e remova o 'Missing (Mono Script)' ou recoloque o script.");
            }
            return true;
        }

        // ------------------------------------------------------------------ cenas

        static void CheckScenes(List<Issue> list, SceneScope scope, Dictionary<string, ItemData> resourceItems, HashSet<string> journalIds,
            Func<string, float, bool> progress, float from, float to)
        {
            if (scope == SceneScope.OpenScenes)
            {
                int count = SceneManager.sceneCount;
                for (int i = 0; i < count; i++)
                {
                    Scene s = SceneManager.GetSceneAt(i);
                    if (!s.isLoaded) continue;
                    if (!Report(progress, "Cena " + SceneLabel(s), Mathf.Lerp(from, to, (float)i / Mathf.Max(1, count)))) return;
                    CheckScene(s, list, resourceItems, journalIds);
                }
                return;
            }

            List<string> paths = new List<string>();
            if (scope == SceneScope.BuildScenes)
            {
                EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
                for (int i = 0; i < scenes.Length; i++)
                    if (scenes[i].enabled && !string.IsNullOrEmpty(scenes[i].path)) paths.Add(scenes[i].path);
            }
            else
            {
                string[] guids = AssetDatabase.FindAssets("t:Scene", new string[] { "Assets" });
                for (int i = 0; i < guids.Length; i++) paths.Add(AssetDatabase.GUIDToAssetPath(guids[i]));
            }

            for (int i = 0; i < paths.Count; i++)
            {
                if (!Report(progress, "Cena " + System.IO.Path.GetFileNameWithoutExtension(paths[i]) + " (" + (i + 1) + "/" + paths.Count + ")",
                        Mathf.Lerp(from, to, (float)i / Mathf.Max(1, paths.Count)))) return;
                Scene s = SceneManager.GetSceneByPath(paths[i]);
                bool wasOpen = s.IsValid() && s.isLoaded;
                try
                {
                    if (!wasOpen) s = EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Additive);
                    CheckScene(s, list, resourceItems, journalIds);
                }
                catch (Exception ex)
                {
                    Add(list, IssueLevel.Error, "Cena: " + System.IO.Path.GetFileNameWithoutExtension(paths[i]), "Não consegui abrir a cena: " + ex.Message, paths[i], "");
                }
                finally
                {
                    if (!wasOpen && s.IsValid()) EditorSceneManager.CloseScene(s, true);
                }
            }
        }

        static string SceneLabel(Scene s)
        {
            return string.IsNullOrEmpty(s.name) ? "(sem nome)" : s.name;
        }

        static void CheckScene(Scene scene, List<Issue> list, Dictionary<string, ItemData> resourceItems, HashSet<string> journalIds)
        {
            string area = "Cena: " + SceneLabel(scene);
            GameObject[] roots = scene.GetRootGameObjects();
            Dictionary<string, SaveableEntity> entityIds = new Dictionary<string, SaveableEntity>();
            List<MonoBehaviour> behaviours = new List<MonoBehaviour>();

            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < all.Length; t++)
                {
                    GameObject go = all[t].gameObject;

                    if (PrefabUtility.IsPrefabAssetMissing(go))
                        AddObject(list, IssueLevel.Error, area, scene, go, "Instância de um prefab que não existe mais.", "Apague o objeto ou recoloque o prefab.");

                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (missing > 0)
                        AddObject(list, IssueLevel.Error, area, scene, go, missing + " componente(s) com script faltando.",
                            "Botão direito no componente > Remove Component, ou recoloque o script.");

                    go.GetComponents<MonoBehaviour>(behaviours);
                    for (int b = 0; b < behaviours.Count; b++)
                    {
                        MonoBehaviour mb = behaviours[b];
                        if (mb == null) continue;
                        CheckBehaviour(list, area, scene, go, mb, resourceItems, journalIds, entityIds);
                    }
                }
            }
        }

        static void CheckBehaviour(List<Issue> list, string area, Scene scene, GameObject go, MonoBehaviour mb,
            Dictionary<string, ItemData> resourceItems, HashSet<string> journalIds, Dictionary<string, SaveableEntity> entityIds)
        {
            // ---- save
            SaveableEntity entity = mb as SaveableEntity;
            if (entity != null)
            {
                SerializedObject eso = new SerializedObject(entity);
                SerializedProperty idProp = eso.FindProperty("id");
                string rawId = idProp != null ? idProp.stringValue : "";
                if (string.IsNullOrEmpty(rawId))
                    AddObject(list, IssueLevel.Warning, area, scene, go, "SaveableEntity sem id próprio: o save usa o caminho na hierarquia, que quebra se você renomear ou mover o objeto.",
                        "Selecione e use Reset no componente (gera um id novo).");
                else
                {
                    SaveableEntity first;
                    if (entityIds.TryGetValue(rawId, out first))
                        AddObject(list, IssueLevel.Error, area, scene, go, "SaveableEntity com o mesmo id de '" + first.name + "': um sobrescreve o estado do outro no save.",
                            "Use Reset no componente deste objeto para gerar um id novo.");
                    else entityIds[rawId] = entity;
                }
                if (go.GetComponent<ISaveable>() == null && go.GetComponent<Pickup>() == null)
                    AddObject(list, IssueLevel.Info, area, scene, go, "SaveableEntity sem nada para salvar neste objeto (nenhum ISaveable, SaveableTransform ou Pickup).", "");
            }

            if (mb is ISaveable && !(mb is SaveableEntity) && go.GetComponent<SaveableEntity>() == null)
                AddObject(list, IssueLevel.Info, area, scene, go, mb.GetType().Name + " guarda estado (ISaveable) mas o objeto não tem SaveableEntity: não entra no save.",
                    "Adicione SaveableEntity no mesmo objeto, se o estado deve persistir.");

            // ---- interação
            Interactable inter = mb as Interactable;
            if (inter != null)
            {
                if (mb.GetComponentInChildren<Collider>(true) == null && mb.GetComponentInParent<Collider>() == null)
                    AddObject(list, IssueLevel.Warning, area, scene, go, mb.GetType().Name + " sem Collider: o jogador não consegue mirar nele.", "Adicione um Collider (pode ser Trigger).");
            }

            Barricada barr = mb as Barricada;
            if (barr != null)
            {
                SerializedObject bso = new SerializedObject(barr);
                SerializedProperty bp = bso.FindProperty("porta");
                bool temPorta = (bp != null && bp.objectReferenceValue != null) || go.GetComponentInParent<Door>() != null;
                if (!temPorta)
                    AddObject(list, IssueLevel.Warning, area, scene, go, "Barricada sem Door: só o NavMeshObstacle bloqueia, e a mira não troca entre abrir e barricar.", "Ponha a Barricada no mesmo objeto da Door.");
                string mat = StringField(barr, "itemMaterial");
                if (!string.IsNullOrEmpty(mat) && resourceItems != null && !resourceItems.ContainsKey(mat))
                    AddObject(list, IssueLevel.Error, area, scene, go, "Barricada com Item Material '" + mat + "' que não existe (ou não está em Resources): ninguém consegue barricar.", "");
                if (go.GetComponentInChildren<UnityEngine.AI.NavMeshObstacle>(true) == null)
                    AddObject(list, IssueLevel.Info, area, scene, go, "Barricada sem NavMeshObstacle: o monstro não sabe que o caminho fechou (ele só ataca se chegar perto).", "Adicione um NavMeshObstacle (Carve ligado) no vão da porta.");
            }

            JournalNote note = mb as JournalNote;
            if (note != null && journalIds != null)
            {
                string cid = StringField(mb, "catalogId");
                if (!string.IsNullOrEmpty(cid) && !journalIds.Contains(cid))
                    AddObject(list, IssueLevel.Warning, area, scene, go, "Nota com Catalog Id '" + cid + "' que não está no catálogo do diário (diz 'Ilegível', a não ser que o registro seja criado por código).", "");
            }

            ExigeItemChave exige = mb as ExigeItemChave;
            if (exige != null)
            {
                if (go.GetComponent<Interactable>() == null)
                    AddObject(list, IssueLevel.Warning, area, scene, go, "Exige Item-Chave precisa estar no mesmo objeto de um Interactable (porta, gaveta...).", "");
                SerializedObject xso = new SerializedObject(exige);
                SerializedProperty arr = xso.FindProperty(ItemIdListField);
                if (arr == null || arr.arraySize == 0)
                    AddObject(list, IssueLevel.Warning, area, scene, go, "Exige Item-Chave sem nenhum item aceito: nada abre aqui.", "Preencha 'Itens Aceitos' com ids de ItemData.");
            }

            // ---- campos: ids de item, referências perdidas, eventos sem alvo
            CheckSerialized(list, area, scene, go, mb, resourceItems);
        }

        static string StringField(UnityEngine.Object o, string field)
        {
            SerializedObject so = new SerializedObject(o);
            SerializedProperty p = so.FindProperty(field);
            return p != null && p.propertyType == SerializedPropertyType.String ? p.stringValue : "";
        }

        static void CheckSerialized(List<Issue> list, string area, Scene scene, GameObject go, MonoBehaviour mb, Dictionary<string, ItemData> resourceItems)
        {
            SerializedObject so = new SerializedObject(mb);
            SerializedProperty p = so.GetIterator();
            int guard = 0;
            bool enter = true;
            HashSet<string> reported = null;
            while (p.Next(enter))
            {
                enter = true;
                if (++guard > MaxPropertiesPerComponent) break;
                if (p.propertyPath == "m_Script") continue;

                if (p.propertyType == SerializedPropertyType.String)
                {
                    string name = p.name;
                    bool isItemField = false;
                    for (int i = 0; i < ItemIdFields.Length; i++) if (name == ItemIdFields[i]) { isItemField = true; break; }
                    if (!isItemField && p.propertyPath.StartsWith(ItemIdListField + ".Array.data[", StringComparison.Ordinal)) isItemField = true;
                    if (isItemField && !string.IsNullOrEmpty(p.stringValue) && !resourceItems.ContainsKey(p.stringValue))
                        AddObject(list, IssueLevel.Error, area, scene, go, mb.GetType().Name + ": o item '" + p.stringValue + "' (" + p.propertyPath + ") não existe em Resources.",
                            "Confira o Id do ItemData (Item Studio).");
                    enter = false;
                    continue;
                }

                if (p.propertyType == SerializedPropertyType.ObjectReference)
                {
                    bool isNull = p.objectReferenceValue == null;
                    if (isNull)
                    {
                        bool lost = HasLostReference(p);
                        if (p.name == "m_Target")
                        {
                            // UnityEvent: alvo vazio com método preenchido
                            string parent = p.propertyPath.Substring(0, p.propertyPath.Length - "m_Target".Length);
                            SerializedProperty method = so.FindProperty(parent + "m_MethodName");
                            if (method != null && !string.IsNullOrEmpty(method.stringValue))
                            {
                                string key = parent + method.stringValue;
                                if (reported == null) reported = new HashSet<string>();
                                if (reported.Add(key))
                                    AddObject(list, IssueLevel.Warning, area, scene, go, mb.GetType().Name + ": um UnityEvent chama '" + method.stringValue + "' mas o objeto-alvo se perdeu (campo " + RootName(p.propertyPath) + ").",
                                        "Abra o evento no Inspector e arraste o objeto de novo.");
                            }
                        }
                        else if (lost)
                        {
                            AddObject(list, IssueLevel.Warning, area, scene, go, mb.GetType().Name + ": referência perdida (Missing) em '" + p.propertyPath + "'.",
                                "Arraste o objeto/asset de novo no campo.");
                        }
                    }
                    continue;
                }
            }
        }

        static string RootName(string propertyPath)
        {
            int dot = propertyPath.IndexOf('.');
            return dot > 0 ? propertyPath.Substring(0, dot) : propertyPath;
        }

#pragma warning disable 618
        static bool HasLostReference(SerializedProperty p)
        {
            // referência "Missing": o objeto ficou sem valor mas o campo ainda guarda o id do que foi apagado
            return p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0;
        }
#pragma warning restore 618

        // ------------------------------------------------------------------ localizar objeto de cena

        static Issue AddObject(List<Issue> list, IssueLevel level, string area, Scene scene, GameObject go, string message, string hint)
        {
            Issue issue = Add(list, level, area, message, "", hint);
            issue.scenePath = scene.path ?? "";
            issue.objectName = go.name;
            issue.objectPath = NamePath(go.transform);
            issue.indexPath = IndexPath(go.transform, scene);
            return issue;
        }

        static string NamePath(Transform t)
        {
            StringBuilder sb = new StringBuilder();
            for (Transform x = t; x != null; x = x.parent)
            {
                if (sb.Length > 0) sb.Insert(0, "/");
                sb.Insert(0, x.name);
            }
            return sb.ToString();
        }

        static string IndexPath(Transform t, Scene scene)
        {
            List<int> idx = new List<int>();
            Transform x = t;
            while (x.parent != null) { idx.Insert(0, x.GetSiblingIndex()); x = x.parent; }
            GameObject[] roots = scene.GetRootGameObjects();
            int rootIndex = Array.IndexOf(roots, x.gameObject);
            idx.Insert(0, rootIndex < 0 ? 0 : rootIndex);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < idx.Count; i++)
            {
                if (i > 0) sb.Append('/');
                sb.Append(idx[i]);
            }
            return sb.ToString();
        }

        /// <summary>Acha de novo o objeto de um problema numa cena aberta. Null se a cena mudou demais.</summary>
        public static GameObject Resolve(Scene scene, Issue issue)
        {
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(issue.indexPath)) return null;
            string[] parts = issue.indexPath.Split('/');
            GameObject[] roots = scene.GetRootGameObjects();
            int first;
            if (!int.TryParse(parts[0], out first) || first < 0 || first >= roots.Length) return FindByName(roots, issue);
            Transform t = roots[first].transform;
            for (int i = 1; i < parts.Length; i++)
            {
                int index;
                if (!int.TryParse(parts[i], out index) || index < 0 || index >= t.childCount) return FindByName(roots, issue);
                t = t.GetChild(index);
            }
            return t.name == issue.objectName ? t.gameObject : FindByName(roots, issue);
        }

        static GameObject FindByName(GameObject[] roots, Issue issue)
        {
            for (int r = 0; r < roots.Length; r++)
            {
                Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                    if (NamePath(all[i]) == issue.objectPath) return all[i].gameObject;
            }
            return null;
        }

        // ------------------------------------------------------------------ relatório em texto

        public static string ToText(List<Issue> issues)
        {
            StringBuilder sb = new StringBuilder();
            int errors = 0, warnings = 0, infos = 0;
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].level == IssueLevel.Error) errors++;
                else if (issues[i].level == IssueLevel.Warning) warnings++;
                else infos++;
            }
            sb.AppendLine("Validação do projeto: " + errors + " erro(s), " + warnings + " aviso(s), " + infos + " info.");
            for (int i = 0; i < issues.Count; i++)
            {
                Issue it = issues[i];
                string tag = it.level == IssueLevel.Error ? "ERRO" : it.level == IssueLevel.Warning ? "AVISO" : "INFO";
                sb.Append("[" + tag + "] " + it.area + ": " + it.message);
                if (!string.IsNullOrEmpty(it.objectPath)) sb.Append(" (" + it.objectPath + ")");
                else if (!string.IsNullOrEmpty(it.assetPath)) sb.Append(" (" + it.assetPath + ")");
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
