using System.Collections.Generic;
using System.Reflection;
using SmartEvents;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS.EditorTools
{
    /// <summary>
    /// Demo com história (mesma classe): as peças de cenário usadas pelas fases — paredes com vãos, portas, itens no chão,
    /// armários, baús, teclado, botões cooperativos, barris, armadilhas, NPCs, cutscenes e o bake do NavMesh.
    /// Convenção: "chão" é o ponto no piso; o +Z local de um móvel é a frente dele.
    /// </summary>
    public static partial class HorrorFPSSetup
    {
        const float StoryWallThickness = 0.3f;

        static Material StoryMat(string name, Color color) { return Mat("Demo_" + name, color); }

        // ------------------------------------------------------------------ geometria

        /// <summary>Peça fixa do cenário (parede, piso, móvel grande): com colisor e marcada como estática.</summary>
        static GameObject StoryBox(Transform parent, string name, Vector3 position, Vector3 size, Material mat)
        {
            GameObject go = Prim(PrimitiveType.Cube, name, position, size, mat, parent, true);
            GameObjectUtility.SetStaticEditorFlags(go, ~(StaticEditorFlags)0);
            return go;
        }

        static GameObject StorySolid(string name, Vector3 position, Vector3 size, Material mat)
        {
            return Prim(PrimitiveType.Cube, name, position, size, mat, null, true);
        }

        static GameObject StoryDecor(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 size, Material mat)
        {
            return Prim(type, name, position, size, mat, parent, false);
        }

        /// <summary>Piso (topo em y = 0) e teto de uma área retangular.</summary>
        static void StoryFloorAndCeiling(Transform env, float x0, float x1, float z0, float z1, float height, Material floor, Material ceiling)
        {
            Vector3 center = new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f);
            StoryBox(env, "Piso", center + new Vector3(0f, -0.25f, 0f), new Vector3(x1 - x0, 0.5f, z1 - z0), floor);
            if (ceiling != null)
                StoryDecor(env, PrimitiveType.Cube, "Teto", center + new Vector3(0f, height + 0.15f, 0f), new Vector3(x1 - x0 + 0.3f, 0.3f, z1 - z0 + 0.3f), ceiling);
        }

        /// <summary>Um vão numa parede: centro (na coordenada que a parede percorre), largura e altura livre.</summary>
        static Vector3 StoryGap(float center, float width, float openingHeight) { return new Vector3(center, width, openingHeight); }

        /// <summary>Parede reta de 'from' a 'to'. alongX: corre no eixo X, em z = fixedAt; senão corre em Z, em x = fixedAt. Os vãos ganham verga.</summary>
        static void StoryWall(Transform env, bool alongX, float fixedAt, float from, float to, float height, Material mat, params Vector3[] gaps)
        {
            List<Vector3> sorted = new List<Vector3>(gaps);
            sorted.Sort(delegate(Vector3 a, Vector3 b) { return a.x.CompareTo(b.x); });
            float cursor = from;
            for (int i = 0; i < sorted.Count; i++)
            {
                float low = sorted[i].x - sorted[i].y * 0.5f;
                float high = sorted[i].x + sorted[i].y * 0.5f;
                StoryWallPiece(env, alongX, fixedAt, cursor, low, 0f, height, mat);
                StoryWallPiece(env, alongX, fixedAt, low, high, sorted[i].z, height, mat);       // verga
                cursor = high;
            }
            StoryWallPiece(env, alongX, fixedAt, cursor, to, 0f, height, mat);
        }

        static void StoryWallPiece(Transform env, bool alongX, float fixedAt, float from, float to, float bottom, float top, Material mat)
        {
            if (to - from < 0.01f || top - bottom < 0.01f) return;
            float middle = (from + to) * 0.5f;
            float y = (bottom + top) * 0.5f;
            Vector3 position = alongX ? new Vector3(middle, y, fixedAt) : new Vector3(fixedAt, y, middle);
            Vector3 size = alongX
                ? new Vector3(to - from, top - bottom, StoryWallThickness)
                : new Vector3(StoryWallThickness, top - bottom, to - from);
            StoryBox(env, bottom > 0f ? "Verga" : "Parede", position, size, mat);
        }

        static void StoryTable(Transform env, string name, Vector3 floor, float width, float depth, float height, Material mat)
        {
            StoryBox(env, name, floor + new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), mat);
        }

        // ------------------------------------------------------------------ portas e passagens

        /// <summary>Porta com a dobradiça em 'hinge'. A folha sai para o +X local (yaw -90 = sai para o +Z do mundo). Entra no save.</summary>
        static Door StoryDoor(string name, Vector3 hinge, float yaw, float width, bool locked, string unlockVariable, string objectName, Material mat)
        {
            const float height = 2.2f;
            GameObject pivot = new GameObject(name);
            pivot.transform.SetPositionAndRotation(hinge, Quaternion.Euler(0f, yaw, 0f));
            Door door = pivot.AddComponent<Door>();
            Prim(PrimitiveType.Cube, "Folha", new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(width - 0.04f, height - 0.03f, 0.08f), mat, pivot.transform, true);
            Material handle = StoryMat("Macaneta", new Color(0.8f, 0.68f, 0.3f));
            Prim(PrimitiveType.Cube, "Maçaneta frente", new Vector3(width - 0.16f, 1f, 0.07f), new Vector3(0.12f, 0.04f, 0.05f), handle, pivot.transform, false);
            Prim(PrimitiveType.Cube, "Maçaneta trás", new Vector3(width - 0.16f, 1f, -0.07f), new Vector3(0.12f, 0.04f, 0.05f), handle, pivot.transform, false);
            new Props(door).Bool("locked", locked).Str("unlockVariable", unlockVariable ?? string.Empty)
                .Str("objectName", objectName).Enum("iconKind", (int)IconKind.Door).Apply();
            AddSaveable(pivot, false);
            return door;
        }

        static GameObject StoryLevelDoor(string name, Vector3 position, Vector3 size, Material mat, string levelId, string spawnId,
            string requiredVariable, string lockedText, string verb, string objectName)
        {
            GameObject go = StorySolid(name, position, size, mat);
            new Props(go.AddComponent<LevelDoor>())
                .Str("levelId", levelId).Str("spawnId", spawnId).Str("requiredVariable", requiredVariable ?? string.Empty)
                .Str("lockedText", lockedText ?? string.Empty).Str("verb", verb).Str("objectName", objectName)
                .Enum("iconKind", (int)IconKind.Door).Apply();
            return go;
        }

        static void StoryCheckpoint(string name, Vector3 center, Vector3 size, string spawnId)
        {
            BoxCollider box = MakeTriggerBox(name, center, size);
            new Props(box.gameObject.AddComponent<Checkpoint>()).Str("setSpawnId", spawnId).Apply();
        }

        static void StoryRecorder(Vector3 floor, Material mat)
        {
            GameObject recorder = StorySolid("Gravador", floor + new Vector3(0f, 0.55f, 0f), new Vector3(0.7f, 1.1f, 0.5f), mat);
            recorder.AddComponent<SavePoint>();
            MakeLight("Luz do gravador", floor + new Vector3(0f, 1.6f, 0f), new Color(1f, 0.2f, 0.15f), 3.5f, 1.2f);
        }

        // ------------------------------------------------------------------ itens, registros e tutoriais

        /// <summary>Item no cenário, pousado em 'surface' (a altura do chão ou do tampo). Salvo: depois de pego, não volta.</summary>
        static GameObject StoryPickup(ItemData item, int amount, Vector3 surface, float yaw, string setVariable)
        {
            if (item == null) return null;
            GameObject root = new GameObject("Item " + item.id);
            root.transform.position = surface;

            Bounds bounds = new Bounds(surface + new Vector3(0f, 0.08f, 0f), new Vector3(0.22f, 0.16f, 0.18f));
            GameObject prefab = item.worldPrefab != null ? item.worldPrefab : item.inspectPrefab;
            GameObject model = prefab != null ? PrefabUtility.InstantiatePrefab(prefab) as GameObject : null;
            Renderer[] renderers = null;
            if (model != null)
            {
                model.transform.SetParent(root.transform, false);
                model.transform.localPosition = Vector3.zero;
                renderers = model.GetComponentsInChildren<Renderer>();
            }
            if (renderers != null && renderers.Length > 0)
            {
                bounds = StoryBounds(renderers);
                model.transform.position += new Vector3(0f, surface.y - bounds.min.y, 0f);       // pousa na superfície
                bounds = StoryBounds(renderers);
            }
            else
            {
                Material mat = StoryMat("Item_" + item.id, item.color);
                Prim(PrimitiveType.Cube, "Modelo", new Vector3(0f, 0.08f, 0f), new Vector3(0.22f, 0.16f, 0.18f), mat, root.transform, false);
            }

            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = bounds.center - surface;
            box.size = new Vector3(Mathf.Max(bounds.size.x, 0.22f), Mathf.Max(bounds.size.y, 0.18f), Mathf.Max(bounds.size.z, 0.22f));
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            new Props(root.AddComponent<WorldItem>()).Obj("data", item).Int("amount", Mathf.Max(1, amount))
                .Str("setVariableOnPickup", setVariable ?? string.Empty).Apply();
            AddSaveable(root, false);
            return root;
        }

        static Bounds StoryBounds(Renderer[] renderers)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        /// <summary>Uma folha que abre o registro do diário 'entryId' (do JournalCatalog).</summary>
        static JournalNote StoryNote(string name, string entryId, Vector3 surface, float yaw)
        {
            GameObject root = new GameObject(name);
            root.transform.SetPositionAndRotation(surface, Quaternion.Euler(0f, yaw, 0f));
            Material paper = StoryMat("Papel", new Color(0.85f, 0.81f, 0.66f));
            Material ink = StoryMat("Tinta", new Color(0.12f, 0.1f, 0.1f));
            Prim(PrimitiveType.Cube, "Folha", new Vector3(0f, 0.012f, 0f), new Vector3(0.24f, 0.012f, 0.32f), paper, root.transform, false);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, "Linha", new Vector3(0f, 0.019f, 0.09f - i * 0.055f), new Vector3(0.17f, 0.002f, 0.012f), ink, root.transform, false);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.05f, 0f);
            box.size = new Vector3(0.3f, 0.12f, 0.38f);
            JournalNote note = root.AddComponent<JournalNote>();
            new Props(note).Str("catalogId", entryId).Bool("readNow", true).Bool("removeWhenTaken", false)
                .Str("verb", "Ler").Str("objectName", name.ToLowerInvariant()).Apply();
            AddSaveable(root, false);
            return note;
        }

        /// <summary>Volume que mostra o cartão de tutorial 'id' a quem passar.</summary>
        static void StoryTutorial(string id, Vector3 center, Vector3 size)
        {
            BoxCollider box = MakeTriggerBox("Tutorial " + id, center, size);
            new Props(box.gameObject.AddComponent<TutorialTrigger>()).Str("tutorialId", id).Apply();
        }

        // ------------------------------------------------------------------ eventos

        /// <summary>Põe num objeto um SmartEventTrigger que liga a variável (bool) uma vez.</summary>
        static SmartEventTrigger StorySetter(GameObject go, SmartEventTrigger.Activation activation, string variable)
        {
            SmartEventTrigger trigger = go.AddComponent<SmartEventTrigger>();
            SerializedObject so = new SerializedObject(trigger);
            so.FindProperty("_activateOn").intValue = (int)activation;
            so.FindProperty("_smartEvent._id").stringValue = System.Guid.NewGuid().ToString("N");
            so.FindProperty("_smartEvent._limitMode").enumValueIndex = (int)TriggerLimitMode.Once;
            SerializedProperty changes = so.FindProperty("_smartEvent._variablesOnTrigger");
            changes.arraySize = 1;
            SerializedProperty change = changes.GetArrayElementAtIndex(0);
            change.FindPropertyRelative("key").stringValue = variable;
            change.FindPropertyRelative("op").enumValueIndex = (int)VariableOp.SetTrue;
            so.ApplyModifiedPropertiesWithoutUndo();
            return trigger;
        }

        /// <summary>Liga um UnityEvent serializado (mesmo privado) do componente 'owner' a um método, como se fosse feito no Inspector.</summary>
        static void StoryWire(Component owner, string field, UnityAction call)
        {
            FieldInfo info = null;
            for (System.Type type = owner.GetType(); type != null && info == null; type = type.BaseType)
                info = type.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (info == null)
            {
                Debug.LogWarning("[Demo] Evento não encontrado: " + field + " em " + owner.GetType().Name);
                return;
            }
            UnityEvent target = info.GetValue(owner) as UnityEvent;
            if (target == null)
            {
                target = new UnityEvent();
                info.SetValue(owner, target);
            }
            UnityEventTools.AddVoidPersistentListener(target, call);
            EditorUtility.SetDirty(owner);
        }

        // ------------------------------------------------------------------ móveis

        /// <summary>Armário de se esconder: porta com fresta, um ponto dentro e a saída na frente.</summary>
        static HidingSpot StoryLocker(string name, Vector3 floor, float yaw, Material mat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetPositionAndRotation(floor, Quaternion.Euler(0f, yaw, 0f));
            Transform t = root.transform;
            Prim(PrimitiveType.Cube, "Fundo", new Vector3(0f, 1f, -0.4f), new Vector3(0.9f, 2f, 0.05f), mat, t, true);
            Prim(PrimitiveType.Cube, "Lado E", new Vector3(-0.475f, 1f, 0f), new Vector3(0.05f, 2f, 0.85f), mat, t, true);
            Prim(PrimitiveType.Cube, "Lado D", new Vector3(0.475f, 1f, 0f), new Vector3(0.05f, 2f, 0.85f), mat, t, true);
            Prim(PrimitiveType.Cube, "Topo", new Vector3(0f, 2.025f, 0f), new Vector3(1f, 0.05f, 0.9f), mat, t, true);

            GameObject pivot = new GameObject("Porta");
            pivot.transform.SetParent(t, false);
            pivot.transform.localPosition = new Vector3(-0.45f, 0f, 0.4f);
            OpenablePart part = pivot.AddComponent<OpenablePart>();
            new Props(part).Float("openNoise", 2f).Float("closeNoise", 2f).Apply();
            Prim(PrimitiveType.Cube, "Folha baixa", new Vector3(0.45f, 0.76f, 0f), new Vector3(0.89f, 1.5f, 0.05f), mat, pivot.transform, true);
            Prim(PrimitiveType.Cube, "Folha alta", new Vector3(0.45f, 1.865f, 0f), new Vector3(0.89f, 0.27f, 0.05f), mat, pivot.transform, true);
            Prim(PrimitiveType.Cube, "Grade E", new Vector3(0.3f, 1.62f, 0f), new Vector3(0.04f, 0.22f, 0.04f), mat, pivot.transform, false);
            Prim(PrimitiveType.Cube, "Grade D", new Vector3(0.6f, 1.62f, 0f), new Vector3(0.04f, 0.22f, 0.04f), mat, pivot.transform, false);

            GameObject inside = new GameObject("Dentro");
            inside.transform.SetParent(t, false);
            inside.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            GameObject exit = new GameObject("Saída");
            exit.transform.SetParent(t, false);
            exit.transform.localPosition = new Vector3(0f, 0.05f, 1.15f);

            HidingSpot spot = root.AddComponent<HidingSpot>();
            new Props(spot).Refs("hidePoints", inside.transform).Obj("exitPoint", exit.transform).Refs("doors", part)
                .Str("objectName", "no armário").Apply();
            return spot;
        }

        /// <summary>Armário com porta que abre (Drawer): pode exigir um item ou variável e entregar o que há dentro.</summary>
        static Drawer StoryCabinet(string name, Vector3 floor, float yaw, Vector3 size, Material body, Material front, params string[] lootIdCount)
        {
            GameObject root = new GameObject(name);
            root.transform.SetPositionAndRotation(floor, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Corpo", new Vector3(0f, size.y * 0.5f, 0f), size, body, root.transform, true);

            GameObject pivot = new GameObject("Porta");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.localPosition = new Vector3(-size.x * 0.5f, 0f, size.z * 0.5f + 0.025f);
            OpenablePart part = pivot.AddComponent<OpenablePart>();
            new Props(part).Float("openEuler.y", -110f).Apply();
            Prim(PrimitiveType.Cube, "Frente", new Vector3(size.x * 0.5f, size.y * 0.5f, 0f), new Vector3(size.x - 0.03f, size.y - 0.03f, 0.04f), front, pivot.transform, true);
            Prim(PrimitiveType.Cube, "Puxador", new Vector3(size.x - 0.12f, size.y * 0.5f, 0.04f), new Vector3(0.04f, 0.16f, 0.04f), body, pivot.transform, false);

            Drawer drawer = root.AddComponent<Drawer>();
            new Props(drawer).Obj("part", part).Str("objectName", name.ToLowerInvariant()).Apply();

            if (lootIdCount != null && lootIdCount.Length > 0)
            {
                SerializedObject so = new SerializedObject(drawer);
                SerializedProperty loot = so.FindProperty("loot");
                loot.arraySize = lootIdCount.Length;
                for (int i = 0; i < lootIdCount.Length; i++)
                {
                    string[] parts = lootIdCount[i].Split(':');                    // "id:quantidade"
                    SerializedProperty entry = loot.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("itemId").stringValue = parts[0];
                    entry.FindPropertyRelative("count").intValue = parts.Length > 1 ? int.Parse(parts[1]) : 1;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            AddSaveable(root, false);
            return drawer;
        }

        /// <summary>Baú ou prateleira que abre na tela de inventário, com um GridContainer próprio. Salvo.</summary>
        static void StoryContainer(string name, Vector3 position, Vector3 size, Material mat, int columns, int rows, ItemData[] items, int[] counts)
        {
            GameObject go = StorySolid(name, position, size, mat);
            InventoryOwner owner = go.AddComponent<InventoryOwner>();
            owner.DisplayName = name;
            GridContainer grid = go.AddComponent<GridContainer>();
            new Props(grid).Str("containerId", "main").Str("displayName", name).Int("width", columns).Int("height", rows).Apply();

            SerializedObject so = new SerializedObject(grid);
            SerializedProperty list = so.FindProperty("startingItems");
            list.arraySize = 0;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                list.arraySize++;
                SerializedProperty entry = list.GetArrayElementAtIndex(list.arraySize - 1);
                entry.FindPropertyRelative("data").objectReferenceValue = items[i];
                entry.FindPropertyRelative("count").intValue = counts[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            new Props(go.AddComponent<ContainerInteractable>()).Str("objectName", name.ToLowerInvariant()).Apply();
            AddSaveable(go, false);
        }

        /// <summary>Teclado numérico de parede (mesma montagem do menu Levels > Create Keypad). O +Z aponta para quem olha.</summary>
        static KeypadPanel StoryKeypad(Vector3 position, float yaw, string code, string setVariable, string saveId)
        {
            Material plate = StoryMat("Teclado", new Color(0.12f, 0.13f, 0.14f));
            Material keyMat = StoryMat("Tecla", new Color(0.7f, 0.72f, 0.7f));
            Material special = StoryMat("TeclaEspecial", new Color(0.62f, 0.45f, 0.2f));
            Material screen = StoryMat("Visor", new Color(0.03f, 0.08f, 0.04f));

            GameObject root = new GameObject("Teclado");
            Prim(PrimitiveType.Cube, "Painel", Vector3.zero, new Vector3(0.2f, 0.3f, 0.03f), plate, root.transform, true);
            Prim(PrimitiveType.Cube, "Visor (fundo)", new Vector3(0f, 0.105f, 0.0155f), new Vector3(0.16f, 0.05f, 0.006f), screen, root.transform, false);
            TextMesh display = StoryText(root.transform, "Visor", "____", new Vector3(0f, 0.105f, 0.0195f), 0.007f, 60, new Color(0.45f, 1f, 0.55f, 1f));

            string[] symbols = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "C", "0", "OK" };
            Vector3 keySize = new Vector3(0.045f, 0.04f, 0.012f);
            for (int i = 0; i < symbols.Length; i++)
            {
                int column = i % 3, row = i / 3;
                bool isSpecial = symbols[i] == "C" || symbols[i] == "OK";
                GameObject key = new GameObject("Tecla " + symbols[i]);
                key.transform.SetParent(root.transform, false);
                key.transform.localPosition = new Vector3((column - 1) * 0.055f, 0.045f - row * 0.052f, 0.0225f);
                key.AddComponent<BoxCollider>().size = keySize;
                GameObject cap = Prim(PrimitiveType.Cube, "Cap", Vector3.zero, keySize, isSpecial ? special : keyMat, key.transform, false);
                StoryText(key.transform, "Rótulo", symbols[i], new Vector3(0f, 0f, keySize.z * 0.5f + 0.0005f), 0.0045f, 40, Color.black);
                KeypadKey component = key.AddComponent<KeypadKey>();
                SerializedObject so = new SerializedObject(component);
                so.FindProperty("symbol").stringValue = symbols[i];
                so.FindProperty("cap").objectReferenceValue = cap.transform;
                so.FindProperty("touchOffset").vector3Value = new Vector3(0f, 0f, keySize.z * 0.5f);
                so.FindProperty("maxDistance").floatValue = 1.8f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            KeypadPanel panel = root.AddComponent<KeypadPanel>();
            new Props(panel).Obj("display", display).Str("code", code).Str("saveId", saveId).Str("setVariable", setVariable)
                .Float("maxDistance", 1.8f).Apply();
            return panel;
        }

        static TextMesh StoryText(Transform parent, string name, string value, Vector3 local, float characterSize, int fontSize, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);       // TextMesh se lê olhando no sentido +Z
            TextMesh text = go.AddComponent<TextMesh>();
            text.text = value;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = characterSize;
            text.fontSize = fontSize;
            text.color = color;
            return text;
        }

        /// <summary>Botão de uma tranca cooperativa, preso numa parede (o +Z aponta para a sala).</summary>
        static CoopButton StoryCoopButton(CoopLock group, string label, Vector3 position, float yaw, Material baseMat, Material capMat, out Renderer lamp)
        {
            GameObject root = new GameObject("Botão " + label);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Base", Vector3.zero, new Vector3(0.3f, 0.4f, 0.1f), baseMat, root.transform, true);
            GameObject plunger = Prim(PrimitiveType.Cube, "Botão", new Vector3(0f, -0.04f, 0.07f), new Vector3(0.14f, 0.14f, 0.05f), capMat, root.transform, true);
            GameObject light = Prim(PrimitiveType.Sphere, "Lâmpada", new Vector3(0f, 0.13f, 0.06f), new Vector3(0.07f, 0.07f, 0.05f), capMat, root.transform, false);
            lamp = light.GetComponent<Renderer>();
            CoopButton button = root.AddComponent<CoopButton>();
            new Props(button).Obj("group", group).Str("label", label).Obj("plunger", plunger.transform).Refs("lamps", lamp)
                .Str("objectName", "o botão " + label).Apply();
            return button;
        }

        // ------------------------------------------------------------------ perigos

        static void StoryBarrel(Vector3 floor, Material mat)
        {
            GameObject barrel = Prim(PrimitiveType.Cylinder, "Barril explosivo", floor + new Vector3(0f, 0.5f, 0f), new Vector3(0.65f, 0.5f, 0.65f), mat, null, true);
            Material band = StoryMat("Faixa", new Color(0.95f, 0.75f, 0.1f));
            Prim(PrimitiveType.Cylinder, "Faixa", new Vector3(0f, 0.2f, 0f), new Vector3(1.03f, 0.08f, 1.03f), band, barrel.transform, false);
            Rigidbody body = barrel.AddComponent<Rigidbody>();
            body.mass = 30f;
            barrel.AddComponent<ExplosiveBarrel>();
            AddSaveable(barrel, true);
        }

        static void StoryBottle(Vector3 surface, Material glass)
        {
            GameObject bottle = Prim(PrimitiveType.Cylinder, "Frasco de vidro", surface + new Vector3(0f, 0.14f, 0f), new Vector3(0.1f, 0.14f, 0.1f), glass, null, true);
            bottle.AddComponent<Rigidbody>().mass = 0.4f;
            new Props(bottle.AddComponent<Breakable>()).Bool("glass", true).Float("noiseRadius", 14f).Float("maxHealth", 4f).Apply();
        }

        static void StoryBearTrap(Vector3 floor, Material metal)
        {
            GameObject root = new GameObject("Armadilha de urso");
            root.transform.position = floor;
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 0.12f, 0f);
            box.size = new Vector3(0.6f, 0.24f, 0.6f);
            Prim(PrimitiveType.Cylinder, "Prato", new Vector3(0f, 0.015f, 0f), new Vector3(0.28f, 0.012f, 0.28f), metal, root.transform, false);
            Transform jawA = StoryJaw(root.transform, "Mandíbula A", 0.3f, metal);
            Transform jawB = StoryJaw(root.transform, "Mandíbula B", -0.3f, metal);
            new Props(root.AddComponent<BearTrap>()).Obj("jawA", jawA).Obj("jawB", jawB).Float("damage", 20f).Float("trapSeconds", 4f)
                .Str("objectName", "a armadilha").Apply();
            AddSaveable(root, false);
        }

        static Transform StoryJaw(Transform parent, string name, float side, Material metal)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            Prim(PrimitiveType.Cube, "Aro", new Vector3(side, 0f, 0f), new Vector3(0.05f, 0.03f, 0.6f), metal, pivot.transform, false);
            for (int i = -2; i <= 2; i++)
                Prim(PrimitiveType.Cube, "Dente", new Vector3(side, 0.045f, i * 0.12f), new Vector3(0.025f, 0.06f, 0.025f), metal, pivot.transform, false);
            return pivot.transform;
        }

        /// <summary>Espelho de parede (o +Z reflete) com um vulto que só existe no reflexo.</summary>
        static void StoryMirror(Vector3 position, float yaw, Vector2 size, GameObject phantom, Material frame)
        {
            GameObject mirror = new GameObject("Espelho");
            mirror.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Moldura", new Vector3(0f, 0f, -0.04f), new Vector3(size.x + 0.12f, size.y + 0.12f, 0.05f), frame, mirror.transform, true);
            MirrorSurface surface = mirror.AddComponent<MirrorSurface>();
            SerializedObject so = new SerializedObject(surface);
            so.FindProperty("size").vector2Value = size;
            SerializedProperty phantoms = so.FindProperty("phantoms");
            phantoms.arraySize = phantom != null ? 1 : 0;
            if (phantom != null)
            {
                SerializedProperty entry = phantoms.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("root").objectReferenceValue = phantom;
                entry.FindPropertyRelative("visibleBelow").floatValue = 0.85f;
                entry.FindPropertyRelative("flicker").floatValue = 0.08f;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void StorySanityZone(string name, Vector3 center, Vector3 size, float pointsPerSecond, float entryShock)
        {
            BoxCollider box = MakeTriggerBox(name, center, size);
            new Props(box.gameObject.AddComponent<SanityZone>()).Float("pointsPerSecond", pointsPerSecond).Float("entryShock", entryShock)
                .Bool("shockOnlyOnce", true).Apply();
        }

        /// <summary>Algo para examinar: mostra uma legenda e, se 'sanityCost' &gt; 0, custa sanidade.</summary>
        static void StoryExaminable(GameObject target, string verb, string objectName, string line, string flag, float sanityCost)
        {
            SanityExaminable examinable = target.AddComponent<SanityExaminable>();
            new Props(examinable).Str("examineVerb", verb).Str("objectName", objectName).Str("examinedFlag", flag ?? string.Empty)
                .Float("sanityCost", sanityCost).Apply();
            SerializedObject so = new SerializedObject(examinable);
            SerializedProperty lines = so.FindProperty("examineLines");
            lines.arraySize = 1;
            SerializedProperty entry = lines.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("speaker").stringValue = string.Empty;
            entry.FindPropertyRelative("text.normal").stringValue = line;
            entry.FindPropertyRelative("seconds").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ personagens

        /// <summary>Um NPC parado, feito de formas simples, que lembra de quem o acerta e do que vê.</summary>
        static GameObject StoryNpc(string name, string actorId, Vector3 floor, float yaw, Material body, Material accent)
        {
            GameObject npc = new GameObject(name);
            npc.transform.SetPositionAndRotation(floor, Quaternion.Euler(0f, yaw, 0f));
            Material skin = StoryMat("Pele", new Color(0.72f, 0.58f, 0.48f));
            Prim(PrimitiveType.Capsule, "Corpo", new Vector3(0f, 0.75f, 0f), new Vector3(0.6f, 0.75f, 0.48f), body, npc.transform, true);
            Prim(PrimitiveType.Sphere, "Cabeça", new Vector3(0f, 1.66f, 0f), new Vector3(0.36f, 0.38f, 0.34f), skin, npc.transform, true);
            Prim(PrimitiveType.Cube, "Olhos", new Vector3(0f, 1.7f, 0.16f), new Vector3(0.2f, 0.035f, 0.025f), accent, npc.transform, false);
            Prim(PrimitiveType.Cube, "Marca", new Vector3(0f, 1.05f, 0.245f), new Vector3(0.22f, 0.22f, 0.02f), accent, npc.transform, false);
            DialogueActor actor = npc.AddComponent<DialogueActor>();
            actor.actorId = actorId;
            actor.displayName = name;
            npc.AddComponent<NpcWitness>();
            return npc;
        }

        static void StoryTalk(GameObject npc, DialogueGraph graph)
        {
            DialogueInteractable talk = npc.AddComponent<DialogueInteractable>();
            talk.dlgActor = npc.GetComponent<DialogueActor>();
            DialogueInteractable.Entry entry = new DialogueInteractable.Entry();
            entry.graph = graph;
            talk.dlgEntries.Add(entry);
        }

        static void StoryReporter(GameObject go, string deed)
        {
            MemoryReporter reporter = go.AddComponent<MemoryReporter>();
            reporter.DeedId = deed;
        }

        // ------------------------------------------------------------------ o monstro no cenário

        static void StoryPatrol(Transform parent, Vector3[] points)
        {
            for (int i = 0; i < points.Length; i++)
            {
                GameObject point = new GameObject("Ronda " + i);
                point.transform.SetParent(parent, false);
                point.transform.position = points[i];
                point.AddComponent<PatrolPoint>();
            }
        }

        static void StoryMonsterPoint(string name, Vector3 position, StalkerSpawnKind kinds)
        {
            GameObject point = new GameObject(name);
            point.transform.position = position;
            point.AddComponent<StalkerSpawnPoint>().kinds = kinds;
        }

        /// <summary>Rota especial do monstro (duto): o primeiro ponto é a entrada e o último, a saída.</summary>
        static void StoryDuctRoute(string name, Vector3[] points)
        {
            GameObject root = new GameObject(name);
            root.transform.position = points[0];
            Transform[] children = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                GameObject point = new GameObject("Ponto " + i);
                point.transform.SetParent(root.transform, false);
                point.transform.position = points[i];
                children[i] = point.transform;
            }
            StalkerRoute route = root.AddComponent<StalkerRoute>();
            new Props(route).Enum("kind", (int)StalkerRouteKind.Duct).Bool("bothWays", true).Bool("hideBody", true).Refs("points", children).Apply();
        }

        /// <summary>Armário de onde o monstro pode saltar. O +Z é a frente.</summary>
        static void StoryAmbush(string name, Vector3 floor, float yaw, Material mat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetPositionAndRotation(floor, Quaternion.Euler(0f, yaw, 0f));
            Transform t = root.transform;
            Prim(PrimitiveType.Cube, "Fundo", new Vector3(0f, 1.25f, -0.55f), new Vector3(1.3f, 2.5f, 0.05f), mat, t, false);
            Prim(PrimitiveType.Cube, "Lado E", new Vector3(-0.675f, 1.25f, 0f), new Vector3(0.05f, 2.5f, 1.15f), mat, t, false);
            Prim(PrimitiveType.Cube, "Lado D", new Vector3(0.675f, 1.25f, 0f), new Vector3(0.05f, 2.5f, 1.15f), mat, t, false);
            Prim(PrimitiveType.Cube, "Topo", new Vector3(0f, 2.525f, 0f), new Vector3(1.4f, 0.05f, 1.2f), mat, t, false);

            GameObject pivot = new GameObject("Portinha");
            pivot.transform.SetParent(t, false);
            pivot.transform.localPosition = new Vector3(-0.65f, 0f, 0.58f);
            OpenablePart part = pivot.AddComponent<OpenablePart>();
            new Props(part).Float("duration", 0.18f).Apply();
            Prim(PrimitiveType.Cube, "Folha", new Vector3(0.65f, 1.25f, 0f), new Vector3(1.28f, 2.45f, 0.05f), mat, pivot.transform, false);

            GameObject hide = new GameObject("HidePoint");
            hide.transform.SetParent(t, false);
            hide.transform.localPosition = Vector3.zero;
            GameObject exit = new GameObject("ExitPoint");
            exit.transform.SetParent(t, false);
            exit.transform.localPosition = new Vector3(0f, 0f, 1.5f);

            StalkerAmbushSpot spot = root.AddComponent<StalkerAmbushSpot>();
            new Props(spot).Obj("hidePoint", hide.transform).Obj("exitPoint", exit.transform).Refs("doorParts", part).Apply();
        }

        /// <summary>Boneco de treino: recebe golpes e tiros por zonas e mostra o dano.</summary>
        static void StoryDummy(Vector3 floor, Material body, Material mark)
        {
            GameObject dummy = new GameObject("Boneco de treino");
            dummy.transform.position = floor;
            Transform t = dummy.transform;
            Prim(PrimitiveType.Cylinder, "Poste", new Vector3(0f, 0.35f, 0f), new Vector3(0.14f, 0.35f, 0.14f), mark, t, false);
            Prim(PrimitiveType.Capsule, "Tronco", new Vector3(0f, 1.1f, 0f), new Vector3(0.55f, 0.45f, 0.4f), body, t, false);
            Prim(PrimitiveType.Sphere, "Cabeça", new Vector3(0f, 1.75f, 0f), new Vector3(0.36f, 0.36f, 0.36f), body, t, false);
            Prim(PrimitiveType.Cube, "Alvo", new Vector3(0f, 1.2f, 0.21f), new Vector3(0.18f, 0.18f, 0.02f), mark, t, false);
            StatsComponent stats = dummy.AddComponent<StatsComponent>();
            stats.ConfigurePreset(StatPreset.Monster);
            HurtboxOwner owner = dummy.AddComponent<HurtboxOwner>();
            owner.target = stats;
            owner.showFloatingText = true;
            StoryHurtSphere(t, "Hurtbox cabeça", new Vector3(0f, 1.75f, 0f), 0.2f, HitZone.Head, "Cabeça");
            StoryHurtCapsule(t, "Hurtbox tronco", new Vector3(0f, 1.1f, 0f), 0.28f, 0.9f, HitZone.Torso, "Tronco");
            StoryHurtCapsule(t, "Hurtbox base", new Vector3(0f, 0.35f, 0f), 0.14f, 0.7f, HitZone.Leg, "Base");
        }

        // ------------------------------------------------------------------ cutscenes

        static SubtitleStep StorySubtitle(CutsceneSequence sequence, string name, string speaker, string text, float seconds)
        {
            SubtitleStep step = AddStep<SubtitleStep>(sequence, name);
            new Props(step).Str("speaker", speaker).Str("text", text).Float("seconds", seconds).Apply();
            return step;
        }

        static void StoryFlicker(CutsceneSequence sequence, string name, float duration, float minIntensity, FlickerLightsStep.EndState end, params Light[] lights)
        {
            FlickerLightsStep step = AddStep<FlickerLightsStep>(sequence, name);
            new Props(step).Refs("lights", lights).Float("duration", duration).Float("minIntensity", minIntensity)
                .Enum("endState", (int)end).Bool("runWithNext", true).Apply();
        }

        static void StorySetVariable(CutsceneSequence sequence, string name, string variable)
        {
            SetVariableStep step = AddStep<SetVariableStep>(sequence, name);
            new Props(step).Str("variable", variable).Apply();
        }

        static void StoryStartObjective(CutsceneSequence sequence, string name, string objectiveId)
        {
            ObjectiveStep step = AddStep<ObjectiveStep>(sequence, name);
            new Props(step).Str("objectiveId", objectiveId).Enum("operation", (int)ObjectiveStep.Operation.Start).Apply();
        }

        static void StoryUnlockEntry(CutsceneSequence sequence, string name, string entryId)
        {
            JournalStep step = AddStep<JournalStep>(sequence, name);
            new Props(step).Str("entryId", entryId).Enum("operation", (int)JournalStep.Operation.Unlock).Apply();
        }

        /// <summary>Disparador sem volume: ao começar o nível (LevelStart) ou quando algo chamar Play() (Manual).</summary>
        static CutsceneTrigger StoryCutsceneTrigger(string name, CutsceneSequence sequence, CutsceneTrigger.PlayWhen when, float startDelay)
        {
            GameObject go = new GameObject(name);
            CutsceneTrigger trigger = go.AddComponent<CutsceneTrigger>();
            new Props(trigger).Obj("sequence", sequence).Enum("playWhen", (int)when).Float("startDelay", startDelay).Apply();
            return trigger;
        }

        // ------------------------------------------------------------------ NavMesh

        /// <summary>
        /// Gera o NavMesh só com os colisores filhos de 'environment' (paredes, piso e móveis grandes). Chame ANTES de pôr portas,
        /// itens e personagens. Não depende do pacote: usa o NavMeshSurface se existir, senão o construtor antigo.
        /// </summary>
        static bool StoryBake(GameObject environment, string navMeshAssetPath)
        {
            try
            {
                System.Type surfaceType = StoryFindType("Unity.AI.Navigation.NavMeshSurface");
                if (surfaceType != null)
                {
                    Component surface = environment.AddComponent(surfaceType);
                    SerializedObject so = new SerializedObject(surface);
                    SerializedProperty collect = so.FindProperty("m_CollectObjects");
                    if (collect != null) collect.intValue = 2;             // só os filhos
                    SerializedProperty geometry = so.FindProperty("m_UseGeometry");
                    if (geometry != null) geometry.intValue = 1;           // colisores
                    so.ApplyModifiedPropertiesWithoutUndo();

                    MethodInfo build = surfaceType.GetMethod("BuildNavMesh", System.Type.EmptyTypes);
                    PropertyInfo data = surfaceType.GetProperty("navMeshData");
                    if (build == null || data == null) return false;
                    build.Invoke(surface, null);
                    Object mesh = data.GetValue(surface, null) as Object;
                    if (mesh == null) return false;
                    AssetDatabase.DeleteAsset(navMeshAssetPath);
                    AssetDatabase.CreateAsset(mesh, navMeshAssetPath);     // sem virar asset, o NavMesh some ao fechar a cena
                    EditorUtility.SetDirty(surface);
                    return true;
                }

                System.Type legacy = StoryFindType("UnityEditor.AI.NavMeshBuilder");
                if (legacy != null)
                {
                    MethodInfo build = legacy.GetMethod("BuildNavMesh", BindingFlags.Public | BindingFlags.Static, null, System.Type.EmptyTypes, null);
                    if (build != null)
                    {
                        build.Invoke(null, null);                           // usa a cena ativa, que já precisa estar salva
                        return true;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Demo] Falha ao gerar o NavMesh: " + e.Message);
            }
            return false;
        }

        static System.Type StoryFindType(string fullName)
        {
            Assembly[] all = System.AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                System.Type type = all[i].GetType(fullName);
                if (type != null) return type;
            }
            return null;
        }
    }
}
