# Comércio: lojas de troca e de compra

Dois jeitos de negociar com um NPC:

- **Troca:** o NPC pede itens do inventário (garrafa, munição, arma...). O jogador põe tudo na **bandeja de troca**, aperta **EFETIVAR TROCA** e pega o que o NPC deixou.
- **Compra:** o jogador paga com **moedas**, **vida**, **sanidade** ou uma forma de pagamento sua. O inventário só aparece se faltar espaço.

Código em `Shops/` (regras) e `UI/Shops/` (telas), namespace `HorrorFPS`. As telas usam o mesmo cursor, arrasto e menu de item do inventário, então funcionam com mouse, controle e tela dividida. Depende de [missões, recompensas e memória](HorrorFPS-Missoes-Memoria.md) (carteira de moedas, ganhos extras, memória dos NPCs).

> Status: as regras de compra e troca foram testadas fora da Unity, com substitutos simples do motor. **As telas ainda não foram compiladas nem testadas na Unity** (o ambiente onde foram feitas não tem a Unity). Se aparecer erro de compilação, algo fora do lugar na tela ou comportamento estranho, mande o texto do erro ou uma captura.

---

## 0. Teste rápido

1. Abra uma cena que tenha jogador e deixe a Scene View olhando para um chão livre.
2. `Tools > Horror FPS > Demo > Create Shop Sample (Barter And Vendor)`. Aparecem o **Catador** (troca), a **Vendedora** (compra), a caixa do Catador e uma mesa com garrafas, munição, bandagens, uma estatueta e um pé de cabra.
3. Dê Play e pegue as coisas da mesa.
4. **Catador:** escolha uma oferta, ponha o pedido na bandeja (arraste, use o menu do item ou **Separar o pedido**), aperte **EFETIVAR TROCA** e pegue o que ele deixou.
5. **Vendedora:** converse, peça algo "para um viajante" (50 moedas, uma vez) e escolha **Quero ver o que você tem**. Para ver a tela de arrumação, compre com a mochila cheia.
6. Memória: revire a caixa do Catador na frente dele (as trocas ficam 50% mais caras nos itens que empilham) ou acerte um dos dois com o pé de cabra (ele deixa de negociar).

---

## 1. Criar uma loja

`Tools > Horror FPS > Shops > Create Barter Shop` ou `Create Buy Shop` (ou `Create > HorrorFPS > Shop`).

| Campo | Para quê |
|---|---|
| `Id` | identificador do estoque no save. Vazio = nome do asset |
| `Merchant Name` | nome no título da tela |
| `Mode` | `Buy` (compra) ou `Barter` (troca) |
| `Greeting` | fala no topo da tela |
| `Npc Id` | memória usada nas condições. Vazio = o `Dialogue Actor` do objeto da loja |
| `Min Health Left` / `Min Sanity Left` | quanto precisa sobrar quando se paga com vida ou sanidade |
| `Attitudes` | como o NPC trata o jogador (seção 5) |
| `Offers` | as ofertas |

### Ofertas

| Campo | Para quê |
|---|---|
| `Nome` / `Descrição` | opcionais; sem nome, vale o primeiro item |
| `O NPC dá` | itens e quantidades |
| `O NPC pede` | (troca) itens e quantidades |
| `Preço` | (compra) uma ou mais partes, pagas **todas juntas**; vazio = de graça |
| `Ganhos extras` | um pacote de recompensas: cura, sanidade, moedas, diário, variável, contador, memória, missão |
| `Estoque` | quantas vezes pode ser feita, somando todos os jogadores. 0 = sem limite |
| `Condições` | as mesmas dos diálogos (missão, memória, variável, item...) |
| `Texto bloqueada` | o que mostrar quando as condições não passam. Vazio = a oferta fica **escondida** |
| `Sinal de missão` | enviado aos objetivos `Signal` quando a oferta é feita |

O cartão mostra o desenho dos itens, moedas, sanidade, cura e registros. Variáveis, memórias e missões ficam escondidas; para um **contador** (almas, favores) aparecer, preencha o `Label` do pacote em `Ganhos extras` (ex.: "2 almas").

O Inspector mostra só os campos do modo da loja e avisa sobre ofertas mal configuradas. `Tools > Horror FPS > Shops > Check Shops And Stock` confere todas as lojas (e ids repetidos); em Play, mostra o estoque.

---

## 2. Pôr na cena

| Jeito | Como |
|---|---|
| **Direto** | `Tools > Horror FPS > Shops > Add Shop Interactable To Selected` num objeto com colisor; escolha a loja. Interagir abre a tela |
| **Por conversa** | ação de diálogo `Open Shop`: a loja abre quando o diálogo termina |
| **Por código** | `Shops.Open(loja, jogador, objetoDoNpc);` |

No `Shop Interactable`: `Required Variable` deixa a loja fechada até uma variável ligar; `On Traded` dispara a cada negócio feito ali; `Restock()` repõe o estoque (ligue num UnityEvent).

A loja não pausa o jogo. A tela fecha sozinha se o jogador cair ou morrer, ou se o NPC for destruído ou desligado.

---

## 3. A tela de troca

À esquerda a mochila (e as abas Chaves, Registros ou Mapa, se alguma oferta pedir algo de lá); no meio a **bandeja de troca**, a lista do que falta, o botão **EFETIVAR TROCA** e a área **Deixado para você**; à direita a mercadoria.

- **Antes de efetivar não existe o que pegar:** a mercadoria é só um desenho no cartão. Os itens nascem na área *Deixado para você* depois do botão.
- O botão só liga quando a bandeja cobre o pedido da oferta escolhida. Se a bandeja serve para uma única oferta, ela já fica escolhida.
- Só sai da bandeja **o que foi pedido**; sobra continua lá.
- Para encher a bandeja: arrastar, menu do item **Pôr na bandeja de troca** (de uma pilha, vai só o que falta) ou **Separar o pedido** (que usa primeiro o que não está equipado e avisa se precisou desequipar).
- **Item de carregar na mão** (tábua, galão) conta enquanto está na mão.
- A área *Deixado para você* não aceita itens postos pelo jogador.
- **Fechar a tela** devolve o que estava na bandeja ao lugar de onde saiu. O que já foi trocado e não foi pego vai para a mochila; sem espaço, fica no chão e o jogo avisa.

---

## 4. A tela de compra

À esquerda as ofertas; à direita **tudo o que a oferta escolhida entrega**, o preço (com quanto você tem) e **COMPRAR**. A mochila não aparece.

- Preço com **vida** ou **sanidade** (ou um pagamento seu que peça) exige **apertar de novo** em até 4 segundos.
- Se algo não couber, a tela vira a de **arrumação**: mochila de um lado, **Sua compra** do outro, com arrastar, girar, organizar e **PEGAR TUDO**. **VOLTAR À LOJA** volta sem perder nada; **ARRUMAR A COMPRA** retorna.
- Ao sair, o que ainda não coube fica no chão. O que foi pago nunca some.

### Formas de pagamento

| Tipo | De onde sai |
|---|---|
| `Coins` | carteira do **grupo** (`Currency` vazio = `moedas`) |
| `Health` | vida de quem compra, direto (sem armadura). Nunca baixa de `Min Health Left` |
| `Sanity` | sanidade de quem compra. Nunca baixa de `Min Sanity Left` |
| `Custom` | um asset `ShopPayment` |

**Contador pronto** (`Tools > Horror FPS > Shops > Create Counter Payment`): usa uma variável numérica como saldo (almas, favores, fichas). `Confirm Twice` pede o segundo aperto.

**Forma nova:** crie uma classe, num arquivo com o nome dela:

```csharp
using UnityEngine;

namespace HorrorFPS
{
    [CreateAssetMenu(menuName = "HorrorFPS/Shop Payment/Pilhas da Lanterna", fileName = "PagamentoBateria")]
    public class BatteryPayment : ShopPayment
    {
        public override int Balance(PlayerContext payer) { /* quanto ele tem */ return 0; }
        public override bool Pay(PlayerContext payer, int amount) { /* tira; false = nada mudou */ return false; }
        public override void Refund(PlayerContext payer, int amount) { /* devolve */ }
    }
}
```

`Describe` muda o texto do preço e `NeedsConfirmation` pede o segundo aperto. Crie o asset e escolha-o num preço `Custom`.

---

## 5. O NPC lembra de você

`Attitudes` é uma lista; vale a **primeira** cujas condições passam.

| Campo | Efeito |
|---|---|
| `Conditions` | ex.: `Remembers me_agrediu`, `Impression` menor que 0, `Quest State` |
| `Refuse` | não atende este jogador |
| `Price Change` | 50 = 50% a mais; -25 = 25% de desconto. Na troca, vale só para itens que empilham |
| `Line` | o que ele diz (substitui a saudação) |

Isso é **por jogador** quando a condição marca "só deste jogador": um pode ter desconto e o outro ser recusado.

Não use a condição `Chance` em ofertas ou atitudes: ela é sorteada a cada avaliação e a tela ficaria piscando.

---

## 6. Regras

- **Tudo ou nada:** se uma parte do pagamento falha, o que já saiu volta. Sem o pedido completo, a troca não mexe em nada.
- Item que não pode repetir (chave, documento) que o jogador já tem deixa a oferta indisponível.
- O **estoque é do jogo**, não de cada jogador, e quem está com a loja aberta vê a mudança na hora.
- Item de carregar na mão dado por um NPC aparece no chão.

---

## 7. Código

```csharp
Shops.Open(loja, jogador, npc);

var visita = new ShopVisit(loja, jogador, npc);
ShopResult compra = Shops.Buy(visita, loja.offers[0]);
if (compra.ok) Shops.DropGoods(compra, jogador);          // sem a tela: o que não coube vai para o chão
else Debug.Log(compra.reason);

ShopResult troca = Shops.Barter(visita, oferta, bandejas, retirada);   // contêineres seus

Shops.Completed += (v, oferta) => { };
Shops.StockLeft(loja, oferta);                            // -1 = sem limite
Shops.Restock(loja);
```

Para outra tela que reaproveite o inventário (conserto, criação de itens...), herde de `InventoryScreenMode` e abra com `InventoryScreen.OpenMode(modo)`.

---

## 8. Save

O estoque usado fica no `GameSession` (`shop.<loja>.<oferta>.n`). Não mude o `Id` da loja nem o das ofertas depois que existirem saves. Duplicar um asset de loja copia o `Id`: troque-o, senão as duas dividem o estoque.

Se o jogo salvar com algo numa bandeja ou numa retirada, o item volta para a mochila ao carregar.
