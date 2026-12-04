using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Inspector de "item + quantidade" numa linha só.</summary>
    [CustomPropertyDrawer(typeof(ShopStack))]
    public class ShopStackDrawer : PropertyDrawer
    {
        const float CountW = 56f;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return DialogueEditorUtil.LineH;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect line = EditorGUI.IndentedRect(position);
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            EditorGUI.PropertyField(new Rect(line.x, line.y, line.width - CountW - 22f, line.height), property.FindPropertyRelative("item"), GUIContent.none);
            EditorGUI.LabelField(new Rect(line.xMax - CountW - 18f, line.y, 14f, line.height), "x");
            EditorGUI.PropertyField(new Rect(line.xMax - CountW, line.y, CountW, line.height), property.FindPropertyRelative("count"), GUIContent.none);
            EditorGUI.indentLevel = indent;
            EditorGUI.EndProperty();
        }
    }

    /// <summary>Inspector de uma parte do preço: mostra só os campos do tipo escolhido.</summary>
    [CustomPropertyDrawer(typeof(ShopPrice))]
    public class ShopPriceDrawer : PropertyDrawer
    {
        static string[] Fields(PriceKind k)
        {
            switch (k)
            {
                case PriceKind.Coins: return new string[] { "amount", "Moedas", "currency", "Moeda (vazio = moedas)" };
                case PriceKind.Health: return new string[] { "amount", "Vida" };
                case PriceKind.Sanity: return new string[] { "amount", "Sanidade" };
            }
            return new string[] { "amount", "Quantidade", "payment", "Forma de pagamento" };
        }

        static string[] FieldsOf(SerializedProperty p)
        {
            return Fields((PriceKind)p.FindPropertyRelative("kind").enumValueIndex);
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

    /// <summary>Inspector de uma oferta: o cabeçalho resume o negócio e só aparecem os campos do modo da loja (compra ou troca).</summary>
    [CustomPropertyDrawer(typeof(ShopOffer))]
    public class ShopOfferDrawer : PropertyDrawer
    {
        static readonly string[] BarterFields =
        {
            "title", "Nome (vazio = o item)", "description", "Descrição", "gives", "O NPC dá", "wants", "O NPC pede",
            "extras", "Ganhos extras", "stock", "Estoque (0 = sem limite)", "conditions", "Condições",
            "lockedText", "Texto bloqueada (vazio = esconde)", "questSignal", "Sinal de missão", "id", "Id (vai para o save)"
        };

        static readonly string[] BuyFields =
        {
            "title", "Nome (vazio = o item)", "description", "Descrição", "gives", "O NPC dá", "price", "Preço (vazio = de graça)",
            "extras", "Ganhos extras", "stock", "Estoque (0 = sem limite)", "conditions", "Condições",
            "lockedText", "Texto bloqueada (vazio = esconde)", "questSignal", "Sinal de missão", "id", "Id (vai para o save)"
        };

        static string[] FieldsOf(SerializedProperty p)
        {
            SerializedProperty mode = p.serializedObject.FindProperty("mode");
            return mode != null && mode.enumValueIndex == (int)ShopMode.Barter ? BarterFields : BuyFields;
        }

        static string Summary(SerializedProperty p)
        {
            string title = p.FindPropertyRelative("title").stringValue;
            string gives = Items(p.FindPropertyRelative("gives"));
            SerializedProperty mode = p.serializedObject.FindProperty("mode");
            bool barter = mode != null && mode.enumValueIndex == (int)ShopMode.Barter;
            string cost = barter ? Items(p.FindPropertyRelative("wants")) : Prices(p.FindPropertyRelative("price"));
            string left = !string.IsNullOrEmpty(title) ? title : (gives.Length > 0 ? gives : "(oferta vazia)");
            if (barter) return cost.Length > 0 ? left + "  ←  " + cost : left;
            return left + "  —  " + (cost.Length > 0 ? cost : "grátis");
        }

        static string Items(SerializedProperty list)
        {
            string text = "";
            if (list == null) return text;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                ItemData item = entry.FindPropertyRelative("item").objectReferenceValue as ItemData;
                if (item == null) continue;
                int count = entry.FindPropertyRelative("count").intValue;
                text += (text.Length > 0 ? ", " : "") + (count > 1 ? count + "x " : "") + item.DisplayNameBase;
            }
            return text;
        }

        static string Prices(SerializedProperty list)
        {
            string text = "";
            if (list == null) return text;
            for (int i = 0; i < list.arraySize; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                int amount = entry.FindPropertyRelative("amount").intValue;
                if (amount <= 0) continue;
                PriceKind kind = (PriceKind)entry.FindPropertyRelative("kind").enumValueIndex;
                string what;
                if (kind == PriceKind.Coins)
                {
                    string currency = entry.FindPropertyRelative("currency").stringValue;
                    what = string.IsNullOrEmpty(currency) ? "moedas" : currency;
                }
                else if (kind == PriceKind.Health) what = "vida";
                else if (kind == PriceKind.Sanity) what = "sanidade";
                else
                {
                    ShopPayment payment = entry.FindPropertyRelative("payment").objectReferenceValue as ShopPayment;
                    what = payment != null ? payment.DisplayName : "(sem forma de pagamento)";
                }
                text += (text.Length > 0 ? " + " : "") + amount + " " + what;
            }
            return text;
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float h = DialogueEditorUtil.LineH + 6f;
            if (property.isExpanded) h += DialogueEditorUtil.FieldsHeight(property, FieldsOf(property)) + 4f;
            return h;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            DialogueEditorUtil.Separator(position);
            float lh = DialogueEditorUtil.LineH;
            Rect head = new Rect(position.x + 12f, position.y + 3f, position.width - 12f, lh);
            property.isExpanded = EditorGUI.Foldout(head, property.isExpanded, Summary(property), true);
            if (property.isExpanded)
                DialogueEditorUtil.DrawFields(position.x + 12f, position.y + lh + 7f, position.width - 12f, property, FieldsOf(property));
            EditorGUI.EndProperty();
        }
    }
}
