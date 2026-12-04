using System.Collections.Generic;
using HorrorFPS.ItemsEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HorrorFPS.EditorTools
{
    /// <summary>
    /// Demo com história (mesma classe): tudo o que é asset. Itens, memória, missão, diálogos, lojas, diário, objetivos, perfil de
    /// reanimação e o monstro. O que já existe é mantido como está (apague o asset "Demo_..." para ele ser recriado).
    /// </summary>
    public static partial class HorrorFPSSetup
    {
        const string StoryQuestId = "demo_curativos";
        const string StoryNurse = "demo_lucia";
        const string StoryMonsterId = "demo_abracador";
        const string StorySnooped = "mexeu_no_armario";
        const string StoryAttacked = "me_agrediu";
        const string StoryHitTrader = "demo_agrediu_catador";     // separada: o Catador esquece, senão o fusível ficaria perdido
        const string StoryApologized = "pediu_desculpa";
        const string StoryHelped = "ajudou_enfermeira";
        const string StoryAbandoned = "abandonou_enfermeira";

        sealed class StoryContent
        {
            public Dictionary<string, ItemData> Items;
            public QuestData Quest;
            public DialogueGraph Nurse;
            public DialogueGraph Vendor;
            public ShopData Barter;
            public ShopData VendorShop;
            public GameObject MonsterPrefab;

            public ItemData Item(string id)
            {
                ItemData data;
                if (!Items.TryGetValue(id, out data) || data == null)
                    Debug.LogWarning("[Demo] Item de exemplo ausente: " + id);
                return data;
            }
        }

        static StoryContent BuildStoryContent()
        {
            StoryContent content = new StoryContent();
            int created;
            content.Items = SampleItems.EnsureAll(out created);
            foreach (KeyValuePair<string, ItemData> kv in DistractionItems.EnsureAll(out created)) content.Items[kv.Key] = kv.Value;
            StoryItems(content.Items);

            StoryMemories();
            content.Quest = StoryQuest(content);
            content.Nurse = StoryNurseDialogue();
            ShopPayment buttons = StoryButtonsPayment();
            content.Barter = StoryBarterShop(content);
            content.VendorShop = StoryVendorShop(content, buttons);
            content.Vendor = StoryVendorDialogue(content.VendorShop);
            StoryJournal();
            StoryObjectives();
            StoryReviveProfile();
            AssetDatabase.SaveAssets();
            content.MonsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StoryMonsterPrefabPath);
            return content;
        }

        // Abrir outra cena pode descarregar assets que só o código segura. Por isso cada construtor chama BuildStoryContent de novo,
        // já com a cena nova aberta (o que existe é só carregado, não recriado).

        static string StoryMonsterPrefabPath { get { return Root + "/Prefabs/Demo_Abracador.prefab"; } }

        // ------------------------------------------------------------------ itens da história

        static void StoryItems(Dictionary<string, ItemData> map)
        {
            WizardUtil.EnsureFolder(WizardUtil.ItemsFolder);
            bool isNew;

            ItemData fuse = StoryItem(map, "demo_fusivel", "Fusível do gerador",
                "Fusível grande, de cerâmica. Só serve na caixa de força do porão.", ItemCategory.Tool, new Color(0.9f, 0.75f, 0.25f), out isNew);
            if (isNew) { fuse.inspectOnFirstPickup = false; EditorUtility.SetDirty(fuse); }

            ItemData teddy = StoryItem(map, "demo_primeiro_ursinho", "Primeiro Ursinho",
                "O primeiro brinquedo que saiu da linha. Um olho é um botão preto; o outro foi costurado em X. Está morno.",
                ItemCategory.Quest, new Color(0.55f, 0.36f, 0.22f), out isNew);
            if (isNew) { teddy.canDrop = false; teddy.inspectOnFirstPickup = true; EditorUtility.SetDirty(teddy); }

            ItemData gasoline = StoryItem(map, "demo_galao", "Galão de gasolina",
                "Cheio e pesado. Precisa das duas mãos. O Catador adora gasolina.", ItemCategory.Junk, new Color(0.7f, 0.12f, 0.1f), out isNew);
            if (isNew) { gasoline.carry = CarryMode.TwoHands; gasoline.carrySpeed = 0.65f; gasoline.inspectOnFirstPickup = false; EditorUtility.SetDirty(gasoline); }

            ItemData plank = StoryItem(map, "demo_tabua", "Tábua com pregos",
                "Serve uma ou duas vezes. Não cabe na mochila: é para usar e largar.", ItemCategory.Weapon, new Color(0.45f, 0.3f, 0.16f), out isNew);
            if (isNew)
            {
                EquipPresets.Apply(plank, EquipPreset.Melee);
                plank.carry = CarryMode.OneHand;
                plank.carrySpeed = 0.9f;
                plank.equip.damage = 22f;
                plank.equip.durability = 6;
                plank.equip.staminaCost = 12f;
                plank.inspectOnFirstPickup = false;
                EditorUtility.SetDirty(plank);
            }

            StoryModel(fuse, StoryFuseModel);
            StoryModel(teddy, StoryTeddyModel);
            StoryModel(gasoline, StoryGasolineModel);
            StoryModel(plank, StoryPlankModel);
        }

        // ------------------------------------------------------------------ modelos dos itens da história

        /// <summary>Dá ao item um modelo simples (usado na inspeção e no cenário), se ele ainda não tem um.</summary>
        static void StoryModel(ItemData data, System.Action<Transform> build)
        {
            if (data == null || data.inspectPrefab != null) return;
            string path = WizardUtil.ModelsFolder + "/Inspect_" + data.id + ".prefab";
            data.inspectPrefab = WizardUtil.BuildPrefab(path, delegate(Scene scene)
            {
                GameObject root = WizardUtil.Root(scene, "Inspect_" + data.id);
                build(root.transform);
                return root;
            });
            EditorUtility.SetDirty(data);
        }

        static void StoryFuseModel(Transform t)
        {
            Material ceramic = WizardUtil.Mat("Demo_Fusivel", new Color(0.9f, 0.75f, 0.25f));
            Material metal = WizardUtil.Mat("Item_Metal", new Color(0.30f, 0.32f, 0.34f));
            Quaternion lie = Quaternion.Euler(0f, 0f, 90f);
            WizardUtil.Prim(t, PrimitiveType.Cylinder, "Corpo", Vector3.zero, new Vector3(0.07f, 0.07f, 0.07f), ceramic, false).transform.localRotation = lie;
            WizardUtil.Prim(t, PrimitiveType.Cylinder, "Tampa E", new Vector3(-0.08f, 0f, 0f), new Vector3(0.085f, 0.016f, 0.085f), metal, false).transform.localRotation = lie;
            WizardUtil.Prim(t, PrimitiveType.Cylinder, "Tampa D", new Vector3(0.08f, 0f, 0f), new Vector3(0.085f, 0.016f, 0.085f), metal, false).transform.localRotation = lie;
        }

        static void StoryTeddyModel(Transform t)
        {
            Material fur = WizardUtil.Mat("Demo_Ursinho", new Color(0.55f, 0.36f, 0.22f));
            Material black = WizardUtil.Mat("Item_Dark", new Color(0.10f, 0.10f, 0.11f));
            Material thread = WizardUtil.Mat("Demo_UrsinhoLinha", new Color(0.7f, 0.1f, 0.08f));
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Corpo", Vector3.zero, new Vector3(0.18f, 0.2f, 0.15f), fur, false);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Cabeça", new Vector3(0f, 0.16f, 0f), new Vector3(0.15f, 0.14f, 0.13f), fur, false);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Orelha E", new Vector3(-0.065f, 0.235f, 0f), new Vector3(0.062f, 0.062f, 0.035f), fur, false);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Orelha D", new Vector3(0.065f, 0.235f, 0f), new Vector3(0.062f, 0.062f, 0.035f), fur, false);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Olho de botão", new Vector3(-0.03f, 0.175f, 0.062f), new Vector3(0.028f, 0.028f, 0.012f), black, false);
            WizardUtil.Prim(t, PrimitiveType.Cube, "Olho costurado A", new Vector3(0.03f, 0.175f, 0.064f), new Vector3(0.032f, 0.006f, 0.005f), thread, false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            WizardUtil.Prim(t, PrimitiveType.Cube, "Olho costurado B", new Vector3(0.03f, 0.175f, 0.064f), new Vector3(0.032f, 0.006f, 0.005f), thread, false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Braço E", new Vector3(-0.11f, 0.02f, 0.02f), new Vector3(0.07f, 0.12f, 0.07f), fur, false);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Braço D", new Vector3(0.11f, 0.02f, 0.02f), new Vector3(0.07f, 0.12f, 0.07f), fur, false);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Perna E", new Vector3(-0.06f, -0.11f, 0.045f), new Vector3(0.08f, 0.08f, 0.12f), fur, false);
            WizardUtil.Prim(t, PrimitiveType.Sphere, "Perna D", new Vector3(0.06f, -0.11f, 0.045f), new Vector3(0.08f, 0.08f, 0.12f), fur, false);
        }

        static void StoryGasolineModel(Transform t)
        {
            Material red = WizardUtil.Mat("Demo_Galao", new Color(0.7f, 0.12f, 0.1f));
            Material black = WizardUtil.Mat("Item_Dark", new Color(0.10f, 0.10f, 0.11f));
            WizardUtil.Prim(t, PrimitiveType.Cube, "Corpo", Vector3.zero, new Vector3(0.3f, 0.4f, 0.17f), red, false);
            WizardUtil.Prim(t, PrimitiveType.Cube, "Alça", new Vector3(-0.03f, 0.235f, 0f), new Vector3(0.17f, 0.045f, 0.045f), red, false);
            WizardUtil.Prim(t, PrimitiveType.Cylinder, "Bico", new Vector3(0.11f, 0.23f, 0f), new Vector3(0.05f, 0.03f, 0.05f), black, false);
        }

        static void StoryPlankModel(Transform t)
        {
            Material wood = WizardUtil.Mat("Demo_Tabua", new Color(0.45f, 0.3f, 0.16f));
            Material metal = WizardUtil.Mat("Item_Metal", new Color(0.30f, 0.32f, 0.34f));
            WizardUtil.Prim(t, PrimitiveType.Cube, "Tábua", Vector3.zero, new Vector3(0.1f, 0.045f, 0.9f), wood, false);
            WizardUtil.Prim(t, PrimitiveType.Cube, "Prego 1", new Vector3(0.02f, 0.045f, 0.3f), new Vector3(0.012f, 0.07f, 0.012f), metal, false);
            WizardUtil.Prim(t, PrimitiveType.Cube, "Prego 2", new Vector3(-0.025f, 0.045f, 0.37f), new Vector3(0.012f, 0.07f, 0.012f), metal, false);
            WizardUtil.Prim(t, PrimitiveType.Cube, "Prego 3", new Vector3(0.01f, 0.045f, 0.42f), new Vector3(0.012f, 0.07f, 0.012f), metal, false);
        }

        static ItemData StoryItem(Dictionary<string, ItemData> map, string id, string title, string text, ItemCategory category, Color color, out bool isNew)
        {
            string path = WizardUtil.ItemsFolder + "/Demo_" + id + ".asset";
            ItemData data = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            isNew = data == null;
            if (isNew)
            {
                data = ScriptableObject.CreateInstance<ItemData>();
                data.id = id;
                data.displayName = new ItemTextSet { text = title };
                data.description = new ItemTextSet { text = text };
                data.category = category;
                data.color = color;
                AssetDatabase.CreateAsset(data, path);
            }
            map[id] = data;
            return data;
        }

        // ------------------------------------------------------------------ memória dos NPCs

        static void StoryMemories()
        {
            bool created;
            MemoryCatalog catalog = QuestMenu.FindOrCreateCatalog(out created);
            StoryMemory(catalog, StoryHelped, "O jogador cumpriu a missão da enfermeira.", MemoryTone.Good, 2);
            StoryMemory(catalog, StoryAbandoned, "O jogador desistiu de ajudar a enfermeira.", MemoryTone.Bad, 1);
            StoryMemory(catalog, StoryAttacked, "O jogador acertou o NPC.", MemoryTone.Bad, 3);
            StoryMemory(catalog, StoryHitTrader, "O jogador acertou o Catador (ele esquece depois de um tempo).", MemoryTone.Bad, 3, 2f);
            StoryMemory(catalog, StoryApologized, "O jogador pediu desculpa.", MemoryTone.Good, 1);
            StoryMemory(catalog, StorySnooped, "O jogador mexeu nas coisas de alguém na frente dele.", MemoryTone.Bad, 1);
            EditorUtility.SetDirty(catalog);
        }

        static void StoryMemory(MemoryCatalog catalog, string id, string description, MemoryTone tone, int weight, float forgetAfterMinutes = 0f)
        {
            for (int i = 0; i < catalog.Memories.Count; i++)
                if (catalog.Memories[i] != null && catalog.Memories[i].id == id) return;       // o que já existe fica como está
            MemoryEntry entry = new MemoryEntry();
            entry.id = id;
            entry.description = description;
            entry.tone = tone;
            entry.weight = weight;
            entry.forgetAfterMinutes = forgetAfterMinutes;
            catalog.Memories.Add(entry);
        }

        // ------------------------------------------------------------------ missão

        static QuestData StoryQuest(StoryContent content)
        {
            WizardUtil.EnsureFolder(QuestMenu.QuestFolder);
            string path = QuestMenu.QuestFolder + "/Demo_Curativos.asset";
            QuestData existing = AssetDatabase.LoadAssetAtPath<QuestData>(path);
            if (existing != null) return existing;

            QuestData quest = ScriptableObject.CreateInstance<QuestData>();
            quest.id = StoryQuestId;
            quest.title = "Curativos para Lúcia";
            quest.description = "A enfermeira do turno da noite está ferida. Ela guarda a chave da ala das portas.";
            quest.npcId = StoryNurse;
            quest.deedOnComplete = StoryHelped;
            quest.deedOnAbandon = StoryAbandoned;
            quest.turnInText = "volte para a Lúcia";

            QuestGoal goal = new QuestGoal();
            goal.text = "levar 2 bandagens";
            goal.kind = QuestGoalKind.DeliverItem;
            goal.item = content.Item("bandagem");
            goal.count = 2;
            QuestStage stage = new QuestStage();
            stage.description = "Há uma bandagem na gaveta da guarita e outra na enfermaria. A Vendedora também vende.";
            stage.goals.Add(goal);
            quest.stages.Add(stage);

            quest.reward = new RewardBundle();
            quest.reward.label = "Chave da ala e moedas";
            quest.reward.rewards.Add(StoryReward(RewardKind.Coins, string.Empty, 20, null));
            quest.reward.rewards.Add(StoryReward(RewardKind.SetVariable, VarWingKey, 1, null));
            quest.choices.Add(StoryBundle("Kit médico", StoryReward(RewardKind.Item, string.Empty, 1, content.Item("kit_medico"))));
            quest.choices.Add(StoryBundle("Pilhas", StoryReward(RewardKind.Item, string.Empty, 6, content.Item("pilhas"))));

            AssetDatabase.CreateAsset(quest, path);
            return quest;
        }

        static Reward StoryReward(RewardKind kind, string key, int amount, ItemData item)
        {
            Reward reward = new Reward();
            reward.kind = kind;
            reward.key = key;
            reward.amount = amount;
            reward.item = item;
            return reward;
        }

        static RewardBundle StoryBundle(string label, Reward reward)
        {
            RewardBundle bundle = new RewardBundle();
            bundle.label = label;
            bundle.rewards.Add(reward);
            return bundle;
        }

        // ------------------------------------------------------------------ diálogos

        static string StoryDialogueDir { get { return ProjectPaths.Folder("Generated/Dialogues"); } }

        static DialogueGraph StoryGraph(string file, string id, string title, out bool isNew)
        {
            WizardUtil.EnsureFolder(StoryDialogueDir);
            string path = StoryDialogueDir + "/" + file + ".asset";
            DialogueGraph graph = AssetDatabase.LoadAssetAtPath<DialogueGraph>(path);
            isNew = graph == null;
            if (!isNew) return graph;
            graph = ScriptableObject.CreateInstance<DialogueGraph>();
            graph.id = id;
            graph.title = title;
            graph.presentation = DialoguePresentation.Full;
            AssetDatabase.CreateAsset(graph, path);
            return graph;
        }

        static DialogueNode StoryLine(DialogueGraph graph, string text, string label)
        {
            DialogueNode node = graph.AddNode(DialogueNodeKind.Line, Vector2.zero);
            node.speakerId = "";
            node.text = text;
            node.label = label;
            return node;
        }

        static void StoryRoute(DialogueNode branch, DialogueNode to, DialogueCondition condition)
        {
            DialogueRoute route = new DialogueRoute();
            route.conditions.Add(condition);
            route.next = to.id;
            branch.routes.Add(route);
        }

        static DialogueCondition StoryCondition(DialogueConditionKind kind, string key)
        {
            DialogueCondition condition = new DialogueCondition();
            condition.kind = kind;
            condition.key = key;
            return condition;
        }

        static DialogueCondition StoryQuestIs(QuestState state)
        {
            DialogueCondition condition = StoryCondition(DialogueConditionKind.QuestState, StoryQuestId);
            condition.questState = state;
            return condition;
        }

        static DialogueAction StoryAction(DialogueActionKind kind, string key, float number)
        {
            DialogueAction action = new DialogueAction();
            action.kind = kind;
            action.key = key;
            action.number = number;
            action.flag = true;
            return action;
        }

        static DialogueTextVariant StoryVariant(int priority, string text, DialogueCondition condition)
        {
            DialogueTextVariant variant = new DialogueTextVariant();
            variant.priority = priority;
            variant.text = text;
            variant.conditions.Add(condition);
            return variant;
        }

        static DialogueGraph StoryNurseDialogue()
        {
            bool isNew;
            DialogueGraph g = StoryGraph("Demo_Lucia", "demo_lucia", "Dona Lúcia (demo da história)", out isNew);
            if (!isNew) return g;

            // o primeiro nó criado é o inicial: decide o assunto pelo que ela lembra e pelo estado da missão
            DialogueNode start = g.AddNode(DialogueNodeKind.Branch, Vector2.zero);
            start.label = "O que ela lembra?";
            DialogueNode angry = StoryLine(g, "Fica longe de mim! Depois do que você fez?", "Agredida");
            DialogueNode forgiven = StoryLine(g, "...Está bem. Mas eu não esqueço fácil.", "Desculpou");
            DialogueNode offer = StoryLine(g, "Vocês ouviram o rádio... Meu braço não para de sangrar. Tragam duas bandagens e eu dou a chave da ala das portas.", "Pedido");
            DialogueNode lore = StoryLine(g, "A fábrica fechou quando o primeiro ursinho começou a abraçar de volta. Ninguém voltou para buscar ele.", "História");
            DialogueNode accepted = StoryLine(g, "Tem uma na gaveta da guarita e outra aqui, na maca. Se faltar, a Vendedora do mercado tem.", "Aceitou");
            DialogueNode active = StoryLine(g, "Conseguiram? Vocês têm {count:bandagem} bandagem(ns).", "Em andamento");
            DialogueNode hint = StoryLine(g, "O código do depósito? Está gravado no fundo da minha caixinha de música. Virem ela.", "Dica");
            DialogueNode gaveUp = StoryLine(g, "...Entendi. Eu me viro.", "Desistiu");
            DialogueNode claim = StoryLine(g, "Obrigada. A ala das portas está destrancada. E peguem mais uma coisa: o que preferem?", "Recompensa");
            DialogueNode thanks = StoryLine(g, "O depósito tem senha. Olhem a caixinha de música antes de ir.", "Entregou o prêmio");
            DialogueNode grateful = StoryLine(g, "O primeiro ursinho ficou no porão. Enquanto ele estiver lá, o Abraçador não vai embora.", "Concluída");
            DialogueNode bye = StoryLine(g, "Falem baixo lá dentro.", "Despedida");
            DialogueNode end = g.AddNode(DialogueNodeKind.End, Vector2.zero);
            end.label = "Fim";

            StoryRoute(start, angry, StoryCondition(DialogueConditionKind.Remembers, StoryAttacked));
            StoryRoute(start, claim, StoryQuestIs(QuestState.ReadyToTurnIn));
            StoryRoute(start, grateful, StoryQuestIs(QuestState.Completed));
            StoryRoute(start, active, StoryQuestIs(QuestState.Active));
            start.next = offer.id;

            DialogueChoice sorry = g.AddChoice(angry, "Desculpa. Não vai se repetir.", forgiven);
            sorry.actions.Add(StoryAction(DialogueActionKind.Forget, StoryAttacked, 1f));
            sorry.actions.Add(StoryAction(DialogueActionKind.Remember, StoryApologized, 1f));
            g.AddChoice(angry, "Ir embora.", end);
            angry.next = end.id;
            forgiven.next = start.id;

            offer.variants.Add(StoryVariant(3, "Voltaram? Da última vez vocês me deixaram na mão. Ainda preciso de duas bandagens.",
                StoryCondition(DialogueConditionKind.Remembers, StoryAbandoned)));
            offer.variants.Add(StoryVariant(2, "Eu vi vocês no meu armário. Mesmo assim... preciso de duas bandagens.",
                StoryCondition(DialogueConditionKind.Remembers, StorySnooped)));
            DialogueChoice yes = g.AddChoice(offer, "Vamos buscar.", accepted);
            yes.conditions.Add(StoryCondition(DialogueConditionKind.QuestCanStart, StoryQuestId));
            yes.actions.Add(StoryAction(DialogueActionKind.StartQuest, StoryQuestId, 1f));
            yes.actions.Add(StoryAction(DialogueActionKind.SetVariable, VarMetNurse, 1f));
            DialogueChoice why = g.AddChoice(offer, "O que aconteceu aqui?", lore);
            why.once = true;
            g.AddChoice(offer, "Agora não.", bye);
            offer.next = bye.id;
            lore.next = offer.id;
            accepted.next = end.id;

            DialogueChoice give = g.AddChoice(active, "Aqui estão.", start);
            give.conditions.Add(StoryCondition(DialogueConditionKind.QuestCanDeliver, StoryQuestId));
            give.whenLocked = DialogueLockedChoice.ShowDisabled;
            give.lockedHint = "vocês não têm bandagens";
            give.actions.Add(StoryAction(DialogueActionKind.DeliverQuest, StoryQuestId, 1f));
            g.AddChoice(active, "Qual é o código do depósito?", hint);
            DialogueChoice quit = g.AddChoice(active, "Desistimos.", gaveUp);
            quit.actions.Add(StoryAction(DialogueActionKind.AbandonQuest, StoryQuestId, 1f));
            g.AddChoice(active, "Ainda não.", bye);
            active.next = bye.id;
            hint.next = end.id;
            gaveUp.next = end.id;

            DialogueChoice medkit = g.AddChoice(claim, "O kit médico.", thanks);
            medkit.actions.Add(StoryAction(DialogueActionKind.ClaimQuest, StoryQuestId, 1f));
            DialogueChoice batteries = g.AddChoice(claim, "As pilhas.", thanks);
            batteries.actions.Add(StoryAction(DialogueActionKind.ClaimQuest, StoryQuestId, 2f));
            g.AddChoice(claim, "Depois a gente escolhe.", bye);
            claim.next = bye.id;
            thanks.next = end.id;

            grateful.variants.Add(StoryVariant(1, "Obrigada pela ajuda. Mas não pensem que esqueci do armário.",
                StoryCondition(DialogueConditionKind.Remembers, StorySnooped)));
            grateful.next = end.id;

            bye.autoAdvance = true;
            bye.duration = 2f;
            bye.next = end.id;

            DialogueGraphWindow.AutoLayout(g);
            EditorUtility.SetDirty(g);
            return g;
        }

        static DialogueGraph StoryVendorDialogue(ShopData shop)
        {
            bool isNew;
            DialogueGraph g = StoryGraph("Demo_Vendedora", "demo_vendedora", "Vendedora (demo da história)", out isNew);
            if (!isNew) return g;

            DialogueNode start = StoryLine(g, "Aceito moedas, botões... e outras coisas.", "Início");
            DialogueNode gift = StoryLine(g, "Trinta moedas. Não contem para o Catador.", "Presente");
            DialogueNode tip = StoryLine(g, "No porão, ele escuta antes de enxergar. Joguem uma garrafa para longe e corram para o outro lado.", "Dica");
            DialogueNode end = g.AddNode(DialogueNodeKind.End, Vector2.zero);
            end.label = "Fim";

            DialogueChoice buy = g.AddChoice(start, "Quero ver o que você tem.", end);
            DialogueAction open = StoryAction(DialogueActionKind.OpenShop, string.Empty, 1f);
            open.shop = shop;
            buy.actions.Add(open);
            DialogueChoice ask = g.AddChoice(start, "Tem alguma coisa para quem está começando?", gift);
            ask.once = true;
            ask.actions.Add(StoryAction(DialogueActionKind.Coins, string.Empty, 30f));
            g.AddChoice(start, "O que você sabe do porão?", tip);
            g.AddChoice(start, "Nada, obrigado.", end);
            start.next = end.id;
            gift.next = start.id;
            tip.next = start.id;

            DialogueGraphWindow.AutoLayout(g);
            EditorUtility.SetDirty(g);
            return g;
        }

        // ------------------------------------------------------------------ comércio

        static ShopPayment StoryButtonsPayment()
        {
            WizardUtil.EnsureFolder(ShopMenu.ShopFolder);
            string path = ShopMenu.ShopFolder + "/Demo_Botoes.asset";
            CounterPayment existing = AssetDatabase.LoadAssetAtPath<CounterPayment>(path);
            if (existing != null) return existing;
            CounterPayment payment = ScriptableObject.CreateInstance<CounterPayment>();
            payment.DisplayName = "botões";
            payment.variable = VarButtons;
            payment.confirmTwice = true;
            AssetDatabase.CreateAsset(payment, path);
            return payment;
        }

        static ShopData StoryShop(string file, string id, string merchant, ShopMode mode, string greeting, out bool isNew)
        {
            WizardUtil.EnsureFolder(ShopMenu.ShopFolder);
            string path = ShopMenu.ShopFolder + "/" + file + ".asset";
            ShopData shop = AssetDatabase.LoadAssetAtPath<ShopData>(path);
            isNew = shop == null;
            if (!isNew) return shop;
            shop = ScriptableObject.CreateInstance<ShopData>();
            shop.id = id;
            shop.merchantName = merchant;
            shop.mode = mode;
            shop.greeting = greeting;
            AssetDatabase.CreateAsset(shop, path);
            return shop;
        }

        static ShopAttitude StoryAttitude(string label, string deed, string line, bool refuse, int priceChange)
        {
            ShopAttitude attitude = new ShopAttitude();
            attitude.label = label;
            attitude.line = line;
            attitude.refuse = refuse;
            attitude.priceChange = priceChange;
            attitude.conditions.Add(StoryCondition(DialogueConditionKind.Remembers, deed));
            return attitude;
        }

        static ShopOffer StoryTrade(string id, ShopStack gives, ShopStack wants, int stock)
        {
            ShopOffer offer = new ShopOffer();
            offer.id = id;
            if (gives != null) offer.gives.Add(gives);
            offer.wants.Add(wants);
            offer.stock = stock;
            return offer;
        }

        static ShopOffer StorySale(string id, ShopStack gives, PriceKind kind, int amount, ShopPayment payment, int stock)
        {
            ShopOffer offer = new ShopOffer();
            offer.id = id;
            offer.gives.Add(gives);
            ShopPrice price = new ShopPrice();
            price.kind = kind;
            price.amount = amount;
            price.payment = payment;
            offer.price.Add(price);
            offer.stock = stock;
            return offer;
        }

        static ShopData StoryBarterShop(StoryContent content)
        {
            bool isNew;
            ShopData shop = StoryShop("Demo_Catador", "demo_catador", "Catador", ShopMode.Barter, "Não quero dinheiro. Quero coisas. Gasolina, principalmente.", out isNew);
            if (!isNew) return shop;

            shop.attitudes.Add(StoryAttitude("Agredido", StoryHitTrader, "Depois do que você fez? Some daqui.", true, 0));
            shop.attitudes.Add(StoryAttitude("Desconfiado", StorySnooped, "Vi você na minha caixa. Agora sai mais caro.", false, 50));

            // a troca da história: o galão (carregado com as duas mãos) pelo fusível
            ShopOffer fuse = StoryTrade("fusivel", new ShopStack(content.Item("demo_fusivel"), 1), new ShopStack(content.Item("demo_galao"), 1), 1);
            fuse.title = "Fusível do gerador";
            fuse.description = "Traga o galão do depósito, nas mãos mesmo.";
            fuse.extras.rewards.Add(StoryReward(RewardKind.SetVariable, VarFuse, 1, null));
            shop.offers.Add(fuse);
            shop.offers.Add(StoryTrade("pilhas", new ShopStack(content.Item("pilhas"), 4), new ShopStack(content.Item("garrafa"), 2), 0));
            shop.offers.Add(StoryTrade("faca", new ShopStack(content.Item("faca"), 1), new ShopStack(content.Item("bandagem"), 1), 1));
            shop.offers.Add(StoryTrade("cartuchos", new ShopStack(content.Item("cartuchos"), 4), new ShopStack(content.Item("municao"), 6), 2));

            // um ganho que não é item: botões, a moeda que só a Vendedora aceita
            ShopOffer statue = StoryTrade("botoes", null, new ShopStack(content.Item("estatueta"), 1), 1);
            statue.title = "Botões pela estatueta";
            statue.description = "Três botões raros.";
            statue.extras.label = "3 botões";
            statue.extras.rewards.Add(StoryReward(RewardKind.AddCounter, VarButtons, 3, null));
            shop.offers.Add(statue);

            EditorUtility.SetDirty(shop);
            return shop;
        }

        static ShopData StoryVendorShop(StoryContent content, ShopPayment buttons)
        {
            bool isNew;
            ShopData shop = StoryShop("Demo_Vendedora", "demo_vendedora", "Vendedora", ShopMode.Buy, "Aceito moedas. E outras coisas.", out isNew);
            if (!isNew) return shop;

            shop.minHealthLeft = 15;
            shop.minSanityLeft = 20;
            shop.attitudes.Add(StoryAttitude("Agredida", StoryAttacked, "Você me bateu. Não vendo nada para você.", true, 0));
            shop.offers.Add(StorySale("bandagens", new ShopStack(content.Item("bandagem"), 2), PriceKind.Coins, 10, null, 0));
            shop.offers.Add(StorySale("kit", new ShopStack(content.Item("kit_medico"), 1), PriceKind.Coins, 30, null, 2));
            shop.offers.Add(StorySale("sinalizadores", new ShopStack(content.Item("sinalizador"), 2), PriceKind.Coins, 10, null, 0));
            shop.offers.Add(StorySale("bandagem_susto", new ShopStack(content.Item("bandagem"), 1), PriceKind.Sanity, 10, null, 0));     // sem moedas a missão não trava
            shop.offers.Add(StorySale("calmantes", new ShopStack(content.Item("calmante"), 2), PriceKind.Health, 20, null, 0));
            shop.offers.Add(StorySale("pilhas", new ShopStack(content.Item("pilhas"), 8), PriceKind.Sanity, 15, null, 0));
            shop.offers.Add(StorySale("ursinho", new ShopStack(content.Item("ursinho"), 1), PriceKind.Custom, 3, buttons, 1));

            EditorUtility.SetDirty(shop);
            return shop;
        }

        // ------------------------------------------------------------------ diário

        static void StoryJournal()
        {
            bool created;
            JournalCatalog catalog = JournalMenu.FindOrCreate(out created);
            StoryEntry(catalog, "demo_nota_vigia", "Caderno do vigia", JournalKind.Note, "Vigia da noite",
                "A energia caiu de novo. A Lúcia ficou na enfermaria.\n\nSe alguém precisar do depósito: ela sabe o código. Guarda tudo naquela caixinha de música.");
            StoryEntry(catalog, "demo_prontuario", "Prontuário", JournalKind.Document, "Enfermaria",
                "Ferimentos por aperto. Terceiro caso na semana.\n\nPacientes relatam um \"abraço\" no escuro. Nenhum viu o rosto.");
            StoryEntry(catalog, "demo_carta_dono", "Carta do dono", JournalKind.Diary, "R. Abraço",
                "Fizemos o primeiro para nunca largar ninguém. Foi o único pedido.\n\nEnquanto o Primeiro Ursinho estiver aqui dentro, o grande não sai. Levem ele embora.");
            StoryEntry(catalog, "demo_gravacao_porao", "Fita do gerador", JournalKind.Recording, "Manutenção",
                "...troquei o fusível duas vezes. Quando o gerador liga, ele vem. Liguem e se escondam. Prendam a respiração.");
            StoryEntry(catalog, "demo_epilogo", "O último turno", JournalKind.Note, "Lúcia",
                "Vocês levaram o ursinho. A fábrica ficou em silêncio pela primeira vez em anos.");
            EditorUtility.SetDirty(catalog);
        }

        static void StoryEntry(JournalCatalog catalog, string id, string title, JournalKind kind, string author, string text)
        {
            for (int i = 0; i < catalog.Entries.Count; i++)
                if (catalog.Entries[i] != null && catalog.Entries[i].id == id) return;
            JournalEntry entry = new JournalEntry();
            entry.id = id;
            entry.title = title;
            entry.kind = kind;
            entry.author = author;
            entry.text = text;
            entry.notify = true;
            catalog.Entries.Add(entry);
        }

        // ------------------------------------------------------------------ objetivos

        static void StoryObjectives()
        {
            bool created;
            ObjectiveCatalog catalog = ObjectivesMenu.FindOrCreate(out created);
            for (int i = 0; i < catalog.Objectives.Count; i++)
                if (catalog.Objectives[i] != null && catalog.Objectives[i].id.StartsWith("sample_")) catalog.Objectives[i].autoStart = false;

            // o primeiro começa pela cutscene de introdução; os outros, quando o anterior termina
            StoryObjective(catalog, "demo_obj_lanterna", "Pegue a lanterna na guarita", "Toque em Interagir para ir para um atalho; segure para ir direto à mochila.", VarFlashlight, null);
            StoryObjective(catalog, "demo_obj_lucia", "Encontre quem pede ajuda no rádio", "A enfermaria fica pela porta da esquerda.", VarMetNurse, "demo_obj_lanterna");
            StoryObjective(catalog, "demo_obj_bandagens", "Leve 2 bandagens para Dona Lúcia", "Gaveta da guarita, maca da enfermaria ou a loja.", VarWingKey, "demo_obj_lucia");
            StoryObjective(catalog, "demo_obj_deposito", "Abra o depósito na ala das portas", "O código está na caixinha de música da enfermaria.", VarDepot, "demo_obj_bandagens");
            StoryObjective(catalog, "demo_obj_fusivel", "Troque o galão por um fusível", "O galão está no depósito. O Catador fica no mercado.", VarFuse, "demo_obj_deposito");
            StoryObjective(catalog, "demo_obj_porao", "Destrave a escada e desça ao porão", "Os dois botões precisam ser apertados quase juntos.", VarBasement, "demo_obj_fusivel");
            StoryObjective(catalog, "demo_obj_gerador", "Instale o fusível e ligue o gerador", "A sala do gerador fica no fundo, à esquerda.", VarGenerator, "demo_obj_porao");
            StoryObjective(catalog, "demo_obj_ursinho", "Pegue o Primeiro Ursinho", "A grade do outro lado abre com o gerador ligado.", VarTeddy, "demo_obj_gerador");
            StoryObjective(catalog, "demo_obj_fugir", "Fuja pelo portão principal", "Suba pelo elevador e volte à guarita.", VarEnd, "demo_obj_ursinho");

            ObjectiveEntry buttons = StoryObjective(catalog, "demo_obj_botoes", "Junte 3 botões para a Vendedora", "Há uma estatueta no mezanino da guarita.", string.Empty, "demo_obj_lucia");
            if (buttons != null) { buttons.counterVariable = VarButtons; buttons.target = 3; buttons.optional = true; }
            EditorUtility.SetDirty(catalog);
        }

        /// <summary>Acrescenta o objetivo se ainda não houver; devolve o novo (ou null se já existia).</summary>
        static ObjectiveEntry StoryObjective(ObjectiveCatalog catalog, string id, string title, string description, string completeVariable, string after)
        {
            for (int i = 0; i < catalog.Objectives.Count; i++)
                if (catalog.Objectives[i] != null && catalog.Objectives[i].id == id) return null;
            ObjectiveEntry entry = new ObjectiveEntry();
            entry.id = id;
            entry.title = title;
            entry.description = description;
            entry.completeVariable = completeVariable;
            entry.startAfter = string.IsNullOrEmpty(after) ? new string[0] : new string[] { after };
            entry.notify = true;
            catalog.Objectives.Add(entry);
            return entry;
        }

        // ------------------------------------------------------------------ reanimação

        static void StoryReviveProfile()
        {
            const string folder = "Assets/Resources/HorrorFPS";            // o mesmo lugar do menu Revive > Create Revive Profile
            const string path = folder + "/ReviveProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<ReviveProfile>(path) != null) return;
            if (Resources.Load<ReviveProfile>("HorrorFPS/ReviveProfile") != null) return;
            EnsureFolder(folder);
            ReviveProfile profile = ScriptableObject.CreateInstance<ReviveProfile>();
            profile.medkitItemIds = new string[] { "kit_medico" };
            profile.debugKeys = true;                                      // F6 a F11 para testar sozinho
            AssetDatabase.CreateAsset(profile, path);
        }

        // ------------------------------------------------------------------ o monstro

        /// <summary>Monta "O Abraçador" numa cena vazia e guarda como prefab, com a StalkerDefinition que o deixa seguir entre fases.</summary>
        static void BuildStoryMonster()
        {
            EnsureFolder(Root + "/Prefabs");
            EnsureFolder(Root + "/Resources/HorrorFPS/Stalkers");
            string prefabPath = StoryMonsterPrefabPath;
            string definitionPath = Root + "/Resources/HorrorFPS/Stalkers/Demo_Abracador.asset";

            StalkerDefinition definition = AssetDatabase.LoadAssetAtPath<StalkerDefinition>(definitionPath);
            bool newDefinition = definition == null;
            if (newDefinition)
            {
                definition = ScriptableObject.CreateInstance<StalkerDefinition>();
                definition.id = StoryMonsterId;
                definition.displayName = "O Abraçador";
                definition.homeLevel = StoryBasementId;
                definition.allowedLevels = new string[] { StoryFactoryId, StoryBasementId };
                definition.follow.enabled = true;
                definition.follow.maxDistance = 40f;
                definition.follow.chance = 1f;
                definition.follow.delay = new Vector2(6f, 10f);
                definition.follow.requireUnseen = true;
                definition.summon.byTime = false;
                definition.summon.byNoise = true;
                definition.summon.noiseRadius = 30f;
                definition.summon.delay = new Vector2(4f, 8f);
                definition.summon.minPlayerDistance = 10f;
                definition.retreat.calmSeconds = 45f;
                definition.retreat.minPlayerDistance = 12f;
                definition.retreat.minLifetime = 60f;
                AssetDatabase.CreateAsset(definition, definitionPath);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                AssetDatabase.SaveAssets();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                definition = AssetDatabase.LoadAssetAtPath<StalkerDefinition>(definitionPath);
                GameObject monster = StoryMonsterObject(definition);
                prefab = PrefabUtility.SaveAsPrefabAsset(monster, prefabPath);
                Object.DestroyImmediate(monster);
                definition = AssetDatabase.LoadAssetAtPath<StalkerDefinition>(definitionPath);
            }
            definition.prefab = prefab;
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Uma pelúcia grande e remendada, feita de formas simples. A origem fica nos pés; +Z é a frente.</summary>
        static GameObject StoryMonsterObject(StalkerDefinition definition)
        {
            Material fur = StoryMat("Pelucia", new Color(0.36f, 0.22f, 0.16f));
            Material belly = StoryMat("Barriga", new Color(0.55f, 0.42f, 0.3f));
            Material button = StoryMat("Botao", new Color(0.03f, 0.03f, 0.03f));
            Material thread = StoryMat("Linha", new Color(0.7f, 0.1f, 0.08f));

            GameObject root = new GameObject("O Abraçador");
            Transform t = root.transform;
            Prim(PrimitiveType.Capsule, "Corpo", new Vector3(0f, 0.95f, 0f), new Vector3(0.85f, 0.75f, 0.7f), fur, t, false);
            Prim(PrimitiveType.Sphere, "Barriga", new Vector3(0f, 0.9f, 0.2f), new Vector3(0.55f, 0.7f, 0.4f), belly, t, false);
            Prim(PrimitiveType.Sphere, "Cabeça", new Vector3(0f, 1.9f, 0f), new Vector3(0.72f, 0.66f, 0.62f), fur, t, false);
            Prim(PrimitiveType.Sphere, "Orelha E", new Vector3(-0.3f, 2.22f, 0f), new Vector3(0.28f, 0.28f, 0.14f), fur, t, false);
            Prim(PrimitiveType.Sphere, "Orelha D", new Vector3(0.3f, 2.22f, 0f), new Vector3(0.28f, 0.28f, 0.14f), fur, t, false);
            Prim(PrimitiveType.Sphere, "Focinho", new Vector3(0f, 1.8f, 0.28f), new Vector3(0.3f, 0.22f, 0.18f), belly, t, false);
            Prim(PrimitiveType.Sphere, "Olho de botão", new Vector3(-0.14f, 1.99f, 0.29f), new Vector3(0.12f, 0.12f, 0.05f), button, t, false);
            GameObject stitchA = Prim(PrimitiveType.Cube, "Olho costurado A", new Vector3(0.14f, 1.99f, 0.3f), new Vector3(0.14f, 0.025f, 0.02f), thread, t, false);
            stitchA.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            GameObject stitchB = Prim(PrimitiveType.Cube, "Olho costurado B", new Vector3(0.14f, 1.99f, 0.3f), new Vector3(0.14f, 0.025f, 0.02f), thread, t, false);
            stitchB.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            GameObject armL = Prim(PrimitiveType.Capsule, "Braço E", new Vector3(-0.58f, 1.05f, 0.05f), new Vector3(0.26f, 0.55f, 0.26f), fur, t, false);
            armL.transform.localRotation = Quaternion.Euler(0f, 0f, -24f);
            GameObject armR = Prim(PrimitiveType.Capsule, "Braço D", new Vector3(0.58f, 1.05f, 0.05f), new Vector3(0.26f, 0.55f, 0.26f), fur, t, false);
            armR.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            Prim(PrimitiveType.Capsule, "Perna E", new Vector3(-0.22f, 0.25f, 0f), new Vector3(0.3f, 0.26f, 0.3f), fur, t, false);
            Prim(PrimitiveType.Capsule, "Perna D", new Vector3(0.22f, 0.25f, 0f), new Vector3(0.3f, 0.26f, 0.3f), fur, t, false);
            Prim(PrimitiveType.Cube, "Remendo", new Vector3(-0.2f, 1.2f, 0.34f), new Vector3(0.18f, 0.18f, 0.03f), thread, t, false);

            GameObject eyes = new GameObject("Olhos");
            eyes.transform.SetParent(t, false);
            eyes.transform.localPosition = new Vector3(0f, 1.95f, 0.36f);

            NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
            agent.height = 2.2f;
            agent.radius = 0.4f;
            agent.baseOffset = 0f;
            Rigidbody body = root.AddComponent<Rigidbody>();       // sem isto a armadilha e os volumes não o percebem
            body.isKinematic = true;
            StalkerSenses senses = root.AddComponent<StalkerSenses>();
            senses.eyes = eyes.transform;
            StalkerBrain brain = root.AddComponent<StalkerBrain>();
            brain.definition = definition;
            brain.showHud = false;
            root.AddComponent<StalkerRouteRunner>();
            root.AddComponent<DeathCauseLabel>().Cause = "O Abraçador não soltou.";

            // zonas de acerto: cabeça, tronco e pernas, com reação e texto flutuante para conferir o dano
            HurtboxOwner owner = root.AddComponent<HurtboxOwner>();
            owner.showFloatingText = true;
            StoryHurtSphere(t, "Hurtbox cabeça", new Vector3(0f, 1.95f, 0f), 0.36f, HitZone.Head, "Cabeça");
            StoryHurtCapsule(t, "Hurtbox tronco", new Vector3(0f, 1.1f, 0f), 0.42f, 1.15f, HitZone.Torso, "Tronco");
            StoryHurtCapsule(t, "Hurtbox pernas", new Vector3(0f, 0.3f, 0f), 0.28f, 0.6f, HitZone.Leg, "Pernas");
            root.AddComponent<HurtboxStalkerReaction>();

            StalkerFinisher finisher = root.AddComponent<StalkerFinisher>();
            StalkerMenu.BuildFinisherCutscene(root, finisher);
            CutsceneSequence sequence = root.GetComponentInChildren<CutsceneSequence>(true);
            if (sequence != null)
            {
                SubtitleStep line = StorySubtitle(sequence, "0 Fala", "O Abraçador", "Fica... só mais um pouquinho...", 2.2f);
                line.transform.SetSiblingIndex(0);
            }
            return root;
        }

        static void StoryHurtSphere(Transform parent, string name, Vector3 local, float radius, HitZone zone, string label)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<SphereCollider>().radius = radius;
            Hurtbox box = go.AddComponent<Hurtbox>();
            box.zone = zone;
            box.label = label;
        }

        static void StoryHurtCapsule(Transform parent, string name, Vector3 local, float radius, float height, HitZone zone, string label)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = height;
            Hurtbox box = go.AddComponent<Hurtbox>();
            box.zone = zone;
            box.label = label;
        }
    }
}
