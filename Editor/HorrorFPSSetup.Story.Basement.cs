using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorrorFPS.EditorTools
{
    /// <summary>
    /// Demo com história (mesma classe): o porão, onde mora o monstro — sala segura ao sul, salão com estantes no meio, sala do
    /// gerador e sala das bonecas ao norte — e o pátio do final.
    /// </summary>
    public static partial class HorrorFPSSetup
    {
        const float StoryBasementHeight = 3.6f;

        static bool BuildStoryBasement()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StoryContent content = BuildStoryContent();
            EditorSceneManager.SaveScene(scene, StoryBasementScenePath);
            SetupAtmosphere(0.045f);
            RenderSettings.ambientLight = new Color(0.028f, 0.032f, 0.042f);

            Material floor = StoryMat("PisoPorao", new Color(0.13f, 0.13f, 0.14f));
            Material wall = StoryMat("ParedePorao", new Color(0.25f, 0.23f, 0.2f));
            Material ceiling = StoryMat("Teto", new Color(0.12f, 0.11f, 0.11f));
            Material wood = StoryMat("Madeira", new Color(0.36f, 0.24f, 0.14f));
            Material metal = StoryMat("Metal", new Color(0.44f, 0.46f, 0.5f));
            Material red = StoryMat("Vermelho", new Color(0.52f, 0.12f, 0.1f));
            Material gold = StoryMat("Dourado", new Color(0.82f, 0.66f, 0.22f));

            GameObject environment = new GameObject("Ambiente");
            Transform env = environment.transform;
            StoryBasementShell(env, floor, wall, ceiling);
            StoryBasementFurniture(env, wood, metal);
            bool baked = StoryBake(environment, Root + "/Scenes/Demo_Porao_NavMesh.asset");

            StorySafeRoom(metal, gold);
            StoryBasementHall(content, wood, metal, red, gold);
            StoryGeneratorRoom(content, wood, metal, red, gold);
            StoryDollRoom(content, wood, metal, red);
            StoryBasementMonster(content);
            StoryBasementAudio();

            MakeSpawnGroup(SpawnPoint.DefaultId, new Vector3(0f, 0.05f, -17f), 0f, 4);
            MakeSpawnGroup("do_elevador", new Vector3(-2f, 0.05f, -17.5f), 90f, 4);
            MakeSpawnGroup("gerador", new Vector3(-6f, 0.05f, 8.8f), 0f, 4);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, StoryBasementScenePath);
            return baked;
        }

        static void StoryBasementShell(Transform env, Material floor, Material wall, Material ceiling)
        {
            const float h = StoryBasementHeight;
            StoryFloorAndCeiling(env, -18.15f, 18.15f, -20.15f, 20.15f, h, floor, ceiling);
            StoryWall(env, true, -20f, -18.15f, 18.15f, h, wall);
            StoryWall(env, true, 20f, -18.15f, 18.15f, h, wall);
            StoryWall(env, false, -18f, -20f, 20f, h, wall);
            StoryWall(env, false, 18f, -20f, 20f, h, wall);

            // sala segura (onde a escada e o elevador chegam): as paredes dela abafam o barulho (Sound Damper no pai dos colisores)
            GameObject muffled = new GameObject("Paredes da sala segura (abafam o barulho)");
            muffled.transform.SetParent(env, false);
            muffled.AddComponent<SoundDamper>().transmission = 0.25f;
            StoryWall(muffled.transform, false, -6f, -20f, -13f, h, wall);
            StoryWall(muffled.transform, false, 6f, -20f, -13f, h, wall);
            StoryWall(muffled.transform, true, -13f, -6.15f, 6.15f, h, wall, StoryGap(0f, 1.4f, 2.2f));

            // norte: sala do gerador (oeste) e sala das bonecas (leste)
            StoryWall(env, true, 6f, -18f, 18f, h, wall, StoryGap(-6f, 1.4f, 2.2f), StoryGap(8f, 1.4f, 2.2f));
            StoryWall(env, false, 0f, 6f, 20f, h, wall);
        }

        static void StoryBasementFurniture(Transform env, Material wood, Material metal)
        {
            Vector3 shelf = new Vector3(0.6f, 2.2f, 4f);
            StoryBox(env, "Estante 1", new Vector3(-9f, 1.1f, -5f), shelf, wood);
            StoryBox(env, "Estante 2", new Vector3(-3f, 1.1f, -3f), shelf, wood);
            StoryBox(env, "Estante 3", new Vector3(3.5f, 1.1f, -6f), shelf, wood);
            StoryBox(env, "Estante 4", new Vector3(10f, 1.1f, -3f), shelf, wood);
            StoryBox(env, "Pilar 1", new Vector3(-9f, 1.8f, 2.5f), new Vector3(0.8f, StoryBasementHeight, 0.8f), metal);
            StoryBox(env, "Pilar 2", new Vector3(9f, 1.8f, 2.5f), new Vector3(0.8f, StoryBasementHeight, 0.8f), metal);

            StoryTable(env, "Mesa das iscas", new Vector3(3f, 0f, -11.2f), 2f, 0.8f, 0.9f, wood);
            StoryBox(env, "Gerador", new Vector3(-12.5f, 0.8f, 17.5f), new Vector3(3.4f, 1.6f, 2.2f), metal);
            StoryTable(env, "Bancada da manutenção", new Vector3(-3f, 0f, 18.6f), 2.2f, 0.9f, 0.9f, wood);
            StoryBox(env, "Pedestal", new Vector3(9f, 0.5f, 17f), new Vector3(0.9f, 1f, 0.9f), wood);
            StoryBox(env, "Estante das bonecas 1", new Vector3(3.5f, 1f, 13f), new Vector3(0.6f, 2f, 4f), wood);
            StoryBox(env, "Estante das bonecas 2", new Vector3(14.5f, 1f, 13f), new Vector3(0.6f, 2f, 4f), wood);
        }

        // ------------------------------------------------------------------ sala segura

        static void StorySafeRoom(Material metal, Material gold)
        {
            MakeLight("Lamp sala segura", new Vector3(0f, 3.1f, -16.5f), new Color(1f, 0.8f, 0.55f), 9f, 1.2f);

            Door door = StoryDoor("Porta de segurança", new Vector3(-0.7f, 0f, -13f), 0f, 1.4f, false, string.Empty, "a porta de segurança", metal);
            new Props(door).Bool("monsterCanOpen", false).Apply();       // o monstro não abre esta
            door.gameObject.AddComponent<SoundDamper>().transmission = 0.25f;

            StoryLevelDoor("Elevador (subir)", new Vector3(-5.77f, 1.2f, -17f), new Vector3(0.16f, 2.4f, 1.6f), gold,
                StoryFactoryId, "do_porao", string.Empty, string.Empty, "Subir", "pelo elevador");
            StoryRecorder(new Vector3(-4f, 0f, -19.4f), metal);
            BuildArsenalTable(new Vector3(5.2f, 0f, -16.5f));

            BoxCollider arrival = MakeTriggerBox("Chegada ao porão", new Vector3(0f, 1.5f, -16.5f), new Vector3(11f, 3f, 6f));
            StorySetter(arrival.gameObject, SmartEvents.SmartEventTrigger.Activation.TriggerEnter, VarBasement);
        }

        // ------------------------------------------------------------------ salão das estantes

        static void StoryBasementHall(StoryContent content, Material wood, Material metal, Material red, Material gold)
        {
            // uma lâmpada com interruptor no meio e outra que só vive com o gerador (e passa a falhar)
            SwitchableLights center = AddFailingLamp("Lamp do salão", new Vector3(0f, 3.2f, -6f), new Color(1f, 0.66f, 0.42f), 10f, 1.15f,
                string.Empty, string.Empty, 0.7f, true, 0f, 5f, 13f, 0.45f);
            AddSaveable(center.gameObject, false);
            GameObject lightSwitch = StorySolid("Interruptor do salão", new Vector3(1.4f, 1.4f, -12.8f), new Vector3(0.2f, 0.3f, 0.08f), metal);
            new Props(lightSwitch.AddComponent<LightSwitch>()).Refs("targets", center).Str("objectName", "a luz do salão").Apply();
            AddVisibilityZone("Visibilidade do salão", new Vector3(0f, 1.5f, -6f), new Vector3(11f, 3f, 11f), VisibilityZone.Preset.Lit, center);
            AddVisibilityZone("Breu do oeste", new Vector3(-13.5f, 1.5f, -3.5f), new Vector3(8.6f, 3f, 18.6f), VisibilityZone.Preset.Darkness, null);

            SwitchableLights powered = AddFailingLamp("Lamp com energia", new Vector3(11f, 3.2f, -8f), new Color(0.7f, 0.85f, 1f), 11f, 1.25f,
                VarGenerator, VarGenerator, 0.5f, false, 6f, 2f, 7f, 0.65f);
            AddSaveable(powered.gameObject, false);
            MakeLight("Luz de emergência leste", new Vector3(15f, 3f, 3f), new Color(0.85f, 0.12f, 0.08f), 7f, 1f);
            MakeLight("Luz de emergência oeste", new Vector3(-6f, 3f, 4.6f), new Color(0.85f, 0.12f, 0.08f), 5f, 0.9f);

            // esconderijos, emboscada do monstro e o duto por onde só ele passa
            StoryLocker("Armário do porão 1", new Vector3(-17.4f, 0f, -6.5f), 90f, metal);
            StoryLocker("Armário do porão 2", new Vector3(-17.4f, 0f, -3f), 90f, metal);
            StoryAmbush("Armário suspeito", new Vector3(17.2f, 0f, -1f), -90f, wood);
            StoryDuctRoute("Duto do monstro", new Vector3[]
            {
                new Vector3(-14f, 0f, 4.6f), new Vector3(-14f, 0.4f, 5.4f), new Vector3(-14f, 0.4f, 6.8f), new Vector3(-14f, 0f, 7.6f)
            });
            Material grate = StoryMat("Grade", new Color(0.06f, 0.06f, 0.07f));
            StoryDecor(null, PrimitiveType.Cube, "Boca do duto (sul)", new Vector3(-14f, 0.55f, 5.83f), new Vector3(1f, 0.8f, 0.03f), grate);
            StoryDecor(null, PrimitiveType.Cube, "Boca do duto (norte)", new Vector3(-14f, 0.55f, 6.17f), new Vector3(1f, 0.8f, 0.03f), grate);

            StoryBarrel(new Vector3(6.5f, 0f, -1f), red);
            StorySteamPipe(new Vector3(17.72f, 1.3f, -9f), metal);
            StoryBearTrap(new Vector3(2.2f, 0f, 4.4f), metal);                  // fora das linhas da ronda
            Material glass = StoryMat("Vidro", new Color(0.35f, 0.6f, 0.45f));
            StoryBottle(new Vector3(3.8f, 0.9f, -11.2f), glass);
            StoryBottle(new Vector3(-9f, 2.2f, -4f), glass);
            StoryBottle(new Vector3(10f, 2.2f, -2f), glass);

            // iscas para jogar longe
            StoryPickup(content.Item("garrafa"), 3, new Vector3(2.4f, 0.9f, -11.2f), 0f, string.Empty);
            StoryPickup(content.Item("sinalizador"), 2, new Vector3(3.1f, 0.9f, -11.2f), 60f, string.Empty);
            StoryPickup(content.Item("radio_portatil"), 1, new Vector3(16.6f, 0f, -12f), 20f, string.Empty);
            StoryPickup(content.Item("pilhas"), 4, new Vector3(-16.8f, 0f, 4.8f), 0f, string.Empty);
            StoryPickup(content.Item("bandagem"), 1, new Vector3(16.8f, 0f, -19f), 0f, string.Empty);

            AddSaveable(MakeDraggable("Caixote", PrimitiveType.Cube, new Vector3(8f, 0.45f, 3.5f), new Vector3(0.9f, 0.9f, 0.9f), 14f, 0, wood), true);
            AddSaveable(MakeDraggable("Cofre do porão", PrimitiveType.Cube, new Vector3(-6f, 0.5f, -10f), new Vector3(1f, 1f, 1f), 110f, 0, gold), true);

            AddNoiseSurface("Poça do porão", new Vector3(6f, 0.1f, 2f), new Vector3(3.4f, 0.25f, 2.6f), NoiseSurface.Preset.Water);
            StoryDecor(null, PrimitiveType.Cube, "Poça (visual)", new Vector3(6f, 0.006f, 2f), new Vector3(3.4f, 0.012f, 2.6f), StoryMat("Agua", new Color(0.12f, 0.22f, 0.3f)));
            AddNoiseSurface("Grade do porão", new Vector3(-6f, 0.1f, 0f), new Vector3(3f, 0.25f, 4f), NoiseSurface.Preset.Metal);
            StoryDecor(null, PrimitiveType.Cube, "Grade (visual)", new Vector3(-6f, 0.006f, 0f), new Vector3(3f, 0.012f, 4f), metal);

            StoryTutorial("noise", new Vector3(0f, 1f, -11.6f), new Vector3(2.6f, 2f, 1.6f));
            StoryTutorial("throwable", new Vector3(3f, 1f, -10f), new Vector3(2.6f, 2f, 1.4f));
            StoryTutorial("hide", new Vector3(-15.6f, 1f, -4.8f), new Vector3(2.2f, 2f, 5f));
            StoryTutorial("firearm", new Vector3(3f, 1f, -17f), new Vector3(2f, 2f, 3f));
        }

        /// <summary>Cano de pressão preso na parede: bater nele faz um estouro (tremor, susto e um barulho que serve de isca fixa).</summary>
        static void StorySteamPipe(Vector3 position, Material metal)
        {
            GameObject pipe = StorySolid("Cano de pressão", position, new Vector3(0.25f, 1.4f, 0.25f), metal);
            CameraImpulseSource burst = pipe.AddComponent<CameraImpulseSource>();
            new Props(burst).Enum("kind", (int)CameraImpulseSource.Kind.Explosion).Float("power", 0.35f).Float("radius", 12f)
                .Float("noiseRadius", 22f).Float("sanityShock", 4f).Apply();
            new Props(pipe.AddComponent<CameraImpulseInteractable>()).Str("detonateVerb", "Bater").Str("objectName", "no cano de pressão")
                .Float("cooldown", 8f).Apply();
        }

        // ------------------------------------------------------------------ sala do gerador

        static void StoryGeneratorRoom(StoryContent content, Material wood, Material metal, Material red, Material gold)
        {
            StoryDoor("Porta da sala do gerador", new Vector3(-6.7f, 0f, 6f), 0f, 1.4f, false, string.Empty, "a porta do gerador", metal);
            StoryCheckpoint("Checkpoint do gerador", new Vector3(-6f, 1.5f, 7.6f), new Vector3(5f, 3f, 1.4f), "gerador");

            MakeLight("Luz fraca do gerador", new Vector3(-15f, 3f, 11f), new Color(1f, 0.55f, 0.25f), 8f, 0.9f);
            SwitchableLights lamp = AddFailingLamp("Lamp do gerador", new Vector3(-9f, 3.2f, 13f), new Color(1f, 0.82f, 0.6f), 12f, 1.35f,
                VarGenerator, VarGenerator, 0.5f, false, 4f, 4f, 11f, 0.4f);
            AddSaveable(lamp.gameObject, false);

            // caixa de força: só abre com o fusível, que fica dentro dela
            Drawer fuseBox = StoryCabinet("Caixa de força", new Vector3(-17.68f, 0.85f, 11.5f), 90f, new Vector3(0.7f, 0.9f, 0.3f), metal, red);
            new Props(fuseBox).Str("requiredItemId", "demo_fusivel").Bool("consumeKey", true).Str("lockedText", "Falta o fusível").Apply();
            SmartEvents.SmartEventTrigger installed = StorySetter(fuseBox.gameObject, SmartEvents.SmartEventTrigger.Activation.None, VarFuseIn);
            StoryWire(fuseBox.GetComponentInChildren<OpenablePart>(), "onOpened", installed.Trigger);

            Lever lever = MakeLever("Alavanca do gerador", new Vector3(-17.77f, 1.2f, 14.6f), Quaternion.Euler(0f, 90f, 0f), VarGenerator,
                "o gerador", "Ligar", "O gerador rugiu. Alguma coisa respondeu.", gold, red);
            new Props(lever).Str("requiredVariable", VarFuseIn).Str("lockedText", "Sem fusível").Float("noise", 40f).Apply();
            AddSaveable(lever.gameObject, false);

            CutsceneSequence roar = MakeSequence("Cutscene do gerador", "demo_gerador_ligou", false);
            CameraShakeStep shake = AddStep<CameraShakeStep>(roar, "1 Tremor");
            new Props(shake).Float("duration", 2f).Float("amplitude", 0.05f).Bool("runWithNext", true).Apply();
            StoryFlicker(roar, "2 Luz acorda", 2f, 0f, FlickerLightsStep.EndState.On, lamp.GetComponent<Light>());
            StorySubtitle(roar, "3 Legenda", string.Empty, "A energia voltou. A porta das bonecas destrancou... e algo ouviu o motor.", 3.5f);
            CutsceneTrigger roarTrigger = StoryCutsceneTrigger("Disparo do gerador", roar, CutsceneTrigger.PlayWhen.Manual, 0f);
            StoryWire(lever, "onPulled", roarTrigger.Play);

            StoryNote("Fita da manutenção", "demo_gravacao_porao", new Vector3(-3.4f, 0.9f, 18.5f), -12f);
            StoryPickup(content.Item("pilhas"), 4, new Vector3(-2.4f, 0.9f, 18.6f), 0f, string.Empty);
            StoryPickup(content.Item("kit_medico"), 1, new Vector3(-1.2f, 0f, 7.2f), 0f, string.Empty);
            StoryLocker("Armário do gerador", new Vector3(-0.6f, 0f, 12f), -90f, metal);
        }

        // ------------------------------------------------------------------ sala das bonecas

        static void StoryDollRoom(StoryContent content, Material wood, Material metal, Material red)
        {
            StoryDoor("Porta das bonecas", new Vector3(7.3f, 0f, 6f), 0f, 1.4f, true, VarGenerator, "a porta das bonecas", red);

            Light dim = MakeLight("Lamp das bonecas", new Vector3(9f, 3.2f, 16f), new Color(0.95f, 0.45f, 0.6f), 10f, 1.1f);
            MakeLight("Lamp da entrada das bonecas", new Vector3(8f, 3f, 8.5f), new Color(0.5f, 0.6f, 1f), 6f, 0.8f);

            Material fur = StoryMat("Boneca", new Color(0.62f, 0.52f, 0.45f));
            Material black = StoryMat("Botao", new Color(0.03f, 0.03f, 0.03f));
            for (int i = 0; i < 6; i++)
            {
                float x = i < 3 ? 3.5f : 14.5f;
                float z = 11.8f + (i % 3) * 1.2f;
                StoryDoll(new Vector3(x, 2f, z), i < 3 ? 90f : -90f, fur, black);
            }
            GameObject broken = StorySolid("Boneca sem olho", new Vector3(12.5f, 0.25f, 18.8f), new Vector3(0.45f, 0.5f, 0.35f), fur);
            StoryDecor(null, PrimitiveType.Sphere, "Cabeça caída", new Vector3(11.9f, 0.18f, 18.6f), new Vector3(0.36f, 0.34f, 0.34f), fur);
            StoryExaminable(broken, "Examinar", "a boneca", "Por dentro não há enchimento. Há um coração de corda, ainda girando.", "demo_boneca", 12f);

            StorySanityZone("Sala das bonecas", new Vector3(9f, 1.5f, 13.2f), new Vector3(17f, 3f, 13f), -1.2f, 8f);

            // o alarme começa desligado; a cutscene do ursinho o liga e o barulho chama o monstro
            GameObject alarm = new GameObject("Alarme da fábrica");
            alarm.transform.position = new Vector3(9f, 2.8f, 7f);
            new Props(alarm.AddComponent<SoundEmitter>()).Float("noiseRadius", 28f).Bool("playOnEnable", true).Float("repeatSeconds", 7f).Apply();
            alarm.SetActive(false);

            CutsceneSequence taken = MakeSequence("Cutscene do ursinho", "demo_pegou_ursinho", false);
            CameraShakeStep shake = AddStep<CameraShakeStep>(taken, "1 Tremor");
            new Props(shake).Float("duration", 2.5f).Float("amplitude", 0.09f).Bool("runWithNext", true).Apply();
            StoryFlicker(taken, "2 Luz falha", 2.5f, 0f, FlickerLightsStep.EndState.On, dim);
            StorySubtitle(taken, "3 Voz", "???", "...não leva ele de mim.", 2.6f);
            ActivateStep ring = AddStep<ActivateStep>(taken, "4 Alarme");
            new Props(ring).Refs("activate", alarm).Apply();
            StorySubtitle(taken, "5 Rádio", "Rádio", "Saiam daí! Pelo elevador, até o portão da guarita!", 3f);
            CutsceneTrigger takenTrigger = StoryCutsceneTrigger("Disparo do ursinho", taken, CutsceneTrigger.PlayWhen.Manual, 0.2f);

            GameObject teddy = StoryPickup(content.Item("demo_primeiro_ursinho"), 1, new Vector3(9f, 1f, 17f), 180f, VarTeddy);
            if (teddy != null) StoryWire(teddy.GetComponent<WorldItem>(), "onPickedUp", takenTrigger.Play);
        }

        static void StoryDoll(Vector3 surface, float yaw, Material fur, Material black)
        {
            GameObject doll = new GameObject("Boneca");
            doll.transform.SetPositionAndRotation(surface, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Capsule, "Corpo", new Vector3(0f, 0.18f, 0f), new Vector3(0.22f, 0.18f, 0.18f), fur, doll.transform, false);
            Prim(PrimitiveType.Sphere, "Cabeça", new Vector3(0f, 0.46f, 0f), new Vector3(0.24f, 0.23f, 0.22f), fur, doll.transform, false);
            Prim(PrimitiveType.Sphere, "Olho E", new Vector3(-0.05f, 0.48f, 0.1f), new Vector3(0.045f, 0.045f, 0.02f), black, doll.transform, false);
            Prim(PrimitiveType.Sphere, "Olho D", new Vector3(0.05f, 0.48f, 0.1f), new Vector3(0.045f, 0.045f, 0.02f), black, doll.transform, false);
        }

        // ------------------------------------------------------------------ o monstro e o som

        static void StoryBasementMonster(StoryContent content)
        {
            Transform patrol = new GameObject("Pontos de ronda").transform;
            StoryPatrol(patrol, new Vector3[]
            {
                new Vector3(-12f, 0f, -8f), new Vector3(12f, 0f, -8f), new Vector3(12f, 0f, 2f), new Vector3(-12f, 0f, 2f),
                new Vector3(0f, 0f, -1f), new Vector3(-8f, 0f, 12f)
            });
            StoryMonsterPoint("Chegada do monstro", new Vector3(14f, 0f, 4f), StalkerSpawnKind.Arrival);
            StoryMonsterPoint("Emboscada sudeste", new Vector3(15f, 0f, -18f), StalkerSpawnKind.Ambush);
            StoryMonsterPoint("Emboscada sudoeste", new Vector3(-15f, 0f, -18f), StalkerSpawnKind.Ambush);

            if (content.MonsterPrefab == null)
            {
                Debug.LogWarning("[Demo] Sem o prefab do monstro: o porão ficou vazio.");
                return;
            }
            GameObject monster = PrefabUtility.InstantiatePrefab(content.MonsterPrefab) as GameObject;
            if (monster != null) monster.transform.SetPositionAndRotation(new Vector3(13f, 0.05f, 1f), Quaternion.Euler(0f, 220f, 0f));
        }

        static void StoryBasementAudio()
        {
            AddAreaAudio("Áudio do porão", Vector3.zero, Vector3.one, true, 0,
                MusicKind.Dread, 0.45f, AmbienceKind.Drips, 0.6f, NoiseSurface.Preset.Concrete, true, true);
            AddAreaAudio("Áudio da sala segura", new Vector3(0f, 1.5f, -16.5f), new Vector3(11.6f, 3f, 6.6f), false, 2,
                MusicKind.Calm, 0.35f, AmbienceKind.Room, 0.35f, NoiseSurface.Preset.Wood, false, false);
            AddAreaAudio("Áudio do gerador", new Vector3(-9f, 1.5f, 13f), new Vector3(17.6f, 3f, 13.6f), false, 1,
                MusicKind.Uneasy, 0.4f, AmbienceKind.Hum, 0.6f, NoiseSurface.Preset.Metal, true, false);
        }

        // ------------------------------------------------------------------ pátio (final)

        static void BuildStoryYard()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupAtmosphere(0.012f);
            RenderSettings.ambientLight = new Color(0.1f, 0.12f, 0.17f);
            RenderSettings.fogColor = new Color(0.06f, 0.08f, 0.12f);

            Material ground = StoryMat("Terra", new Color(0.16f, 0.17f, 0.13f));
            Material wall = StoryMat("Parede", new Color(0.36f, 0.31f, 0.29f));
            Material wood = StoryMat("Madeira", new Color(0.36f, 0.24f, 0.14f));
            Material red = StoryMat("Vermelho", new Color(0.52f, 0.12f, 0.1f));

            Transform env = new GameObject("Ambiente do pátio").transform;
            StoryFloorAndCeiling(env, -12f, 12f, -12f, 14f, 3f, ground, null);
            StoryWall(env, true, -11.8f, -12f, 12f, 6f, wall);              // a fachada da fábrica
            StoryWall(env, true, 13.8f, -12f, 12f, 2.2f, wood);
            StoryWall(env, false, -11.8f, -12f, 14f, 2.2f, wood);
            StoryWall(env, false, 11.8f, -12f, 14f, 2.2f, wood);
            StoryBox(env, "Caminhão (carroceria)", new Vector3(6f, 1.2f, 7f), new Vector3(2.4f, 1.8f, 4.2f), red);
            StoryBox(env, "Caminhão (cabine)", new Vector3(6f, 0.9f, 10.1f), new Vector3(2.4f, 1.8f, 1.8f), wall);

            GameObject moon = new GameObject("Luar");
            moon.transform.rotation = Quaternion.Euler(42f, -30f, 0f);
            Light light = moon.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.62f, 0.72f, 1f);
            light.intensity = 0.75f;
            Light porch = MakeLight("Luz da saída", new Vector3(0f, 3.2f, -10.4f), new Color(1f, 0.7f, 0.45f), 9f, 1.2f);

            StoryLevelDoor("Voltar para a fábrica", new Vector3(0f, 1.4f, -11.6f), new Vector3(2.6f, 2.8f, 0.14f), red,
                StoryFactoryId, SpawnPoint.DefaultId, string.Empty, string.Empty, "Voltar", "para a fábrica");

            // passagem por área: a fase troca quando todos os jogadores vivos estão em cima da faixa, sem apertar nada
            StoryDecor(null, PrimitiveType.Cube, "Faixa da trilha (visual)", new Vector3(-7f, 0.008f, 12.4f), new Vector3(3f, 0.016f, 2.2f), red);
            MakeLight("Luz da trilha", new Vector3(-7f, 2.6f, 12.4f), new Color(0.85f, 0.2f, 0.15f), 5f, 1f);
            BoxCollider trail = MakeTriggerBox("Trilha de volta (passagem por área)", new Vector3(-7f, 1.5f, 12.4f), new Vector3(3f, 3f, 2.2f));
            new Props(trail.gameObject.AddComponent<LevelTrigger>()).Str("levelId", StoryFactoryId).Str("spawnId", "ala")
                .Bool("requireAllPlayers", true).Apply();
            MakeSpawnGroup(SpawnPoint.DefaultId, new Vector3(0f, 0.05f, -9f), 0f, 4);

            Transform cameras = new GameObject("Câmeras do final").transform;
            Vector3 focus = new Vector3(0f, 2.2f, -11.6f);
            Transform target = MakeMarker("Alvo", cameras, focus, focus + Vector3.forward);
            Transform from = MakeMarker("Câmera A", cameras, new Vector3(-1.5f, 1.7f, -5f), focus);
            Transform to = MakeMarker("Câmera B", cameras, new Vector3(-7f, 5.5f, 9f), focus);

            CutsceneSequence ending = MakeSequence("Cutscene final", "demo_final", true);
            CameraMoveStep move = AddStep<CameraMoveStep>(ending, "1 Câmera se afasta");
            new Props(move).Obj("from", from).Obj("to", to).Obj("lookAt", target).Float("duration", 12f).Bool("runWithNext", true).Apply();
            StoryFlicker(ending, "2 A luz apaga", 5f, 0f, FlickerLightsStep.EndState.Off, porch);
            StorySubtitle(ending, "3 Rádio", "Lúcia", "Vocês levaram ele. Escutem... está tudo quieto.", 4f);
            StorySubtitle(ending, "4 Voz", "???", "...até o próximo abraço.", 3.5f);
            StoryUnlockEntry(ending, "5 Epílogo no diário", "demo_epilogo");
            StorySetVariable(ending, "6 Fim", VarEnd);
            StorySubtitle(ending, "7 Fim", string.Empty, "FIM DA DEMO", 4f);
            StoryCutsceneTrigger("Disparo do final", ending, CutsceneTrigger.PlayWhen.LevelStart, 0.8f);

            AddAreaAudio("Áudio do pátio", Vector3.zero, Vector3.one, true, 0,
                MusicKind.Calm, 0.45f, AmbienceKind.Wind, 0.7f, NoiseSurface.Preset.Concrete, true, false);

            EditorSceneManager.SaveScene(scene, StoryYardScenePath);
        }
    }
}
