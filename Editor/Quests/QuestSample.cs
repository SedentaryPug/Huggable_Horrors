using System.Collections.Generic;
using HorrorFPS.ItemsEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Exemplo jogável de missão + recompensa + memória, montado na cena aberta:
    ///   - a enfermeira pede duas bandagens; paga em moedas e deixa escolher entre a chave de ferro e pilhas;
    ///   - bater nela, desistir da missão ou mexer no armário na frente dela fica na memória e muda a conversa.
    /// </summary>
    static class QuestSample
    {
        const string QuestId = "remedios_enfermeira";
        const string Npc = "enfermeira";

        const string Helped = "ajudou_enfermeira";
        const string Abandoned = "abandonou_enfermeira";
        const string Attacked = "me_agrediu";
        const string Apologized = "pediu_desculpa";
        const string Snooped = "mexeu_no_armario";

        static string DialogueDir { get { return ProjectPaths.Folder("Generated/Dialogues"); } }

        [MenuItem(HorrorFPSMenu.Demo + "Create Quest Sample (Nurse)", false, HorrorFPSMenu.DemoOrder + 5)]
        static void Create()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Missão de exemplo", "Saia do Play antes de criar o exemplo.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Missão de exemplo",
                    "Vai criar na CENA ABERTA, onde a Scene View está olhando: uma enfermeira (cápsula), um armário, duas bandagens e um pé de cabra.\n\n" +
                    "Também cria (se não existirem) a missão, o diálogo, as ações de memória e os itens de exemplo. A cena precisa ter um jogador.",
                    "Criar", "Cancelar"))
                return;

            int newItems;
            Dictionary<string, ItemData> items = SampleItems.EnsureAll(out newItems);
            bool newCatalog;
            MemoryCatalog catalog = QuestMenu.FindOrCreateCatalog(out newCatalog);
            AddMemories(catalog);
            QuestData quest = FindOrBuildQuest(items);
            DialogueGraph graph = FindOrBuildDialogue();
            GameObject root = BuildScene(graph, items["bandagem"], items["pe_de_cabra"]);
            AssetDatabase.SaveAssets();

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            if (HorrorUtil.FindFirst<PlayerContext>() == null)
                Debug.LogWarning("[Quests] Não achei um jogador nesta cena. Se ele não aparece sozinho ao dar Play, abra uma cena que tenha jogador (ex.: uma fase do Full Game Demo) e crie o exemplo nela.", root);
            Debug.Log("[Quests] Exemplo criado: " + AssetDatabase.GetAssetPath(quest) + " e " + AssetDatabase.GetAssetPath(graph)
                + ". Dê Play, fale com a enfermeira, pegue as duas bandagens e volte. Salve a cena para guardar os objetos.", root);
        }

        // ------------------------------------------------------------------ memória

        static void AddMemories(MemoryCatalog catalog)
        {
            Add(catalog, Memory(Helped, "O jogador cumpriu a missão da enfermeira.", MemoryTone.Good, 2));
            Add(catalog, Memory(Abandoned, "O jogador desistiu de ajudar a enfermeira.", MemoryTone.Bad, 1));
            Add(catalog, Memory(Attacked, "O jogador acertou o NPC.", MemoryTone.Bad, 3));
            MemoryEntry sorry = Memory(Apologized, "O jogador pediu desculpa.", MemoryTone.Good, 1);
            sorry.announceText = "{0} aceitou a desculpa. Por enquanto.";
            Add(catalog, sorry);
            MemoryEntry snoop = Memory(Snooped, "O jogador mexeu no armário na frente de alguém.", MemoryTone.Bad, 1);
            snoop.announceText = "{0} viu você mexer no armário.";
            snoop.spreads = true;
            snoop.spreadDelaySeconds = 30f;
            Add(catalog, snoop);
            EditorUtility.SetDirty(catalog);
        }

        static MemoryEntry Memory(string id, string description, MemoryTone tone, int weight)
        {
            MemoryEntry e = new MemoryEntry();
            e.id = id;
            e.description = description;
            e.tone = tone;
            e.weight = weight;
            return e;
        }

        static void Add(MemoryCatalog catalog, MemoryEntry entry)
        {
            for (int i = 0; i < catalog.Memories.Count; i++)
                if (catalog.Memories[i] != null && catalog.Memories[i].id == entry.id) return;
            catalog.Memories.Add(entry);
        }

        // ------------------------------------------------------------------ missão

        static QuestData FindOrBuildQuest(Dictionary<string, ItemData> items)
        {
            WizardUtil.EnsureFolder(QuestMenu.QuestFolder);
            string path = QuestMenu.QuestFolder + "/Sample_RemediosEnfermeira.asset";
            QuestData existing = AssetDatabase.LoadAssetAtPath<QuestData>(path);
            if (existing != null) return existing;

            QuestData q = ScriptableObject.CreateInstance<QuestData>();
            q.id = QuestId;
            q.title = "Remédios da enfermeira";
            q.description = "A enfermeira precisa de ataduras para cuidar dos feridos.";
            q.npcId = Npc;
            q.deedOnComplete = Helped;
            q.deedOnAbandon = Abandoned;
            q.turnInText = "volte para a enfermeira";

            QuestGoal bring = new QuestGoal();
            bring.text = "levar 2 bandagens";
            bring.kind = QuestGoalKind.DeliverItem;
            bring.item = items["bandagem"];
            bring.count = 2;
            QuestStage stage = new QuestStage();
            stage.description = "Procure ataduras por perto e entregue à enfermeira.";
            stage.goals.Add(bring);
            q.stages.Add(stage);

            q.reward = Bundle("Pagamento", Coins(15));
            q.choices.Add(Bundle("Chave", Item(items["chave_ferro"], 1)));
            q.choices.Add(Bundle("Pilhas", Item(items["pilhas"], 4)));

            AssetDatabase.CreateAsset(q, path);
            return q;
        }

        static RewardBundle Bundle(string label, Reward reward)
        {
            RewardBundle b = new RewardBundle();
            b.label = label;
            b.rewards.Add(reward);
            return b;
        }

        static Reward Coins(int amount)
        {
            Reward r = new Reward();
            r.kind = RewardKind.Coins;
            r.amount = amount;
            return r;
        }

        static Reward Item(ItemData item, int amount)
        {
            Reward r = new Reward();
            r.kind = RewardKind.Item;
            r.item = item;
            r.amount = amount;
            return r;
        }

        // ------------------------------------------------------------------ diálogo

        static DialogueGraph FindOrBuildDialogue()
        {
            WizardUtil.EnsureFolder(DialogueDir);
            string path = DialogueDir + "/Sample_Enfermeira.asset";
            DialogueGraph existing = AssetDatabase.LoadAssetAtPath<DialogueGraph>(path);
            if (existing != null) return existing;

            DialogueGraph g = ScriptableObject.CreateInstance<DialogueGraph>();
            g.id = "enfermeira_exemplo";
            g.title = "Enfermeira (missão de exemplo)";
            g.presentation = DialoguePresentation.Full;
            AssetDatabase.CreateAsset(g, path);

            // o primeiro nó criado é o inicial: ele decide o assunto pelo que ela lembra e pelo estado da missão
            DialogueNode start = g.AddNode(DialogueNodeKind.Branch, Vector2.zero);
            start.label = "O que ela lembra?";
            DialogueNode angry = Line(g, "Fica longe de mim! Depois do que você fez?", "Agredida");
            DialogueNode forgiven = Line(g, "...Está bem. Mas eu não esqueço fácil.", "Desculpou");
            DialogueNode offer = Line(g, "Ei... pode me ajudar? Preciso de duas bandagens para os feridos.", "Pedido");
            DialogueNode accepted = Line(g, "Obrigada. Deve haver algumas por aqui.", "Aceitou");
            DialogueNode active = Line(g, "Conseguiu? Você está com {count:bandagem} bandagem(ns).", "Em andamento");
            DialogueNode gaveUp = Line(g, "...Entendi. Eu me viro.", "Desistiu");
            DialogueNode claim = Line(g, "Você conseguiu! Leve estas moedas e mais uma coisa. O que prefere?", "Recompensa");
            DialogueNode thanks = Line(g, "É sua. Obrigada de verdade.", "Entregou o prêmio");
            DialogueNode grateful = Line(g, "Graças a você, eles estão melhores.", "Concluída");
            DialogueNode bye = Line(g, "Tome cuidado.", "Despedida");
            DialogueNode end = g.AddNode(DialogueNodeKind.End, Vector2.zero);
            end.label = "Fim";

            Route(start, angry, Remembers(Attacked));
            Route(start, claim, State(QuestState.ReadyToTurnIn));
            Route(start, grateful, State(QuestState.Completed));
            Route(start, active, State(QuestState.Active));
            start.next = offer.id;

            // agredida: dá para pedir desculpa uma única vez
            DialogueChoice sorry = g.AddChoice(angry, "Desculpa. Não vai se repetir.", forgiven);
            sorry.once = true;
            sorry.actions.Add(Action(DialogueActionKind.Forget, Attacked, 1f));
            sorry.actions.Add(Action(DialogueActionKind.Remember, Apologized, 1f));
            g.AddChoice(angry, "Ir embora.", end);
            angry.next = end.id;
            forgiven.next = start.id;

            // pedido: o texto muda conforme o que ela lembra
            offer.variants.Add(Variant(3, "Voltou? Da última vez você me deixou na mão. Ainda preciso de duas bandagens.", Remembers(Abandoned)));
            offer.variants.Add(Variant(2, "Eu vi você no meu armário. Mesmo assim... preciso de duas bandagens.", Remembers(Snooped)));
            offer.variants.Add(Variant(1, "Você pediu desculpa. Mostre que foi sério: traga duas bandagens.", Remembers(Apologized)));
            DialogueChoice yes = g.AddChoice(offer, "Eu trago.", accepted);
            yes.conditions.Add(Quest(DialogueConditionKind.QuestCanStart));
            yes.actions.Add(Action(DialogueActionKind.StartQuest, QuestId, 1f));
            g.AddChoice(offer, "Agora não.", bye);
            offer.next = bye.id;
            accepted.next = end.id;

            // em andamento: entregar (volta ao início, que já vê o estado novo), desistir ou sair
            DialogueChoice give = g.AddChoice(active, "Aqui estão.", start);
            give.conditions.Add(Quest(DialogueConditionKind.QuestCanDeliver));
            give.whenLocked = DialogueLockedChoice.ShowDisabled;
            give.lockedHint = "você não tem bandagens";
            give.actions.Add(Action(DialogueActionKind.DeliverQuest, QuestId, 1f));
            DialogueChoice quit = g.AddChoice(active, "Desisto. Procure outra pessoa.", gaveUp);
            quit.actions.Add(Action(DialogueActionKind.AbandonQuest, QuestId, 1f));
            g.AddChoice(active, "Ainda não.", bye);
            active.next = bye.id;
            gaveUp.next = end.id;

            // recompensa com escolha: o número da ação é a escolha da missão
            DialogueChoice key = g.AddChoice(claim, "A chave.", thanks);
            key.actions.Add(Action(DialogueActionKind.ClaimQuest, QuestId, 1f));
            DialogueChoice batteries = g.AddChoice(claim, "As pilhas.", thanks);
            batteries.actions.Add(Action(DialogueActionKind.ClaimQuest, QuestId, 2f));
            g.AddChoice(claim, "Depois eu escolho.", bye);
            claim.next = bye.id;
            thanks.next = end.id;

            grateful.variants.Add(Variant(1, "Obrigada pela ajuda. Mas não pense que esqueci do armário.", Remembers(Snooped)));
            grateful.next = end.id;

            bye.autoAdvance = true;
            bye.duration = 2f;
            bye.next = end.id;

            DialogueGraphWindow.AutoLayout(g);
            EditorUtility.SetDirty(g);
            return g;
        }

        static DialogueNode Line(DialogueGraph g, string text, string label)
        {
            DialogueNode n = g.AddNode(DialogueNodeKind.Line, Vector2.zero);
            n.speakerId = "";
            n.text = text;
            n.label = label;
            return n;
        }

        static void Route(DialogueNode branch, DialogueNode to, DialogueCondition condition)
        {
            DialogueRoute r = new DialogueRoute();
            r.conditions.Add(condition);
            r.next = to.id;
            branch.routes.Add(r);
        }

        static DialogueCondition Remembers(string deed)
        {
            DialogueCondition c = new DialogueCondition();
            c.kind = DialogueConditionKind.Remembers;
            c.key = deed;
            return c;
        }

        static DialogueCondition State(QuestState state)
        {
            DialogueCondition c = Quest(DialogueConditionKind.QuestState);
            c.questState = state;
            return c;
        }

        static DialogueCondition Quest(DialogueConditionKind kind)
        {
            DialogueCondition c = new DialogueCondition();
            c.kind = kind;
            c.key = QuestId;
            return c;
        }

        static DialogueAction Action(DialogueActionKind kind, string key, float number)
        {
            DialogueAction a = new DialogueAction();
            a.kind = kind;
            a.key = key;
            a.number = number;
            return a;
        }

        static DialogueTextVariant Variant(int priority, string text, DialogueCondition condition)
        {
            DialogueTextVariant v = new DialogueTextVariant();
            v.priority = priority;
            v.text = text;
            v.conditions.Add(condition);
            return v;
        }

        // ------------------------------------------------------------------ cena

        static GameObject BuildScene(DialogueGraph graph, ItemData bandage, ItemData crowbar)
        {
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 spot = view != null ? view.pivot : Vector3.zero;
            RaycastHit hit;
            if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out hit, 30f)) spot = hit.point;
            else spot.y = 0f;
            // a enfermeira olha na direção de quem está olhando a Scene View
            Quaternion facing = Quaternion.Euler(0f, view != null ? view.rotation.eulerAngles.y + 180f : 180f, 0f);

            GameObject root = new GameObject("Exemplo - Missão da enfermeira");
            root.transform.SetPositionAndRotation(spot, facing);

            Material skin = WizardUtil.Mat("QuestSample_Enfermeira", new Color(0.75f, 0.82f, 0.86f));
            Material wood = WizardUtil.Mat("QuestSample_Madeira", new Color(0.36f, 0.25f, 0.16f));
            Material cloth = WizardUtil.Mat("QuestSample_Bandagem", new Color(0.92f, 0.89f, 0.80f));

            GameObject nurse = new GameObject("Enfermeira");
            nurse.transform.SetParent(root.transform, false);
            WizardUtil.Prim(nurse.transform, PrimitiveType.Capsule, "Corpo", new Vector3(0f, 1f, 0f), new Vector3(0.7f, 1f, 0.7f), skin);
            WizardUtil.Prim(nurse.transform, PrimitiveType.Cube, "Frente", new Vector3(0f, 1.55f, 0.34f), new Vector3(0.28f, 0.08f, 0.06f), wood, false);
            DialogueActor actor = nurse.AddComponent<DialogueActor>();
            actor.actorId = Npc;
            actor.displayName = "Enfermeira";
            DialogueInteractable talk = nurse.AddComponent<DialogueInteractable>();
            talk.dlgActor = actor;
            DialogueInteractable.Entry entry = new DialogueInteractable.Entry();
            entry.graph = graph;
            talk.dlgEntries.Add(entry);
            nurse.AddComponent<NpcWitness>();

            // armário à vista dela: mexer nele é uma ação que pode ser lembrada
            GameObject cabinet = WizardUtil.Prim(root.transform, PrimitiveType.Cube, "Armário", new Vector3(2.2f, 0.8f, 1.4f), new Vector3(0.8f, 1.6f, 0.5f), wood);
            UnityEventInteractable open = cabinet.AddComponent<UnityEventInteractable>();
            SerializedObject so = new SerializedObject(open);
            Set(so, "verb", "Mexer");
            Set(so, "objectName", "Armário");
            so.ApplyModifiedPropertiesWithoutUndo();
            MemoryReporter reporter = cabinet.AddComponent<MemoryReporter>();
            reporter.DeedId = Snooped;
            UnityEventTools.AddVoidPersistentListener(open.onInteract, reporter.Report);

            WizardUtil.Prim(root.transform, PrimitiveType.Cube, "Mesa", new Vector3(-2f, 0.35f, 1.4f), new Vector3(1.1f, 0.7f, 0.6f), wood);
            Pickup(root.transform, bandage, new Vector3(-2.25f, 0.76f, 1.4f), cloth);
            Pickup(root.transform, bandage, new Vector3(-1.75f, 0.76f, 1.4f), cloth);
            // só para testar a memória de agressão
            Pickup(root.transform, crowbar, new Vector3(-2f, 0.74f, 1.4f), wood).transform.localScale = new Vector3(0.07f, 0.06f, 0.5f);

            Undo.RegisterCreatedObjectUndo(root, "Create Quest Sample");
            return root;
        }

        static void Set(SerializedObject so, string field, string value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null) p.stringValue = value;
        }

        static GameObject Pickup(Transform parent, ItemData item, Vector3 localPosition, Material material)
        {
            GameObject go = WizardUtil.Prim(parent, PrimitiveType.Cube, item.DisplayNameBase, localPosition, new Vector3(0.24f, 0.12f, 0.18f), material);
            WorldItem world = go.AddComponent<WorldItem>();
            SerializedObject so = new SerializedObject(world);
            SerializedProperty data = so.FindProperty("data");
            if (data != null) data.objectReferenceValue = item;
            so.ApplyModifiedPropertiesWithoutUndo();
            SaveableEntity entity = go.AddComponent<SaveableEntity>();
            entity.AssignNewId();       // pego uma vez, continua pego no save
            return go;
        }
    }
}
