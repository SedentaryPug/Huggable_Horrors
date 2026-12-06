# HorrorFPS — Câmeras cinematográficas (Cinemachine): teclado, inventário e registros

Status: **escrito e conferido só por sintaxe (parser C#) e contra o código-fonte do Cinemachine 3.1; NÃO compilado nem testado no Unity.**
Entregue como `cameras-cinemachine.patch`. Arquivos novos precisam do `.meta` gerado pelo Unity.

## Instalar

1. Na pasta `Assets/HorrorFPS`, aplique o patch (`git apply cameras-cinemachine.patch`; se o repositório for o próprio projeto com outra raiz, use `--directory`).
2. Package Manager ▸ instale **Cinemachine 3.1 ou mais novo** (`com.unity.cinemachine`). A versão 2.x não serve.
3. `Editor/CinemachineDefine.cs` liga o símbolo `HORRORFPS_CINEMACHINE` sozinho. Sem o pacote, o jogo funciona como antes.
   Se um dia remover o pacote e der erro de compilação, apague o símbolo em *Player Settings ▸ Scripting Define Symbols*.

Não precisa montar nada na cena nem no prefab: `PlayerFocusCamera` e `KeypadFocusInput` entram pelo `PlayerModules`.

## Como funciona

- Fora do foco o `CinemachineBrain` fica **desligado**: primeira pessoa, head bob e `CameraFx` continuam iguais.
- No foco o brain liga, mistura da câmera do jogador para o enquadramento e, ao soltar, volta e se desliga.
- Split-screen: cada jogador usa um canal (`Channel01` + índice).
- Morte, cutscene e troca de nível cortam direto para a primeira pessoa.

## Teclado numérico

| Ação | Teclado e mouse | Controle |
|---|---|---|
| Escolher tecla | apontar com o mouse, ou setas / WASD | D-pad / analógico esquerdo |
| Apertar | clique, ou E | A ou X |
| Digitar direto | 0–9, Enter = OK, Delete ou C = apagar | — |
| Sair | Backspace, Tab, I | B, Y |

Ajustes no `KeypadPanel`: `Cinematic Focus`, `Focus View` (pose manual), `Focus Distance` (0,42 m), `Focus Fov` (40), `Focus Blend` (0,45 s).

## Inventário, diário e registros

Ajustes no `PlayerFocusCamera` (`Inventory Shot`, `Records Shot`: deslocamento, inclinação, FOV, transição; e liga/desliga de cada um).
A aba Registros e Objetivos e o leitor de notas usam o `Records Shot`; com um baú aberto a câmera não se mexe.

## Conversas com NPCs

Entregue em `cameras-dialogo-npc.patch`, **aplicado depois** do `cameras-cinemachine.patch`.

- No diálogo completo a câmera enquadra quem fala e passa de um NPC para outro; nas falas do jogador ou do narrador ela fica onde estava.
- Em conversa para todos os jogadores, cada um enquadra o orador na própria tela.
- Orador a mais de 6 m ou atrás de parede não puxa a câmera. Levar dano devolve a primeira pessoa até o fim da conversa.
- Falas curtas sem travar o jogador, ou com `faceSpeaker` / `LookAtSpeaker` desligados, não mexem na câmera.
- Ajustes por NPC no `DialogueActor`: `Cinematic Focus`, `Focus Distance` (1,3 m), `Focus Fov` (42), `Focus Blend` (0,6 s). O alvo é o `Look Point` / `Look Offset`.
- Sem Cinemachine continua o olhar de relance (`DialogueCameraLook`).

## Usar em outras funções

```csharp
PlayerFocusCamera cam = PlayerFocusCamera.For(player);
cam.Focus(this, posicao, rotacao, 45f, 0.5f);   // pose no mundo
cam.ShowView(this, new ViewShot(new Vector3(0f, -0.1f, 0.1f), 25f, 55f, 0.4f));   // relativa ao jogador
cam.Release(this);                              // sempre com a mesma chave
```
Quem chama deve travar o olhar/movimento enquanto o foco durar (`AddControlLock` ou `FirstPersonController.LookLocked`).

## Conferir no Play

- Item na mão (lanterna, arma) e os braços de primeira pessoa acompanham a câmera e podem tapar o teclado.
- A mão do corpo (`PokeHandIK`) pode passar na frente da câmera; ajuste `Focus Distance` ou `Hover Height`.
- Enquanto digita, atalhos, inventário e botões das mãos ficam desligados (inclusive a lanterna).
