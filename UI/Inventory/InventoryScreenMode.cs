using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Um "modo" da tela de inventário: usa o mesmo cursor, arrasto, menu de item e efeitos, mas monta a própria janela
    /// (as lojas de troca e de compra são modos). Abra com InventoryScreen.OpenMode(modo).
    /// </summary>
    public abstract class InventoryScreenMode
    {
        InventoryScreen ui;

        /// <summary>A tela que está mostrando este modo.</summary>
        public InventoryScreen Ui { get { return ui; } }

        internal void Attach(InventoryScreen screen) { ui = screen; }

        public abstract string Title { get; }
        public abstract Vector2 WindowSize { get; }
        /// <summary>O jogador vê a própria mochila nesta janela (habilita organizar).</summary>
        public virtual bool ShowsInventory { get { return true; } }
        /// <summary>Verdadeiro fecha a tela (ex.: o jogador caiu, o NPC sumiu).</summary>
        public virtual bool ShouldClose { get { return false; } }

        /// <summary>Monta o conteúdo da janela.</summary>
        public abstract void Build();
        /// <summary>A janela vai ser desmontada (fechando ou remontando): solte referências a elementos.</summary>
        public virtual void Teardown() { }
        /// <summary>Algo mudou no inventário: atualize textos e botões.</summary>
        public virtual void Refresh() { }
        public virtual void Tick(float dt) { }
        /// <summary>Aperto do botão de pegar sem nada na mão. Verdadeiro = o modo tratou (botão, cartão...).</summary>
        public virtual bool Click(ContainerView view, Vector2 screenPoint) { return false; }
        /// <summary>Botão Voltar. Verdadeiro = o modo tratou e a tela continua aberta.</summary>
        public virtual bool Back() { return false; }
        /// <summary>A peça da mão pode ser solta nesta vista? 'reason' (opcional) é mostrado quando não pode.</summary>
        public virtual bool CanDrop(ItemInstance held, ContainerView view, out string reason) { reason = ""; return true; }
        /// <summary>A peça vai ser solta na vista (ela ainda está no lugar de onde saiu).</summary>
        public virtual void BeforeDrop(ItemInstance held, ContainerView view) { }
        /// <summary>Preenche o painel de informações. 'item' é o item na mão ou sob o cursor. Verdadeiro = o modo preencheu.</summary>
        public virtual bool WriteInfo(ItemInstance item, ContainerView view) { return false; }
        /// <summary>Mostra um aviso dentro da janela. Falso = o aviso segue para o HUD.</summary>
        public virtual bool ShowMessage(string text) { return false; }
        /// <summary>Opções do menu de um item.</summary>
        public virtual void BuildMenu(ItemInstance item, List<ItemMenu.Entry> entries) { }
        /// <summary>A tela vai fechar: devolva o que estiver em contêineres de passagem.</summary>
        public virtual void Closing() { }
    }
}
