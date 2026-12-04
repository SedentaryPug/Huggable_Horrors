using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Definição de uma missão (um asset por missão). Crie em Tools > Horror FPS > Quests > Create Quest e deixe o asset em
    /// Assets/HorrorFPS/Resources/HorrorFPS/Quests para o jogo achar sozinho. O andamento não fica aqui: vai para as variáveis
    /// do save (GameSession), então salvar, carregar e Novo Jogo funcionam sozinhos. A lista de missões é do grupo todo.
    /// </summary>
    [CreateAssetMenu(menuName = "HorrorFPS/Quest", fileName = "Quest")]
    public class QuestData : ScriptableObject
    {
        public const string ResourceFolder = "HorrorFPS/Quests";

        [Header("Identidade")]
        [Tooltip("Id único, sem espaços. Vazio = nome do asset. É com ele que diálogos, scripts e o save se referem à missão.")]
        public string id = "";
        public string title = "Nova missão";
        [TextArea(2, 5)] public string description = "";
        [Tooltip("Id do NPC dono da missão (o actorId do Dialogue Actor). É ele que lembra das ações da missão. Pode ficar vazio.")]
        public string npcId = "";

        [Header("Quando pode ser aceita")]
        [Tooltip("Ids de missões que precisam ter sido concluídas antes.")]
        public string[] requiresQuests = new string[0];
        [Tooltip("Condições extras (as mesmas dos diálogos: variável, item, memória do NPC, moedas...). Vazio = nenhuma.")]
        public List<DialogueCondition> availableWhen = new List<DialogueCondition>();
        [Tooltip("Começa sozinha assim que puder (missão principal). Uma vez só.")]
        public bool autoStart;
        [Tooltip("Pode ser feita de novo depois de concluída ou falhada.")]
        public bool repeatable;

        [Header("Andamento")]
        public List<QuestStage> stages = new List<QuestStage>();
        [Tooltip("Ligado: depois das etapas é preciso voltar e receber (ação de diálogo Claim Quest). Desligado: conclui e paga na hora.")]
        public bool turnInRequired = true;
        [Tooltip("Texto do objetivo 'voltar para receber'. Vazio = texto padrão.")]
        public string turnInText = "";

        [Header("Falha")]
        [Tooltip("Segundos de jogo para cumprir as etapas. 0 = sem limite.")]
        public float timeLimit;
        [Tooltip("A missão falha se esta variável do jogo ficar verdadeira. Vazio = não usa.")]
        public string failWhenVariable = "";

        [Header("Recompensas")]
        public RewardBundle reward = new RewardBundle();
        [Tooltip("Se houver pacotes aqui, o jogador escolhe UM ao receber, além da recompensa acima (obriga a voltar para receber).")]
        public List<RewardBundle> choices = new List<RewardBundle>();
        [Tooltip("Aplicado a quem aceitou, se a missão falhar (valores negativos = punição).")]
        public RewardBundle failure = new RewardBundle();

        [Header("Memória do NPC (ids de ações; vazio = não lembra)")]
        public string deedOnAccept = "";
        public string deedOnComplete = "";
        public string deedOnFail = "";
        public string deedOnAbandon = "";

        [Header("Avisos")]
        [Tooltip("Avisa os jogadores quando a missão começa, termina ou falha, e mostra os objetivos na tela.")]
        public bool notify = true;

        public string Id { get { return string.IsNullOrEmpty(id) ? name : id; } }
        public string Title { get { return string.IsNullOrEmpty(title) ? Id : title; } }
        public bool HasChoices { get { return choices != null && choices.Count > 0; } }
        public bool NeedsTurnIn { get { return turnInRequired || HasChoices; } }
        public int StageCount { get { return stages != null ? stages.Count : 0; } }
    }
}
