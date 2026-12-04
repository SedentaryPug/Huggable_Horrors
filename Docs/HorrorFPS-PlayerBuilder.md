# Horror FPS Framework — Player Builder (prefab completo do jogador numa janela só)

**Tools ▸ Horror FPS ▸ Player ▸ Player Builder (corpo + braços + clipes)**

Uma janela recebe três coisas e gera o prefab completo do jogador:
- **o modelo do corpo**: o que os outros jogadores veem;
- **o modelo dos braços**: o que você vê em primeira pessoa;
- **a pasta dos clipes** do Mixamo.

Ela substitui os setups separados que existiam antes (tabela no fim).

> **Aviso:** escrito **sem compilar**. A sintaxe foi conferida por um parser de C#. Se algo não compilar, mande a mensagem do Console.

---

## 1. Campos

| Campo | O que pôr | Vazio |
|---|---|---|
| **Corpo** | FBX humanoide do jogador inteiro (ex.: `Y Bot`) | os outros veem o boneco de teste de primitivas |
| **Braços** | FBX só de braços com os ossos do Mixamo (`mixamorig:*`; ex.: `braço_modelo.fbx`); vira **Generic** | o dono vê o próprio corpo sem a cabeça |
| **Pasta dos clipes** | pasta com os FBX de animação do Mixamo (`idle`, `walking`, `running`, `sneaking_left`, `jumping`, `landing`, `climbing_ladder`…). Assume a pasta do corpo | corpo e braços em T-pose |
| **Nome / Pasta** do prefab | padrão `Player` em `Prefabs/` do framework | — |
| **Adicionar ao catálogo de personagens** | cria o `CharacterDefinition` do prefab | — |
| Avançado ▸ **Recriar os Animator Controllers** | monta de novo os dois controllers com a pasta. **Apaga clipes que você pôs à mão neles** | só cria se não existir ou se estiver sem clipes |
| Avançado ▸ **Pose de agachado parado** | instante (0..1) do andar agachado usado como pose parada, quando não há clipe de agachado parado | — |

- A janela lembra os campos entre sessões.
- Na primeira vez, ela tenta achar os modelos pelo nome: "braço"/"arms" para os braços, "Y Bot"/"corpo" para o corpo.
- Embaixo da pasta aparece **quais papéis têm clipe** e quais faltam (estado omitido no controller).

## 2. O que o botão faz (em ordem)

1. **Corpo em Humanoid**, com Read/Write ligado (para separar a cabeça pelos pesos do skin).
2. **Clipes em Humanoid**, cada FBX de animação com o PRÓPRIO avatar (*Create From This Model*), ajustados por papel: loop, rotação, altura e deslocamento.
3. **`PlayerBody.controller`**: só é montado com os clipes se não existir, se estiver sem clipes, ou se você marcar *Recriar*.
4. **Braços em Generic** (avatar próprio, Strip Bones e Optimize Game Objects desligados) + **`FirstPersonArms.controller`** (cópia do controller do corpo; os estados de ação ficam **vazios**, sem clipes provisórios: clipes Humanoid de corpo inteiro não tocam num rig Generic). Os ossos (e os dedos) são achados pelo nome do Mixamo e o IK dos braços funciona igual. Para animar, arraste nos estados clipes **Generic feitos no esqueleto dos braços** (ex.: animações do próprio FBX dos braços). Com os parâmetros iguais aos do corpo, os dois Animators seguem juntos.
   - é uma cópia do controller do corpo, refeita quando o do corpo é refeito;
   - as ações têm a tag `ArmsClip` e ficam sem clipe (braços Generic; veja abaixo).
5. **Prefab básico**: movimento, câmera, input, interação, HUD e atributos. Depois os **módulos**: inventário, sanidade e corpo.
6. **Dentro do prefab:**
   - **corpo animado**: Animator + `PlayerBodyRig`, respiração, molas, recuo de parede, cabeça separada, regiões. Um corpo de modelo anterior é desativado;
   - **braços na câmera**: só o dono vê, com o corte do que não é braço;
   - **Body Visibility**: Arms Only (ou Full Body No Head, sem braços);
   - os dois Animators ligados aos controllers. Os braços copiam os parâmetros e gatilhos do corpo no mesmo quadro.
7. **Catálogo** (se marcado). O prefab fica selecionado no Project.

O **Resultado** aparece na janela e no Console: ✔ o que ficou pronto, ⚠ o que falta.

## 3. Rodar de novo

- **Atualizar** (padrão): mantém o que você ajustou no prefab (posições, campos, componentes extras). Completa ou troca o corpo, os braços e os controllers. Trocar o modelo do corpo desativa o anterior. Trocar os braços desativa os anteriores.
- **Recriar do zero**: volta ao prefab básico e monta tudo de novo.

## 4. Menus removidos (o código continua, usado pela janela)

| Menu antigo | Agora |
|---|---|
| `Player > Create Player Prefab` | Player Builder (passo 5) |
| `Player > Add Item, Sanity and Body Modules To Player Prefab` | Player Builder (passo 5) |
| `Animation > Add Animation Rig To Player Prefab (placeholder body)` | Player Builder com **Corpo** vazio |
| `Animation > Create Player Animator Controller` | Player Builder (passo 3) |
| `Animation > Mixamo: Humanoid + Locomotion Controller` | Player Builder (passos 1–3, campo **Pasta dos clipes**) |
| `Animation > Setup Selected Model As Player Body` | Player Builder, campo **Corpo** |
| `Animation > Split Head From Selected Player Body` | automático no passo 6 |
| `Animation > Setup Selected Model As First Person Arms` | Player Builder, campo **Braços** |
| `Animation > Create First Person Arms Animator Controller` | Player Builder (passo 4) |
| `Animation > First Person Arms: Setup Completo` | Player Builder |

Os outros docs ainda citam esses menus por nome. Leia "menu X" como o passo correspondente do Player Builder.

## 5. Problemas comuns

| Resultado | O que fazer |
|---|---|
| ⚠ "Corpo: o Unity não conseguiu montar o avatar Humanoid" | selecione o FBX ▸ Rig ▸ Configure e confira o mapeamento dos ossos |
| Console: `Required human bone 'Head' not found` no FBX dos braços | o *Strip Bones* do importador tirou os ossos sem peso no skin (cabeça, pescoço). O Player Builder agora desliga o *Strip Bones* sozinho; à mão: FBX ▸ Rig ▸ **Strip Bones** desmarcado ▸ Apply |
| ⚠ "Nenhum FBX de animação do Mixamo reconhecido" | a pasta está errada, ou os arquivos não têm nomes reconhecíveis (`walking.fbx`…). Baixe do Mixamo como *FBX Binary, Without Skin, 30 fps* |
| ⚠ "clipe(s) continuam Generic" | são `.anim` extraídos de FBX Generic: use os FBX originais na pasta |
| ⚠ "PlayerBody.controller mantido" e o corpo em T-pose | marque Avançado ▸ *Recriar os Animator Controllers* |
| O corpo usa outro controller | foi posto à mão: a janela mantém. Para trocar, marque *Recriar* |

### Braços em Generic (decisão atual)

O corpo é Humanoid (precisa do avatar para IK, mãos e retarget dos clipes do Mixamo). Os braços são **Generic**: não dependem de ter peso em todos os ossos do corpo (o que dava "Required human bone 'LeftUpperLeg' not found" num FBX só de braços) nem de a hierarquia/escala bater com a do corpo (o que dava "Copied Avatar Rig Configuration mis-match").

O que muda:
- **Clipes de corpo inteiro (Humanoid) não tocam nos braços.** Por isso o `FirstPersonArms.controller` não leva mais clipes provisórios. Enquanto os estados de ação estiverem vazios, os braços ficam só no IK (mira, pegar, usar).
- **Clipes dos braços têm de ser Generic e feitos no mesmo esqueleto** (nomes e eixos do FBX dos braços): exportados do Blender com o próprio rig dos braços. Um clipe Generic do Mixamo aplicado nesse esqueleto sai torto, porque os eixos dos ossos são diferentes.
- O Animator dos braços fica na raiz do FBX dos braços (os caminhos dos clipes começam em `Armature/mixamorig:Hips/...`), então os clipes têm de ser importados de FBX exportados com esse mesmo nó `Armature`.
- O console mostra `[Anim] Braços ...: avatar Generic, controller ..., modo clipe + IK`.

### Erro "Parent for 'mixamorig:Hips' differs ..." (FBX de animação)

Vinha de copiar o avatar do corpo para o FBX do clipe quando o `Hips` fica em lugares diferentes da hierarquia (direto na raiz x dentro de `Armature`). Por isso os FBX de animação **não copiam mais o avatar**: cada um usa o próprio (Create From This Model). O Humanoid retargeta pelo mapeamento dos ossos e ignora a hierarquia, então os clipes tocam igual. Se o erro vermelho já está no console, rode o Player Builder de novo: o FBX do clipe é reconfigurado.

### Resumo dos avatares

| Modelo | Avatar |
|---|---|
| Corpo | Humanoid, próprio (Create From This Model) |
| Braços | **Generic**, próprio |
| Clipes de locomoção (FBX do Mixamo) | Humanoid, cada FBX com o próprio avatar |

### Erro "playerPrefab must be set in order to be able to join new players"

É o `PlayerInputManager` (Input System) sem prefab: ele reclama a cada botão apertado, porque não sabe qual jogador criar. Acontece quando o `LocalPlayerManager` (objeto `LocalPlayers` da cena Core) está com **Player Prefab** vazio ou apontando para um prefab que sumiu.

- O Player Builder agora liga o prefab que ele montou ao **Player Prefab** do `LocalPlayerManager` (e do `PlayerInputManager`) nas cenas abertas e na cena Core do projeto. Só preenche se estiver vazio ou apontando para esse mesmo prefab; se já usa outro, avisa no relatório e não mexe.
- Em jogo, se o campo continuar vazio (e o catálogo de personagens não estiver ativo), o `LocalPlayerManager` mostra um erro único e claro no Console e fecha a entrada de jogadores, em vez de repetir o erro do Input System.
