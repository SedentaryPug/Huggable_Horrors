using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HorrorFPS.EditorTools
{
    /// <summary>
    /// Demo com história (mesma classe): a fábrica, em quatro áreas — guarita (z de -22 a -8), enfermaria (oeste, -8 a 6),
    /// mercado (leste, -8 a 6) e ala das portas (norte, 6 a 22) — mais o escritório, carregado por streaming pela parede leste.
    /// </summary>
    public static partial class HorrorFPSSetup
    {
        const float StoryHeight = 4f;

        static bool BuildStoryFactory()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StoryContent content = BuildStoryContent();
            EditorSceneManager.SaveScene(scene, StoryFactoryScenePath);      // salva antes: o NavMesh é guardado ao lado da cena
            SetupAtmosphere(0.028f);

            Material floor = StoryMat("Piso", new Color(0.19f, 0.18f, 0.19f));
            Material wall = StoryMat("Parede", new Color(0.36f, 0.31f, 0.29f));
            Material ceiling = StoryMat("Teto", new Color(0.12f, 0.11f, 0.11f));
            Material wood = StoryMat("Madeira", new Color(0.36f, 0.24f, 0.14f));
            Material metal = StoryMat("Metal", new Color(0.44f, 0.46f, 0.5f));
            Material red = StoryMat("Vermelho", new Color(0.52f, 0.12f, 0.1f));
            Material gold = StoryMat("Dourado", new Color(0.82f, 0.66f, 0.22f));
            Material cloth = StoryMat("Tecido", new Color(0.72f, 0.75f, 0.74f));

            GameObject environment = new GameObject("Ambiente");
            Transform env = environment.transform;
            StoryFactoryShell(env, floor, wall, ceiling);
            StoryFactoryFurniture(env, wood, metal, cloth);
            bool baked = StoryBake(environment, Root + "/Scenes/Demo_Fabrica_NavMesh.asset");

            Light[] introLights = StoryGuardRoom(content, wood, metal, red, gold);
            StoryInfirmary(content, wood, metal, cloth, gold);
            StoryMarket(content, wood, metal, red, cloth);
            StoryDoorWing(content, wood, metal, red, gold);
            StoryFactoryMonsterPoints();
            StoryFactoryAudio();
            StoryIntro(introLights);

            MakeSpawnGroup(SpawnPoint.DefaultId, new Vector3(0f, 0.05f, -19f), 0f, 4);
            MakeSpawnGroup("ala", new Vector3(0f, 0.05f, 9f), 0f, 4);
            MakeSpawnGroup("do_porao", new Vector3(13.4f, 0.05f, 9.2f), 270f, 4);

            // o escritório (cena à parte) carrega quando alguém chega perto da abertura leste; o volume cobre a sala inteira
            BoxCollider stream = MakeTriggerBox("Streaming do escritório", new Vector3(19.5f, 1.5f, 14f), new Vector3(15f, 3f, 11f));
            new Props(stream.gameObject.AddComponent<SceneStreamer>()).Str("sceneName", StoryOfficeScene).Float("unloadDelay", 3f).Apply();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, StoryFactoryScenePath);
            return baked;
        }

        static void StoryFactoryShell(Transform env, Material floor, Material wall, Material ceiling)
        {
            StoryFloorAndCeiling(env, -16.15f, 16.15f, -22.15f, 22.15f, StoryHeight, floor, ceiling);

            // paredes de fora (a leste tem a abertura do escritório)
            StoryWall(env, true, -22f, -16.15f, 16.15f, StoryHeight, wall);
            StoryWall(env, true, 22f, -16.15f, 16.15f, StoryHeight, wall);
            StoryWall(env, false, -16f, -22f, 22f, StoryHeight, wall);
            StoryWall(env, false, 16f, -22f, 22f, StoryHeight, wall, StoryGap(13.7f, 2.4f, 2.6f));

            // guarita | enfermaria e mercado: duas portas e uma passagem baixa (agachado)
            StoryWall(env, true, -8f, -16f, 16f, StoryHeight, wall, StoryGap(-8f, 1.4f, 2.2f), StoryGap(-3.5f, 1.2f, 1.35f), StoryGap(8f, 1.4f, 2.2f));
            // enfermaria | mercado: um arco
            StoryWall(env, false, 0f, -8f, 6f, StoryHeight, wall, StoryGap(-1f, 3f, 2.6f));
            // ala das portas: a porta da ala (chave da Lúcia) e o portão de serviço (atalho, abre pelo norte)
            StoryWall(env, true, 6f, -16f, 16f, StoryHeight, wall, StoryGap(-8f, 1.4f, 2.2f), StoryGap(8f, 1.4f, 2.6f));
            // depósito (noroeste) e almoxarifado com grade (nordeste)
            StoryWall(env, false, -8f, 12f, 22f, StoryHeight, wall, StoryGap(14.5f, 1.4f, 2.2f));
            StoryWall(env, true, 12f, -16f, -8f, StoryHeight, wall);
            StoryWall(env, false, 8f, 16f, 22f, StoryHeight, wall, StoryGap(19f, 1.4f, 2.2f));
            StoryWall(env, true, 16f, 8f, 16f, StoryHeight, wall);
        }

        /// <summary>Móveis grandes: entram no NavMesh, então o monstro desvia deles.</summary>
        static void StoryFactoryFurniture(Transform env, Material wood, Material metal, Material cloth)
        {
            // guarita: mesa da lanterna, mesa do vigia, mezanino e a plataforma depois do salto
            StoryTable(env, "Mesa de entrada", new Vector3(-5f, 0f, -18f), 2f, 0.9f, 0.9f, wood);
            StoryTable(env, "Mesa do vigia", new Vector3(-11f, 0f, -18f), 1.8f, 0.9f, 0.9f, wood);
            StoryBox(env, "Mezanino", new Vector3(13.4f, 0.8f, -19.4f), new Vector3(4.9f, 1.6f, 5f), metal);
            StoryBox(env, "Plataforma do salto", new Vector3(13.4f, 0.8f, -14f), new Vector3(4.9f, 1.6f, 2f), metal);

            // enfermaria: maca, mesinha e a mesa da caixinha de música
            StoryBox(env, "Maca", new Vector3(-6f, 0.3f, 4f), new Vector3(2f, 0.6f, 1f), cloth);
            StoryTable(env, "Mesinha da enfermaria", new Vector3(-10f, 0f, 4.8f), 1.2f, 0.7f, 0.8f, wood);
            StoryTable(env, "Mesa da caixinha", new Vector3(-3f, 0f, 5.4f), 0.9f, 0.6f, 0.9f, wood);

            // mercado: banca e prateleira de vidros
            StoryTable(env, "Banca", new Vector3(7.5f, 0f, -3.5f), 2.4f, 0.9f, 0.9f, wood);
            StoryTable(env, "Prateleira de frascos", new Vector3(15.4f, 0f, -1f), 0.7f, 2f, 0.9f, wood);

            // depósito e almoxarifado
            StoryTable(env, "Bancada do depósito", new Vector3(-15.2f, 0f, 17.6f), 1f, 4f, 0.8f, wood);
            StoryBox(env, "Estante do corredor 1", new Vector3(-3f, 1.1f, 15f), new Vector3(0.6f, 2.2f, 4f), wood);
            StoryBox(env, "Estante do corredor 2", new Vector3(3f, 1.1f, 15f), new Vector3(0.6f, 2.2f, 4f), wood);
        }

        // ------------------------------------------------------------------ guarita

        static Light[] StoryGuardRoom(StoryContent content, Material wood, Material metal, Material red, Material gold)
        {
            // luzes: uma falha com o medo e a sanidade e tem interruptor; a zona de visibilidade segue a que apaga
            SwitchableLights lamp = AddFailingLamp("Lamp guarita", new Vector3(-9f, 3.6f, -15f), new Color(1f, 0.74f, 0.5f), 11f, 1.35f,
                string.Empty, string.Empty, 0.6f, true, 0f, 6f, 16f, 0.35f);
            AddSaveable(lamp.gameObject, false);
            GameObject lightSwitch = StorySolid("Interruptor da guarita", new Vector3(-2f, 1.4f, -21.8f), new Vector3(0.2f, 0.3f, 0.08f), metal);
            new Props(lightSwitch.AddComponent<LightSwitch>()).Refs("targets", lamp).Str("objectName", "a luz da guarita").Apply();
            AddVisibilityZone("Visibilidade da guarita", new Vector3(-9f, 1.5f, -15f), new Vector3(12f, 3f, 12f), VisibilityZone.Preset.Lit, lamp);
            AddVisibilityZone("Canto escuro da guarita", new Vector3(5f, 1.5f, -20f), new Vector3(7f, 3f, 4f), VisibilityZone.Preset.Darkness, null);
            Light second = MakeLight("Lamp entrada", new Vector3(3f, 3.6f, -14f), new Color(0.65f, 0.75f, 1f), 11f, 1.1f);

            StoryPickup(content.Item("lanterna"), 1, new Vector3(-5.4f, 0.9f, -18f), 20f, VarFlashlight);
            StoryPickup(content.Item("pilhas"), 4, new Vector3(-4.6f, 0.9f, -18f), 0f, string.Empty);

            // mesa do vigia: o caderno dele e o rádio
            StoryNote("Caderno do vigia", "demo_nota_vigia", new Vector3(-11.5f, 0.9f, -17.95f), 15f);
            GameObject radio = StorySolid("Rádio da guarita", new Vector3(-10.5f, 1.05f, -18f), new Vector3(0.5f, 0.3f, 0.2f), metal);
            RadioSet set = radio.AddComponent<RadioSet>();
            SerializedObject so = new SerializedObject(set);
            SerializedProperty list = so.FindProperty("transmissions");
            list.arraySize = 3;
            SetTransmission(list.GetArrayElementAtIndex(0), "demo_radio_chegada", "Rádio",
                "...aqui é a Lúcia. Estou na enfermaria, pela porta da esquerda. Tragam a lanterna e não corram.", string.Empty);
            SetTransmission(list.GetArrayElementAtIndex(1), "demo_radio_ala", "Rádio",
                "A ala das portas está aberta? O porão precisa de um fusível. O Catador tem um, mas ele não aceita dinheiro.", VarWingKey);
            SetTransmission(list.GetArrayElementAtIndex(2), "demo_radio_fuga", "Rádio",
                "Vocês estão com o ursinho! O portão principal, aí na guarita. CORRAM.", VarTeddy);
            so.ApplyModifiedPropertiesWithoutUndo();
            AddSaveable(radio, false);

            // gaveta do vigia (uma das duas bandagens da missão) e o armário que abre na tela de inventário
            StoryCabinet("Gaveta do vigia", new Vector3(-15.45f, 0f, -14f), 90f, new Vector3(0.8f, 1f, 0.6f), wood, metal, "bandagem:1", "garrafa:1");
            StoryContainer("Armário da guarita", new Vector3(-15.5f, 1f, -11f), new Vector3(0.6f, 2f, 1.2f), metal, 4, 3,
                new ItemData[] { content.Item("calmante"), content.Item("pilhas") }, new int[] { 2, 4 });

            AddSaveable(MakeDraggable("Caixa da guarita", PrimitiveType.Cube, new Vector3(6f, 0.4f, -17f), new Vector3(0.8f, 0.8f, 0.8f), 8f, 0, wood), true);
            StoryBottle(new Vector3(-4.15f, 0.9f, -17.7f), StoryMat("Vidro", new Color(0.35f, 0.6f, 0.45f)));

            // escada, mezanino (a estatueta que o Catador troca por botões) e o salto até a plataforma
            MakeLadder("Escada do mezanino", new Vector3(10.9f, 0f, -19.5f), -90f, LadderMode.Fixed, new Vector2(0.8f, 1.9f), false, metal);
            StoryPickup(content.Item("estatueta"), 1, new Vector3(14.6f, 1.6f, -21f), 30f, string.Empty);
            StoryPickup(content.Item("pilhas"), 4, new Vector3(14f, 1.6f, -14f), 0f, string.Empty);

            // quatro pisos para ouvir (e comparar) os passos
            StoryFloorPatch("Piso de metal", new Vector3(5f, 0f, -11.5f), new Vector2(3f, 3f), NoiseSurface.Preset.Metal, metal);
            StoryFloorPatch("Piso de madeira", new Vector3(-3.6f, 0f, -12f), new Vector2(3f, 3f), NoiseSurface.Preset.Wood, wood);
            StoryFloorPatch("Tapete", new Vector3(0f, 0f, -16.5f), new Vector2(2.4f, 4f), NoiseSurface.Preset.Carpet, red);
            StoryFloorPatch("Poça", new Vector3(-11f, 0f, -10.5f), new Vector2(3f, 2.4f), NoiseSurface.Preset.Water,
                StoryMat("Agua", new Color(0.12f, 0.22f, 0.3f)));

            StoryRecorder(new Vector3(4f, 0f, -21.4f), metal);

            // portas para a enfermaria (esquerda) e o mercado (direita)
            StoryDoor("Porta da enfermaria", new Vector3(-8.7f, 0f, -8f), 0f, 1.4f, false, string.Empty, "a porta da enfermaria", wood);
            StoryDoor("Porta do mercado", new Vector3(7.3f, 0f, -8f), 0f, 1.4f, false, string.Empty, "a porta do mercado", wood);

            StoryLevelDoor("Portão principal", new Vector3(0f, 1.4f, -21.75f), new Vector3(2.6f, 2.8f, 0.2f), red,
                StoryYardId, SpawnPoint.DefaultId, VarTeddy, "O portão não abre. A voz no rádio pediu o ursinho.", "Sair", "pelo portão principal");
            MakeLight("Luz do portão", new Vector3(0f, 3.2f, -20.8f), new Color(0.9f, 0.15f, 0.1f), 4f, 1f);

            StoryTutorial("move", new Vector3(0f, 1f, -19f), new Vector3(5f, 2f, 2f));
            StoryTutorial("interact", new Vector3(-5f, 1f, -16.8f), new Vector3(2.6f, 2f, 1.4f));
            StoryTutorial("hotbar", new Vector3(-5f, 1f, -15.4f), new Vector3(2.6f, 2f, 1.2f));
            StoryTutorial("journal", new Vector3(-11f, 1f, -16.8f), new Vector3(2.4f, 2f, 1.4f));
            StoryTutorial("inventory", new Vector3(-14f, 1f, -12.5f), new Vector3(2f, 2f, 4f));
            StoryTutorial("grab", new Vector3(6f, 1f, -15.8f), new Vector3(2f, 2f, 1.4f));
            StoryTutorial("sprint", new Vector3(3f, 1f, -13.6f), new Vector3(3f, 2f, 1.2f));
            StoryTutorial("noise", new Vector3(0f, 1f, -12f), new Vector3(3f, 2f, 2f));
            StoryTutorial("crouch", new Vector3(-3.5f, 1f, -9.2f), new Vector3(2.4f, 2f, 1.6f));
            StoryTutorial("flashlight", new Vector3(-8f, 1f, -9.4f), new Vector3(2.4f, 2f, 1.6f));
            StoryTutorial("ladder", new Vector3(9.8f, 1f, -19.5f), new Vector3(1.8f, 2f, 2f));
            StoryTutorial("jump", new Vector3(13.4f, 2.6f, -18f), new Vector3(4f, 2f, 1.6f));
            StoryTutorial("objectives", new Vector3(-1.6f, 1f, -17.6f), new Vector3(1.6f, 2f, 1.6f));

            return new Light[] { lamp.GetComponent<Light>(), second };
        }

        static void StoryFloorPatch(string name, Vector3 floor, Vector2 size, NoiseSurface.Preset preset, Material mat)
        {
            StoryDecor(null, PrimitiveType.Cube, name + " (visual)", floor + new Vector3(0f, 0.006f, 0f), new Vector3(size.x, 0.012f, size.y), mat);
            AddNoiseSurface(name, floor + new Vector3(0f, 0.1f, 0f), new Vector3(size.x, 0.25f, size.y), preset);
        }

        // ------------------------------------------------------------------ enfermaria

        static void StoryInfirmary(StoryContent content, Material wood, Material metal, Material cloth, Material gold)
        {
            MakeLight("Lamp enfermaria", new Vector3(-9f, 3.6f, 0f), new Color(0.7f, 0.85f, 1f), 12f, 1.25f);
            MakeLight("Lamp da maca", new Vector3(-4f, 2.8f, 4f), new Color(1f, 0.7f, 0.5f), 5f, 0.8f);

            // Dona Lúcia: diálogo com ramificações, missão e memória
            GameObject nurse = StoryNpc("Dona Lúcia", StoryNurse, new Vector3(-11f, 0f, 2f), 205f, cloth, StoryMat("Cruz", new Color(0.75f, 0.1f, 0.1f)));
            StoryTalk(nurse, content.Nurse);

            // o armário dela, à vista: abrir é uma ação que ela lembra
            Drawer cabinet = StoryCabinet("Armário da Lúcia", new Vector3(-15.55f, 0f, 0f), 90f, new Vector3(0.9f, 1.6f, 0.5f), wood, cloth, "bandagem:1", "calmante:1");
            MemoryReporter reporter = cabinet.gameObject.AddComponent<MemoryReporter>();
            reporter.DeedId = StorySnooped;
            OpenablePart door = cabinet.GetComponentInChildren<OpenablePart>();
            StoryWire(door, "onOpened", reporter.Report);

            StoryPickup(content.Item("bandagem"), 1, new Vector3(-6f, 0.6f, 4f), 40f, string.Empty);
            StoryNote("Prontuário", "demo_prontuario", new Vector3(-10.25f, 0.8f, 4.8f), -10f);
            StoryPickup(content.Item("calmante"), 1, new Vector3(-9.7f, 0.8f, 4.8f), 0f, string.Empty);

            StoryMusicBox(new Vector3(-3f, 0.9f, 5.4f), wood, gold);

            // a fotografia: examinar custa sanidade
            GameObject photo = StorySolid("Fotografia", new Vector3(-15.8f, 1.6f, 4f), new Vector3(0.06f, 0.6f, 0.9f), wood);
            StoryDecor(null, PrimitiveType.Cube, "Foto (papel)", new Vector3(-15.76f, 1.6f, 4f), new Vector3(0.02f, 0.5f, 0.78f), StoryMat("Foto", new Color(0.6f, 0.55f, 0.45f)));
            StoryExaminable(photo, "Examinar", "a fotografia",
                "A turma do turno da noite, todos abraçados. O último abraço é grande demais para ser de gente.", "demo_foto", 8f);

            StoryLocker("Armário da enfermaria", new Vector3(-15.4f, 0f, -5.5f), 90f, metal);
            StoryTutorial("hide", new Vector3(-13.8f, 1f, -5.5f), new Vector3(2f, 2f, 2f));
        }

        /// <summary>A caixinha de música: o código do depósito está gravado no fundo (vire-a na inspeção).</summary>
        static void StoryMusicBox(Vector3 surface, Material wood, Material gold)
        {
            GameObject box = new GameObject("Caixinha de música");
            box.transform.position = surface + new Vector3(0f, 0.09f, 0f);
            Prim(PrimitiveType.Cube, "Caixa", Vector3.zero, new Vector3(0.3f, 0.18f, 0.22f), wood, box.transform, false);
            Prim(PrimitiveType.Cube, "Tampa", new Vector3(0f, 0.1f, 0f), new Vector3(0.32f, 0.025f, 0.24f), gold, box.transform, false);
            Prim(PrimitiveType.Cube, "Manivela", new Vector3(0.175f, 0f, 0f), new Vector3(0.05f, 0.025f, 0.025f), gold, box.transform, false);
            Prim(PrimitiveType.Cube, "Gravação", new Vector3(0f, -0.092f, 0f), new Vector3(0.18f, 0.004f, 0.08f), gold, box.transform, false);
            BoxCollider collider = box.AddComponent<BoxCollider>();
            collider.size = new Vector3(0.34f, 0.22f, 0.26f);
            new Props(box.AddComponent<InspectableObject>()).Str("title", "Caixinha de música")
                .Str("description", "Uma caixinha de lata. Pesa mais embaixo do que em cima.").Str("saveId", "demo_caixinha")
                .Str("objectName", "a caixinha de música").Apply();

            GameObject spot = new GameObject("Ponto: fundo");
            spot.transform.SetParent(box.transform, false);
            spot.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            spot.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            SphereCollider sphere = spot.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.05f;
            SceneHotspot hotspot = spot.AddComponent<SceneHotspot>();
            hotspot.label = "Ler o fundo";
            hotspot.message = "Gravado a canivete: 0412.";
            hotspot.setVariable = "demo_viu_codigo";
        }

        // ------------------------------------------------------------------ mercado

        static void StoryMarket(StoryContent content, Material wood, Material metal, Material red, Material cloth)
        {
            MakeLight("Lamp mercado", new Vector3(8f, 3.6f, -1f), new Color(1f, 0.72f, 0.45f), 13f, 1.35f);
            SwitchableLights stall = AddFailingLamp("Lamp da banca", new Vector3(12f, 3.2f, 3f), new Color(1f, 0.55f, 0.7f), 7f, 1.1f,
                string.Empty, string.Empty, 0.7f, true, 0f, 3f, 9f, 0.5f);
            AddSaveable(stall.gameObject, false);

            // o Catador: loja de troca (inventário dos dois lados, bandeja e botão de efetivar)
            GameObject trader = StoryNpc("Catador", "demo_catador", new Vector3(12f, 0f, -5f), 288f,
                StoryMat("Catador", new Color(0.3f, 0.34f, 0.2f)), wood);
            ShopInteractable trade = trader.AddComponent<ShopInteractable>();
            trade.Shop = content.Barter;
            new Props(trader.GetComponent<NpcWitness>()).Str("hitDeed", StoryHitTrader).Apply();     // bater nele: recusa por 2 minutos

            // a caixa dele: revirar é uma ação que ele lembra (e cobra mais caro)
            GameObject crate = StorySolid("Caixa do Catador", new Vector3(10.2f, 0.3f, -6.6f), new Vector3(0.8f, 0.6f, 0.6f), wood);
            UnityEventInteractable rummage = crate.AddComponent<UnityEventInteractable>();
            new Props(rummage).Str("verb", "Revirar").Str("objectName", "a caixa do Catador").Apply();
            MemoryReporter reporter = crate.AddComponent<MemoryReporter>();
            reporter.DeedId = StorySnooped;
            UnityEventTools.AddVoidPersistentListener(rummage.onInteract, reporter.Report);

            // a Vendedora: conversa, dá moedas uma vez e abre a loja de compra
            GameObject vendor = StoryNpc("Vendedora", "demo_vendedora", new Vector3(12f, 0f, 3f), 252f,
                StoryMat("Vendedora", new Color(0.5f, 0.2f, 0.45f)), cloth);
            StoryTalk(vendor, content.Vendor);

            // o que há na banca: garrafas e munição para trocar, e o pé de cabra
            StoryPickup(content.Item("garrafa"), 4, new Vector3(6.7f, 0.9f, -3.5f), 0f, string.Empty);
            StoryPickup(content.Item("municao"), 18, new Vector3(7.5f, 0.9f, -3.5f), 25f, string.Empty);
            StoryPickup(content.Item("pe_de_cabra"), 1, new Vector3(8.35f, 0.9f, -3.5f), 90f, string.Empty);

            StoryDummy(new Vector3(4f, 0f, 4f), cloth, red);

            Material glass = StoryMat("Vidro", new Color(0.35f, 0.6f, 0.45f));
            StoryBottle(new Vector3(15.4f, 0.9f, -1.6f), glass);
            StoryBottle(new Vector3(15.4f, 0.9f, -1f), glass);
            StoryBottle(new Vector3(15.4f, 0.9f, -0.4f), glass);

            StoryTutorial("melee", new Vector3(4f, 1f, 2.4f), new Vector3(3f, 2f, 1.4f));
            StoryTutorial("throwable", new Vector3(7.5f, 1f, -4.9f), new Vector3(3f, 2f, 1.4f));
            StoryTutorial("plush", new Vector3(10f, 1f, 3.4f), new Vector3(1.6f, 2f, 2f));
        }

        // ------------------------------------------------------------------ ala das portas

        static void StoryDoorWing(StoryContent content, Material wood, Material metal, Material red, Material gold)
        {
            MakeLight("Lamp ala oeste", new Vector3(-5f, 3.6f, 10f), new Color(0.65f, 0.75f, 1f), 11f, 1.15f);
            MakeLight("Lamp ala leste", new Vector3(9f, 3.6f, 11f), new Color(1f, 0.68f, 0.45f), 11f, 1.1f);
            MakeLight("Lamp ala fundo", new Vector3(0f, 3.6f, 19f), new Color(1f, 0.6f, 0.4f), 10f, 1f);
            MakeLight("Lamp depósito", new Vector3(-12f, 3.6f, 17f), new Color(1f, 0.8f, 0.55f), 9f, 1.2f);
            MakeLight("Lamp almoxarifado", new Vector3(12f, 3.6f, 19f), new Color(0.6f, 1f, 0.75f), 8f, 1f);

            // porta trancada pela chave da missão e o atalho que só abre pelo lado de dentro (e fica aberto no save)
            StoryDoor("Porta da ala", new Vector3(-8.7f, 0f, 6f), 0f, 1.4f, true, VarWingKey, "a porta da ala", red);
            Shortcut gate = MakeShortcutGate("Portão de serviço", new Vector3(8f, 0f, 6f), Quaternion.identity, 1.38f, 2.6f, metal,
                Shortcut.Side.Front, "o portão de serviço");
            // o NavMesh foi gerado sem a folha: este bloqueio segura o monstro enquanto o atalho está fechado
            GameObject block = new GameObject("Bloqueio do NavMesh");
            block.transform.SetParent(gate.transform, false);
            block.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            NavMeshObstacle obstacle = block.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(1.4f, 2.6f, 0.5f);
            obstacle.carving = true;
            new Props(gate).Str("setVariable", "demo_atalho").Str("openedHint", "Atalho aberto: o mercado fica a um passo.")
                .Obj("blocker", obstacle).Apply();

            StoryCheckpoint("Checkpoint da ala", new Vector3(0f, 1.5f, 9.6f), new Vector3(31.4f, 3f, 1.4f), "ala");
            StoryRecorder(new Vector3(-15.2f, 0f, 7.6f), metal);

            // ---- o depósito: porta com senha (0412), o galão (duas mãos), a tábua (uma mão) e as armas
            StoryDoor("Porta do depósito", new Vector3(-8f, 0f, 13.8f), -90f, 1.4f, true, VarDepot, "a porta do depósito", metal);
            StoryKeypad(new Vector3(-7.83f, 1.3f, 15.9f), 90f, "0412", VarDepot, "demo_teclado_deposito");
            StoryPickup(content.Item("taco"), 1, new Vector3(-15.2f, 0.8f, 16f), 0f, string.Empty);
            StoryPickup(content.Item("pistola"), 1, new Vector3(-15.2f, 0.8f, 16.7f), 90f, string.Empty);
            StoryPickup(content.Item("espingarda"), 1, new Vector3(-15.2f, 0.8f, 17.6f), 0f, string.Empty);
            StoryPickup(content.Item("cartuchos"), 8, new Vector3(-15.2f, 0.8f, 18.5f), 0f, string.Empty);
            StoryPickup(content.Item("kit_medico"), 1, new Vector3(-15.2f, 0.8f, 19.2f), 0f, string.Empty);
            StoryPickup(content.Item("demo_galao"), 1, new Vector3(-11.5f, 0f, 20.5f), 25f, string.Empty);
            StoryPickup(content.Item("demo_tabua"), 1, new Vector3(-9.8f, 0f, 20f), -35f, string.Empty);
            StoryLocker("Armário do depósito", new Vector3(-11f, 0f, 12.6f), 0f, metal);

            // ---- almoxarifado: grade elétrica aberta por uma alavanca (ou arrombada)
            Door cage = StoryDoor("Grade elétrica", new Vector3(8f, 0f, 18.3f), -90f, 1.4f, true, VarCage, "a grade", metal);
            new Props(cage).Bool("canBeForced", true).Apply();          // outro caminho: arrombar (você com golpes fortes, ou o monstro)
            Lever lever = MakeLever("Alavanca da grade", new Vector3(7.77f, 1.2f, 17.2f), Quaternion.Euler(0f, -90f, 0f), VarCage,
                "a alavanca da grade", "Puxar", "Um estalo: a grade destrancou.", gold, red);
            AddSaveable(lever.gameObject, false);
            StoryContainer("Prateleira do almoxarifado", new Vector3(15.3f, 0.7f, 19f), new Vector3(0.9f, 1.4f, 1.8f), wood, 5, 4,
                new ItemData[] { content.Item("cartuchos"), content.Item("municao"), content.Item("pilhas"), content.Item("calmante"), content.Item("bandagem") },
                new int[] { 4, 12, 6, 1, 2 });
            StoryPickup(content.Item("sinalizador"), 2, new Vector3(11.5f, 0f, 21.2f), 70f, string.Empty);
            StoryPickup(content.Item("radio_portatil"), 1, new Vector3(9.6f, 0f, 21f), 30f, string.Empty);

            // ---- tranca cooperativa: dois botões distantes liberam a escada (sozinho, a janela fica bem maior)
            GameObject lockRoot = new GameObject("Tranca cooperativa da escada");
            lockRoot.transform.position = new Vector3(0f, 0f, 21f);
            CoopLock coop = lockRoot.AddComponent<CoopLock>();
            Renderer lampLeft, lampRight;
            CoopButton left = StoryCoopButton(coop, "da esquerda", new Vector3(-5f, 1.2f, 21.8f), 180f, metal, red, out lampLeft);
            CoopButton right = StoryCoopButton(coop, "da direita", new Vector3(5f, 1.2f, 21.8f), 180f, metal, red, out lampRight);
            new Props(coop).Refs("buttons", left, right).Enum("mode", (int)CoopLock.Mode.Timed).Float("windowSeconds", 3f)
                .Bool("requireDistinctPlayers", true).Bool("shortHandedFallback", true).Float("shortHandedGraceSeconds", 10f)
                .Str("outputVariable", VarStairs).Refs("statusLamps", lampLeft, lampRight).Apply();
            AddSaveable(lockRoot, false);

            StoryLevelDoor("Escada do porão", new Vector3(0f, 1.2f, 21.78f), new Vector3(1.6f, 2.4f, 0.14f), wood,
                StoryBasementId, SpawnPoint.DefaultId, VarStairs, "Trancada: os dois botões precisam ser apertados quase juntos.", "Descer", "para o porão");
            StoryLevelDoor("Elevador de carga", new Vector3(15.76f, 1.2f, 8.3f), new Vector3(0.16f, 2.4f, 1.5f), gold,
                StoryBasementId, "do_elevador", VarStairs, "Sem energia: destravem a escada primeiro.", "Descer", "pelo elevador");

            StoryBarrel(new Vector3(-14.6f, 0f, 11f), red);
        }

        static void StoryFactoryMonsterPoints()
        {
            Transform patrol = new GameObject("Pontos de ronda").transform;
            StoryPatrol(patrol, new Vector3[]
            {
                new Vector3(-8f, 0f, -1f), new Vector3(8f, 0f, -1f), new Vector3(0f, 0f, 11f), new Vector3(-4f, 0f, -15f), new Vector3(6f, 0f, 19f)
            });
            StoryMonsterPoint("Chegada do monstro", new Vector3(11f, 0f, 14f), StalkerSpawnKind.Arrival);
            StoryMonsterPoint("Emboscada fundo", new Vector3(5f, 0f, 20f), StalkerSpawnKind.Ambush);
            StoryMonsterPoint("Emboscada oeste", new Vector3(-6f, 0f, 20f), StalkerSpawnKind.Ambush);
            StoryMonsterPoint("Emboscada guarita", new Vector3(9f, 0f, -10f), StalkerSpawnKind.Ambush);
        }

        static void StoryFactoryAudio()
        {
            AddAreaAudio("Áudio da fábrica", Vector3.zero, Vector3.one, true, 0,
                MusicKind.Calm, 0.35f, AmbienceKind.Room, 0.5f, NoiseSurface.Preset.Concrete, true, false);
            AddAreaAudio("Áudio da enfermaria", new Vector3(-8f, 1.5f, -1f), new Vector3(15.6f, 3f, 13.6f), false, 1,
                MusicKind.Uneasy, 0.35f, AmbienceKind.Drips, 0.35f, NoiseSurface.Preset.Concrete, true, false);
            AddAreaAudio("Áudio do mercado", new Vector3(8f, 1.5f, -1f), new Vector3(15.6f, 3f, 13.6f), false, 1,
                MusicKind.Calm, 0.45f, AmbienceKind.Hum, 0.4f, NoiseSurface.Preset.Concrete, true, false);
            AddAreaAudio("Áudio da ala das portas", new Vector3(0f, 1.5f, 14f), new Vector3(31.6f, 3f, 15.6f), false, 1,
                MusicKind.Uneasy, 0.45f, AmbienceKind.Rumble, 0.45f, NoiseSurface.Preset.Concrete, true, false);
        }

        static void StoryIntro(Light[] lights)
        {
            Transform cameras = new GameObject("Câmeras da introdução").transform;
            Vector3 focus = new Vector3(-6f, 1f, -18f);
            Transform target = MakeMarker("Alvo", cameras, focus, focus + Vector3.forward);
            Transform from = MakeMarker("Câmera A", cameras, new Vector3(-13.5f, 3.2f, -9.5f), focus);
            Transform to = MakeMarker("Câmera B", cameras, new Vector3(-2.4f, 1.8f, -15.4f), focus);

            CutsceneSequence intro = MakeSequence("Cutscene de introdução", "demo_intro", true);
            CameraMoveStep move = AddStep<CameraMoveStep>(intro, "1 Câmera passeia");
            new Props(move).Obj("from", from).Obj("to", to).Obj("lookAt", target).Float("duration", 9f).Bool("runWithNext", true).Apply();
            StoryFlicker(intro, "2 Luzes piscam", 2.2f, 0.05f, FlickerLightsStep.EndState.On, lights);
            StorySubtitle(intro, "3 Rádio", "Rádio", "...tem alguém aí? A energia caiu. Aqui é a Lúcia, da enfermaria.", 4f);
            StorySubtitle(intro, "4 Rádio", "Rádio", "Peguem a lanterna na mesa. E falem baixo: ele ainda está aqui.", 4f);
            StorySetVariable(intro, "5 Marca como vista", "demo_intro_vista");
            StoryStartObjective(intro, "6 Primeiro objetivo", "demo_obj_lanterna");
            StoryCutsceneTrigger("Disparo da introdução", intro, CutsceneTrigger.PlayWhen.LevelStart, 0.8f);
        }

        // ------------------------------------------------------------------ escritório (cena aditiva)

        static void BuildStoryOffice()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StoryContent content = BuildStoryContent();

            Material floor = StoryMat("PisoEscritorio", new Color(0.22f, 0.13f, 0.1f));
            Material wall = StoryMat("ParedeEscritorio", new Color(0.26f, 0.3f, 0.26f));
            Material ceiling = StoryMat("Teto", new Color(0.12f, 0.11f, 0.11f));
            Material wood = StoryMat("Madeira", new Color(0.36f, 0.24f, 0.14f));
            Material gold = StoryMat("Dourado", new Color(0.82f, 0.66f, 0.22f));
            Material shadow = StoryMat("Vulto", new Color(0.02f, 0.015f, 0.015f));

            // as coordenadas são as do mundo: o escritório começa onde a fábrica termina (x = 16)
            Transform env = new GameObject("Ambiente do escritório").transform;
            StoryFloorAndCeiling(env, 16.15f, 26.15f, 8.85f, 19.15f, StoryHeight, floor, ceiling);
            StoryWall(env, false, 26f, 9f, 19f, StoryHeight, wall);
            StoryWall(env, true, 9f, 16.15f, 26.15f, StoryHeight, wall);
            StoryWall(env, true, 19f, 16.15f, 26.15f, StoryHeight, wall);
            StoryTable(env, "Escrivaninha", new Vector3(22f, 0f, 17.4f), 2.4f, 1f, 0.8f, wood);
            StoryTable(env, "Arquivo", new Vector3(24.8f, 0f, 10f), 1.6f, 0.7f, 1.2f, wood);

            SwitchableLights lamp = AddFailingLamp("Lamp escritório", new Vector3(21f, 3.4f, 14f), new Color(1f, 0.72f, 0.5f), 10f, 1.2f,
                string.Empty, string.Empty, 0.8f, true, 0f, 3f, 11f, 0.5f);
            AddSaveable(lamp.gameObject, false);

            StoryNote("Carta do dono", "demo_carta_dono", new Vector3(21.5f, 0.8f, 17.3f), 8f);
            StoryPickup(content.Item("ursinho"), 1, new Vector3(22.7f, 0.8f, 17.4f), 180f, string.Empty);
            StoryPickup(content.Item("calmante"), 1, new Vector3(24.8f, 1.2f, 10f), 0f, string.Empty);
            StoryPickup(content.Item("pilhas"), 4, new Vector3(24.3f, 1.2f, 10f), 0f, string.Empty);

            // o espelho e quem só aparece nele
            GameObject phantom = new GameObject("Vulto do espelho");
            phantom.transform.position = new Vector3(18.6f, 0f, 15.6f);
            Prim(PrimitiveType.Capsule, "Corpo", new Vector3(0f, 1f, 0f), new Vector3(0.8f, 1.05f, 0.6f), shadow, phantom.transform, false);
            Prim(PrimitiveType.Sphere, "Cabeça", new Vector3(0f, 2.15f, 0f), new Vector3(0.6f, 0.55f, 0.55f), shadow, phantom.transform, false);
            StoryMirror(new Vector3(25.78f, 1.25f, 14f), -90f, new Vector2(1.4f, 2f), phantom, gold);

            StorySanityZone("Ar pesado do escritório", new Vector3(21.5f, 1.5f, 14f), new Vector3(9f, 3f, 9f), -0.8f, 6f);
            AddAreaAudio("Áudio do escritório", new Vector3(21.2f, 1.5f, 14f), new Vector3(9.8f, 3f, 10f), false, 3,
                MusicKind.Dread, 0.35f, AmbienceKind.Room, 0.5f, NoiseSurface.Preset.Wood, true, true);

            EditorSceneManager.SaveScene(scene, StoryOfficeScenePath);
        }
    }
}
