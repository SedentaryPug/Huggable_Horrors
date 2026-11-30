# Diário e ruído (agachar silencioso)

Dois sistemas: o **diário** (reler notas, páginas de diário e gravações que o grupo achou) e o **ruído do jogador** (agachar e andar devagar fazem menos barulho para quem escuta). O par do ruído para quem **enxerga** (agachar, sombra e lanterna mudam o quanto o monstro vê) está em `HorrorFPS-Visibilidade.md`. Código em `Journal/` e em `Body/` + `UI/` (namespace `HorrorFPS`). O diário é criado sozinho ao iniciar o jogo: não precisa estar em cena.

> Status: escritos e revisados no código, **ainda não compilados nem testados na Unity** (o ambiente onde foram feitos não tem a Unity). Se aparecer erro de compilação ou algo estranho em Play, mande o texto do erro.

---

## 1. Diário

### O que o jogador vê

- **Aviso** no canto da tela quando um registro novo entra: `Novo registro (Inventário > Registros): <título>`.
- **Inventário > Registros** (o diário mora aqui, não há página no menu de pausa): uma **lista simples, sem grade**, com tudo o que o jogador pode ler, agrupado em Diários, Notas, Gravações, Documentos e **Como jogar** (as dicas de comandos do tutorial, com os botões do jogador; não contam como "não lidas"), e o **leitor** com o texto completo ao lado. `● novo` marca o que ainda não foi lido (e o mesmo contador aparece na aba). Mouse: clique escolhe, roda rola a lista ou o texto (conforme onde está o cursor). Teclado/controle: cima/baixo trocam de registro, direita/esquerda levam o cursor da lista para o texto e de volta, e no texto cima/baixo (ou o analógico direito) rolam. Z/X (LT/RT) trocam de aba. Documentos do jogador (itens da aba Registros) e entradas do diário aparecem juntos; um documento que já virou entrada do diário não aparece duas vezes.
- **Nota no mundo** (`JournalNote`): o jogador olha, aperta interagir (`Ler`) e o registro abre no meio da tela **sem pausar o jogo** (ler com um monstro por perto é arriscado). Enquanto lê ele fica parado; fecha com **Voltar** (Backspace / B) ou **E / X**; fecha sozinho ao levar dano, morrer ou começar uma cutscene. Rola o texto com W S / setas cima-baixo / roda do mouse / analógico direito.
- **Páginas e imagens** (veja a seção abaixo): um registro pode ter várias páginas, cada uma com uma **imagem** e/ou **texto**. Página com os dois abre mostrando a imagem; o botão **Ler** põe o texto por cima dela (e volta à imagem). Entre páginas há uma transição: a folha **vira como num livro** (com sombra), desliza ou esmaece.
- O diário é **do grupo** (como os objetivos): quem achou, achou para todos.

### Como definir os registros

Três formas, que se misturam:

1. **Catálogo** (recomendado): `Tools > Horror FPS > Journal > Create Journal Catalog` cria `Resources/HorrorFPS/JournalCatalog.asset`. Cada registro tem:

| Campo | Para quê |
|---|---|
| `Id` | identificador único, sem espaços nem `;` (`diario_dr_meyer_1`). É por ele que eventos, scripts e o save se referem ao registro |
| `Title` / `Kind` | título e tipo (Nota, Diário, Gravação, Documento: só muda o grupo e o rótulo) |
| `Author` / `Date` | linha embaixo do título (`Dr. Meyer • 12 de março`), opcionais |
| `Text` | texto completo; aceita rich text (`<b>`, `<i>`, `<color=#ff0000>`). **Linha em branco separa parágrafos** (rola no leitor do inventário) |
| `Item Id` | opcional: id de um item de documento (aba Registros). Ao **pegar o item** o registro entra no diário; título/texto vazios vêm do item |
| `Unlock Variable` | opcional: entra sozinho quando esta variável do jogo ficar verdadeira (a mesma de Pickup, Door, SmartEvent, Set Variable) |
| `Notify` | mostra o aviso ao entrar |

2. **Automático pelo inventário**: todo documento da aba **Registros** (item com categoria Documento / `Tab Rule = Records`) que o jogador pegar, ou já levar consigo ao começar, entra no diário sozinho com o id `item_<id do item>`, usando o *Texto de leitura* do item (ou a descrição). Desligue em `JournalCatalog > Auto Collect Records`. O item continua na aba Registros do inventário: lá é o que ele **carrega**; o diário guarda tudo que ele **achou**, mesmo que largue ou guarde o item.
3. **Código**: `Journal.Register(new JournalEntry { id = "...", title = "...", text = "..." })`. Um registro com o mesmo id de um do catálogo o substitui.

### Páginas com imagem e texto

Cada registro do catálogo tem, além do `Text`:

| Campo | Para quê |
|---|---|
| `Pages` | lista de páginas. Cada página tem `Image` (Sprite: a folha escaneada, uma foto, um desenho) e/ou `Text`. **Com alguma página na lista, o campo `Text` do registro é ignorado** |
| `Open On Text` | páginas com imagem **e** texto abrem direto no texto (o jogador ainda pode voltar à imagem). Desligado (padrão): abrem na imagem e o jogador aperta **Ler** |
| `Page Turn` | transição entre páginas: `Auto` (padrão do catálogo), `Page Turn` (virar a folha), `Slide` (deslizar), `Fade` (esmaecer), `None` |

- **Só texto, várias páginas, sem imagem**: no `Text` do registro (ou no *Texto de leitura* de um item), uma linha que tem **só `---`** quebra a página. Vale também para as dicas de "Como jogar".
- Página **só com imagem**: só se vê a imagem. Página **só com texto**: abre no texto (sobre o papel).
- Importe as imagens como **Sprite (2D and UI)** no Texture Type; elas aparecem inteiras (sem cortar), centralizadas na página.

**Botões**

| Onde | Ler / ver a imagem | Página seguinte / anterior |
|---|---|---|
| Nota aberta no mundo | Espaço / Enter / clique (A no controle) | D / A, setas → ←, R / Q (D-pad → ←, RB / LB) |
| Inventário > Registros | clique em cima da página, ou E (X no controle) | R / Q (RB / LB), as setas `‹ ›` da barra, ou → ← com o cursor em cima do texto (← na primeira página volta para a lista) |

A barra embaixo do leitor mostra a dica (`Espaço: ler`, `Q / R: páginas`) e o contador `‹ 2 / 5 ›`; ela só aparece quando há o que mostrar. Ao trocar de página o modo escolhido continua (se estava lendo, a próxima página abre no texto).

**Opções no `JournalCatalog` (seção Leitura)**

| Campo | Padrão | Para quê |
|---|---|---|
| `Paper Turn` | Page Turn | transição de Diários, Notas e Documentos (quando o registro está em `Auto`) |
| `Recording Turn` | Fade | transição de Gravações (fita não vira página) |
| `Turn Duration` | 0,45 s | duração da virada (deslizar e esmaecer usam 70 % disso) |
| `Page Turn Sound` / `Volume` | vazio | som ao trocar de página (canal Interface) |
| `Paper Sprite` | vazio | fundo das páginas (textura de papel). Vazio = o painel escuro da interface |
| `Ink Color` | marrom escuro | cor do texto sobre o `Paper Sprite` (texto sobre imagem continua claro, com fundo escuro atrás) |

Como a virada funciona: a folha atual encolhe na horizontal presa pela borda esquerda (a lombada), escurecendo, e projeta uma sombra sobre a página de baixo; voltando, a folha anterior sai da lombada e cobre a atual. Apertar de novo no meio da animação termina a virada na hora e começa a próxima.

### Como usar em cena (sem programar)

- **`Journal Note`** (`Tools > Horror FPS > Journal > Create Journal Note In Scene`): uma folha de papel com Collider. Escreva o id de um registro do catálogo em `Catalog Id` (o recomendado: o texto fica no catálogo e vale em qualquer cena). Sem `Catalog Id` dá para escrever o registro na própria nota, mas ele só aparece no diário se a cena da nota já foi carregada ao abrir um save: use só para testar. Opções: `Read Now` (abre o texto na hora; desligado, só guarda no diário), `Remove When Taken` (a nota some do mundo; com um `SaveableEntity` no objeto continua sumida ao carregar o save), evento `On Read`. O texto da dica (`Ler`) muda pelos campos `Verb` e `Object Name` do `Interactable`.
- **Componente `Journal Actions`** (`Add Journal Actions To Selected`): `UnlockEntry`, `LockEntry`, `MarkEntryRead` (usam o `Entry Id`) e as versões `...ById(string)`. Ligue num UnityEvent: `SmartEventTrigger` (volume "entrou na sala", com **Once** e **Save**), botão, `Interactable`, fim de diálogo...
- **Passo de cutscene `Journal`** (`HorrorFPS/Cutscene/Steps/Journal`): põe um registro no diário, tira ou marca como lido (ao pular a cutscene o resultado é aplicado igual).
- **Condição de SmartEvent `Diário/Estado do registro`**: roda um evento só se o registro está Não achou / Achou e não leu / Leu.
- **Por variável**: preencha `Unlock Variable` no catálogo; tudo que mexe em variáveis (Pickup, SmartEvent, Set Variable) coloca o registro no diário sozinho.

### Como usar em código

```csharp
Journal.Unlock("diario_dr_meyer_1");          // entra no diário (e aparece o aviso)
Journal.Unlock("id", false);                   // entra em silêncio, sem aviso
bool achou = Journal.IsUnlocked("diario_dr_meyer_1");
JournalEntryState s = Journal.StateOf("id");   // NotFound / Unread / Read
Journal.MarkRead("id");                        // some o "novo"
Journal.Lock("id");                            // tira do diário e esquece que foi lido
JournalReader.OpenFor(player, Journal.Get("id")); // abre o registro na tela deste jogador (e põe no diário)
var paginas = new List<RecordPage>();
Journal.PagesOf(entry, paginas);               // as páginas prontas (imagem + texto), já com as quebras "---"
Journal.PageTurnOf(entry);                     // a transição que vale para ele (nunca Auto)
Journal.Unlocked += e => ...;                  // também Journal.Changed
```

### Como funciona por dentro

- O que o jogador achou e leu fica nas **variáveis do save** (`GameSession`): `journal.order` (ids separados por `;`, na ordem em que achou) e `journal.read.<id>` = 1. Por isso **salvar, carregar e Novo Jogo funcionam sozinhos**, sem código de save. O texto **não** vai para o save: vem do catálogo / do item, então um registro que você edita no catálogo muda nos saves antigos também.
- Um registro achado cujo id não existe mais no catálogo (e que não é `item_...`) simplesmente não aparece na lista (continua contado no save).
- `JournalRunner` (criado sozinho) reavalia os `Unlock Variable` quando uma variável muda e a cada meio segundo, e mostra o aviso na tela.
- `RecordReader` (o leitor usado pela nota do mundo e pela aba Registros) tem duas páginas uma sobre a outra (a que sai e a que entra) e anima a troca em `Tick(dt)`. API: `Show(título, info, páginas, reset, transição, abrirNoTexto)`, `NextPage()`, `PrevPage()`, `ToggleText()`, `Scroll()`, `Click(ponto)`. Com `reset` falso (o mesmo registro redesenhado, ex.: ao marcar como lido) ele mantém a página, o modo e a rolagem.
- `JournalReader` é um módulo do jogador (grupo *Interface*), instalado por `PlayerModules.Install`: abre o leitor (reusa o `RecordReader` da aba Registros), trava o jogador com `PlayerContext.AddControlLock` e liga o inventário ao diário (`InventoryOwner.Picked`). Solta o jogador **dois quadros depois** de fechar, para o mesmo aperto de E que fecha não reabrir a nota que ele está olhando.

### Se algo não funciona

| Sintoma | Causa provável |
|---|---|
| A nota diz `Ilegível` e não deixa interagir | `Catalog Id` não existe no catálogo (ou nota sem `Id`). Veja o aviso amarelo no Console |
| O registro entrou mas não aparece em Inventário > Registros | o id não está no catálogo e a nota era de outra cena (veja acima); ou o id tem `;` |
| A aba Registros não aparece no inventário | não há registro achado, documento nem dica de tutorial com `In Menu` ligado (com as dicas padrão ela sempre aparece) |
| Documento da aba Registros não vira registro | `Auto Collect Records` desligado, ou o item não é da aba Registros |
| A imagem não aparece na página | a textura não está importada como **Sprite (2D and UI)** |
| O texto do registro sumiu depois de pôr uma imagem | com páginas na lista `Pages`, o `Text` do registro é ignorado: ponha o texto na própria página |
| O botão Ler não faz nada | a página não tem imagem **e** texto juntos (só um dos dois não alterna) |
| O leitor fecha na hora | alguém travou/pausou o jogo no mesmo instante (cutscene, loading), ou o jogador levou dano |

---

## 2. Ruído do jogador: agachar silencioso

O `PlayerMotionProbe` já emitia o barulho dos passos para o `NoiseSystem` (o que o Perseguidor e qualquer `NoiseListener` ouvem). Agora o raio do barulho de cada passo é:

> **postura × velocidade × piso × modificadores**

| Fator | Como é |
|---|---|
| Postura | agachado `crouchNoise` (1,5 m) < andando `walkNoise` (5 m) < correndo `runNoise` (11 m) |
| Velocidade | cai junto com a velocidade em relação à normal da postura (`speedInfluence` 0,7; mínimo 25 %): andar bem devagar (analógico de leve, agachado) faz quase nada. Parado não faz barulho nenhum |
| Piso | `NoiseSurface` sob os pés |
| Modificadores | `SetNoiseModifier(chave, multiplicador)`: botas silenciosas (0,5), sapato de salto (1,5), um nível com vento... |

O agachar agora é lido **direto do `FirstPersonController`** (vale no instante do botão, sem esperar a câmera descer); sem controlador, a sonda volta a deduzir pela altura da câmera (`Read Controller State`). Pulo e pouso também respeitam o piso e os modificadores.

### `NoiseSurface` (piso que abafa ou denuncia)

Componente no objeto do piso (ou num pai do collider): `Tapete` 0,45, `Grama` 0,6, `Madeira` 1,1, `Concreto` 1, `Cascalho` 1,6, `Metal` 1,7, `Vidro quebrado` 2,2, `Água` 1,4 (ou `Custom` e digite). Para um tapete sobre um piso comum, crie uma **caixa baixa (até uns 0,3 m)** deitada no chão com um Collider marcado como **Trigger** e o componente: vale o piso mais próximo dos pés. O mesmo `Preset` escolhe o **som** do passo (tapete macio, metal ressoando, vidro estalando...) e, se você preencher `Footsteps`, os seus clipes: ver `HorrorFPS-Audio.md` (o som é do `FootstepAudio`; o raio de barulho para a IA continua só deste componente).

### Medidor de ruído na tela (`NoiseMeterHUD`)

Três barrinhas no canto superior direito (abaixo do lugar dos avisos; o indicador de visibilidade fica logo abaixo) mostram o quanto o jogador está sendo ouvido: `Silencioso` (cinza, nenhuma barra), `Baixo` (1 barra verde: agachado ou devagar), `Médio` (2 amarelas: andando), `Alto` (3 vermelhas: correndo ou piso barulhento). Cada passo dá uma piscada. Aparece quando há o que mostrar (andando ou agachado) e some sozinho. **Opções > Indicadores de furtividade** liga e desliga este medidor e o de visibilidade (vale para todos os jogadores deste computador).

Os limites ficam no `PlayerMotionProbe` (`Quiet Below` 2,5 m e `Loud From` 8 m, em raio de barulho).

### O barulho que o jogador joga (iscas)

Barulho de propósito, longe do jogador: garrafa, sinalizador e rádio emitem `NoiseKind.Distraction` **a partir do objeto jogado** (não do jogador), então o monstro vai ao ponto em vez de ir atrás de quem jogou. Ver [`HorrorFPS-Distracoes`](HorrorFPS-Distracoes.md).

### Dicas de tutorial relacionadas

- `crouch` (já existia) agora explica que agachar faz menos barulho e deixa o jogador mais difícil de ver.
- `noise`: aparece **uma vez** na primeira vez que o jogador faz barulho **alto**, e explica o medidor (`TutorialWhen.LoudNoise`).
- `journal`: aparece uma vez quando o primeiro registro entra no diário (`TutorialWhen.JournalUnlocked`); manda o jogador abrir a mochila na aba Registros.

### Em código

```csharp
PlayerMotionProbe probe = player.GetComponentInChildren<PlayerMotionProbe>();
probe.Level;               // Silent / Quiet / Normal / Loud
probe.NoiseRadius;         // raio (m) que ele faz agora, suavizado
probe.CurrentStepRadius;   // raio que o próximo passo teria
probe.SetNoiseModifier(this, 0.5f);   // botas silenciosas; 1 remove
probe.SetNoiseModifier(this, 1f);
```

O Perseguidor não precisa de mudança: ele já escuta `NoiseSystem` e decide pelo volume que chega (distância, paredes, audição dele). Agachado, o raio é menor, então ele precisa chegar mais perto para ouvir.
