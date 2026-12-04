using System.Collections.Generic;
using HorrorFPS.ItemsEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Exemplo jogável do comércio, montado na cena aberta:
    ///   - o Catador TROCA garrafas, munição, bandagens e um pé de cabra pelo que ele guarda;
    ///   - a Vendedora VENDE por moedas, vida, sanidade ou "almas" (conversando com ela);
    ///   - mexer na caixa do Catador encarece as trocas; bater em um deles faz ele parar de negociar.
    /// </summary>
    static class ShopSample
    {
        const string Attacked = "me_agrediu";
        const string Snooped = "mexeu_no_armario";
        const string Souls = "almas";

        static string DialogueDir { get { return ProjectPaths.Folder("Generated/Dialogues"); } }

        [MenuItem(HorrorFPSMenu.Demo + "Create Shop Sample (Barter And Vendor)", false, HorrorFPSMenu.DemoOrder + 6)]
        static void Create()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Comércio de exemplo", "Saia do Play antes de criar o exemplo.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Comércio de exemplo",
                    "Vai criar na CENA ABERTA, onde a Scene View está olhando: um Catador (troca), uma Vendedora (compra), a caixa do Catador e uma mesa com coisas para negociar.\n\n" +
                    "Também cria (se não existirem) as duas lojas, uma forma de pagamento, o diálogo, as ações de memória e os itens de exemplo. A cena precisa ter um jogador.",
                    "Criar", "Cancelar"))
                return;

            int created;
            Dictionary<string, ItemData> items = SampleItems.EnsureAll(out created);
            Dictionary<string, ItemData> distractions = DistractionItems.EnsureAll(out created);
            ItemData bottle = distractions[DistractionItems.BottleId];

            bool newCatalog;
            AddMemories(QuestMenu.FindOrCreateCatalog(out newCatalog));
            CounterPayment souls = FindOrBuildPayment();
            ShopData barter = FindOrBuildBarter(items, bottle);
            ShopData vendor = FindOrBuildVendor(items, souls);
            DialogueGraph graph = FindOrBuildDialogue(vendor);
            GameObject root = BuildScene(barter, graph, items, bottle);
            AssetDatabase.SaveAssets();

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            if (HorrorUtil.FindFirst<PlayerContext>() == null)
                Debug.LogWarning("[Shops] Não achei um jogador nesta cena. Se ele não aparece sozinho ao dar Play, abra uma cena que tenha jogador (ex.: uma fase do Full Game Demo) e crie o exemplo nela.", root);
            Debug.Log("[Shops] Exemplo criado: " + AssetDatabase.GetAssetPath(barter) + " e " + AssetDatabase.GetAssetPath(vendor)
                + ". Dê Play, pegue as coisas da mesa, troque com o Catador e converse com a Vendedora (ela dá moedas uma vez). Salve a cena para guardar os objetos.", root);
        }

        // ------------------------------------------------------------------ memória e pagamento

        static void AddMemories(MemoryCatalog catalog)
        {
            Add(catalog, Attacked, "O jogador acertou o NPC.", 3);
            Add(catalog, Snooped, "O jogador mexeu nas coisas de alguém na frente dele.", 1);
            EditorUtility.SetDirty(catalog);
        }

        static void Add(MemoryCatalog catalog, string id, string description, int weight)
        {
            for (int i = 0; i < catalog.Memories.Count; i++)
                if (catalog.Memories[i] != null && catalog.Memories[i].id == id) return;       // o que já existe fica como está
            MemoryEntry e = new MemoryEntry();
            e.id = id;
            e.description = description;
            e.tone = MemoryTone.Bad;
            e.weight = weight;
            catalog.Memories.Add(e);
        }

        static CounterPayment FindOrBuildPayment()
        {
            WizardUtil.EnsureFolder(ShopMenu.ShopFolder);
            string path = ShopMenu.ShopFolder + "/Sample_Almas.asset";
            CounterPayment existing = AssetDatabase.LoadAssetAtPath<CounterPayment>(path);
            if (existing != null) return existing;

            CounterPayment p = ScriptableObject.CreateInstance<CounterPayment>();
            p.DisplayName = "almas";
            p.variable = Souls;
            p.confirmTwice = true;
            AssetDatabase.CreateAsset(p, path);
            return p;
        }

        // ------------------------------------------------------------------ lojas

        static ShopData FindOrBuildBarter(Dictionary<string, ItemData> items, ItemData bottle)
        {
            string path = ShopMenu.ShopFolder + "/Sample_Catador.asset";
            ShopData existing = AssetDatabase.LoadAssetAtPath<ShopData>(path);
            if (existing != null) return existing;

            ShopData s = ScriptableObject.CreateInstance<ShopData>();
            s.id = "catador_exemplo";
            s.merchantName = "Catador";
            s.mode = ShopMode.Barter;
            s.greeting = "Não quero dinheiro. Quero coisas.";

            ShopAttitude angry = Attitude("Agredido", Attacked, "Depois do que você fez? Some daqui.");
            angry.refuse = true;
            s.attitudes.Add(angry);
            ShopAttitude wary = Attitude("Desconfiado", Snooped, "Vi você na minha caixa. Agora sai mais caro.");
            wary.priceChange = 50;
            s.attitudes.Add(wary);

            s.offers.Add(Barter("pilhas", "", Stack(items["pilhas"], 4), Stack(bottle, 2), 0));
            s.offers.Add(Barter("calmantes", "", Stack(items["calmante"], 2), Stack(items["municao"], 6), 0));
            s.offers.Add(Barter("faca", "", Stack(items["faca"], 1), Stack(items["bandagem"], 2), 1));
            s.offers.Add(Barter("chave", "", Stack(items["chave_ferro"], 1), Stack(items["pe_de_cabra"], 1), 1));

            // um ganho que não é item: soma num contador, que a Vendedora aceita como pagamento
            ShopOffer statue = new ShopOffer();
            statue.id = "estatueta";
            statue.title = "Almas pela estatueta";
            statue.description = "Ele paga com duas almas. Só a Vendedora sabe o que fazer com elas.";
            statue.wants.Add(Stack(items["estatueta"], 1));
            statue.extras.label = "2 almas";
            Reward counter = new Reward();
            counter.kind = RewardKind.AddCounter;
            counter.key = Souls;
            counter.amount = 2;
            statue.extras.rewards.Add(counter);
            s.offers.Add(statue);

            AssetDatabase.CreateAsset(s, path);
            return s;
        }

        static ShopData FindOrBuildVendor(Dictionary<string, ItemData> items, ShopPayment souls)
        {
            string path = ShopMenu.ShopFolder + "/Sample_Vendedora.asset";
            ShopData existing = AssetDatabase.LoadAssetAtPath<ShopData>(path);
            if (existing != null) return existing;

            ShopData s = ScriptableObject.CreateInstance<ShopData>();
            s.id = "vendedora_exemplo";
            s.merchantName = "Vendedora";
            s.mode = ShopMode.Buy;
            s.greeting = "Aceito moedas. E outras coisas.";
            s.minHealthLeft = 15;
            s.minSanityLeft = 20;

            ShopAttitude angry = Attitude("Agredida", Attacked, "Você me bateu. Não vendo nada para você.");
            angry.refuse = true;
            s.attitudes.Add(angry);

            s.offers.Add(Sale("bandagens", Stack(items["bandagem"], 2), Price(PriceKind.Coins, 10, null), 0));
            s.offers.Add(Sale("kit", Stack(items["kit_medico"], 1), Price(PriceKind.Coins, 25, null), 2));
            s.offers.Add(Sale("municao", Stack(items["municao"], 6), Price(PriceKind.Coins, 15, null), 0));
            s.offers.Add(Sale("calmantes", Stack(items["calmante"], 2), Price(PriceKind.Health, 20, null), 0));
            s.offers.Add(Sale("pilhas", Stack(items["pilhas"], 8), Price(PriceKind.Sanity, 15, null), 0));
            s.offers.Add(Sale("ursinho", Stack(items["ursinho"], 1), Price(PriceKind.Custom, 2, souls), 1));

            AssetDatabase.CreateAsset(s, path);
            return s;
        }

        static ShopAttitude Attitude(string label, string deed, string line)
        {
            ShopAttitude a = new ShopAttitude();
            a.label = label;
            a.line = line;
            DialogueCondition c = new DialogueCondition();
            c.kind = DialogueConditionKind.Remembers;
            c.key = deed;
            a.conditions.Add(c);
            return a;
        }

        static ShopStack Stack(ItemData item, int count) { return new ShopStack(item, count); }

        static ShopOffer Barter(string id, string title, ShopStack gives, ShopStack wants, int stock)
        {
            ShopOffer o = new ShopOffer();
            o.id = id;
            o.title = title;
            o.gives.Add(gives);
            o.wants.Add(wants);
            o.stock = stock;
            return o;
        }

        static ShopOffer Sale(string id, ShopStack gives, ShopPrice price, int stock)
        {
            ShopOffer o = new ShopOffer();
            o.id = id;
            o.gives.Add(gives);
            o.price.Add(price);
            o.stock = stock;
            return o;
        }

        static ShopPrice Price(PriceKind kind, int amount, ShopPayment payment)
        {
            ShopPrice p = new ShopPrice();
            p.kind = kind;
            p.amount = amount;
            p.payment = payment;
            return p;
        }

        // ------------------------------------------------------------------ diálogo da vendedora

        static DialogueGraph FindOrBuildDialogue(ShopData vendor)
        {
            WizardUtil.EnsureFolder(DialogueDir);
            string path = DialogueDir + "/Sample_Vendedora.asset";
            DialogueGraph existing = AssetDatabase.LoadAssetAtPath<DialogueGraph>(path);
            if (existing != null) return existing;

            DialogueGraph g = ScriptableObject.CreateInstance<DialogueGraph>();
            g.id = "vendedora_exemplo";
            g.title = "Vendedora (comércio de exemplo)";
            g.presentation = DialoguePresentation.Full;
            AssetDatabase.CreateAsset(g, path);

            DialogueNode start = Line(g, "O que vai ser hoje?", "Início");       // o primeiro nó criado é o inicial
            DialogueNode gift = Line(g, "Cinquenta moedas. Não conte para ninguém.", "Presente");
            DialogueNode end = g.AddNode(DialogueNodeKind.End, Vector2.zero);
            end.label = "Fim";

            DialogueChoice buy = g.AddChoice(start, "Quero ver o que você tem.", end);
            DialogueAction open = new DialogueAction();
            open.kind = DialogueActionKind.OpenShop;
            open.shop = vendor;
            buy.actions.Add(open);

            DialogueChoice ask = g.AddChoice(start, "Tem alguma coisa para um viajante?", gift);
            ask.once = true;
            DialogueAction coins = new DialogueAction();
            coins.kind = DialogueActionKind.Coins;
            coins.number = 50f;
            ask.actions.Add(coins);

            g.AddChoice(start, "Nada, obrigado.", end);
            start.next = end.id;
            gift.next = start.id;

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

        // ------------------------------------------------------------------ cena

        static GameObject BuildScene(ShopData barter, DialogueGraph graph, Dictionary<string, ItemData> items, ItemData bottle)
        {
            SceneView view = SceneView.lastActiveSceneView;
            Vector3 spot = view != null ? view.pivot : Vector3.zero;
            RaycastHit hit;
            if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out hit, 30f)) spot = hit.point;
            else spot.y = 0f;
            // os dois olham na direção de quem está olhando a Scene View
            Quaternion facing = Quaternion.Euler(0f, view != null ? view.rotation.eulerAngles.y + 180f : 180f, 0f);

            GameObject root = new GameObject("Exemplo - Comércio");
            root.transform.SetPositionAndRotation(spot, facing);

            Material coat = WizardUtil.Mat("ShopSample_Catador", new Color(0.45f, 0.38f, 0.26f));
            Material dress = WizardUtil.Mat("ShopSample_Vendedora", new Color(0.45f, 0.2f, 0.28f));
            Material wood = WizardUtil.Mat("ShopSample_Madeira", new Color(0.36f, 0.25f, 0.16f));

            GameObject scavenger = Npc(root.transform, "Catador", "catador", new Vector3(1.8f, 0f, 0f), coat, wood);
            ShopInteractable trade = scavenger.AddComponent<ShopInteractable>();
            trade.Shop = barter;

            GameObject vendor = Npc(root.transform, "Vendedora", "vendedora", new Vector3(-1.8f, 0f, 0f), dress, wood);
            DialogueInteractable talk = vendor.AddComponent<DialogueInteractable>();
            talk.dlgActor = vendor.GetComponent<DialogueActor>();
            DialogueInteractable.Entry entry = new DialogueInteractable.Entry();
            entry.graph = graph;
            talk.dlgEntries.Add(entry);

            // a caixa do Catador, à vista dele: revirar é uma ação que ele lembra
            GameObject box = WizardUtil.Prim(root.transform, PrimitiveType.Cube, "Caixa do Catador", new Vector3(3.2f, 0.3f, 1.1f), new Vector3(0.7f, 0.6f, 0.5f), wood);
            UnityEventInteractable rummage = box.AddComponent<UnityEventInteractable>();
            SerializedObject so = new SerializedObject(rummage);
            Set(so, "verb", "Revirar");
            Set(so, "objectName", "Caixa");
            so.ApplyModifiedPropertiesWithoutUndo();
            MemoryReporter reporter = box.AddComponent<MemoryReporter>();
            reporter.DeedId = Snooped;
            UnityEventTools.AddVoidPersistentListener(rummage.onInteract, reporter.Report);

            // o que dá para negociar
            WizardUtil.Prim(root.transform, PrimitiveType.Cube, "Mesa", new Vector3(0f, 0.35f, 1.5f), new Vector3(2.2f, 0.7f, 0.6f), wood);
            Pickup(root.transform, bottle, 4, new Vector3(-0.85f, 0.82f, 1.5f), new Vector3(0.1f, 0.24f, 0.1f));
            Pickup(root.transform, items["municao"], 18, new Vector3(-0.45f, 0.76f, 1.5f), new Vector3(0.2f, 0.12f, 0.16f));
            Pickup(root.transform, items["bandagem"], 2, new Vector3(-0.05f, 0.76f, 1.5f), new Vector3(0.24f, 0.12f, 0.18f));
            Pickup(root.transform, items["estatueta"], 1, new Vector3(0.35f, 0.82f, 1.5f), new Vector3(0.12f, 0.24f, 0.12f));
            Pickup(root.transform, items["pe_de_cabra"], 1, new Vector3(0.8f, 0.74f, 1.5f), new Vector3(0.07f, 0.06f, 0.5f));

            Undo.RegisterCreatedObjectUndo(root, "Create Shop Sample");
            return root;
        }

        static GameObject Npc(Transform parent, string name, string actorId, Vector3 localPosition, Material body, Material mark)
        {
            GameObject npc = new GameObject(name);
            npc.transform.SetParent(parent, false);
            npc.transform.localPosition = localPosition;
            WizardUtil.Prim(npc.transform, PrimitiveType.Capsule, "Corpo", new Vector3(0f, 1f, 0f), new Vector3(0.7f, 1f, 0.7f), body);
            WizardUtil.Prim(npc.transform, PrimitiveType.Cube, "Frente", new Vector3(0f, 1.55f, 0.34f), new Vector3(0.28f, 0.08f, 0.06f), mark, false);
            DialogueActor actor = npc.AddComponent<DialogueActor>();
            actor.actorId = actorId;
            actor.displayName = name;
            npc.AddComponent<NpcWitness>();         // lembra de quem o acerta e do que vê
            return npc;
        }

        static void Set(SerializedObject so, string field, string value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p != null) p.stringValue = value;
        }

        static void Pickup(Transform parent, ItemData item, int amount, Vector3 localPosition, Vector3 size)
        {
            Material material = WizardUtil.Mat("ShopSample_" + item.Id, item.color);
            GameObject go = WizardUtil.Prim(parent, PrimitiveType.Cube, item.DisplayNameBase, localPosition, size, material);
            WorldItem world = go.AddComponent<WorldItem>();
            SerializedObject so = new SerializedObject(world);
            SerializedProperty data = so.FindProperty("data");
            if (data != null) data.objectReferenceValue = item;
            SerializedProperty count = so.FindProperty("amount");
            if (count != null) count.intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
            SaveableEntity entity = go.AddComponent<SaveableEntity>();
            entity.AssignNewId();       // pego uma vez, continua pego no save
        }
    }
}
