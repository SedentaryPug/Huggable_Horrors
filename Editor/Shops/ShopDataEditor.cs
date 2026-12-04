using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Inspector da loja: os campos de sempre e os avisos de ofertas mal configuradas.</summary>
    [CustomEditor(typeof(ShopData))]
    public class ShopDataEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            ShopData shop = (ShopData)target;
            EditorGUILayout.HelpBox(shop.mode == ShopMode.Barter
                    ? "TROCA: o jogador põe na bandeja o que o NPC pede, aperta Efetivar Troca e pega o que ele deixou."
                    : "COMPRA: o jogador escolhe a oferta e paga. O inventário só aparece se faltar espaço.", MessageType.None);
            DrawDefaultInspector();

            List<string> problems = new List<string>();
            Check(shop, problems);
            if (problems.Count > 0) EditorGUILayout.Space(6);
            for (int i = 0; i < problems.Count; i++) EditorGUILayout.HelpBox(problems[i], MessageType.Warning);
        }

        /// <summary>Junta em 'problems' o que está errado ou não vai funcionar como parece.</summary>
        public static void Check(ShopData shop, List<string> problems)
        {
            if (shop == null) return;
            if (shop.offers == null || shop.offers.Count == 0) { problems.Add("A loja não tem nenhuma oferta."); return; }
            bool barter = shop.mode == ShopMode.Barter;
            for (int i = 0; i < shop.offers.Count; i++)
            {
                ShopOffer o = shop.offers[i];
                if (o == null) continue;
                string who = "Oferta " + (i + 1) + ": ";

                int gives = 0;
                if (o.gives != null)
                    for (int k = 0; k < o.gives.Count; k++)
                    {
                        ShopStack s = o.gives[k];
                        if (s == null || s.item == null) { problems.Add(who + "há uma linha de 'O NPC dá' sem item."); continue; }
                        gives++;
                        if (!s.item.AllowsDuplicates && s.count > 1) problems.Add(who + "'" + s.item.DisplayNameBase + "' não repete: o jogador recebe só 1.");
                    }
                if (gives == 0 && (o.extras == null || o.extras.IsEmpty)) problems.Add(who + "não dá nada (nem item, nem ganho extra).");

                if (barter)
                {
                    int wants = 0;
                    if (o.wants != null)
                        for (int k = 0; k < o.wants.Count; k++)
                        {
                            if (o.wants[k] == null || o.wants[k].item == null) problems.Add(who + "há uma linha de 'O NPC pede' sem item.");
                            else wants++;
                        }
                    if (wants == 0) problems.Add(who + "é uma troca sem item pedido: não pode ser efetivada.");
                    if (o.price != null && o.price.Count > 0) problems.Add(who + "tem preço, mas a loja é de troca (o preço é ignorado).");
                }
                else
                {
                    if (o.price != null)
                        for (int k = 0; k < o.price.Count; k++)
                        {
                            ShopPrice p = o.price[k];
                            if (p == null) continue;
                            if (p.amount <= 0) problems.Add(who + "há uma parte do preço com valor 0 (é ignorada).");
                            else if (p.kind == PriceKind.Custom && p.payment == null) problems.Add(who + "preço Custom sem forma de pagamento.");
                        }
                    if (o.wants != null && o.wants.Count > 0) problems.Add(who + "tem itens pedidos, mas a loja é de compra (são ignorados). Use o modo Barter.");
                }

                if (HasChance(o.conditions)) problems.Add(who + "condição 'Chance' é sorteada a cada avaliação: a oferta ficaria piscando.");
            }
            if (shop.attitudes != null)
                for (int i = 0; i < shop.attitudes.Count; i++)
                    if (shop.attitudes[i] != null && HasChance(shop.attitudes[i].conditions))
                        problems.Add("Atitude " + (i + 1) + ": condição 'Chance' é sorteada a cada avaliação: o preço mudaria sozinho.");
        }

        static bool HasChance(List<DialogueCondition> conditions)
        {
            if (conditions == null) return false;
            for (int i = 0; i < conditions.Count; i++) if (conditions[i] != null && conditions[i].kind == DialogueConditionKind.Chance) return true;
            return false;
        }
    }
}
