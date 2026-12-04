# Horror FPS Framework — Braços em primeira pessoa (dono vê só os braços, os outros veem o corpo)

> **Atualização:** os menus de setup citados neste doc foram trocados pela janela **Tools ▸ Horror FPS ▸ Player ▸ Player Builder (corpo + braços + clipes)**, que gera o prefab completo. Veja `HorrorFPS-PlayerBuilder.md` (seção 4 traduz cada menu antigo).

Cada jogador passa a ver **só um par de braços** preso à câmera, segurando os itens. Os **outros jogadores** (split-screen) continuam vendo o **corpo inteiro**, agora **com o item na mão do corpo** (antes o item aparecia flutuando na frente da câmera de quem segurava). O corpo inteiro não some de verdade para o dono: ele continua **projetando sombra**.

Complementa `HorrorFPS-Animacao-Corpo.md` (corpo, regiões, visibilidade) e `HorrorFPS-Maos-Equipamento.md` (mãos, duas mãos, golpe, coice).

> **Aviso:** escrito **sem compilar**. A sintaxe foi conferida por um parser de C#; o resto foi checado lendo o código e o FBX dos braços (`braço_modelo.fbx`, seção 2b). Espere uma rodada de ajuste no Play (seção 6). Se algo não compilar, mande a mensagem do Console.

---

## 1. Como funciona

```
EquipmentController (já existia)            FirstPersonArms (novo, nos braços, filho da câmera)
  move o modelo do item na frente  ───────▶   TryGetHandGrip(mão) = onde a palma deve segurar
  da câmera: balanço, golpe forte,            IK de 2 ossos (braço + antebraço) leva o punho até lá
  coice, recarga, estilo, arremesso,          gira a mão (dedos e costas) e fecha os dedos
  tremor do batimento                         mão livre: desce para fora da tela
        │
        └─ cópia só visual do item ──▶ osso da mão do CORPO (o que os outros veem)
```

- **Funciona sem clipes.** Os braços seguem o modelo do item, e o modelo já se mexe por código. Por isso **todo o movimento que já existe vale para os braços**: golpe fraco/forte, coice (exagerado com arma pesada numa mão), recarga, troca de estilo (coronhada), arremesso, tremor do batimento, mira nas duas mãos.
- **Duas mãos (G)** e **item carregado com as duas mãos**: a outra mão vai para o ponto de apoio do item.
- **Teclado numérico:** a mão aponta o dedo nos braços (o dono vê) e no corpo (os outros veem). É o mesmo `PokeHandIK`.
- **Morto:** os braços somem.
- **Com Animator Controller** (seção 4b): o Animator dos braços recebe **os mesmos parâmetros e gatilhos do corpo, no mesmo quadro**. A mão livre segue o clipe; a mão com item continua no IK; estados com a tag `ArmsClip` tiram o IK e deixam o clipe mandar.
- **Atual (Player Builder): os braços são Generic.** Os ossos e os dedos são achados pelos nomes do Mixamo e só clipes Generic feitos no esqueleto dos braços tocam neles (veja `HorrorFPS-PlayerBuilder.md`). O resto desta página descreve também o modo Humanoid.
- O rig é achado pelo **avatar Humanoid** (braço, antebraço, mão e as três falanges de cada dedo). Sem Humanoid, os ossos são procurados pelos **nomes do Mixamo** (`RightArm`, `RightForeArm`, `RightHand`...), sem dedos.

## 2. Instalar

### Pelo Player Builder

**Tools ▸ Horror FPS ▸ Player ▸ Player Builder (corpo + braços + clipes)**. Arraste o FBX do corpo, o FBX dos braços e a pasta dos clipes, e clique em **Criar/Atualizar prefab do jogador**. A janela faz tudo o que está descrito abaixo, junto com o corpo e os controllers. Ver `HorrorFPS-PlayerBuilder.md`.

### O que a instalação dos braços faz (referência; os menus separados foram removidos)

1. Ponha o FBX dos braços no projeto. Ele precisa estar em **metros** (um braço de adulto tem ~0,55 m do ombro ao punho; o Console avisa se estiver fora de 0,3–1,2 m).
2. Selecione o FBX no Project e rode **Tools ▸ Horror FPS ▸ Animation ▸ Setup Selected Model As First Person Arms**. Se ele não estiver em Humanoid, o menu pergunta se deve converter.
   - instancia os braços como **filho da câmera** do prefab do jogador (rodar de novo reaproveita a instância; braços antigos são desativados);
   - **corta dos meshes o que não é braço** (pelos pesos do skin: fica o triângulo cujo peso está, na média, ≥ 50% nos ombros e nos ossos abaixo deles). Meshes novos `..._ArmsOnly` em `Generated/Animation/Meshes`; o FBX só ganha *Read/Write*. Rodar de novo não corta duas vezes;
   - Animator sem root motion e sempre animando, componente `FirstPersonArms`, `BodyPart` = **FirstPerson** em todos os renderers, **sem sombra**;
   - `BodyVisibility` ▸ **Owner View = Arms Only**;
   - **Near Clip** da câmera para 0,05 se estiver maior (os braços ficam perto da lente);
   - se o Animator dos braços não tem controller, cria o **`FirstPersonArms.controller`** e liga (seção 4b).
3. Dê Play com **2 jogadores** e confira:
   - na sua tela: só os braços, com o item na mão; mão vazia fica fora da tela; ao olhar para baixo você não vê o próprio corpo, mas vê a **sombra** dele;
   - na tela do outro: o seu **corpo inteiro**, com o **item na mão do corpo**, e **nada** de braços ou item flutuando na frente da sua câmera.

### 2b. O FBX enviado (`braço_modelo.fbx`)

Lido por dentro (exportado do Blender 5.2):
- **Esqueleto completo do Y Bot do Mixamo** (65 ossos `mixamorig:*`, com quadril, coluna, pernas e cabeça): o avatar **Humanoid** monta sem problema. O menu converte (o FBX vem como Generic do Blender).
- **Escala certa:** ombro → punho = 0,55 m; ombros a 1,44 m do chão. Personagem de frente para +Z, pose T, palmas para baixo (é o que o `FirstPersonArms` espera).
- **`Alpha_Surface`**: só os braços (7.925 polígonos, todos nos ossos dos braços).
- **`Alpha_Joints`**: ainda tem **as juntas do tronco, das pernas e do pescoço** (4.400 de 11.120 polígonos). Sem cortar, elas apareceriam flutuando embaixo da câmera ao olhar para baixo. **O menu corta sozinho**; se preferir, apague-as no Blender.
- Um clipe `Armature|mixamo.com` de 1 quadro vem junto: não é usado (o controller dos braços usa os clipes do corpo, seção 4b).

O corpo do jogador (Y Bot ou o boneco de teste) **continua sendo necessário**: é o que os outros veem. Sem corpo, o menu avisa.

## 3. Quem vê o quê (atualizado)

`BodyVisibility` ganhou o campo **Owner View**:

| Owner View | O dono vê | Os outros veem |
|---|---|---|
| **Arms Only** (padrão) | braços de primeira pessoa + item da câmera. Corpo inteiro só como **sombra** | corpo inteiro + item na mão do corpo |
| **Full Body No Head** (o modo antigo) | corpo sem a cabeça + item da câmera | idem |
| **Custom** | máscara `ownerSees` | máscara `othersSee` |

- **Arms Only sem braços instalados** vira **Full Body No Head** sozinho (com uma mensagem no Console). Prefabs antigos não ficam "sem corpo" por causa da atualização.
- Região nova **`FirstPerson`**: os braços e o modelo do item preso à câmera. **Nenhuma** câmera de outro jogador, cutscene ou câmera de morte a vê, e ela nunca projeta sombra.
- A **Scene View** do editor vê tudo (dá para ajustar os braços com o jogo rodando).
- O item na mão do corpo é região `Held`: o dono não o vê (vê o da câmera), os outros sim, e ele projeta sombra.

## 4. Ajustar os braços (`FirstPersonArms`, no objeto dos braços)

Tudo pode ser mexido **com o jogo rodando** (o alinhamento refaz sozinho).

| Campo | Para quê |
|---|---|
| `autoAlign`, `shoulderOffset` (0; −0,24; −0,06) | onde fica o ponto entre os ombros em relação à câmera. **Z maior = braços mais dobrados; Y menor = braços mais baixos.** Desligue `autoAlign` para posicionar à mão |
| `blendTime` (0,18 s) | tempo da mão subir até o item / descer ao guardar |
| `restPosition` (0,2; −0,6; −0,02), `restEuler` (90; 0; 0) | mão livre (escrito para a direita; a esquerda é o espelho). O padrão é fora da tela |
| `rightHandEuler`, `leftHandEuler` | giro extra da mão em **todas** as poses (se a mão estiver torcida em qualquer item, é aqui) |
| `palmDepth` (0,02 m) | folga entre a palma e o cabo |
| `elbowOut` (0,3), `elbowDown` (0,35), `elbowBack` (0,05) | para onde os cotovelos apontam |
| `gripCurl` (62°), `thumbGripCurl` (28°), `restCurl` (14°), `invertCurl` | dedos fechando no item / mão livre. **Dedos dobrando para trás: marque `invertCurl`** |
| `hideWhenDead` | some com os braços na morte |
| `debugGizmos` | com o objeto selecionado: punho-alvo (verde) e cotovelo-alvo (amarelo) |

## 4b. Animator Controller dos braços (sincronizado com o do corpo)

**Menu:** `Tools ▸ Horror FPS ▸ Animation ▸ Create First Person Arms Animator Controller` (o setup da seção 2 já roda isso se o Animator dos braços estiver sem controller).

O que o menu faz:
1. **Copia o `PlayerBody.controller`** para `Generated/Animation/FirstPersonArms.controller`: mesmos parâmetros, layers (Base, Upper Body, Flashlight, Additive), estados, blend trees e transições. Sem o controller do corpo, monta um igual com os clipes do Mixamo achados no projeto.
2. Marca os estados de ação **`Attack`, `Fire`, `Reload`, `Equip`, `Interact`** com a tag **`ArmsClip`**.
3. Põe nos estados de ação que estiverem **vazios** um clipe de **corpo inteiro provisório**, só para ver o gatilho chegando nos braços: Attack ← pulo, Fire/Reload ← pouso, Equip ← parada de corrida, Interact ← virar. O Console lista o que foi posto. **Troque pelos clipes de braço quando tiver.**
4. Liga o controller a **todos os `FirstPersonArms` da cena aberta** (salve a cena/prefab depois).

Rodar de novo pergunta: **Só completar** (acrescenta parâmetros que faltam, marca tags e preenche só os estados vazios, sem mexer nos clipes que você pôs) ou **Recriar** (copia o do corpo de novo).

### Como os dois Animators andam juntos

```
PlayerAnimDriver ──▶ PlayerBodyRig (corpo)  ── SetFloat/SetBool/SetInteger/SetTrigger ──▶ Animator do corpo
                                     └──── os mesmos valores, no mesmo quadro ──────────▶ Animator dos braços (seguidor)
```

- O `FirstPersonArms` se registra como **seguidor** do `PlayerBodyRig` (`AddFollower`). Cada parâmetro que o corpo recebe vai igual para os braços. Os floats suavizados são copiados **já suavizados**, e os gatilhos (`Jump`, `Land`, `Attack`, `Fire`, `Reload`, `Equip`, `Interact`, `Gasp`, `Hit`, `StopRun`) disparam nos dois no mesmo quadro.
- **Pesos das layers:** os braços copiam o peso da layer do corpo com o mesmo nome (Upper Body sobe com item na mão, Flashlight com a lanterna).
- **Tempo do clipe:** quando o estado da layer Base é o mesmo nos dois, o clipe dos braços é acertado pelo do corpo (`syncBaseLayerTime`), e o balanço do passo bate com os pés que os outros veem.
- **Sem corpo** (ou com o corpo sem controller): os braços leem o `PlayerAnimDriver` sozinhos, com a mesma regra do `PlayerBodyRig`.

### Quem manda no braço: IK ou clipe

| Situação | Braço |
|---|---|
| Mão **livre** | **clipe** (`emptyHandAnimation` = 1; em 0 volta o comportamento antigo: mão desce para fora da tela) |
| Mão **segurando item**, apoio de duas mãos, apertando tecla | **IK** (segue o modelo do item, como antes) |
| Estado tocando com tag **`ArmsClip`** | **clipe** nos dois braços, mesmo segurando item |
| Tag **`RightArmClip`** / **`LeftArmClip`** | **clipe** só naquele braço |

- A troca IK ↔ clipe é suave (`clipBlendTime`, 0,15 s).
- Uma layer cujo estado atual tem tag de braço **sobe para peso 1** enquanto ele toca (`boostTaggedLayers`). Por isso o `Interact` aparece mesmo de mão vazia, quando a layer Upper Body está com peso 0.
- **`lockShoulders`** (ligado): clipes de corpo inteiro sobem e descem o quadril (agachar, correr). Sem a trava, os braços sairiam da tela. Com ela, o ponto entre os ombros fica sempre no mesmo lugar diante da câmera.
- Para um clipe de braço novo: arraste-o no estado (ou crie um estado com o gatilho certo), e marque a tag se ele precisar mandar no braço com item.

Campos novos no `FirstPersonArms` (cabeçalho "Animator Controller (clipes)"): `followBodyAnimator`, `syncBaseLayerTime`, `lockShoulders`, `emptyHandAnimation`, `clipBlendTime`, `boostTaggedLayers`.

> **Com os clipes provisórios fica estranho, e é esperado:** um clipe de corpo inteiro não foi feito para a câmera. O braço parado fica pendurado ao lado do corpo (quase fora da tela), e o "Attack" é um pulo. O objetivo é só ver os gatilhos chegando ao mesmo tempo nos dois Animators. Durante um estado `ArmsClip`, o **item continua preso à câmera** (não segue a mão do clipe); com clipes de braço de verdade, alinhe o clipe ao movimento procedural do item ou deixe o estado sem tag.

## 5. Ajustar a pegada de cada item (`ItemEquip`, seção "Na mão")

Campos novos no item. Como o `ItemData` é um asset, **o que você ajusta no Play fica salvo**.

| Campo | Para quê |
|---|---|
| `handGripPosition`, `handGripEuler` | onde fica o **meio da palma** da mão que segura e como ela gira, a partir do ponto do item na mão. Eixos da câmera (X direita, Y cima, Z frente), girados junto com o estilo de uso (a coronhada leva a mão junto). Zero = "aperto de mão" no ponto do item: dedos para a frente, polegar para cima, palma para o meio da tela. **Escrito para a mão direita**; na esquerda é espelhado sozinho |
| `supportGripPosition` (−0,02; −0,05; 0,14), `supportGripEuler` (0; 0; 70) | a outra mão no modo duas mãos / carregado com as duas mãos. O padrão põe a palma para cima, por baixo e à frente do ponto do item |
| `bodyHeldPosition`, `bodyHeldEuler` | o item na mão do **corpo** (visto pelos outros), em relação ao osso da mão |

Receita: equipe o item, dê pause, selecione o asset do item, ajuste `handGripPosition` até a palma ficar no cabo e `handGripEuler` até os dedos envolverem o cabo. Depois `G` (duas mãos) e ajuste o `supportGrip*`. Por último, olhe pela tela do outro jogador e ajuste o `bodyHeld*`.

> Mudou um campo de pegada de um item que tem **estilos de uso**? Os estilos guardam uma cópia do item: o ajuste aparece no estilo depois de trocar de cena (ou de chamar `ItemEquip.ClearStyleCache()`).

## 6. O que pode precisar de ajuste no primeiro teste

| Sintoma | O que mexer |
|---|---|
| Braços longe/perto demais, esticados | `shoulderOffset` (Z para a frente dobra os braços); ou o `heldPosition` do item |
| Mão torcida em todos os itens | `rightHandEuler` / `leftHandEuler` |
| Mão torcida em um item só | `handGripEuler` daquele item |
| Dedos dobrando para trás | `invertCurl` |
| Cotovelo para dentro/para cima | `elbowOut` / `elbowDown` |
| Antebraço "torcido como bala" perto do punho | limite deste IK (a rotação da mão não é distribuída no antebraço). Diminua os giros extremos do `handGripEuler` |
| Braços enormes ou minúsculos | escala do FBX (Import Settings ▸ Scale Factor); o Console avisa |
| Pedaços do corpo (juntas) flutuando embaixo da câmera | o corte não rodou (Console: "não achei os ossos dos ombros"); rode o menu de novo com o FBX em Humanoid, ou apague-os no Blender |
| Os braços não aparecem | o objeto não está dentro da câmera; Owner View diferente de Arms Only/Full Body; os renderers sem `BodyPart = FirstPerson` (rode o menu de novo) |
| O outro jogador vê os braços flutuando | o `BodyPart` do renderer não está como `FirstPerson`; ou a câmera do outro é filha do jogador errado |
| O outro jogador não vê o item na mão do corpo | o corpo não é Humanoid (sem osso da mão) ou está desativado; o `bodyHeldPosition` está longe da mão |
| Item na mão do corpo gigante/minúsculo | o osso da mão do corpo tem escala (FBX em centímetros); ajuste o Scale Factor do corpo |

## 7. Arquivos

| Arquivo | Mudança |
|---|---|
| `Animation/FirstPersonArms.cs` (novo) | os braços: ossos pelo avatar (ou nome), alinhamento dos ombros, IK de 2 ossos, rotação da mão medida no próprio rig, dedos, toque, esconder na morte; com controller: segue o Animator do corpo, mistura IK/clipe por tag, trava os ombros |
| `Editor/Animation/FirstPersonArmsSetup.cs` (novo) | menu **Animation ▸ Setup Selected Model As First Person Arms** (cria e liga o controller dos braços se faltar) |
| `Editor/Animation/PlayerBuilderWindow.cs` (novo) | janela **Player ▸ Player Builder**: corpo + braços + clipes num prefab só |
| `Editor/Animation/FirstPersonArmsControllerBuilder.cs` (novo) | menu **Animation ▸ Create First Person Arms Animator Controller**: copia o controller do corpo, tags `ArmsClip`, clipes provisórios, liga na cena |
| `Animation/PlayerBodyRig.cs` | seguidores (`AddFollower`/`RemoveFollower`): repassa parâmetros e gatilhos para outro Animator no mesmo quadro |
| `Editor/Animation/PlayerAnimatorControllerBuilder.cs` | `BuildAt(caminho, clipes, fase)`: monta o controller do contrato em outro caminho |
| `Editor/Animation/BodyMeshSplitter.cs` | `KeepOnlySubtrees`: corta dos meshes o que não pesa nos ossos dos braços |
| `Animation/BodyPart.cs` | região `FirstPerson` |
| `Animation/BodyVisibility.cs` | `ownerView` (Arms Only / Full Body No Head / Custom), máscara `othersSee`, visão dos outros separada da visão "em repouso" |
| `Animation/BodyViewHook.cs` | três visões (dono / outros / repouso); Scene View vê tudo |
| `Animation/IK/PokeHandIK.cs` | `TryGetPoke`, `Tilt`; `For()` também liga os braços (e funciona com braços sem corpo animado) |
| `Equipment/EquipmentController.cs` | modelo da câmera = região `FirstPerson`; cópia do item na mão do corpo (`AttachBodyModel`, escondida junto com o item guardado, girada com o estilo); `TryGetHandGrip` |
| `Items/ItemEquip.cs`, `Editor/ItemEquipDrawer.cs` | `handGrip*`, `supportGrip*`, `bodyHeld*` na seção "Na mão" |

## 8. Limitações

- **Nada foi compilado nem testado no Unity**, e o FBX dos braços não foi aberto.
- Ainda sem clipes próprios dos braços: o controller usa os de corpo inteiro como provisórios (seção 4b). Com item na mão, o movimento vem do procedural dos itens.
- Num estado `ArmsClip` o item não acompanha a mão do clipe (continua preso à câmera).
- A rotação da mão não é distribuída pelo antebraço (giros grandes torcem o punho).
- O item na mão do corpo usa a mesma posição (`bodyHeldPosition`) nas duas mãos: com ossos de mão espelhados no rig, o item da mão esquerda do corpo pode precisar de outro ajuste.
- O corpo visto pelos outros segura o item com os alvos fixos do `PlayerBodyRig` (não reproduz golpe/coice da primeira pessoa; ele toca os gatilhos `Attack`/`Fire` do Animator, que dependem de clipes).
- O dono não vê as próprias pernas ao olhar para baixo (só a sombra). Para mostrar as pernas também, use Owner View = Custom com `ownerSees = FirstPerson | Legs | Feet`.
