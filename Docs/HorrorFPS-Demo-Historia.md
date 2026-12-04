# Demo com história: "O Último Turno" (testar o jogo de ponta a ponta)

Status: **NÃO compilada nem testada no Unity.** Fora do editor foram conferidos a compilação (com substitutos das classes da Unity) e os nomes e tipos dos campos que a demo preenche. Isso não pega erro de posição no cenário, colisão, NavMesh, tela ou ritmo. Se aparecer erro no Console ou algo estranho em jogo, mande o texto ou uma captura.

Turno da noite na Fábrica de Brinquedos Abraço Quente. A energia caiu, Dona Lúcia pede ajuda pelo rádio e no porão mora **O Abraçador**. Ele só vai embora quando o **Primeiro Ursinho** sair da fábrica.

---

## 1. Criar e jogar

1. Espere o projeto compilar.
2. `Tools > Horror FPS > Demo > Create Story Demo (testar todas as funções)`.
3. Responda se o **Novo jogo** do menu principal deve começar por esta demo.
4. Dê Play em `Demo_Fabrica` (o menu a deixa aberta), ou em `MainMenu` > Novo jogo.

O menu cria as cenas `Demo_Fabrica`, `Demo_Escritorio` (carrega sozinha, por streaming), `Demo_Porao` e `Demo_Patio`, mais itens, NPCs, missão, diálogos, lojas, objetivos, registros do diário, o monstro e as três fases no `GameCatalog`.

- **Se avisar que não gerou o NavMesh:** abra a cena citada e use `Window > AI > Navigation > Bake`.
- **Rodar o menu de novo** recria as quatro cenas do zero. Assets e entradas que começam com `Demo_` ou `demo_` são mantidos; apague o que quiser recriar. Comece um jogo novo (saves antigos podem não combinar).
- **Inventário, sanidade ou corpo não funcionam:** o prefab do jogador é antigo. Rode `Player > Add Item, Sanity and Body Modules To Player Prefab`.
- **Itens de exemplo criados antes do pacote das portas** ficam com `Door Damage Multiplier = 1` (ajuste pé de cabra e faca no Inspector).
- Os objetivos de exemplo (`sample_...`) deixam de começar sozinhos.

## 2. Atalhos de teste

| Tecla / menu | O que faz |
|---|---|
| **F1** | modo deus inteiro (F2 invencível, F3 invisível para o monstro, F4 estamina, F5 munição, bateria e durabilidade) |
| `Demo > Story Skip > Para a ala das portas` | só no Play: pula para o capítulo 4 |
| `Demo > Story Skip > Para o porão` | pula para o capítulo 6 com fusível, faca, garrafas e kit |
| `Demo > Story Skip > Para a fuga (com o ursinho)` | pula para o capítulo 7 |
| **F6 / F7** | derruba o jogador 1 / 2 (estado caído) |
| **F8 / F9** | levanta sem / com kit |
| **F10 / F11** | diagnóstico da reanimação / dá um kit ao jogador 1 |
| `Player > Death Test > ...` | ferir, matar, matar por queda, game over, reviver |

- F6 a F11 dependem de **Debug Keys** no `ReviveProfile`. A demo liga isso quando cria o perfil; se você já tinha um, use `Revive > Toggle Revive Debug Keys`.
- No Editor a **visão de depuração do monstro** aparece sozinha e usa F8 a F11 também. **F8** a esconde (e levanta um jogador caído, se houver).
- Os pulos de capítulo dão os itens só ao jogador 1.

## 3. Controles que o roteiro usa (teclado e mouse)

| Ação | Tecla |
|---|---|
| Andar, pular, correr, agachar | WASD, Espaço, Shift, Ctrl |
| Interagir / pegar | **E** (toque: vai para um atalho; segurar ~1 s: vai direto para a mochila) |
| Arrastar objeto | botão esquerdo do mouse |
| Usar o item da mão | botão esquerdo / direito (arma branca: segurar 0,3 s e soltar = golpe forte) |
| Duas mãos | **G** (toque: item da direita; segurar: o da esquerda) |
| Largar o item da mão | **Q** |
| Recarregar / trocar o estilo (coronhada) | R / V |
| Prender a respiração | H |
| Inventário (aba Registros = diário) / objetivos / pausa | Tab / J / Esc |

## 4. Roteiro

### Capítulo 1: guarita

- [ ] A introdução passeia com a câmera, pisca as luzes e o rádio fala. Teste também **pular** (segure o botão mostrado na tela): o primeiro objetivo precisa aparecer do mesmo jeito.
- [ ] Pegue a **lanterna** com um toque e as pilhas segurando E. Veja a tela de inspeção da primeira vez.
- [ ] Ligue a lanterna, ponha em cada mão, recarregue a bateria.
- [ ] Mesa do vigia: leia o **caderno** (aparece na aba Registros) e use o **rádio** (um toque liga; com fala pendente, outro toque a ouve). Surgem falas novas quando a ala abre e quando você pega o Primeiro Ursinho.
- [ ] **Gaveta do vigia** (bandagem e garrafa) e **armário da guarita** (tela de container: mover, dividir, organizar).
- [ ] **Interruptor**, lâmpada que falha e o indicador de **visibilidade** (claro perto da lâmpada, escuro no canto sudeste, muda com a luz apagada).
- [ ] Arraste a **caixa**. Quebre o frasco da mesa.
- [ ] Ande, agache e corra sobre os quatro **pisos** (metal, madeira, tapete, poça) olhando o medidor de ruído.
- [ ] **Escada** do mezanino (estatueta) e **salto** até a plataforma.
- [ ] Passagem baixa na parede norte (entre a porta da enfermaria e o meio da sala): só **agachado**.
- [ ] **Gravador**: salve, saia para o menu, continue e confira se tudo voltou.
- [ ] **Portão principal** não abre ainda.
- [ ] Os cartões de **tutorial** aparecem uma vez; confira a página "Como jogar" na pausa.

### Capítulo 2: enfermaria

- [ ] Converse com **Dona Lúcia**. Peça a história, aceite a missão ("Vamos buscar."). Confira a missão e o objetivo (J).
- [ ] Junte **2 bandagens** (gaveta da guarita, maca, armário dela ou a loja) e entregue. Sem bandagem, a opção aparece apagada.
- [ ] Escolha o prêmio (**kit médico** ou **pilhas**). Vêm junto 20 moedas e a chave da ala.
- [ ] **Memória:** abra o armário dela na frente dela e veja a fala mudar.
- [ ] **Memória:** acerte-a com uma arma; ela corta a conversa até você **pedir desculpa**.
- [ ] Desista da missão em uma partida e aceite de novo: ela se lembra.
- [ ] **Caixinha de música:** inspecione, vire e clique em **Ler o fundo** (`0412`).
- [ ] **Prontuário** (diário), **fotografia** (examinar custa sanidade) e **armário** para se esconder.

### Capítulo 3: mercado

- [ ] **Vendedora:** peça as 30 moedas (uma vez só), pergunte do porão e abra a **loja de compra**. Compre com moedas, **vida**, **sanidade** e **botões**.
- [ ] Compre com a mochila cheia: aparece a tela de arrumação.
- [ ] **Catador:** loja de **troca**. Ponha o pedido na bandeja, aperte **EFETIVAR TROCA** e retire o que ele deixou. Tente retirar antes de efetivar (não pode).
- [ ] Estatueta por **3 botões**, e botões pela **pelúcia** na Vendedora (objetivo opcional).
- [ ] Revire a **caixa do Catador** na frente dele: as trocas de itens que empilham encarecem 50%.
- [ ] Acerte o Catador: ele se recusa a negociar e **esquece depois de 2 minutos** de jogo (assim o fusível não se perde). A Vendedora agredida não perdoa.
- [ ] **Boneco de treino:** golpe fraco, forte, tiro; dano por zona.
- [ ] Bata sem parar com uma arma numa mão até a estamina zerar: o golpe sai fraco e a **arma escapa**. Repita com duas mãos (G): não escapa.
- [ ] Segure o botão da mão com a **pelúcia**: abraço recupera sanidade; apertar demais faz ela chiar.
- [ ] Quebre frascos, **atire garrafas**.

### Capítulo 4: ala das portas

- [ ] A **porta da ala** abre com a chave. Passar por ela grava o **checkpoint**.
- [ ] **Portões:** o portão de serviço só abre pelo lado norte e fica aberto (atalho para o mercado).
- [ ] **Teclado** do depósito: erre uma vez e depois `0412`.
- [ ] Depósito: taco, pistola, espingarda, cartuchos, kit médico, armário. Teste recarga, coronhada (V), recuo com uma mão e mira com duas.
- [ ] **Galão** (item de duas mãos: anda devagar, não vai para a mochila) e **tábua com pregos** (uma mão, quebra após poucos golpes).
- [ ] Leve o galão **nas mãos** até o Catador e troque pelo **fusível**.
- [ ] **Almoxarifado:** abra a grade pela alavanca, ou (em outra partida) arrombe com golpes fortes. Prateleira, sinalizadores, rádio portátil.
- [ ] **Barril explosivo:** atire ou bata. O barulho pode chamar o monstro.
- [ ] **Tranca cooperativa:** aperte os dois botões em até 3 s (sozinho, você tem 10 s). Em cooperativo, jogadores diferentes.
- [ ] **Escada do porão** ou **elevador de carga**.

### Capítulo 5: escritório (abertura leste da ala)

- [ ] A cena carrega ao chegar perto e descarrega quando todos saem.
- [ ] **Carta do dono**, pelúcia, pilhas, calmante.
- [ ] **Espelho:** com a sanidade abaixo de 85% aparece alguém que só existe no reflexo.
- [ ] O ar da sala drena sanidade.

### Capítulo 6: porão

**Sala segura (sul)**

- [ ] Mesa de armas, gravador, elevador para subir.
- [ ] A **porta de segurança** o monstro não abre. As paredes e a porta **abafam o barulho** (compare atirar dentro e fora).

**Salão das estantes**

- [ ] Interruptor, **breu do oeste**, dois **armários** para se esconder e prender a respiração (H).
- [ ] **Distrações:** jogue garrafa, sinalizador e rádio. Repita a mesma isca e veja se ele aprende.
- [ ] **Cano de pressão** (parede leste): bata nele. Tremor, susto e uma isca fixa.
- [ ] **Armário suspeito** (emboscada), **duto** por onde só ele passa, **armadilha de urso**, barril.
- [ ] Arraste o **caixote** e o **cofre** (muito pesado).
- [ ] **Som do monstro:** escute os passos dele na poça, na grade e no concreto, andando e correndo; a respiração por estado e o alerta quando ele nota você.
- [ ] Acerte **cabeça, tronco e pernas** e veja a reação.
- [ ] Deixe-se pegar uma vez: **finalizador**, tela de morte, recarga do checkpoint.

**Portas (use qualquer uma)**

- [ ] Toque (abre ou fecha rápido); segurar em pé (devagar e **escora**); segurar agachado (devagar, deixa **fresta**); toque para fechar e segurar (bate e escora).
- [ ] Feche com ele atrás: ele abre ou **esmurra**. Escore com um e com dois jogadores.

**Sala do gerador (noroeste)**

- [ ] Checkpoint, fita da manutenção, kit, armário.
- [ ] A alavanca diz **Sem fusível**. Abra a **caixa de força** (gasta o fusível) e puxe a alavanca: cutscene, luzes novas, porta das bonecas destrancada.

**Sala das bonecas (nordeste)**

- [ ] Sanidade cai rápido. Examine a **boneca sem olho**.
- [ ] Pegue o **Primeiro Ursinho** (não pode ser largado): inspeção, cutscene e **alarme** que chama o monstro.

### Capítulo 7: fuga e final

- [ ] Volte pelo **elevador** da sala segura. Veja se ele **segue entre fases**.
- [ ] Corra até a guarita e saia pelo **Portão principal**.
- [ ] Pátio: cutscene final, registro **O último turno** e "FIM DA DEMO".
- [ ] A **trilha de volta** (faixa vermelha) troca de fase por área, quando todos os jogadores vivos pisam nela. A porta ao sul também volta.

## 5. Cooperativo (2 a 4 jogadores)

Aperte um botão num controle para entrar. Confira:

- [ ] Tela dividida, HUD e inventário de cada um; moedas são do grupo.
- [ ] Botões da escada com jogadores diferentes; trilha do pátio esperando todos.
- [ ] Escorar porta em dupla; arrastar o cofre em dupla.
- [ ] Um cai (F6) e o outro reanima, com e sem kit.
- [ ] Modo de cada jogador independente: um escondido, outro correndo.

## 6. Onde cada sistema aparece

| Sistema | Capítulos |
|---|---|
| Movimento, interação, pegar (toque e segurar), tutoriais | 1 |
| Inventário, atalhos, containers, gavetas, inspeção | 1, 4 |
| Lanterna, luz que falha, visibilidade, ruído por piso | 1, 6 |
| Diário, rádio, objetivos, cutscenes | 1, 2, 6, 7 |
| Diálogo com ramificações, missão, recompensas, memória | 2, 3 |
| Lojas de troca e de compra, moedas e botões | 3 |
| Armas brancas, estamina, arma escapando, armas de fogo, zonas de dano | 3, 4, 6 |
| Pelúcia, sanidade, espelho | 3, 5, 6 |
| Portas, atalho, teclado, alavanca, tranca cooperativa | 4, 6 |
| Perseguidor: rotas, emboscada, esconderijos, distrações, sons, seguir entre fases | 6, 7 |
| Barril, armadilha, impulsos de câmera, abafador de som | 4, 6 |
| Troca de fase por porta, por área e streaming; save e checkpoint | todos |
| Reanimação e morte | 5 e 6 desta página |

## 7. Limites conhecidos

- O cenário é feito de formas simples, sem modelos nem animações importadas. **Corpo animado, Mixamo e personagens** dependem dos seus modelos.
- As **ferramentas do Editor** (Item Studio, Dialogue Editor, árvore de comportamento, grafo de perfil) não são testadas jogando.
- A demo não usa nem testa um pacote de desempenho ou LOD.
- Barulho muito alto na fábrica (tiro, explosão) pode **chamar o monstro antes** da descida. É de propósito.
- O NavMesh é gerado antes de pôr móveis pequenos, armários e NPCs: o monstro pode passar por dentro de alguns. Se incomodar, adicione `NavMeshObstacle` neles ou gere o NavMesh de novo com a cena pronta (deixe as portas fora, ver `Stalker > Prepare Doors For NavMesh`).
- Arquivos gerados: cenas `Scenes/Demo_*`, itens e prefabs `Demo_*`, diálogos em `Generated/Dialogues`, o monstro em `Resources/HorrorFPS/Stalkers`.

## 8. Onde mexer

| Quero mudar | Arquivo |
|---|---|
| Menu, catálogo e pulos de capítulo | `Editor/HorrorFPSSetup.Story.cs` |
| Itens, missão, diálogos, lojas, diário, objetivos, monstro | `Editor/HorrorFPSSetup.Story.Content.cs` |
| Peças de cenário reutilizáveis | `Editor/HorrorFPSSetup.Story.Kit.cs` |
| Fábrica e escritório | `Editor/HorrorFPSSetup.Story.Factory.cs` |
| Porão e pátio | `Editor/HorrorFPSSetup.Story.Basement.cs` |
