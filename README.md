# Huggable Horrors

Jogo de terror em primeira pessoa feito na **Unity**, com **multiplayer local em tela dividida** (1 a 4 jogadores).
Tudo é C# puro mais o asset de input; a interface é criada por código (não há prefab de UI).

Esta pasta (`Assets/HorrorFPS`) é o framework e o jogo. Os documentos detalhados ficam em [`Docs/`](Docs/).

## Começando

**Requisitos:** Unity **2022.3 LTS** ou **Unity 6**; pacote **Input System** (`com.unity.inputsystem`) com
*Project Settings > Player > Active Input Handling* em **Input System Package (New)** (ou *Both*).

1. Abra o projeto na Unity e espere compilar.
2. Se as cenas ainda não estiverem montadas: **Tools > Horror FPS > Demo > Create Full Game Demo** (cria o prefab do jogador, materiais, as cenas, o catálogo do jogo e ajusta os *Build Settings*).
3. Abra a cena **MainMenu** e dê **Play**. Jogador 1 = teclado e mouse; para o jogador 2, aperte um botão em um **controle**.

Também dá para dar Play direto em `Level_Hall` ou `Level_Cellar`: o jogo se monta sozinho.

## Onde fica cada coisa

| Pasta | O que tem |
|---|---|
| `Core/`, `Player/`, `Input/`, `World/`, `Stats/` | base: jogador por contexto, movimento, interação, input (só `PlayerInputHandler` lê o input), status |
| `Flow/`, `Save/`, `Cutscenes/`, `UI/` | troca de cenas (`SceneDirector`, `GameCatalog`), save/load, cutscenes, menus e HUD |
| `Items/`, `Inventory/`, `Equipment/` | itens, inventário (lista/grade), mãos, armas e lanterna |
| `Sanity/`, `Body/` | sanidade por jogador, respiração, batimento, tremor, impulsos de câmera; barulho e visibilidade do jogador (agachar, pisos, sombras) |
| `Animation/`, `Characters/`, `Clips/` | corpo animado visível aos outros jogadores, personagens, clipes do Mixamo |
| `Dialogue/`, `SmartEvents/` | diálogos em grafo e eventos com condições |
| `Props/` | objetos interativos (gaveta, esconderijo, barril, espelho, armadilha, botões coop) |
| `Stalker/` | o perseguidor: IA, sentidos, árvore de comportamento, rotas e hurtboxes |
| `Revive/` | estado "caído" cooperativo |
| `Objectives/`, `Tutorials/` | objetivos da partida (lista, faixa, página no menu) e dicas de tutorial que aparecem uma vez por jogador (página "Como jogar") |
| `Journal/` | diário: notas, páginas de diário e gravações que o grupo achou, com leitor na tela e lista na aba Registros do inventário |
| `Quests/`, `Rewards/`, `Memory/` | missões, recompensas e moedas do grupo, memória dos NPCs |
| `Shops/` | comércio: lojas de troca e de compra (telas em `UI/Shops/`) |
| `Editor/` (e `SmartEvents/Editor/`) | **todo** código que usa `UnityEditor`: menus, janelas e inspetores |
| `Scenes/`, `Prefabs/`, `Materials/`, `Resources/`, `Generated/` | assets: `Core`, `MainMenu` e níveis; prefab do jogador; catálogo em `Resources/HorrorFPS` |
| `Docs/` | documentação |

## Menus do Editor (`Tools > Horror FPS`)

Os menus são agrupados por área, sem números:

| Área | Para quê |
|---|---|
| **Player** | prefab do jogador, módulos de itens/sanidade/corpo, inventário inicial, catálogo de personagens |
| **Items** | Item Studio (criar itens e fotografar o ícone) |
| **Dialogue** | editor de diálogos |
| **Animation** | rig de animação, Animator Controller, modelo humanoide (Mixamo), separar a cabeça |
| **Enemy** | New Enemy (cria o inimigo completo), Create Example Enemy, editor da árvore de comportamento, rotas e emboscadas |
| **Hurtbox** | zonas de dano nos inimigos |
| **Revive** | perfil e diagnóstico da reanimação |
| **Quests** | criar missão e catálogo de memória, componentes para NPCs e objetos, estado no Play |
| **Shops** | criar lojas e formas de pagamento, vendedor na cena, conferir e repor estoque |
| **Objectives** | catálogo de objetivos e ações para eventos |
| **Journal** | catálogo do diário, nota na cena e ações para eventos |
| **Tutorials** | catálogo de dicas, volume de dica, reiniciar dicas vistas |
| **Performance** | criar LOD, relatório da cena, medidor de FPS |
| **Demo** | jogo completo de demonstração e itens/diálogos/objetivos/registros de exemplo |

Lista completa, e a tabela "número antigo → caminho novo", em [`Docs/Menus.md`](Docs/Menus.md).

## Controles padrão

| Ação | Teclado e mouse | Controle |
|---|---|---|
| Mover / Olhar | WASD / mouse | Analógico esq. / dir. |
| Pular / Correr / Agachar | Espaço / Shift / Ctrl | A / L3 / B |
| Interagir | E | X |
| Agarrar e arrastar objeto | Botão esquerdo do mouse (com um item que bloqueia o arrastar na mão, o botão é do item) | RT |
| Usar item da mão esquerda / direita | Botão esquerdo / direito do mouse | LT / RT |
| Os dois lados na mesma mão (duas mãos) | G (toque = item da direita, segurar = item da esquerda) | RB |
| Mirar | Q | Select |
| Recarregar / Lanterna | R / F | D-pad ↓ / ↑ |
| Mostrar objetivos | J | R3 (clique do analógico direito) |
| Pausar | Esc | Start |

Tudo é remapeável em **Controles** (menu de pausa e menu principal > Opções). Detalhes das mãos em
[`Docs/HorrorFPS-Maos-Equipamento.md`](Docs/HorrorFPS-Maos-Equipamento.md).

## Documentação

| Doc | Assunto |
|---|---|
| [`HorrorFPS-Arquitetura`](Docs/HorrorFPS-Arquitetura.md) | base: input, movimento, interação, status, split-screen, fluxo de cenas, save, cutscenes |
| [`HorrorFPS-Demo-Historia`](Docs/HorrorFPS-Demo-Historia.md) | demo com história: como criar e o roteiro para testar o jogo de ponta a ponta |
| [`HorrorFPS-Maos-Equipamento`](Docs/HorrorFPS-Maos-Equipamento.md) | duas mãos, escolha da mão, tecla G, golpe fraco/forte |
| [`HorrorFPS-Itens-Sanidade-Corpo`](Docs/HorrorFPS-Itens-Sanidade-Corpo.md) | itens, inventário, sanidade, corpo, personagens, Item Studio, armas e lanterna |
| [`HorrorFPS-Animacao-Corpo`](Docs/HorrorFPS-Animacao-Corpo.md) · [`Locomocao-Mixamo`](Docs/HorrorFPS-Locomocao-Mixamo.md) | corpo visível aos outros jogadores, Animator, Mixamo |
| [`HorrorFPS-Perseguidor`](Docs/HorrorFPS-Perseguidor.md) · [`ArvoreComportamento`](Docs/HorrorFPS-ArvoreComportamento.md) | IA do perseguidor e a árvore de comportamento editável |
| [`HorrorFPS-GanchosDeCena`](Docs/HorrorFPS-GanchosDeCena.md) | ligar eventos de assets (diálogo, árvore do perseguidor) a objetos da cena, por NPC ou por monstro |
| [`HorrorFPS-Props`](Docs/HorrorFPS-Props.md) | props interativos |
| [`HorrorFPS-Reanimacao`](Docs/HorrorFPS-Reanimacao.md) | reanimação em co-op |
| [`HorrorFPS-Contexto-Scripts`](Docs/HorrorFPS-Contexto-Scripts.md) | guia de referência do código (receitas, armadilhas, índice de classes) |
| [`HorrorFPS-Objetivos-Tutorial`](Docs/HorrorFPS-Objetivos-Tutorial.md) | objetivos (lista, faixa, eventos, save) e dicas de tutorial de uma vez só + página "Como jogar" |
| [`HorrorFPS-Missoes-Memoria`](Docs/HorrorFPS-Missoes-Memoria.md) | missões com etapas, recompensas e moedas, memória dos NPCs sobre o que os jogadores fizeram |
| [`HorrorFPS-Comercio`](Docs/HorrorFPS-Comercio.md) | lojas de troca (bandeja e botão de efetivar) e de compra (moedas, vida, sanidade ou pagamento próprio) |
| [`HorrorFPS-Diario-Ruido`](Docs/HorrorFPS-Diario-Ruido.md) | diário (notas, gravações, leitor na tela, aba Registros do inventário) e ruído do jogador (agachar silencioso, pisos, medidor) |
| [`HorrorFPS-Visibilidade`](Docs/HorrorFPS-Visibilidade.md) | visibilidade do jogador para o Perseguidor: agachar, sombra e lanterna, zonas de visibilidade, indicador na tela |
| [`HorrorFPS-Audio`](Docs/HorrorFPS-Audio.md) | música e ambiente por área (zonas de áudio), camada de tensão, passos por tipo de piso, rádio com legenda, volumes nas Opções |
| [`HorrorFPS-Iluminacao-Niveis`](Docs/HorrorFPS-Iluminacao-Niveis.md) | luz que falha (sanidade, medo, roteiro), atalhos que se abrem, alavanca, níveis Túneis e Casa de força, menu para criar um nível novo |
| [`HorrorFPS-Distracoes`](Docs/HorrorFPS-Distracoes.md) | garrafa, sinalizador e rádio que o jogador joga para atrair o monstro (barulho do objeto, não do jogador); o monstro aprende iscas repetidas |
| [`HorrorFPS-MorteDano`](Docs/HorrorFPS-MorteDano.md) | cena de morte (câmera cai, corpo tomba), marcas de dano na tela (vida baixa, direção do golpe), "como morreu" e tela de morte mais forte; opção de efeitos suaves |
| [`HorrorFPS-Desempenho`](Docs/HorrorFPS-Desempenho.md) | orçamento de sombras, LOD, espelhos em tela dividida, relatório e medidor |
| [`Menus`](Docs/Menus.md) | todos os menus do Editor |
| [`Contribuindo`](Docs/Contribuindo.md) | convenções e cuidados antes de mexer no código |

Antes de mexer no código, leia [`Docs/Contribuindo.md`](Docs/Contribuindo.md).
