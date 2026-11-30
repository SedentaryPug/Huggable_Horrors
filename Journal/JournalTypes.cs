using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Tipo de registro do diário (só muda o grupo e o rótulo na lista).</summary>
    public enum JournalKind
    {
        Note = 0,
        Diary = 1,
        Recording = 2,
        Document = 3
    }

    /// <summary>Como o leitor passa de uma página para a outra.</summary>
    public enum JournalPageTurn
    {
        /// <summary>Usa o padrão do JournalCatalog (Diário, Nota e Documento viram a página; Gravação esmaece).</summary>
        Auto = 0,
        /// <summary>A folha vira como num livro, presa pela lombada à esquerda.</summary>
        PageTurn = 1,
        /// <summary>A página sai deslizando para o lado e a outra entra.</summary>
        Slide = 2,
        /// <summary>Uma página esmaece na outra.</summary>
        Fade = 3,
        /// <summary>Troca na hora, sem animação.</summary>
        None = 4
    }

    /// <summary>
    /// Uma página de um registro: uma imagem (a folha escaneada, uma foto, um desenho...) e/ou o texto que vai com ela.
    /// Com imagem E texto, o leitor abre mostrando a imagem e o jogador aperta "Ler" para ver o texto por cima dela (e volta à imagem
    /// apertando de novo). Só imagem: só se vê a imagem. Só texto: abre direto no texto.
    /// </summary>
    [Serializable]
    public class JournalPage
    {
        [Tooltip("Imagem da página (Sprite). Vazio = página só de texto.")]
        public Sprite image;
        [TextArea(4, 14)]
        [Tooltip("Texto da página (o que o jogador lê ao apertar 'Ler'). Aceita rich text. Vazio = página só de imagem.")]
        public string text = "";
    }

    /// <summary>Situação de um registro para o jogador (usada pela condição de SmartEvent e por Journal.StateOf).</summary>
    public enum JournalEntryState
    {
        /// <summary>Ainda não achou.</summary>
        NotFound = 0,
        /// <summary>Achou, mas ainda não leu.</summary>
        Unread = 1,
        /// <summary>Achou e leu.</summary>
        Read = 2
    }

    /// <summary>
    /// Um registro do diário: uma nota, página de diário, gravação ou documento que o jogador encontrou e pode reler quando quiser
    /// (Inventário > Registros). Definido no JournalCatalog (Assets > Create > HorrorFPS > Journal Catalog) ou por código (Journal.Register).
    /// Ser "encontrado" NÃO fica aqui: vai para as variáveis do save (GameSession), então salvar, carregar e Novo Jogo funcionam sozinhos.
    /// </summary>
    [Serializable]
    public class JournalEntry
    {
        [Tooltip("Identificador único, sem espaços nem ';' (ex.: diario_dr_meyer_1). É com ele que eventos, scripts e o save se referem ao registro.")]
        public string id = "";
        [Tooltip("Título mostrado na lista e no topo do texto. Vazio com um 'Item Id' = nome do item.")]
        public string title = "";
        public JournalKind kind = JournalKind.Note;
        [Tooltip("Quem escreveu (aparece embaixo do título). Opcional.")]
        public string author = "";
        [Tooltip("Data escrita no registro, como o personagem a escreveria (ex.: 12 de março). Opcional.")]
        public string date = "";
        [TextArea(6, 16)]
        [Tooltip("O texto completo. Aceita rich text (<b>, <i>, <color=#ff0000>). Uma linha só com --- quebra a página. Vazio com um 'Item Id' = texto de leitura do item. Ignorado se a lista 'Pages' tiver alguma página.")]
        public string text = "";

        [Header("Páginas com imagem")]
        [Tooltip("Opcional: as páginas do registro, cada uma com imagem e/ou texto. Vazio = o registro usa o campo 'Text' acima (com --- separando as páginas).")]
        public List<JournalPage> pages = new List<JournalPage>();
        [Tooltip("Páginas com imagem e texto abrem direto no texto (o jogador ainda pode voltar à imagem). Desligado: abrem mostrando a imagem e o jogador aperta 'Ler'.")]
        public bool openOnText = false;
        [Tooltip("Como passar de página. Auto = o padrão do JournalCatalog para este tipo de registro.")]
        public JournalPageTurn pageTurn = JournalPageTurn.Auto;

        [Header("Como é encontrado")]
        [Tooltip("Opcional: id de um item de documento (aba Registros). Ao pegar o item, este registro entra no diário sozinho; título e texto vazios vêm do item.")]
        public string itemId = "";
        [Tooltip("Opcional: entra no diário sozinho quando esta variável do jogo ficar verdadeira (a mesma de Pickup, Door, SmartEvent e Set Variable).")]
        public string unlockVariable = "";

        [Header("Aviso")]
        [Tooltip("Mostra um aviso na tela quando o registro entra no diário.")]
        public bool notify = true;
    }
}
