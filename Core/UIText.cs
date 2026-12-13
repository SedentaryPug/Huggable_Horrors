namespace HorrorFPS
{
    /// <summary>
    /// Todos os textos da interface num lugar só (facilita traduzir / trocar por um sistema de localização).
    /// </summary>
    public static class UIText
    {
        // Pausa
        public const string PauseTitle = "PAUSADO";
        public const string Resume = "Continuar";
        public const string Controls = "Controles";
        public const string Settings = "Opções";
        public const string QuitGame = "Sair do jogo";
        public const string Back = "Voltar";
        public const string LoadGame = "Carregar jogo";
        public const string MainMenuButton = "Menu principal";
        public const string ConfirmMainMenu = "Voltar ao menu principal? O progresso não salvo será perdido.";
        public const string ConfirmQuit = "Sair do jogo? O progresso não salvo será perdido.";
        public const string Yes = "Sim";
        public const string No = "Não";

        // Menu principal
        public const string NewGame = "Novo jogo";
        public const string ContinueGame = "Continuar";
        public const string LoadMenu = "Carregar";
        public const string OptionsMenu = "Opções";
        public const string ExitMenu = "Sair";
        public const string ConfirmNewGame = "Começar um novo jogo?";
        public const string ExitConfirmShort = "Sair do jogo?";

        // Salvar / carregar
        public const string SaveSlotsTitle = "SALVAR JOGO";
        public const string LoadSlotsTitle = "CARREGAR JOGO";
        public const string SlotName = "Slot {0}";
        public const string AutosaveSlotName = "Salvamento automático";
        public const string EmptySlot = "Vazio";
        public const string CorruptSlot = "Arquivo ilegível";
        public const string SlotSave = "Salvar";
        public const string SlotLoad = "Carregar";
        public const string SlotDelete = "Apagar";
        public const string ConfirmOverwrite = "Sobrescrever?";
        public const string ConfirmDelete = "Apagar?";
        public const string ConfirmLoad = "Carregar? (progresso não salvo será perdido)";
        public const string PlayTime = "Jogado: {0}";
        public const string PlayersCount = "{0} jogador(es)";
        public const string NoSaves = "Nenhum jogo salvo ainda.";
        public const string SaveGame = "Salvar jogo";
        public const string CannotSaveNow = "Não é possível salvar agora";
        public const string GameSaved = "Jogo salvo";
        public const string Autosaved = "Salvo automaticamente";
        public const string SaveFailed = "Falha ao salvar";
        public const string LoadFailed = "Falha ao carregar o jogo";

        // Fases / mundo
        public const string Loading = "Carregando...";
        public const string Enter = "Entrar";
        public const string Take = "Pegar";
        public const string PickedUp = "Pegou: {0}";
        public const string LockedNeedsKey = "Trancado. Procure a chave";

        // Inspeção (item novo, objeto do cenário) e teclado numérico
        public const string InspectNewItem = "ITEM NOVO";
        public const string InspectLeave = "Deixar";
        public const string InspectClose = "Fechar";
        public const string InspectHintItem = "{0}  Pegar     {1}  Deixar     Arrastar / analógico direito: girar     Roda: aproximar";
        public const string InspectHintObject = "Arrastar / analógico direito / setas: girar     Roda: aproximar     {0}  Fechar";
        public const string InspectPromptPad = "{0}  {1}";
        public const string Examine = "Examinar";
        public const string KeypadUse = "Usar teclado";
        public const string KeypadExit = "Sair do teclado";
        public const string KeypadPress = "Apertar";
        public const string KeypadClear = "Apagar";
        public const string KeypadConfirm = "Confirmar";
        public const string KeypadLocked = "Bloqueado ({0} s)";
        public const string KeypadWrong = "Código incorreto";
        public const string KeypadOpened = "Destrancado";
        public const string KeypadAlreadyOpen = "Já destrancado";

        // Cutscenes
        public const string HoldToSkip = "Segure {0} para pular";
        public const string Skipping = "Pulando...";

        // Fim de jogo
        public const string GameOverTitle = "VOCÊ MORREU";
        public const string LoadLastSave = "Carregar último save";

        // Controles
        public const string ControlsTitle = "CONTROLES";
        public const string ResetDefaults = "Restaurar padrão";
        public const string PressAKey = "Pressione uma tecla...";
        public const string RebindCancelHint = "Cancelar: {0}";
        public const string SwitchScheme = "Mostrando: {0}  (trocar)";
        public const string SchemeKeyboardMouse = "Teclado e Mouse";
        public const string SchemeGamepad = "Controle";
        public const string ControlsOwner = "Jogador {0}";

        // Opções
        public const string SettingsTitle = "OPÇÕES";
        public const string MouseSensitivity = "Sensibilidade do mouse";
        public const string GamepadSensitivity = "Sensibilidade do controle";
        public const string AutosaveEvery = "Autosave a cada";
        public const string AutosaveOff = "Desligado";
        public const string AutosaveMinutes = " min";
        public const string ProfileOf = "Perfil do jogador";
        public const string ProfilePlayer = "Jogador ";
        public const string ProfileSens = "  Sensibilidade (x)";
        public const string ProfileInvertY = "  Inverter Y";
        public const string ProfileInvertGlobal = "Como as Opções";
        public const string ProfileFov = "  Campo de visão (+/-)";
        public const string InvertY = "Inverter eixo Y";
        public const string PromptStyle = "Dica de interação";
        public const string PromptButton = "Botão + texto";
        public const string PromptIcon = "Somente ícone";
        public const string GrabMode = "Arrastar objetos";
        public const string CrouchMode = "Agachar";
        public const string ModeHold = "Segurar";
        public const string ModeToggle = "Alternar";
        public const string On = "Ligado";
        public const string Off = "Desligado";

        // Nomes das actions
        public static string ActionName(string action)
        {
            switch (action)
            {
                case InputNames.Move: return "Mover";
                case InputNames.Look: return "Olhar";
                case InputNames.Jump: return "Pular";
                case InputNames.Sprint: return "Correr";
                case InputNames.Crouch: return "Agachar";
                case InputNames.Interact: return "Interagir";
                case InputNames.Grab: return "Agarrar / Arrastar";
                case InputNames.Pause: return "Pausar";
                default: return action;
            }
        }

        public static string StatName(StatType type)
        {
            switch (type)
            {
                case StatType.Health: return "Vida";
                case StatType.Stamina: return "Fôlego";
                case StatType.Sanity: return "Sanidade";
                case StatType.Fear: return "Medo";
                case StatType.Durability: return "Integridade";
                default: return type.ToString();
            }
        }

        public static string CompositePart(string part)
        {
            switch (part)
            {
                case "up": return "Frente";
                case "down": return "Trás";
                case "left": return "Esquerda";
                case "right": return "Direita";
                case "negative": return "Afastar";
                case "positive": return "Aproximar";
                default: return part;
            }
        }

        // Interação / HUD
        public const string Interact = "Interagir";
        public const string Release = "Soltar";
        public const string Grab = "Arrastar";
        public const string Climb = "Subir";
        public const string LookAtLadder = "Olhe para a escada para subir";
        public const string LetGo = "Soltar";
        public const string TooHeavy = "Muito pesado";
        public const string Locked = "Trancado";
        public const string Open = "Abrir";
        public const string Close = "Fechar";
        public const string DeviceLost = "Controle desconectado";

        // Objetivos
        public const string ObjectivesButton = "Objetivos";
        public const string ObjectivesTitle = "OBJETIVOS";
        public const string ObjectivesHeader = "OBJETIVOS";
        public const string ObjectiveNew = "NOVO OBJETIVO";
        public const string ObjectiveDone = "OBJETIVO CONCLUÍDO";
        public const string ObjectiveFailed = "OBJETIVO FALHOU";
        public const string ObjectiveOptionalTag = "(opcional) ";
        public const string ObjectivesMore = "+{0} objetivo(s)";
        public const string NoObjectives = "Nenhum objetivo no momento";
        public const string ObjectivesActive = "EM ANDAMENTO";
        public const string ObjectivesDone = "CONCLUÍDOS";
        public const string ObjectivesFailedSection = "FALHARAM";
        public const string ObjectivesEmpty = "Nenhum objetivo ainda.";

        // Diário
        public const string JournalRead = "Ler";
        public const string JournalUnreadable = "Ilegível";
        public const string JournalUnlocked = "Novo registro (Inventário > Registros): {0}";
        public const string JournalAlready = "Já está no diário: {0}";
        public const string JournalKindNote = "Nota";
        public const string JournalKindDiary = "Diário";
        public const string JournalKindRecording = "Gravação";
        public const string JournalKindDocument = "Documento";
        public const string JournalHeaderNote = "NOTAS";
        public const string JournalHeaderDiary = "DIÁRIOS";
        public const string JournalHeaderRecording = "GRAVAÇÕES";
        public const string JournalHeaderDocument = "DOCUMENTOS";
        public const string RecordsHeader = "REGISTROS";
        public const string JournalEmpty = "Nenhum registro ainda.\nNotas, diários e gravações que você achar ficam guardados aqui.";
        public const string JournalCount = "{0} registro(s)";
        public const string JournalCountUnread = "{0} registro(s)  •  {1} novo(s)";
        public const string JournalNewTag = "● novo";
        public const string RecordsBack = "‹  Voltar às categorias";
        public const string RecordsCountTips = "{0} dica(s)";
        public const string RecordsPickCategory = "Escolha uma categoria à esquerda\npara ver tudo o que há nela.";
        public const string RecordsPickRecord = "Escolha um registro da lista para ler.";
        public const string RecordsDescDiary = "Páginas de diário que você encontrou.";
        public const string RecordsDescNote = "Bilhetes e anotações soltas.";
        public const string RecordsDescRecording = "Gravações para ouvir de novo.";
        public const string RecordsDescDocument = "Documentos e papéis que você guardou.";
        public const string RecordsDescHowTo = "As dicas de comandos do jogo.";
        public const string JournalReaderHint = "{0} fecha  •  W / S ou roda do mouse rolam o texto";
        public const string JournalReaderHintPad = "{0} fecha  •  Analógico direito rola o texto";
        // leitor de registros com páginas (imagem e texto)
        public const string ReaderRead = "{0}: ler";
        public const string ReaderShowImage = "{0}: ver a imagem";
        public const string ReaderPages = "{0}: páginas";
        public const string ReaderClick = "Clique";
        public const string ReaderPageKeysKeyboard = "A / D";

        // Ruído e visibilidade (agachar silencioso)
        public const string NoiseIndicator = "Indicadores de furtividade";
        public const string SoftDamageFx = "Efeitos de dano suaves";
        public const string AudioSection = "Áudio";
        public const string OpenAudio = "Abrir";
        public const string GameSection = "Jogo e acessibilidade";
        public const string Difficulty = "Dificuldade";
        public const string SprintMode = "Correr";
        public const string AimMode = "Mirar";
        public const string SoundSubtitles = "Legendas de som";
        public const string Photosensitive = "Modo fotossensível";
        public const string MasterVolume = "Volume geral";
        public const string MusicVolume = "Música";
        public const string AmbienceVolume = "Ambiente";
        public const string EffectsVolume = "Efeitos";
        public const string VoiceVolume = "Vozes";
        public const string InterfaceVolume = "Interface";
        public const string NoiseSilent = "Silencioso";
        public const string NoiseQuiet = "Baixo";
        public const string NoiseNormal = "Médio";
        public const string NoiseLoud = "Alto";
        public const string NoiseCrouched = "Agachado";
        public const string VisibilityHidden = "Escondido";
        public const string VisibilityLow = "Pouco visível";
        public const string VisibilityNormal = "Visível";
        public const string VisibilityHigh = "Muito visível";
        public const string VisibilityCrouched = "agachado";
        public const string VisibilityShadow = "na sombra";
        public const string VisibilityLit = "iluminado";
        public const string VisibilityLamp = "lanterna ligada";

        // Dicas / Como jogar
        public const string HowToPlayButton = "Como jogar";
        public const string HowToPlayTitle = "COMO JOGAR";
        public const string TipHeader = "DICA";
        public const string TipsOn = "Dicas na tela: Ligado";
        public const string TipsOnPause = "Dicas na tela: Ligado e pausa";
        public const string TipsOff = "Dicas na tela: Desligado";
        public const string TipContinue = "Aperte {0} para continuar";
        public const string TipsReplay = "Rever dicas";
        public const string TipsReplayDone = "As dicas vão aparecer de novo";
        public const string HowToPlayEmpty = "Nenhuma dica cadastrada.";
        public const string JournalHeaderHowTo = "COMO JOGAR";
        public const string JournalKindTip = "Dica";
        public const string TipsLabel = "Dicas na tela";
        public const string TipsValueOn = "Ligado";
        public const string TipsValueOnPause = "Ligado e pausa";
        public const string TipsValueOff = "Desligado";
        public const string TipsReplayButton = "Rever";
        public const string ObjectivesSummary = "{0} em andamento  •  {1} concluído(s)  •  {2} falharam";
        public const string ExitButton = "Sair";
        public const string ExitTitle = "SAIR";
        public const string KeyMoveKeyboard = "W A S D";
        public const string KeyMovePad = "Analógico esq.";
        public const string KeyLookKeyboard = "Mouse";
        public const string KeyLookPad = "Analógico dir.";
        public const string KeyScroll = "Scroll";
        public const string KeyDpadUpDown = "D-pad cima/baixo";
        public const string KeyDpadLeftRight = "D-pad esq./dir.";

        // Missões
        public const string QuestAccepted = "Missão aceita: {0}";
        public const string QuestReady = "Missão pronta para entregar: {0}";
        public const string QuestCompleted = "Missão concluída: {0}";
        public const string QuestFailed = "Missão falhou: {0}";
        public const string QuestAbandoned = "Missão abandonada: {0}";
        public const string QuestTurnInGoal = "volte para receber a recompensa";
        public const string QuestDelivered = "Entregou {0}x {1} ({2}/{3})";

        // Recompensas
        public const string RewardReceived = "Recebeu: {0}";
        public const string RewardSanity = "sanidade {0}";
        public const string RewardSanityAll = "sanidade {0} (todos)";
        public const string RewardHeal = "+{0} de vida";
        public const string RewardAlreadyOwned = "{0} (você já tem)";
        public const string RewardOnFloor = "{0} (no chão)";

        // Memória dos NPCs
        public const string MemoryAnnounce = "{0} vai se lembrar disso.";
        public const string MemoryAnnounceEveryone = "Isso vai ser lembrado.";

        // Comércio
        public const string ShopOpenVerb = "Negociar";
        public const string ShopClosed = "Fechado";
        public const string ShopRefused = "{0} não quer negociar com você.";
        public const string ShopBroken = "Esta oferta está mal configurada.";
        public const string ShopLocked = "Ainda não disponível.";
        public const string ShopSoldOut = "Esgotado.";
        public const string ShopAlreadyOwned = "Você já tem {0}.";
        public const string ShopMissing = "Falta: {0}.";
        public const string ShopPaymentFailed = "O pagamento falhou.";
        public const string ShopHealthTooLow = "Você precisa ficar com pelo menos {0} de vida.";
        public const string ShopSanityTooLow = "Você precisa ficar com pelo menos {0} de sanidade.";
        public const string ShopHealthName = "vida";
        public const string ShopSanityName = "sanidade";
        public const string ShopPriceHealth = "{0} de vida";
        public const string ShopPriceSanity = "{0} de sanidade";
        public const string ShopFree = "de graça";
        public const string ShopOfferFallback = "Oferta";
        public const string ShopExtraRecord = "um registro";
        public const string ShopBarterTitle = "TROCA — {0}";
        public const string ShopBuyTitle = "COMPRA — {0}";
        public const string ShopDeliveryTitle = "COMPRADO — ABRA ESPAÇO";
        public const string ShopBagLabel = "SUA MOCHILA";
        public const string ShopGoodsLabel = "MERCADORIA DE {0}";
        public const string ShopNothingForSale = "Nada à venda por enquanto.";
        public const string ShopMoreOffers = "ofertas {0}–{1} de {2}  (role para ver as outras)";
        public const string ShopAsksMore = "Está pedindo mais de você.";
        public const string ShopAsksLess = "Está facilitando para você.";
        public const string ShopStockLeft = "restam {0}";
        public const string ShopReady = "pronto para efetivar";
        public const string ShopWants = "Pede: {0}";
        public const string ShopPriceLine = "Preço: {0}";
        public const string ShopOfferContainer = "Bandeja de troca";
        public const string ShopPickupContainer = "Retirada";
        public const string ShopOfferTray = "Bandeja de troca";
        public const string ShopOfferTrayHint = "Ponha aqui o que é pedido.\nNada sai daqui sem efetivar a troca.";
        public const string ShopPickupTray = "Deixado para você";
        public const string ShopPickupTrayHint = "Depois de efetivar a troca,\na mercadoria aparece aqui.";
        public const string ShopBoughtTray = "Sua compra";
        public const string ShopBoughtTrayHint = "Tudo guardado.";
        public const string ShopPickAnOffer = "Escolha uma oferta à direita.";
        public const string ShopInHand = "(na sua mão)";
        public const string ShopConfirmBarter = "EFETIVAR TROCA";
        public const string ShopSeparate = "Separar o pedido";
        public const string ShopTakeAll = "PEGAR TUDO";
        public const string ShopBarterDone = "Troca feita.";
        public const string ShopStow = "Guardar na mochila";
        public const string ShopOfferThis = "Pôr na bandeja de troca";
        public const string ShopReturnItem = "Devolver à mochila";
        public const string ShopUnequipped = "Desequipado para a troca: {0}.";
        public const string ShopPickupOnlyOwn = "Aqui só fica o que foi deixado para você.";
        public const string ShopYouReceive = "VOCÊ RECEBE";
        public const string ShopPriceLabel = "PREÇO";
        public const string ShopYouHave = "você tem {0}";
        public const string ShopYourBalances = "Você tem —  {0}";
        public const string ShopBuy = "COMPRAR";
        public const string ShopConfirmBuy = "APERTE DE NOVO: PAGAR {0}";
        public const string ShopBuyDone = "Comprado.";
        public const string ShopBoughtNoRoom = "Não coube tudo: abra espaço na mochila.";
        public const string ShopArrange = "ARRUMAR A COMPRA ({0})";
        public const string ShopArrangeHint = "Arraste, gire e organize a mochila. Para abrir espaço, use \"Jogar fora\" no menu do item. O que ficar de fora cai no chão ao sair.";
        public const string ShopBackToShop = "VOLTAR À LOJA";
        public const string ShopLeave = "SAIR";
        public const string ShopNoRoom = "Sem espaço para {0}.";
        public const string ShopLeftOnFloor = "Ficou no chão: {0}.";

        // pegar do chão (toque = atalho, segurar = mochila)
        public const string PickupHoldHint = "segure para guardar direto na mochila";
        public const string PickedToHotbar = "Pegou: {0}  (atalho {1})";
        public const string PickedHotbarFull = "Atalhos cheios: {0} foi para a mochila";
        public const string PickedToBag = "Na mochila: {0}";
    }
}
