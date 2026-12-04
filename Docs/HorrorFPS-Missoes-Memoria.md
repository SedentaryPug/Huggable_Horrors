# Missões, recompensas e memória dos NPCs

Três sistemas que se encaixam: o NPC **pede** algo (missão), **paga** por isso (recompensa) e **lembra** do que os jogadores fizeram (memória). Código em `Quests/`, `Rewards/` e `Memory/` (namespace `HorrorFPS`). Usam o que o jogo já tem: diálogos, objetivos, inventário, diário e save.

> Status: a lógica de missões, recompensas, memória e o diálogo da enfermeira foram testados fora da Unity, com substitutos simples do motor. **Ainda não foram compilados nem testados na Unity** (o ambiente onde foram feitos não tem a Unity). Se aparecer erro de compilação ou algo estranho em Play, mande o texto do erro.

Para gastar as moedas e trocar itens, veja o [comércio](HorrorFPS-Comercio.md).

---

## 0. Teste rápido: a enfermeira

1. Abra uma cena que tenha jogador (ex.: uma fase do jogo de demonstração) e deixe a Scene View olhando para um chão livre.
2. `Tools > Horror FPS > Demo > Create Quest Sample (Nurse)`. Aparecem a enfermeira (uma cápsula), um armário, duas bandagens e um pé de cabra. A missão, o diálogo, os itens e as ações de memória são criados como assets.
3. Dê Play, fale com ela, aceite, pegue as bandagens, volte, entregue e escolha o prêmio (chave ou pilhas).
4. Para ver a memória, em outras tentativas:
   - **mexa no armário** na frente dela: aparece "Enfermeira viu você mexer no armário." e a conversa muda;
   - **desista** da missão e fale de novo;
   - ponha o **pé de cabra** na mão e **bata** nela: ela fica brava até um pedido de desculpa (que só vale uma vez).
5. `Tools > Horror FPS > Quests > Log Quest And Memory State` (em Play) escreve no Console as moedas, o estado das missões e o que cada NPC lembra.

---

## 1. Missões

### Criar

`Tools > Horror FPS > Quests > Create Quest` cria um asset em `Resources/HorrorFPS/Quests` (nessa pasta o jogo acha sozinho).

| Campo | Para quê |
|---|---|
| `Id` | identificador sem espaços; diálogos, scripts e o save usam ele. Vazio = nome do asset |
| `Title` / `Description` | texto da lista de objetivos |
| `Npc Id` | `actorId` do NPC dono da missão; é ele que lembra das ações da missão |
| `Requires Quests` | ids de missões que precisam ter sido concluídas antes |
| `Available When` | condições extras, as mesmas dos diálogos |
| `Auto Start` | começa sozinha quando puder (missão principal) |
| `Repeatable` | pode ser refeita depois de concluída ou falhada |
| `Stages` | etapas, em ordem; cada uma com um ou mais objetivos |
| `Turn In Required` / `Turn In Text` | precisa voltar para receber (se desligado, conclui e paga na hora) |
| `Time Limit` / `Fail When Variable` | como a missão falha sozinha |
| `Reward` / `Choices` / `Failure` | o que paga, o que o jogador escolhe e a punição |
| `Deed On Accept / Complete / Fail / Abandon` | ação que o NPC passa a lembrar em cada momento |
| `Notify` | mostra avisos e a faixa de objetivos |

### Tipos de objetivo

| Tipo | Cumpre quando |
|---|---|
| `Variable` | a variável do jogo fica verdadeira (ou o contador chega em `Count`). Serve para `Pickup`, `Door`, `SmartEvent`, cutscene |
| `Signal` | o sinal é enviado `Count` vezes **com a etapa ativa** (matar, ligar um gerador, entrar numa sala) |
| `Have Item` | o grupo junta `Count` unidades (mochilas e mãos). Não consome; depois de cumprido não volta atrás |
| `Deliver Item` | o item é entregue numa conversa. Pode ser aos poucos |
| `Survive` | pelo menos um jogador fica vivo por `Seconds` com a etapa ativa |

`Optional` marca um objetivo extra: a etapa avança sem ele. `Bonus` é uma recompensa paga na hora em que o objetivo é cumprido.

### Como anda

Não começou → **Ativa** (etapa 1, 2...) → **Pronta para entregar** → **Concluída** (ou **Falhou**).

- A missão é **do grupo**: qualquer jogador ajuda. Quem aceitou é o "dono" e recebe o que é pago automaticamente.
- Cada objetivo aparece na lista de **Objetivos** que o jogo já tinha (canto da tela, **J**, aba do inventário).
- **Desistir** volta a missão para "não começou": dá para aceitar de novo. Itens já entregues continuam contando e bônus já pagos não se repetem.
- **Falhar** é definitivo, a não ser que a missão seja `Repeatable`.
- O tempo de limite e de sobrevivência para com o jogo pausado.

---

## 2. Recompensas

Um **pacote** é uma lista de recompensas entregues juntas.

| Tipo | O que faz |
|---|---|
| `Item` | põe no inventário; o que não couber (ou se carrega na mão) cai aos pés do jogador |
| `Coins` | soma moedas (negativo tira; o saldo não fica abaixo de zero) |
| `Sanity` / `Sanity All` | sanidade de quem recebe / de todos |
| `Heal` | recupera vida |
| `Journal Entry` | libera um registro do diário |
| `Set Variable` / `Add Counter` | liga uma variável (porta, atalho, evento) ou soma num contador |
| `Memory` | um NPC passa a lembrar de uma ação |
| `Start Quest` | começa a próxima missão |

- **Escolha:** com pacotes em `Choices`, o jogador leva a recompensa fixa **mais um** deles (ação de diálogo `Claim Quest`, número 1, 2...).
- **Moedas são do grupo:** uma carteira só para todos os jogadores. Dá para ter moedas diferentes (o nome é livre; vazio = `moedas`).

Fora das missões: `Rewards.Announce(jogador, Rewards.Grant(pacote, jogador));`

---

## 3. Memória dos NPCs

Não há barra de confiança. Cada NPC guarda **o que** aconteceu, **quantas vezes**, **quando** e **qual jogador** fez; diálogos, missões e eventos perguntam por isso.

### Catálogo de ações

`Tools > Horror FPS > Quests > Create Memory Catalog` cria `Resources/HorrorFPS/MemoryCatalog.asset`.

| Campo | Para quê |
|---|---|
| `Id` | ex.: `ajudou_enfermeira` |
| `Tone` / `Weight` | boa, ruim ou neutra, e quanto pesa na impressão |
| `Forget After Minutes` | minutos de jogo até esquecer (0 = nunca) |
| `Spreads` / `Spread Delay Seconds` | vira boato: depois do atraso os outros NPCs também sabem |
| `Silent` / `Announce Text` | sem aviso, ou aviso próprio (`{0}` = nome do NPC). Padrão: "{0} vai se lembrar disso." |

Ação fora do catálogo também é lembrada, mas neutra e sem aviso (o Console avisa uma vez).

### Como um NPC fica sabendo

| Caminho | Como |
|---|---|
| **Vendo ou ouvindo** | `NPC Witness` no NPC (visão com alcance, ângulo e paredes; audição para ações barulhentas) + `Memory Reporter` no objeto, com `Report` ligado num UnityEvent |
| **Direto** | `Memory Reporter` no modo `Npc` (um NPC) ou `Everyone` (todos) |
| **Apanhando** | o `NPC Witness` lembra `Hit Deed` (padrão `me_agrediu`) quando um jogador o acerta com item ou arma; precisa de colisor |
| **Pela missão** | campos `Deed On ...` |
| **Pela conversa ou prêmio** | ação de diálogo `Remember`, recompensa `Memory` |

O autor da ação num `Memory Reporter` é o jogador **mais perto** do objeto.

### Perguntar e perdoar

- **Lembra de X?** (de qualquer um, ou só do jogador da conversa).
- **Impressão:** soma dos pesos das ações boas que o NPC lembra menos os das ruins. Cada ação repetida conta no máximo 3 vezes.
- **Esquecer** (`Forget`): o NPC perdoa, inclusive o boato que já tinha chegado a ele. Com o NPC `*`, acaba o boato; quem viu com os próprios olhos continua lembrando.
- **Reações:** em `NPC Witness > Reactions`, um UnityEvent roda quando o NPC vê, ouve ou é informado diretamente (trancar uma porta, chamar o monstro, mudar a luz). Boato que chega depois não dispara reação.

O prazo de esquecer e o atraso do boato usam o **tempo de jogo** da partida (parado no pause).

---

## 4. Nos diálogos

### Condições

| Tipo | Campos |
|---|---|
| `Quest State` | id da missão, estado |
| `Quest Can Start` | id da missão |
| `Quest Can Deliver` | id da missão (quem fala tem algo para entregar) |
| `Remembers` | id da ação, NPC (vazio = com quem se fala), só deste jogador |
| `Impression` | NPC, comparação, valor, só deste jogador |
| `Coins` | moeda, comparação, quantidade |

### Ações

`Start Quest`, `Deliver Quest`, `Claim Quest` (número = escolha), `Fail Quest`, `Abandon Quest`, `Quest Signal`, `Coins`, `Remember`, `Forget`.

No texto: `{coins}`, `{coins:nome_da_moeda}` (e o `{count:id_do_item}` de sempre).

### Receita de uma conversa de missão

1. Primeiro nó **Condition**, com as rotas nesta ordem: lembra de algo grave → `Quest State = Ready To Turn In` → `Completed` → `Active` → senão, o pedido.
2. No pedido, a escolha "aceito" com condição `Quest Can Start` e ação `Start Quest`.
3. Em andamento, a escolha "aqui está" com `Quest Can Deliver` + `Deliver Quest`, voltando ao primeiro nó.
4. Pronta: uma escolha por prêmio, cada uma com `Claim Quest` e seu número.

O diálogo da enfermeira (`Generated/Dialogues/Sample_Enfermeira`) segue essa receita.

---

## 5. Sem diálogo

- **`Quest Actions`** (`Tools > Horror FPS > Quests > Add Quest Actions To Selected`): `StartQuest`, `DeliverQuest`, `ClaimQuest`, `ClaimQuestChoice(int)`, `FailQuest`, `AbandonQuest`, `SendSignal` e as versões `...ById(string)`. Ligue em qualquer UnityEvent.
- **Condições de SmartEvent:** `Missões/Estado da missão`, `NPC/Lembra de`, `NPC/Impressão`, `Moedas/Saldo`.
- **Código:**

```csharp
Quests.Start("remedios_enfermeira", jogador);
Quests.Signal("gerador_ligado");
Quests.Claim("remedios_enfermeira", jogador, 2);
Quests.Completed += missao => { };                 // também Started, StageChanged, Failed...

Wallet.Add(jogador, 15);
if (Wallet.TrySpend(jogador, 10)) { }

NpcMemory.Remember("enfermeira", "ajudou_enfermeira", jogador);
bool lembra = NpcMemory.Remembers("enfermeira", "me_agrediu");
int impressao = NpcMemory.Impression("enfermeira");
NpcMemory.Forget("enfermeira", "me_agrediu");
```

---

## 6. Save

Tudo fica nas variáveis do `GameSession` (`quest.*`, `wallet.*`, `mem.*`): salvar, carregar e Novo Jogo funcionam sozinhos. Duas regras:

- Não mude o `Id` de uma missão ou ação depois que existirem saves.
- Reordenar etapas ou objetivos de uma missão em andamento bagunça o progresso salvo dela.

Para testar de novo sem reiniciar: `Quests.Reset("id")`.
