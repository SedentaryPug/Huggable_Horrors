using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Inspector das recompensas: mostra só os campos do tipo escolhido.</summary>
    [CustomPropertyDrawer(typeof(Reward))]
    public class RewardDrawer : PropertyDrawer
    {
        static string[] Fields(RewardKind k)
        {
            switch (k)
            {
                case RewardKind.Item: return new string[] { "item", "Item", "amount", "Quantidade" };
                case RewardKind.Coins: return new string[] { "amount", "Moedas (negativo tira)", "key", "Moeda (vazio = moedas)" };
                case RewardKind.Sanity: return new string[] { "amount", "Sanidade (+/-)" };
                case RewardKind.SanityAll: return new string[] { "amount", "Sanidade de todos (+/-)" };
                case RewardKind.Heal: return new string[] { "amount", "Vida" };
                case RewardKind.JournalEntry: return new string[] { "key", "Id da entrada do diário" };
                case RewardKind.SetVariable: return new string[] { "key", "Variável", "amount", "Negativo = desligar" };
                case RewardKind.AddCounter: return new string[] { "key", "Contador", "amount", "Somar" };
                case RewardKind.Memory: return new string[] { "key", "Id da ação", "npc", "NPC (vazio = o da missão)", "amount", "Vezes" };
                case RewardKind.StartQuest: return new string[] { "key", "Id da missão" };
            }
            return new string[0];
        }

        static string[] FieldsOf(SerializedProperty p)
        {
            return Fields((RewardKind)p.FindPropertyRelative("kind").enumValueIndex);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return DialogueEditorUtil.LineH + 3f + DialogueEditorUtil.FieldsHeight(property, FieldsOf(property)) + 4f;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            DialogueEditorUtil.Separator(position);
            float lh = DialogueEditorUtil.LineH;
            EditorGUI.PropertyField(new Rect(position.x, position.y + 2f, position.width, lh), property.FindPropertyRelative("kind"), GUIContent.none);
            DialogueEditorUtil.DrawFields(position.x, position.y + lh + 5f, position.width, property, FieldsOf(property));
            EditorGUI.EndProperty();
        }
    }

    /// <summary>Inspector dos objetivos de missão: mostra só os campos do tipo escolhido.</summary>
    [CustomPropertyDrawer(typeof(QuestGoal))]
    public class QuestGoalDrawer : PropertyDrawer
    {
        static string[] Fields(QuestGoalKind k)
        {
            switch (k)
            {
                case QuestGoalKind.Variable: return new string[] { "text", "Texto", "kind", "Tipo", "key", "Variável", "count", "Quantidade", "optional", "Extra", "bonus", "Bônus ao cumprir" };
                case QuestGoalKind.Signal: return new string[] { "text", "Texto", "kind", "Tipo", "key", "Sinal", "count", "Vezes", "optional", "Extra", "bonus", "Bônus ao cumprir" };
                case QuestGoalKind.Survive: return new string[] { "text", "Texto", "kind", "Tipo", "seconds", "Segundos", "optional", "Extra", "bonus", "Bônus ao cumprir" };
            }
            return new string[] { "text", "Texto", "kind", "Tipo", "item", "Item", "count", "Quantidade", "optional", "Extra", "bonus", "Bônus ao cumprir" };
        }

        static string[] FieldsOf(SerializedProperty p)
        {
            return Fields((QuestGoalKind)p.FindPropertyRelative("kind").enumValueIndex);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return DialogueEditorUtil.FieldsHeight(property, FieldsOf(property)) + 6f;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            DialogueEditorUtil.Separator(position);
            DialogueEditorUtil.DrawFields(position.x, position.y + 3f, position.width, property, FieldsOf(property));
            EditorGUI.EndProperty();
        }
    }
}
