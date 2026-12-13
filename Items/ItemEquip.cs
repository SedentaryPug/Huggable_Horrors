using System;
using UnityEngine;

namespace HorrorFPS
{
    public enum EquipKind
    {
        None = 0,        // sem comportamento próprio (vale o jeito antigo: a ação principal do item)
        Flashlight = 1,  // lanterna (item de mão): liga/desliga com o botão da mão, bateria, pisca quando fraca
        Melee = 2,       // arma branca: golpe com dano na frente da câmera, durabilidade opcional
        Firearm = 3,     // arma de fogo: carregador, munição da mochila, recarga, coice, barulho
        Throwable = 4,   // arremessável: garrafa, sinalizador, rádio. Segurar o botão carrega a força, soltar joga (uma unidade por vez)
        Spray = 5        // jato (extintor): segurar o botão solta a fumaça na frente, gasta a carga e atordoa o monstro que ela pega
    }

    /// <summary>O que o objeto jogado faz (EquipKind.Throwable). Todos viram "isca" para o monstro: o som sai do objeto, não do jogador.</summary>
    public enum ThrowEffect
    {
        Shatter = 0,   // garrafa: quebra ao bater e faz um barulho forte, uma vez só
        Flare = 1,     // sinalizador: acende ao ser jogado, queima com luz vermelha e chama o monstro até apagar
        Radio = 2,     // rádio: começa a tocar quando cai e chama o monstro até a bateria acabar
        Trap = 3       // armadilha: o item jogado se planta onde cai e arma sozinho (vira uma BearTrap: dano, prende e faz barulho)
    }

    /// <summary>Peso do item nas mãos: decide o que dá para fazer segurando com uma mão só.</summary>
    public enum HandGrip
    {
        Auto = 0,   // arma de fogo de vários projéteis ou automática = pesada; o resto = leve
        Light = 1,  // uma mão sem problemas (faca, pistola)
        Heavy = 2   // espingarda, rifle, taco: com uma mão só não recarrega, o coice é muito mais forte e a arma pode escapar da mão
    }

    /// <summary>
    /// Outro jeito de usar o mesmo item (ItemEquip.styles): a espingarda vira arma de golpe (coronhada), a arma automática passa a
    /// atirar um tiro por vez... O jogador troca com V (ou segurando R / D-pad baixo). O estilo atual fica na instância do item
    /// (contador EquipState.Style), então vai para o save e acompanha o item se ele for largado e pego de novo.
    /// </summary>
    [Serializable]
    public class EquipStyle
    {
        [Tooltip("Nome do estilo, mostrado na tela ao trocar (ex.: 'Coronhada').")]
        public string label = "Coronhada";
        [Tooltip("Como o item é usado neste estilo. Arma branca: golpe (toque = fraco, segurar = forte). Arma de fogo: muda o modo de tiro. Arremessável: o item passa a ser jogado (usa os campos de arremesso do item). Jato: usa os campos de jato do item (extintor). Lanterna e Nenhum não valem como estilo (fica o normal).")]
        public EquipKind kind = EquipKind.Melee;

        [Header("Na mão")]
        [Tooltip("Soma à posição normal do modelo na mão neste estilo (X direita, Y cima, Z frente).")]
        public Vector3 heldPositionOffset = Vector3.zero;
        [Tooltip("Soma à rotação normal do modelo neste estilo. Ex.: (0, 180, 0) vira a arma de costas, com a coronha para a frente.")]
        public Vector3 heldEulerOffset = Vector3.zero;

        [Header("Golpe (estilo arma branca)")]
        public float damage = 20f;
        [Tooltip("Alcance do golpe em metros.")]
        public float range = 1.8f;
        [Tooltip("Largura do golpe (raio da esfera lançada para a frente).")]
        public float hitRadius = 0.35f;
        [Tooltip("Duração do golpe fraco (o forte dura mais, como na arma branca).")]
        public float swingSeconds = 0.65f;
        [Tooltip("Raio do barulho do golpe (metros).")]
        public float noise = 8f;
        [Tooltip("Liga o golpe forte (segurar o botão e soltar).")]
        public bool heavyAttack = true;
        [Tooltip("Som do golpe que acerta. Vazio = som gerado por código.")]
        public AudioClip hitSound;

        [Header("Disparo acidental (só se o item for arma de fogo)")]
        [Tooltip("Chance (0..1) de a arma disparar sozinha a cada golpe, SE houver bala no carregador. Gasta a bala, faz o barulho do tiro e o tiro pode acertar qualquer um, até outro jogador. 0 = nunca.")]
        [Range(0f, 1f)] public float misfireChance = 0.15f;
        [Tooltip("O golpe forte multiplica a chance por este valor.")]
        public float heavyMisfireMultiplier = 1.5f;
        [Tooltip("Marcado: só pode disparar quando o golpe ACERTA alguma coisa. Desmarcado: qualquer golpe (até no ar).")]
        public bool misfireOnlyOnHit = false;
        [Tooltip("Marcado: o tiro acidental sai para TRÁS (o cano aponta para trás na coronhada). Desmarcado: sai para a frente.")]
        public bool misfireBackward = true;
        [Tooltip("Chance (0..1) de o tiro acidental acertar QUEM SEGURA a arma. Quando não acerta, segue na direção acima. 0 = nunca fere o próprio jogador.")]
        [Range(0f, 1f)] public float selfHitChance = 0.3f;
        [Tooltip("Dano em quem segura = dano da arma x projéteis x este valor.")]
        public float selfDamageMultiplier = 0.5f;

        [Header("Tiro (estilo arma de fogo)")]
        [Tooltip("Neste estilo, segurar o botão continua atirando.")]
        public bool automatic = false;
        [Tooltip("Tiros por segundo neste estilo (0 = o mesmo do normal).")]
        public float shotsPerSecond = 0f;
        [Tooltip("Multiplica a dispersão neste estilo (1 = igual).")]
        public float spreadMultiplier = 1f;
    }

    /// <summary>
    /// Comportamento de um item quando EQUIPADO (campo 'equip' do ItemData). O estado (munição no carregador, bateria,
    /// durabilidade, lanterna ligada) fica na instância do item e vai para o save.
    /// Controles: botão esquerdo / LT usa o item da mão esquerda e botão direito / RT o da mão direita (com duas mãos, qualquer um, menos arma de fogo);
    /// arma branca: toque = golpe fraco, segurar o botão e soltar = golpe forte; arremessável: segurar carrega a força, soltar joga;
    /// G segura o item com as duas mãos (com um em cada mão: toque = direita, segurar = esquerda); arma de fogo nas duas mãos: direito / LT segurado foca, esquerdo / RT atira;
    /// R recarrega; a lanterna é item de mão e liga/desliga com o botão da mão em que está.
    /// </summary>
    [Serializable]
    public class ItemEquip
    {
        public EquipKind kind;
        [Tooltip("Peso nas mãos. Auto: arma de fogo de vários projéteis ou automática conta como pesada.")]
        public HandGrip grip = HandGrip.Auto;
        [Tooltip("Com o item equipado, o jogador não consegue agarrar e arrastar objetos (o botão esquerdo / RT passa a ser do item). Desmarque em itens que não usam esse botão. (A lanterna usa o botão da mão para ligar, então sempre bloqueia o arrastar.)")]
        public bool blocksGrab = true;

        // ---- na mão
        [Tooltip("Modelo mostrado na mão. Vazio = o modelo de inspeção do item (ou o do mundo).")]
        public GameObject heldPrefab;
        [Tooltip("Posição do modelo em relação à câmera (X direita, Y cima, Z frente).")]
        public Vector3 heldPosition = new Vector3(0.22f, -0.2f, 0.45f);
        [Tooltip("Rotação do modelo na mão. Os modelos de exemplo ficam deitados no eixo X: (0, -90, 0) aponta para a frente.")]
        public Vector3 heldEuler = Vector3.zero;
        public float heldScale = 1f;

        // ---- braços de primeira pessoa (FirstPersonArms) e corpo visto pelos outros
        [Tooltip("Braços de primeira pessoa: onde fica o meio da palma da mão que SEGURA o item, em metros, a partir do ponto do item na mão. " +
                 "Eixos da câmera (X direita, Y cima, Z frente) e girados junto com o estilo de uso. Escrito para a mão DIREITA (a esquerda é o espelho). Ajuste no Play.")]
        public Vector3 handGripPosition = Vector3.zero;
        [Tooltip("Giro da mão que segura (graus). Zero = 'aperto de mão': dedos para a frente, polegar para cima, palma para o meio da tela.")]
        public Vector3 handGripEuler = Vector3.zero;
        [Tooltip("Duas mãos (G) ou item carregado com as duas mãos: onde fica a palma da OUTRA mão, que apoia (escrito para a mão esquerda apoiando o item da direita).")]
        public Vector3 supportGripPosition = new Vector3(-0.02f, -0.05f, 0.14f);
        [Tooltip("Giro da mão que apoia (graus). O padrão (0, 0, 70) deixa a palma virada para cima, por baixo do item.")]
        public Vector3 supportGripEuler = new Vector3(0f, 0f, 70f);
        [Tooltip("Corpo visto pelos OUTROS jogadores: posição do modelo do item em relação ao osso da mão do corpo (metros).")]
        public Vector3 bodyHeldPosition = Vector3.zero;
        [Tooltip("Corpo visto pelos outros: rotação do modelo do item em relação ao osso da mão do corpo.")]
        public Vector3 bodyHeldEuler = Vector3.zero;

        // ---- geral
        [Tooltip("Dano por golpe, ou por projétil (arma de fogo). Vai para IDamageable (StatsComponent) e para HitTarget.")]
        public float damage = 25f;
        [Tooltip("Alcance em metros (golpe ou tiro).")]
        public float range = 2f;
        [Tooltip("Raio do barulho (metros) ouvido por inimigos (NoiseSystem).")]
        public float noise = 10f;
        [Tooltip("Som do golpe/tiro/clique. Vazio = som gerado por código.")]
        public AudioClip useSound;

        // ---- lanterna
        public float lightRange = 22f;
        [Range(10f, 120f)] public float lightAngle = 60f;
        public float lightIntensity = 2.6f;
        public Color lightColor = new Color(1f, 0.93f, 0.76f, 1f);
        [Tooltip("Segundos de luz que a bateria dura (0 = nunca acaba). As pilhas do inventário recarregam.")]
        public int batterySeconds = 360;

        // ---- arma branca
        [Tooltip("Duração do golpe (o dano acontece no meio do movimento).")]
        public float swingSeconds = 0.55f;
        [Tooltip("Largura do golpe (raio da esfera lançada para a frente).")]
        public float hitRadius = 0.35f;
        [Tooltip("Golpes que acertam algo antes de quebrar (0 = não quebra).")]
        public int durability;
        [Tooltip("Liga o golpe forte: um toque dá o golpe FRACO (rápido) e segurar o botão carrega o golpe FORTE, que sai ao soltar. Desligado: o golpe sai assim que aperta.")]
        public bool heavyAttack = true;
        [Tooltip("Segundos segurando o botão para o golpe contar como forte (soltar antes dá o golpe fraco).")]
        public float heavyHoldSeconds = 0.3f;
        [Tooltip("Dano do golpe forte = dano x este valor. O golpe forte também alcança um pouco mais largo.")]
        public float heavyDamageMultiplier = 1.8f;
        [Tooltip("O golpe forte dura este tanto a mais que o fraco (1,5 = 50% mais lento).")]
        public float heavySwingMultiplier = 1.5f;
        [Tooltip("O barulho do golpe forte = barulho x este valor.")]
        public float heavyNoiseMultiplier = 1.4f;
        [Tooltip("Durabilidade gasta por golpe forte que acerta (o fraco gasta 1).")]
        public int heavyDurabilityCost = 2;

        // ---- arma de fogo
        public float shotsPerSecond = 3f;
        [Tooltip("Segurar o botão continua atirando.")]
        public bool automatic;
        [Tooltip("Projéteis por disparo (espingarda = vários).")]
        public int pellets = 1;
        [Tooltip("Dispersão máxima em graus.")]
        public float spread = 0.6f;
        public int magazineSize = 9;
        [Tooltip("Item da mochila consumido ao recarregar. Vazio = munição infinita.")]
        public ItemData ammoItem;
        public float reloadSeconds = 1.6f;
        [Tooltip("Força do coice na cabeça (0..1).")]
        [Range(0f, 1f)] public float recoil = 0.7f;
        public AudioClip emptySound;
        public AudioClip reloadSound;

        [Header("Mira (botão direito / LT, segurando)")]
        [Tooltip("Campo de visão ao mirar (0 = sem zoom). O campo de visão normal vem da câmera do jogador.")]
        public float aimFov = 50f;
        [Tooltip("Posição do modelo ao mirar, em relação à câmera (X direita, Y cima, Z frente).")]
        public Vector3 aimPosition = new Vector3(0f, -0.14f, 0.42f);
        [Tooltip("Multiplica a dispersão ao mirar (0 = tiro certeiro, 1 = igual a sem mirar).")]
        [Range(0f, 1f)] public float aimSpreadMultiplier = 0.3f;
        [Tooltip("Tempo para entrar na mira, em segundos.")]
        public float aimSeconds = 0.15f;

        [Header("Precisão (a mira na tela mostra esta abertura)")]
        [Tooltip("Dispersão que cada tiro soma, em graus. Atirar em sequência abre a mira; parar de atirar fecha.")]
        public float bloomPerShot = 0.5f;
        [Tooltip("Limite da dispersão somada pelos tiros seguidos, em graus.")]
        public float bloomMax = 3f;
        [Tooltip("Quanto a dispersão dos tiros seguidos fecha por segundo (graus) depois que para de atirar. A mão tremendo fecha mais devagar.")]
        public float bloomRecover = 4f;
        [Tooltip("Dispersão somada correndo, em graus (andando conta cerca de metade, agachado ou parado = 0, no ar = tudo). Mirando conta menos.")]
        public float moveSpread = 1.2f;

        [Header("Arma pesada com uma mão só")]
        [Tooltip("A dispersão fica x este valor quando a arma PESADA é segurada com uma mão só (1 = igual).")]
        public float oneHandSpreadMultiplier = 2f;
        [Tooltip("O coice fica x este valor com uma mão só. Passando de 1 o coice é exagerado: a câmera e o modelo na mão sobem mais.")]
        public float oneHandRecoilMultiplier = 2f;
        [Tooltip("Chance (0..1) de a arma escapar da mão a cada tiro com uma mão só. Sobe até 50% com a mão tremendo. 0 = nunca escapa.")]
        [Range(0f, 1f)] public float oneHandDropChance = 0.2f;

        // ---- arremessável (garrafa, sinalizador, rádio)
        [Tooltip("O que o objeto jogado faz: Garrafa (quebra e faz barulho), Sinalizador (queima e chama) ou Rádio (toca e chama).")]
        public ThrowEffect throwEffect = ThrowEffect.Shatter;
        [Tooltip("Modelo do objeto jogado. Vazio = o modelo da mão (ou do mundo, ou um bloco simples).")]
        public GameObject throwPrefab;
        [Tooltip("Velocidade do arremesso com a força cheia, em metros por segundo.")]
        public float throwSpeed = 13f;
        [Tooltip("Segundos segurando o botão até a força cheia. Um toque rápido joga fraco (perto).")]
        public float throwChargeSeconds = 0.55f;
        [Tooltip("Força do toque rápido, de 0 a 1 (a força cheia vale 1).")]
        [Range(0f, 1f)] public float throwMinPower = 0.35f;
        [Tooltip("Quanto o arremesso sobe em relação ao olhar (0 = reto, 0,3 = arco suave).")]
        public float throwArc = 0.22f;
        [Tooltip("Raio do barulho (metros) quando o objeto bate em algo. É isto que a garrafa faz. 0 = sem barulho de impacto.")]
        public float throwNoise = 28f;
        [Tooltip("Som da batida. Vazio = som gerado por código (vidro, para a garrafa).")]
        public AudioClip throwImpactSound;
        [Tooltip("Por quantos segundos o objeto continua chamando depois de jogado (sinalizador queimando, rádio tocando). 0 = só o barulho do impacto.")]
        public float lureSeconds = 0f;
        [Tooltip("Raio de cada chamado do objeto, em metros.")]
        public float lureNoise = 20f;
        [Tooltip("Segundos entre um chamado e outro enquanto o objeto está ativo.")]
        public float lureInterval = 2.5f;
        [Tooltip("Som que o objeto toca enquanto está ativo (em laço). Vazio = chiado do sinalizador ou estática de rádio, gerados por código.")]
        public AudioClip lureSound;
        [Tooltip("Marcado: o monstro SEMPRE vai investigar (como um barulho de história). Desmarcado: ele aprende que este objeto é isca depois de algumas viagens em vão e passa a ignorá-lo.")]
        public bool lureAlwaysInvestigate;
        [Tooltip("Nome da fonte no aprendizado do monstro. Vazio = o id do item (todas as garrafas ensinam a mesma coisa).")]
        public string lureKey = "";
        [Tooltip("Sinalizador: cor, alcance e intensidade da luz.")]
        public Color flareColor = new Color(1f, 0.28f, 0.16f, 1f);
        public float flareRange = 15f;
        public float flareIntensity = 3.2f;
        [Tooltip("Dano no que o objeto jogado acertar na PRIMEIRA batida (monstro, jogador, caixa). 0 = só distrai.")]
        public float throwDamage = 0f;

        // ---- extras de arma branca
        [Tooltip("Dano em QUEM SEGURA quando o item quebra na mão (o caco de vidro corta a mão). 0 = nada.")]
        public float breakSelfDamage = 0f;
        [Tooltip("Chance (0..1) de cada golpe que acerta abrir um sangramento no alvo (só quem tem vida: monstro, jogador).")]
        [Range(0f, 1f)] public float bleedChance = 0f;
        [Tooltip("Dano por segundo do sangramento.")]
        public float bleedDamagePerSecond = 2f;
        [Tooltip("Quanto tempo o sangramento dura (segundos). Um sangramento novo no mesmo alvo renova o tempo.")]
        public float bleedSeconds = 5f;
        [Tooltip("Machado: corta madeira. Contra um Breakable marcado como madeira o dano é multiplicado por 'Wood Damage Multiplier' (as outras armas fazem o dano reduzido do próprio Breakable).")]
        public bool chopsWood;
        public float woodDamageMultiplier = 3f;

        // ---- jato (EquipKind.Spray, ou estilo Jato: extintor)
        [Tooltip("Alcance do jato em metros.")]
        public float sprayRange = 4.5f;
        [Tooltip("Abertura do cone do jato, em graus.")]
        [Range(5f, 60f)] public float sprayAngle = 22f;
        [Tooltip("Segundos de jato que a carga dura (0 = não acaba).")]
        public float spraySeconds = 8f;
        [Tooltip("Segundos que o monstro fica atordoado (parado e cego) depois de pego pelo jato.")]
        public float sprayStunSeconds = 3f;
        [Tooltip("Raio do barulho do jato (metros), repetido enquanto o botão está apertado.")]
        public float sprayNoise = 12f;
        public Color sprayColor = new Color(0.92f, 0.94f, 0.96f, 1f);

        // ---- chama (lanterna do tipo isqueiro)
        [Tooltip("Luz de chama (ponto alaranjado tremendo) no lugar do feixe da lanterna. A 'bateria' vira o fluido do isqueiro.")]
        public bool flame;
        [Tooltip("Onde fica a chama, em metros, no espaço do modelo na mão (o pavio).")]
        public Vector3 flamePoint = new Vector3(0f, 0.04f, 0f);
        [Tooltip("Filho do modelo que abre ao acender (a tampa do isqueiro). Procura pelo nome (contém). Vazio = nenhum.")]
        public string lidChild = "Tampa";
        [Tooltip("Giro da tampa aberta, somado ao giro fechado.")]
        public Vector3 lidOpenEuler = new Vector3(0f, 0f, 105f);
        [Tooltip("Aceso, acende velas, tochas e pavios (componente Lightable) que o jogador olha e usa.")]
        public bool ignites = true;

        // ---- estilos de uso (tecla V)
        [Tooltip("Nome do jeito normal de usar o item, mostrado ao voltar para ele (ex.: 'Tiro').")]
        public string baseStyleLabel = "Normal";
        [Tooltip("Outros jeitos de usar este item. V (ou segurar R / D-pad baixo) passa para o próximo; depois do último, volta ao normal. Vazio = o item só tem o jeito normal.")]
        public EquipStyle[] styles;
        [Tooltip("Duração da animação de troca de estilo, em segundos (a mão fica ocupada; mãos trêmulas demoram mais).")]
        public float styleSwitchSeconds = 0.7f;

        [NonSerialized] ItemEquip[] resolvedStyles;

        /// <summary>True se o item solta jato (é do tipo Jato ou tem um estilo Jato).</summary>
        public bool HasSpray
        {
            get
            {
                if (kind == EquipKind.Spray) return true;
                if (styles != null)
                    for (int i = 0; i < styles.Length; i++)
                        if (styles[i] != null && styles[i].kind == EquipKind.Spray) return true;
                return false;
            }
        }

        /// <summary>True se o item tem outro jeito de usar além do normal.</summary>
        public bool HasStyles { get { return styles != null && styles.Length > 0; } }

        /// <summary>Quantos jeitos de usar existem, contando o normal.</summary>
        public int StyleCount { get { return 1 + (styles != null ? styles.Length : 0); } }

        /// <summary>Nome do estilo 'index' (0 = normal).</summary>
        public string StyleLabel(int index)
        {
            if (index <= 0 || styles == null || index > styles.Length || styles[index - 1] == null) return baseStyleLabel;
            return styles[index - 1].label;
        }

        /// <summary>Dados do estilo 'index' (0 ou inválido = nulo, o jeito normal).</summary>
        public EquipStyle GetStyle(int index)
        {
            if (index <= 0 || styles == null || index > styles.Length) return null;
            return styles[index - 1];
        }

        /// <summary>
        /// O equipamento como ele se comporta no estilo 'index': 0 = este mesmo objeto; os outros são cópias deste com os valores do
        /// estilo por cima (tipo, pose na mão, golpe ou modo de tiro). As cópias são guardadas para não criar lixo a cada quadro.
        /// </summary>
        public ItemEquip ForStyle(int index)
        {
            EquipStyle s = GetStyle(index);
            if (s == null) return this;
            if (resolvedStyles == null || resolvedStyles.Length != styles.Length) resolvedStyles = new ItemEquip[styles.Length];
            ItemEquip c = resolvedStyles[index - 1];
            if (c != null) return c;

            c = (ItemEquip)MemberwiseClone();
            c.styles = null;
            c.resolvedStyles = null;
            c.heldPosition = heldPosition + s.heldPositionOffset;
            c.heldEuler = heldEuler + s.heldEulerOffset;
            if (s.kind == EquipKind.Melee)
            {
                c.kind = EquipKind.Melee;
                c.grip = HandGrip.Light;            // golpear com a arma não tem a penalidade de arma pesada numa mão só
                c.damage = s.damage;
                c.range = s.range;
                c.hitRadius = s.hitRadius;
                c.swingSeconds = s.swingSeconds;
                c.noise = s.noise;
                c.heavyAttack = s.heavyAttack;
                c.durability = 0;                   // a coronhada não gasta a arma
                c.useSound = s.hitSound;
            }
            else if (s.kind == EquipKind.Throwable)
            {
                c.kind = EquipKind.Throwable;      // os campos de arremesso são os do próprio item (o caco de vidro vira arremesso)
                c.durability = 0;
            }
            else if (s.kind == EquipKind.Spray)
            {
                c.kind = EquipKind.Spray;          // os campos de jato são os do próprio item (o extintor solta o jato)
                c.durability = 0;
            }
            else if (s.kind == EquipKind.Firearm && kind == EquipKind.Firearm)
            {
                c.automatic = s.automatic;
                if (s.shotsPerSecond > 0f) c.shotsPerSecond = s.shotsPerSecond;
                c.spread = spread * Mathf.Max(0f, s.spreadMultiplier);
            }
            resolvedStyles[index - 1] = c;
            return c;
        }

        /// <summary>Esquece as cópias dos estilos (chame se mudar os estilos por código com o jogo rodando).</summary>
        public void ClearStyleCache() { resolvedStyles = null; }

        /// <summary>True se o item é pesado (ver HandGrip): com uma mão só não recarrega.</summary>
        public bool IsHeavy
        {
            get
            {
                if (grip == HandGrip.Heavy) return true;
                if (grip == HandGrip.Light) return false;
                return kind == EquipKind.Firearm && (pellets > 1 || automatic);
            }
        }
    }

    /// <summary>Estado de um equipamento guardado na instância do item (contadores e flags) e textos para a interface.</summary>
    public static class EquipState
    {
        public const string Ready = "eq_init";
        public const string Lit = "ligada";          // mesma flag usada nas descrições e no hotspot da lanterna de exemplo
        public const string Battery = "battery";
        public const string Ammo = "ammo";
        public const string Durability = "dur";
        public const string Style = "style";        // estilo de uso atual (0 = normal; ver ItemEquip.styles)
        public const string Spray = "spray";        // carga do jato, em décimos de segundo (extintor)

        public static bool Has(ItemData d, EquipKind k) { return d != null && d.equip != null && d.equip.kind == k; }

        /// <summary>Índice do estilo de uso atual do item (0 = o normal). Sempre válido para os estilos do item.</summary>
        public static int StyleOf(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null || !it.data.equip.HasStyles) return 0;
            int s = it.GetCounter(Style);
            return s < 0 || s >= it.data.equip.StyleCount ? 0 : s;
        }

        /// <summary>O equipamento como o item se comporta agora (no estilo atual). Nulo se o item não tem equipamento.</summary>
        public static ItemEquip Effective(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return null;
            return it.data.equip.ForStyle(StyleOf(it));
        }

        /// <summary>Nome do estilo atual ("" se o item só tem o jeito normal).</summary>
        public static string StyleLabel(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null || !it.data.equip.HasStyles) return "";
            return it.data.equip.StyleLabel(StyleOf(it));
        }

        /// <summary>Dá o estado inicial (carregador cheio, bateria cheia...) na primeira vez que o item é usado.</summary>
        public static void Ensure(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null || it.HasFlag(Ready)) return;
            ItemEquip e = it.data.equip;
            switch (e.kind)
            {
                case EquipKind.Flashlight: if (e.batterySeconds > 0) it.SetCounter(Battery, e.batterySeconds); break;
                case EquipKind.Firearm: it.SetCounter(Ammo, Mathf.Max(0, e.magazineSize)); break;
                case EquipKind.Melee: if (e.durability > 0) it.SetCounter(Durability, e.durability); break;
            }
            if (e.HasSpray && e.spraySeconds > 0f) it.SetCounter(Spray, SprayFull(e));
            it.SetFlag(Ready);
        }

        public static int AmmoOf(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return 0;
            return it.HasFlag(Ready) ? it.GetCounter(Ammo) : Mathf.Max(0, it.data.equip.magazineSize);
        }

        public static int BatteryOf(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return 0;
            return it.HasFlag(Ready) ? it.GetCounter(Battery) : it.data.equip.batterySeconds;
        }

        /// <summary>Carga cheia do jato, em décimos de segundo.</summary>
        public static int SprayFull(ItemEquip e) { return e == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(e.spraySeconds * 10f)); }

        /// <summary>Carga do jato que resta, em décimos de segundo.</summary>
        public static int SprayOf(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return 0;
            return it.HasFlag(Ready) ? it.GetCounter(Spray) : SprayFull(it.data.equip);
        }

        public static int DurabilityOf(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return 0;
            return it.HasFlag(Ready) ? it.GetCounter(Durability) : it.data.equip.durability;
        }

        /// <summary>Texto curto do estado (para o painel de informações do inventário). Vazio se o item não tem estado.</summary>
        public static string Status(ItemInstance it)
        {
            if (it == null || it.data == null || it.data.equip == null) return "";
            ItemEquip e = it.data.equip;
            string style = e.HasStyles ? "  •  " + StyleLabel(it) : "";
            if (e.HasSpray && e.spraySeconds > 0f)
                style = "  •  Carga " + Mathf.RoundToInt(100f * SprayOf(it) / SprayFull(e)) + "%" + style;
            switch (e.kind)
            {
                case EquipKind.Firearm:
                    return "Carregador " + AmmoOf(it) + "/" + e.magazineSize + style;
                case EquipKind.Flashlight:
                    if (e.flame)
                    {
                        if (e.batterySeconds <= 0) return it.HasFlag(Lit) ? "aceso" : "apagado";
                        return "Fluido " + Mathf.RoundToInt(100f * BatteryOf(it) / Mathf.Max(1, e.batterySeconds)) + "%" + (it.HasFlag(Lit) ? "  •  aceso" : "");
                    }
                    if (e.batterySeconds <= 0) return it.HasFlag(Lit) ? "ligada" : "desligada";
                    return "Bateria " + Mathf.RoundToInt(100f * BatteryOf(it) / Mathf.Max(1, e.batterySeconds)) + "%" + (it.HasFlag(Lit) ? "  •  ligada" : "");
                case EquipKind.Melee:
                    if (e.durability > 0) return "Durabilidade " + DurabilityOf(it) + "/" + e.durability + style;
                    return style.Length > 5 ? style.Substring(5) : "";
                case EquipKind.Throwable:
                    return "Quantidade " + Mathf.Max(1, it.stack);
                case EquipKind.Spray:
                    return style.Length > 5 ? style.Substring(5) : style;
                case EquipKind.None:
                    return style.Length > 5 ? style.Substring(5) : style;
            }
            return "";
        }
    }
}
