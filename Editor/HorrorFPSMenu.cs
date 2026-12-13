namespace HorrorFPS
{
    /// <summary>
    /// Onde cada menu do framework mora em Tools > Horror FPS. Todo [MenuItem] do projeto usa estas constantes,
    /// então a árvore de menus inteira é decidida AQUI, em um lugar só.
    ///
    /// Menu novo: escolha a área (Player, Items, Dialogue, Animation, Enemy (Stalker), Hurtbox, Revive, Objectives, Journal, Tutorials, Audio, World (Levels), Performance, Demo, Project), use o caminho dela e
    /// some um número à ordem da área para o item ficar na posição certa:
    ///     [MenuItem(HorrorFPSMenu.Stalker + "Meu Menu Novo", false, HorrorFPSMenu.StalkerOrder + 10)]
    /// Área nova: acrescente o caminho e uma ordem aqui (de 10 em 10 as áreas se mantêm juntas, sem separadores soltos).
    /// Não coloque número no nome do menu: ele não serve de ordem (a ordem é o 3º argumento) e quebra toda vez que alguém insere um item.
    ///
    /// Cuidado: "Tools/Horror FPS/..." só pode ser usado dentro de uma pasta Editor (UnityEditor não existe no build do jogo).
    /// </summary>
    public static class HorrorFPSMenu
    {
        public const string Root = "Tools/Horror FPS/";

        // ------------------------------------------------------------------ áreas (submenus)
        public const string Player    = Root + "Player/";      // prefab do jogador, módulos, inventário inicial, personagens
        public const string Items     = Root + "Items/";       // itens
        public const string Dialogue  = Root + "Dialogue/";    // diálogos
        public const string Animation = Root + "Animation/";   // corpo animado, controller, Mixamo
        public const string Stalker   = Root + "Enemy/";       // inimigo (perseguidor): New Enemy, exemplo, árvore de comportamento, rotas
        public const string Hurtbox   = Root + "Hurtbox/";     // zonas de dano
        public const string Revive    = Root + "Revive/";      // reanimação em co-op
        public const string Objectives = Root + "Objectives/"; // objetivos da partida (catálogo, ações em cena)
        public const string Quests     = Root + "Quests/";     // missões, recompensas e memória dos NPCs
        public const string Journal   = Root + "Journal/";     // diário (catálogo, nota em cena, ações para eventos)
        public const string Shops     = Root + "Shops/";       // comércio: lojas de compra e de troca
        public const string Tutorials = Root + "Tutorials/";   // dicas de tutorial (catálogo, volumes, reiniciar dicas vistas)
        public const string Audio    = Root + "Audio/";      // música e ambiente por área, passos por piso, rádio
        public const string Levels   = Root + "World/";      // mundo: luz que falha, atalhos, alavancas, zonas de visibilidade, pisos, superfícies e níveis novos
        public const string Performance = Root + "Performance/"; // LOD, relatório da cena, medidor na tela
        public const string Demo      = Root + "Demo/";        // jogo de demonstração e exemplos prontos
        public const string Project   = Root + "Project/";     // conferência do projeto (validador de itens, save, diário, cenas e prefabs)

        // ------------------------------------------------------------------ ordem das áreas (3º argumento do [MenuItem])
        public const int PlayerOrder    = 10;
        public const int ItemsOrder     = 20;
        public const int DialogueOrder  = 30;
        public const int AnimationOrder = 40;
        public const int StalkerOrder   = 50;   // 50 a 64 (em uso: +0 a +16)
        public const int HurtboxOrder   = 60;
        public const int ReviveOrder    = 70;
        public const int ObjectivesOrder = 80;
        public const int QuestsOrder    = 82;   // 82 a 84, entre Objetivos e Diário
        public const int JournalOrder   = 85;   // 85 a 87, entre Objetivos e Dicas
        public const int ShopsOrder     = 88;   // 88 e 89, entre Diário e Dicas
        public const int TutorialsOrder = 90;
        public const int AudioOrder     = 95;   // 95 a 99, entre Dicas e Níveis
        public const int LevelsOrder    = 100;  // 100 a 110 (em uso: +0 a +10), entre Áudio e Demo
        public const int PerformanceOrder = 105; // 105 a 107, entre Níveis e Demo
        public const int DemoOrder      = 110;
        public const int ProjectOrder   = 120;  // 120 a 129, depois de Demo
    }
}
