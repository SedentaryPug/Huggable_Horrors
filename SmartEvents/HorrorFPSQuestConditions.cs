using System;
using HorrorFPS;

namespace SmartEvents
{
    // Condições de missões, memória dos NPCs e moedas.

    [Serializable, ConditionMenu("Missões/Estado da missão")]
    public class QuestStateCondition : SmartCondition
    {
        [UnityEngine.SerializeField] private string _questId = "";
        [UnityEngine.SerializeField] private QuestState _state = QuestState.Active;

        protected override bool Check(SmartEventContext context)
        {
            return Quests.StateOf(_questId) == _state;
        }
    }

    [Serializable, ConditionMenu("NPC/Lembra de")]
    public class NpcRemembersCondition : SmartCondition
    {
        [UnityEngine.SerializeField] private string _npcId = "";
        [UnityEngine.SerializeField] private string _deed = "";
        [UnityEngine.Tooltip("Só vale se foi o jogador que disparou o evento.")]
        [UnityEngine.SerializeField] private bool _byInstigator = false;

        protected override bool Check(SmartEventContext context)
        {
            if (!_byInstigator) return NpcMemory.Remembers(_npcId, _deed);
            PlayerContext player = context.Instigator != null ? context.Instigator.GetComponentInParent<PlayerContext>() : null;
            return player != null && NpcMemory.Remembers(_npcId, _deed, player);
        }
    }

    [Serializable, ConditionMenu("NPC/Impressão")]
    public class NpcImpressionCondition : SmartCondition
    {
        [UnityEngine.SerializeField] private string _npcId = "";
        [UnityEngine.Tooltip("Ações boas menos as ruins que o NPC lembra. 0 = sem opinião.")]
        [UnityEngine.SerializeField] private CompareOp _compare = CompareOp.GreaterOrEqual;
        [UnityEngine.SerializeField] private int _value = 1;

        protected override bool Check(SmartEventContext context)
        {
            return _compare.Compare(NpcMemory.Impression(_npcId), _value);
        }
    }

    [Serializable, ConditionMenu("Moedas/Saldo")]
    public class CoinsCondition : SmartCondition
    {
        [UnityEngine.Tooltip("Vazio = moedas.")]
        [UnityEngine.SerializeField] private string _currency = "";
        [UnityEngine.SerializeField] private CompareOp _compare = CompareOp.GreaterOrEqual;
        [UnityEngine.SerializeField] private int _value = 1;

        protected override bool Check(SmartEventContext context)
        {
            return _compare.Compare(Wallet.Get(null, _currency), _value);
        }
    }
}
