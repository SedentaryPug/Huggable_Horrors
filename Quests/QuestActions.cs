using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Ponte entre a cena e as missões: UnityEvent não chama métodos estáticos, então este componente expõe métodos de
    /// instância. Ligue-os em qualquer UnityEvent (Pickup, Door, Interactable, SmartEventTrigger). O "jogador" de cada ação é
    /// o que estiver mais perto deste objeto.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Quests/Quest Actions")]
    public class QuestActions : MonoBehaviour
    {
        [Tooltip("Id da missão usada pelos métodos sem parâmetro.")]
        [SerializeField] string questId = "";
        [Tooltip("Sinal enviado por 'Send Signal' (objetivos do tipo Signal).")]
        [SerializeField] string signalId = "";
        [Tooltip("Quanto cada sinal conta.")]
        [SerializeField, Min(1)] int signalAmount = 1;

        public string QuestId { get { return questId; } set { questId = value; } }
        public string SignalId { get { return signalId; } set { signalId = value; } }

        public void StartQuest() { Quests.Start(questId, Player()); }
        public void DeliverQuest() { Quests.Deliver(questId, Player()); }
        public void ClaimQuest() { Quests.Claim(questId, Player()); }
        public void ClaimQuestChoice(int choice) { Quests.Claim(questId, Player(), choice); }
        public void FailQuest() { Quests.Fail(questId); }
        public void AbandonQuest() { Quests.Abandon(questId, Player()); }
        public void SendSignal() { Quests.Signal(signalId, signalAmount); }

        public void StartQuestById(string id) { Quests.Start(id, Player()); }
        public void FailQuestById(string id) { Quests.Fail(id); }
        public void SendSignalById(string id) { Quests.Signal(id, signalAmount); }

        PlayerContext Player() { return PlayerPick.Nearest(transform.position); }
    }
}
