# Menus do Editor (`Tools > Horror FPS`)

Os menus ficam agrupados por área, **sem números**. O caminho de cada área e a ordem dos itens são definidos em um só lugar: `Editor/HorrorFPSMenu.cs`. Para criar um menu novo, veja [`Contribuindo.md`](Contribuindo.md).

## Menus atuais

### Player — prefab do jogador, módulos, inventário inicial e personagens

| Menu | Arquivo |
|---|---|
| `Tools > Horror FPS > Player > Player Builder (corpo + braços + clipes)` | `Editor/Animation/PlayerBuilderWindow.cs` |
| `Tools > Horror FPS > Player > Starting Inventory` | `Editor/PlayerInventoryWindow.cs` |
| `Tools > Horror FPS > Player > Character Catalog` | `Editor/CharacterCatalogUtil.cs` |
| `Tools > Horror FPS > Player > Add Selected Player Prefab(s) As Characters` | `Editor/CharacterCatalogUtil.cs` |
| `Tools > Horror FPS > Player > Death Test > Hurt Player (30)` · `Kill Player` · `Kill Player By Fall` · `Kill All Players (Game Over)` · `Revive Player` | `Editor/DeathMenu.cs` |

Zona de visibilidade, piso de barulho, superfícies, luz que falha, atalho, alavanca, teclado e novo nível não têm mais menu: coloque os componentes pelo **Add Component > Huggable Horrors**. O submenu **Death Test** só funciona em Play mode e age no jogador selecionado (ou no 1): [`HorrorFPS-MorteDano.md`](HorrorFPS-MorteDano.md).

### Items — itens

| Menu | Arquivo |
|---|---|
| `Tools > Horror FPS > Items > Item Studio` | `Editor/ItemStudioWindow.cs` |

### Dialogue — diálogos

| Menu | Arquivo |
|---|---|
| `Tools > Horror FPS > Dialogue > Dialogue Editor` | `Editor/Dialogue/DialogueGraphWindow.cs` |

### Animation — (sem menus)

Os setups de animação (prefab, módulos, corpo, Mixamo, cabeça, braços de primeira pessoa e Animator Controllers) viraram a janela **Player > Player Builder**. Os menus antigos e o que os substitui: [`HorrorFPS-PlayerBuilder.md`](HorrorFPS-PlayerBuilder.md), seção 4.

### Enemy — inimigo (perseguidor), árvore de comportamento e rotas

| Menu | Arquivo |
|---|---|
| `Tools > Horror FPS > Enemy > New Enemy (From Selected Model)` — cria um inimigo completo a partir do modelo selecionado na cena | `Editor/Stalker/EnemyMenu.cs` |
| `Tools > Horror FPS > Enemy > Create Example Enemy` — arena de teste com um inimigo já completo | `Editor/Stalker/EnemyMenu.cs` |
| `Tools > Horror FPS > Enemy > Stalker Tree Editor` | `Editor/Stalker/StalkerTreeMenu.cs` |
| `Tools > Horror FPS > Enemy > Add Route Runner To Selected Stalker` | `Editor/Stalker/StalkerWorldMenu.cs` |
| `Tools > Horror FPS > Enemy > Create Stalker Route From Selected Ladder` | `Editor/Stalker/StalkerWorldMenu.cs` |
| `Tools > Horror FPS > Enemy > Create Stalker Route (Duct, Vault, Drop...) At Scene View` | `Editor/Stalker/StalkerWorldMenu.cs` |
| `Tools > Horror FPS > Enemy > Create Stalker Ambush Spot From Selected` | `Editor/Stalker/StalkerWorldMenu.cs` |
| `Tools > Horror FPS > Enemy > Add Route Animator Parameters` | `Editor/Stalker/StalkerWorldMenu.cs` |
| `Tools > Horror FPS > Enemy > Open Stalker Profile Graph Canvas` | `Editor/Stalker/Graph/StalkerGraphMenu.cs` |
| `Tools > Horror FPS > Enemy > Open Stalker Tree Canvas` | `Editor/Stalker/Graph/StalkerGraphMenu.cs` |
| `Tools > Horror FPS > Enemy > Check All Stalker Trees` | `Editor/Stalker/StalkerTreeCheckMenu.cs` |

**New Enemy** acrescenta ao modelo o NavMeshAgent, o Stalker Senses, o Stalker Brain, a árvore padrão, o perfil em grafo e o Route Runner; no modo "Completo" cria também as zonas de dano e a Stalker Definition. **Create Example Enemy** monta a arena do `StalkerMenu.BuildDemo` na cena aberta com o inimigo completo (árvore com rugido, finalizador, rádio isca), sem Definição para não aparecer nos seus níveis.

### Quests — missões, recompensas e memória dos NPCs

| Menu | Arquivo |
|---|---|
| `Tools > Horror FPS > Quests > Create Quest` | `Editor/Quests/QuestMenu.cs` |
| `Tools > Horror FPS > Quests > Create Memory Catalog` | `Editor/Quests/QuestMenu.cs` |
| `Tools > Horror FPS > Quests > Add Quest Actions To Selected` · `Add NPC Witness To Selected` · `Add Memory Reporter To Selected` | `Editor/Quests/QuestMenu.cs` |
| `Tools > Horror FPS > Quests > Log Quest And Memory State` | `Editor/Quests/QuestMenu.cs` |
| `Tools > Horror FPS > Demo > Create Quest Sample (Nurse)` | `Editor/Quests/QuestSample.cs` |

Detalhes: [`HorrorFPS-Missoes-Memoria.md`](HorrorFPS-Missoes-Memoria.md).

### Shops — comércio (troca e compra)

| Menu | Arquivo |
|---|---|
| `Tools > Horror FPS > Shops > Create Barter Shop` · `Create Buy Shop` · `Create Counter Payment` | `Editor/Shops/ShopMenu.cs` |
| `Tools > Horror FPS > Shops > Add Shop Interactable To Selected` | `Editor/Shops/ShopMenu.cs` |
| `Tools > Horror FPS > Shops > Check Shops And Stock` · `Restock All Shops` (em Play) | `Editor/Shops/ShopMenu.cs` |
| `Tools > Horror FPS > Demo > Create Shop Sample (Barter And Vendor)` | `Editor/Shops/ShopSample.cs` |

Detalhes: [`HorrorFPS-Comercio.md`](HorrorFPS-Comercio.md).

### Demo com história — roteiro para testar o jogo de ponta a ponta

| Menu | Arquivo |
|---|---|
| `Tools > Horror FPS > Demo > Create Story Demo (testar todas as funções)` | `Editor/HorrorFPSSetup.Story.cs` |
| `Tools > Horror FPS > Demo > Story Skip > Para a ala das portas` · `Para o porão` · `Para a fuga (com o ursinho)` (em Play) | `Editor/HorrorFPSSetup.Story.cs` |

Detalhes: [`HorrorFPS-Demo-Historia.md`](HorrorFPS-Demo-Historia.md).

Menus que mudaram em 06/12/2026: a área `Levels` (Create Failing Light, Add Light Failure To Selected, Create Shortcut, Create Lever, Create New Level Scene, Create Keypad, Add Inspectable Object To Selected, Add Scene Hotspot To Selected) e `Player > Create Visibility Zone`, `Create Noise Surface` e `Surfaces` saíram do menu (montagem de cena é feita pelo Add Component); `Stalker` virou `Enemy`. Saíram `Items > Create Distraction Items` (use o Item Studio), `Stalker > Add Stalker To Selected Object`, `Create Stalker Definition From Selected`, `Create Stalker Tree (Default)`, `Create Stalker Tree (Example: Roar On Spot)`, `Create Stalker Profile Graph (From Selected / Default Monster)`, `Create Stalker Test Scene` e `Create Stalker Test Arena In Open Scene`: tudo isso agora é feito por `Enemy > New Enemy` e `Enemy > Create Example Enemy`.

## De onde veio cada menu (número antigo → caminho novo)

Os docs e o histórico do Git antigos citam os menus pelo número. A tabela traduz:

| Antigo | Novo |
|---|---|
| 1. Create Player Prefab | `Player > Create Player Prefab` |
| 3. Create Full Game Demo (menu, níveis, save, cutscenes) | `Demo > Create Full Game Demo (menu, níveis, save, cutscenes)` |
| 4. Add Item, Sanity and Body modules to Player Prefab | `Player > Add Item, Sanity and Body Modules To Player Prefab` |
| 5. Create Sample Items | `Demo > Create Sample Items` |
| 7. Player Starting Inventory | `Player > Starting Inventory` |
| 8. Character Catalog | `Player > Character Catalog` |
| 9. Add Selected Player Prefab(s) as Characters | `Player > Add Selected Player Prefab(s) As Characters` |
| 10. Item Studio | `Items > Item Studio` |
| 11. Dialogue Editor | `Dialogue > Dialogue Editor` |
| 12. Create Sample Dialogues | `Demo > Create Sample Dialogues` |
| 14. Add Animation Rig To Player Prefab (placeholder body) | `Animation > Add Animation Rig To Player Prefab (placeholder body)` |
| 15. Create Player Animator Controller | `Animation > Create Player Animator Controller` |
| 16. Setup Selected Model As Player Body | `Animation > Setup Selected Model As Player Body` |
| 19. Add Stalker To Selected Object | `Stalker > Add Stalker To Selected Object` |
| 20. Create Stalker Definition From Selected | `Stalker > Create Stalker Definition From Selected` |
| 21. Create Revive Profile | `Revive > Create Revive Profile` |
| 22. Toggle Revive Debug Keys | `Revive > Toggle Revive Debug Keys` |
| 23. Revive Diagnostics (Play Mode) | `Revive > Revive Diagnostics (Play Mode)` |
| 24. Stalker Tree Editor | `Stalker > Stalker Tree Editor` |
| 25. Create Stalker Tree (Default) | `Stalker > Create Stalker Tree (Default)` |
| 26. Create Stalker Tree (Example: Roar On Spot) | `Stalker > Create Stalker Tree (Example: Roar On Spot)` |
| 31. Mixamo: Humanoid + Locomotion Controller | `Animation > Mixamo: Humanoid + Locomotion Controller` |
| 32. Split Head From Selected Player Body | `Animation > Split Head From Selected Player Body` |
| 36. Add Route Runner To Selected Stalker | `Stalker > Add Route Runner To Selected Stalker` |
| 37. Create Stalker Route From Selected Ladder | `Stalker > Create Stalker Route From Selected Ladder` |
| 38. Create Stalker Route (Duct, Vault, Drop...) At Scene View | `Stalker > Create Stalker Route (Duct, Vault, Drop...) At Scene View` |
| 39. Create Stalker Ambush Spot From Selected | `Stalker > Create Stalker Ambush Spot From Selected` |
| 40. Add Route Animator Parameters | `Stalker > Add Route Animator Parameters` |
| 41. Add Humanoid Hurtboxes To Selected | `Hurtbox > Add Humanoid Hurtboxes To Selected` |
| 42. Add Simple Hurtbox Zones (Head/Torso/Legs) To Selected | `Hurtbox > Add Simple Hurtbox Zones (Head/Torso/Legs) To Selected` |
| 43. Remove Hurtboxes From Selected | `Hurtbox > Remove Hurtboxes From Selected` |
| 44. Create Hurtbox Test Dummy | `Hurtbox > Create Hurtbox Test Dummy` |
| 45. Create 'Hurtbox' Physics Layer | `Hurtbox > Create 'Hurtbox' Physics Layer` |

### Performance

`Tools > Horror FPS > Performance`: **Add LOD To Selected**, **Scene Performance Report** e **Show Performance Meter**
(ver [`HorrorFPS-Desempenho.md`](HorrorFPS-Desempenho.md)).

### Menus que não existem mais

| Antigo | O que aconteceu |
|---|---|
| 27. Create Showcase Scene (Everything) | **Removido** junto com a cena `Level_Showcase`, os materiais `Showcase*` e o código gerador (`HorrorFPSSetup.Showcase*`, `DemoProps`, `PropsDemoBuilder*`). Está no histórico do Git (commit anterior a "Remove a cena Showcase"). |
| 2. Create Demo Scene · 6. Create Demo Props In Open Scene · 13. Create Dialogue Demo Props · 17. Create Props Demo · 18. Create Stalker Demo | Já não estavam no repositório (repetiam o que a cena completa montava). A bancada do perseguidor (18) voltou como `Stalker > Create Stalker Test Scene` e `Stalker > Create Stalker Test Arena In Open Scene`, e hoje é `Enemy > Create Example Enemy`. |
| 28 a 30, 33 a 35 | Números que nunca chegaram a este repositório. Docs antigos de IK das mãos (maçaneta, válvula) citam menus 34/36/37 que não existem aqui; no repositório, 36 e 37 eram as rotas do perseguidor. |
