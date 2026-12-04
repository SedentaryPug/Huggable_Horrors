# Desempenho: sombras, LOD e espelhos

Em tela dividida o mundo é desenhado uma vez por jogador. O que está aqui segura esse custo. Os números ficam em
[`Performance/PerfBudget.cs`](../Performance/PerfBudget.cs).

## O que funciona sozinho

| Sistema | 1 jogador | 2 | 3 | 4 |
|---|---|---|---|---|
| Luzes pontuais/spot com sombra ao mesmo tempo | 8 | 7 | 6 | 6 |
| Multiplicador do LOD Bias | 1,0 | 0,85 | 0,7 | 0,7 |
| Espelho redesenha a cada (quadros) | 1 | 2 | 3 | 3 |

- **Sombras:** ficam nas luzes mais próximas de alguma câmera da tela. Além de 20 m (`ShadowDistance`) fora do alcance, a luz
  fica sem sombra. Só `Light.shadows` é alterado. Luz direcional não entra. Lanternas contam no orçamento.
- **Espelhos:** longe (mais de 60% do `Max Distance`) esperam um quadro a mais, inclusive com 1 jogador.
- O `PerfDirector` é criado ao iniciar e devolve tudo o que mudou quando é desligado.

**Cuidado:** luz sem sombra atravessa parede. Se aparecer um vazamento, ponha **HorrorFPS > Performance > Keep Shadows** na luz,
ou reduza o `Range` dela.

## Menus (`Tools > Horror FPS > Performance`)

| Menu | O que faz |
|---|---|
| Add LOD To Selected | cria um `LODGroup`. Filhos terminados em `_LOD0`, `_LOD1`... viram níveis; sem sufixo, o objeto só deixa de ser desenhado quando fica minúsculo na tela |
| Scene Performance Report | malhas, triângulos, objetos sem LOD, luzes com sombra e as 5 malhas mais pesadas sem LOD |
| Show Performance Meter | FPS, tempo médio e pior quadro, sombras ativas (Editor e Development Build) |

O menu **não cria malhas simplificadas**: elas vêm do Blender (modificador *Decimate*), exportadas com os sufixos acima.

## Ao montar um nível

1. Marque paredes, chão e móveis que não se mexem como **Static** e gere o **Occlusion Culling**
   (*Window > Rendering > Occlusion Culling*). Em corredores fechados costuma ser o maior ganho. Portas não devem ser *Occluder Static*.
2. Luz fixa que nunca apaga pode ser *Baked*.
3. Meça com o medidor e o Profiler antes e depois, com 1 e com 4 jogadores.
