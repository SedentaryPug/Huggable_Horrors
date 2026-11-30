using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Lista dos registros do diário do jogo. Fica em Assets/HorrorFPS/Resources/HorrorFPS/JournalCatalog.asset (o menu
    /// Tools > Horror FPS > Journal > Create Journal Catalog cria). Sem o asset o sistema funciona: documentos da aba Registros
    /// entram no diário sozinhos, e registros também podem ser criados por código (Journal.Register).
    /// </summary>
    [CreateAssetMenu(menuName = "HorrorFPS/Journal Catalog", fileName = "JournalCatalog")]
    public class JournalCatalog : ScriptableObject
    {
        public const string ResourcePath = "HorrorFPS/JournalCatalog";

        [Tooltip("Todo documento da aba Registros (diários, notas e gravações em item) que o jogador pegar entra no diário sozinho, mesmo que não esteja na lista abaixo. Desligue se quiser controlar tudo pela lista.")]
        [SerializeField] bool autoCollectRecords = true;
        [SerializeField] List<JournalEntry> entries = new List<JournalEntry>();

        [Header("Imagens das categorias (aba Registros)")]
        [Tooltip("Aparece no painel da direita quando o jogador passa o cursor sobre a categoria. Vazio = um desenho simples feito por código.")]
        [SerializeField] Sprite diaryImage;
        [SerializeField] Sprite noteImage;
        [SerializeField] Sprite recordingImage;
        [SerializeField] Sprite documentImage;
        [Tooltip("Categoria \"Como jogar\" (as dicas de comandos).")]
        [SerializeField] Sprite howToImage;

        [Header("Leitura (páginas)")]
        [Tooltip("Transição entre páginas de Diários, Notas e Documentos.")]
        [SerializeField] JournalPageTurn paperTurn = JournalPageTurn.PageTurn;
        [Tooltip("Transição entre páginas de Gravações (fita não vira página).")]
        [SerializeField] JournalPageTurn recordingTurn = JournalPageTurn.Fade;
        [Tooltip("Duração da troca de página, em segundos.")]
        [Range(0.1f, 1.5f)]
        [SerializeField] float turnDuration = 0.45f;
        [Tooltip("Som ao virar a página (opcional).")]
        [SerializeField] AudioClip pageTurnSound;
        [Range(0f, 1f)]
        [SerializeField] float pageTurnVolume = 0.6f;
        [Tooltip("Fundo das páginas (uma textura de papel, opcional). Vazio = o painel escuro da interface.")]
        [SerializeField] Sprite paperSprite;
        [Tooltip("Cor do texto sobre o 'Paper Sprite' (tinta). Só vale quando há um 'Paper Sprite'.")]
        [SerializeField] Color inkColor = new Color(0.16f, 0.12f, 0.09f, 1f);

        public bool AutoCollectRecords { get { return autoCollectRecords; } }
        public float TurnDuration { get { return turnDuration; } }
        public AudioClip PageTurnSound { get { return pageTurnSound; } }
        public float PageTurnVolume { get { return pageTurnVolume; } }
        public Sprite PaperSprite { get { return paperSprite; } }
        public Color InkColor { get { return inkColor; } }

        /// <summary>Transição padrão para um tipo de registro (nunca Auto).</summary>
        public JournalPageTurn TurnFor(JournalKind kind)
        {
            JournalPageTurn t = kind == JournalKind.Recording ? recordingTurn : paperTurn;
            return t == JournalPageTurn.Auto ? JournalPageTurn.PageTurn : t;
        }
        public IList<JournalEntry> Entries { get { return entries; } }

        /// <summary>Imagem da categoria (null = sem imagem; a aba Registros desenha um ícone simples no lugar).</summary>
        public Sprite ImageFor(JournalKind kind)
        {
            switch (kind)
            {
                case JournalKind.Diary: return diaryImage;
                case JournalKind.Recording: return recordingImage;
                case JournalKind.Document: return documentImage;
                default: return noteImage;
            }
        }

        public Sprite HowToImage { get { return howToImage; } }

        public static JournalCatalog Load()
        {
            return Resources.Load<JournalCatalog>(ResourcePath);
        }
    }
}
