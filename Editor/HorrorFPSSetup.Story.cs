using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorrorFPS.EditorTools
{
    /// <summary>
    /// Demo com história, "O Último Turno" na Fábrica de Brinquedos Abraço Quente: uma partida curta que passa pelas funções do
    /// framework, para testar o jogo de ponta a ponta. O roteiro e a lista do que conferir em cada capítulo estão em
    /// Docs/HorrorFPS-Demo-Historia.md. Cenas, assets e variáveis dela começam com "Demo_" ou "demo_".
    /// Divisão: este arquivo (menu, catálogo, atalhos de capítulo), Story.Content (itens, missão, diálogos, lojas, registros,
    /// monstro), Story.Kit (peças de cenário), Story.Factory (fábrica e escritório) e Story.Basement (porão e pátio).
    /// </summary>
    public static partial class HorrorFPSSetup
    {
        static string StoryFactoryScenePath { get { return Root + "/Scenes/Demo_Fabrica.unity"; } }
        static string StoryOfficeScenePath { get { return Root + "/Scenes/Demo_Escritorio.unity"; } }
        static string StoryBasementScenePath { get { return Root + "/Scenes/Demo_Porao.unity"; } }
        static string StoryYardScenePath { get { return Root + "/Scenes/Demo_Patio.unity"; } }

        const string StoryFactoryId = "demo_fabrica";
        const string StoryBasementId = "demo_porao";
        const string StoryYardId = "demo_patio";
        const string StoryOfficeScene = "Demo_Escritorio";

        // variáveis da história (GameSession): o roteiro inteiro anda por elas
        const string VarFlashlight = "demo_tem_lanterna";
        const string VarMetNurse = "demo_falou_lucia";
        const string VarWingKey = "demo_chave_ala";
        const string VarDepot = "demo_deposito";
        const string VarFuse = "demo_tem_fusivel";
        const string VarStairs = "demo_escada";
        const string VarCage = "demo_grade";
        const string VarBasement = "demo_no_porao";
        const string VarFuseIn = "demo_fusivel_instalado";
        const string VarGenerator = "demo_gerador";
        const string VarTeddy = "demo_ursinho";
        const string VarEnd = "demo_fim";
        const string VarButtons = "demo_botoes";

        // ------------------------------------------------------------------ menu

        [MenuItem(HorrorFPSMenu.Demo + "Create Story Demo (testar todas as funções)", false, HorrorFPSMenu.DemoOrder + 7)]
        public static void CreateStoryDemoMenu()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Demo com história", "Saia do Play antes de criar a demo.", "OK");
                return;
            }
            GameObject prefab = EnsurePlayerPrefab(false);
            if (prefab == null) return;

            string[] scenePaths = { StoryFactoryScenePath, StoryOfficeScenePath, StoryBasementScenePath, StoryYardScenePath };
            string existing = string.Empty;
            for (int i = 0; i < scenePaths.Length; i++)
                if (AssetDatabase.LoadMainAssetAtPath(scenePaths[i]) != null) existing += "\n  • " + scenePaths[i];

            string question = "Vai criar quatro cenas (fábrica, escritório por streaming, porão e pátio), o monstro \"O Abraçador\", NPCs, uma missão, " +
                "duas lojas, itens, objetivos, registros do diário e níveis no GameCatalog.\n\n" +
                "Os objetivos de exemplo (id começando em \"sample_\") deixam de começar sozinhos, para não misturar com a história.\n" +
                "A demonstração antiga não é apagada.";
            if (existing.Length > 0) question += "\n\nEstas cenas já existem e serão RECRIADAS do zero (o que você editou nelas se perde):" + existing;
            if (!EditorUtility.DisplayDialog("Demo com história", question, "Criar", "Cancelar")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            bool newCatalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath) == null;
            bool startHere = newCatalog || EditorUtility.DisplayDialog("Demo com história",
                "O \"Novo jogo\" do menu principal deve começar por esta demo?\n\n(Dá para trocar depois no campo First Level do GameCatalog.)",
                "Sim, começar pela história", "Não mexer");

            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Resources/HorrorFPS");
            EnsureFolder(Root + "/Prefabs");

            BuildStoryContent();                                    // todos os assets antes das cenas
            InputActionAsset actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (AssetDatabase.LoadMainAssetAtPath(CoreScenePath) == null) BuildCoreScene(prefab);
            if (AssetDatabase.LoadMainAssetAtPath(MenuScenePath) == null) BuildMainMenuScene(actions);

            BuildStoryMonster();
            BuildStoryOffice();
            BuildStoryYard();
            bool bakedBasement = BuildStoryBasement();
            bool bakedFactory = BuildStoryFactory();

            UpdateStoryCatalog(startHere);
            AddToBuildSettings(MenuScenePath);
            AddToBuildSettings(CoreScenePath);
            for (int i = 0; i < scenePaths.Length; i++) AddToBuildSettings(scenePaths[i]);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(StoryFactoryScenePath);

            string bake = bakedBasement && bakedFactory
                ? "NavMesh gerado nas duas fases."
                : "ATENÇÃO: não consegui gerar o NavMesh sozinho em " + (!bakedFactory ? "Demo_Fabrica " : string.Empty) + (!bakedBasement ? "Demo_Porao" : string.Empty) +
                  ". Abra a cena e use Window > AI > Navigation > Bake.";
            EditorUtility.DisplayDialog("Demo com história",
                "Demo criada. " + bake + "\n\n" +
                "Dê Play em Demo_Fabrica (aberta agora). O roteiro e o que testar em cada capítulo estão em Docs/HorrorFPS-Demo-Historia.md.\n\n" +
                "Atalhos de teste no Play: F1 modo deus, F2 a F5 por partes. Para pular capítulos: Tools > Horror FPS > Demo > Story Skip.",
                "OK");
        }

        // ------------------------------------------------------------------ catálogo

        static void UpdateStoryCatalog(bool startHere)
        {
            GameCatalog catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
            bool isNew = catalog == null;
            if (isNew) catalog = ScriptableObject.CreateInstance<GameCatalog>();

            if (string.IsNullOrEmpty(catalog.mainMenuScene)) catalog.mainMenuScene = "MainMenu";
            if (string.IsNullOrEmpty(catalog.coreScene)) catalog.coreScene = "Core";
            if (string.IsNullOrEmpty(catalog.gameTitle)) catalog.gameTitle = "Huggable Horrors";

            UpsertLevel(catalog, StoryFactoryId, "Fábrica Abraço Quente", "Demo_Fabrica",
                "Toque em Interagir para pegar para um atalho; segure para mandar direto para a mochila.");
            UpsertLevel(catalog, StoryBasementId, "Porão da fábrica", "Demo_Porao",
                "Ele escuta. Correr no metal e na água faz muito mais barulho que andar agachado no tapete.");
            UpsertLevel(catalog, StoryYardId, "Pátio", "Demo_Patio",
                "Fim da linha.");

            if (startHere || string.IsNullOrEmpty(catalog.firstLevel)) catalog.firstLevel = StoryFactoryId;

            if (isNew) AssetDatabase.CreateAsset(catalog, CatalogPath);
            else EditorUtility.SetDirty(catalog);
        }

        // ------------------------------------------------------------------ pular capítulos (só no Play)

        [MenuItem(HorrorFPSMenu.Demo + "Story Skip/Para a ala das portas", false, HorrorFPSMenu.DemoOrder + 8)]
        static void SkipToWing()
        {
            StorySkip(StoryFactoryId, "ala",
                new string[] { VarFlashlight, VarMetNurse, VarWingKey },
                new string[] { "lanterna", "pilhas" });
        }

        [MenuItem(HorrorFPSMenu.Demo + "Story Skip/Para o porão", false, HorrorFPSMenu.DemoOrder + 9)]
        static void SkipToBasement()
        {
            StorySkip(StoryBasementId, SpawnPoint.DefaultId,
                new string[] { VarFlashlight, VarMetNurse, VarWingKey, VarDepot, VarFuse, VarStairs },
                new string[] { "lanterna", "pilhas", "demo_fusivel", "faca", "garrafa", "kit_medico" });
        }

        [MenuItem(HorrorFPSMenu.Demo + "Story Skip/Para a fuga (com o ursinho)", false, HorrorFPSMenu.DemoOrder + 10)]
        static void SkipToEscape()
        {
            StorySkip(StoryFactoryId, "do_porao",
                new string[] { VarFlashlight, VarMetNurse, VarWingKey, VarDepot, VarFuse, VarStairs, VarBasement, VarFuseIn, VarGenerator, VarTeddy },
                new string[] { "lanterna", "pilhas", "demo_primeiro_ursinho" });
        }

        /// <summary>Liga as variáveis dos capítulos anteriores, dá o equipamento ao primeiro jogador e viaja.</summary>
        static void StorySkip(string level, string spawn, string[] variables, string[] itemIds)
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Demo com história", "Os atalhos de capítulo só funcionam no Play: abra Demo_Fabrica, aperte Play e escolha o capítulo.", "OK");
                return;
            }
            for (int i = 0; i < variables.Length; i++) GameSession.SetBool(variables[i], true);

            if (PlayerContext.All.Count > 0)
            {
                InventoryOwner inventory = PlayerRef.Find<InventoryOwner>(PlayerContext.All[0]);
                if (inventory != null)
                {
                    for (int i = 0; i < itemIds.Length; i++)
                    {
                        ItemData data = ItemDatabase.Find(itemIds[i]);
                        if (data != null) inventory.AddItem(data, data.stackable ? 4 : 1);
                        else Debug.LogWarning("[Demo] Item não encontrado: " + itemIds[i] + " (rode o menu que cria a demo).");
                    }
                }
            }
            SceneDirector.GoToLevel(level, spawn);
        }
    }
}
