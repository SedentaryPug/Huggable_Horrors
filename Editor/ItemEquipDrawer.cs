using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS.ItemsEditor
{
    /// <summary>
    /// Campo "equip" do ItemData: escolhe o tipo (o "script" do item: lanterna, arma branca, arma de fogo, arremessável, jato), mostra só os
    /// campos daquele tipo (a lista de campos vem do <see cref="ItemScriptCatalog"/>) e tem botões de modelo (Lanterna, Pistola, Garrafa,
    /// Sinalizador...) que preenchem tudo, inclusive o slot de equipar.
    /// </summary>
    [CustomPropertyDrawer(typeof(ItemEquip))]
    public class ItemEquipDrawer : PropertyDrawer
    {
        const float Pad = 2f;

        // estilos de uso (tecla V): arma branca e arma de fogo
        static readonly string[] Styles = { "baseStyleLabel", "styleSwitchSeconds", "styles" };

        // blocos recolhidos / abertos (por item e por bloco)
        static readonly Dictionary<string, bool> Open = new Dictionary<string, bool>();

        static bool HasStyleSection(EquipKind k) { return k == EquipKind.Melee || k == EquipKind.Firearm; }

        /// <summary>O ItemData dono deste campo é um item carregado (ItemData.carry diferente de Nenhum)?</summary>
        static bool IsCarried(SerializedProperty p)
        {
            SerializedProperty c = p.serializedObject.FindProperty("carry");
            return c != null && c.enumValueIndex != 0;
        }

        static EquipKind KindOf(SerializedProperty p)
        {
            SerializedProperty k = p.FindPropertyRelative("kind");
            return k == null ? EquipKind.None : (EquipKind)k.enumValueIndex;
        }

        /// <summary>Os tipos dos estilos de uso (para mostrar também os campos de arremesso e jato que eles usam).</summary>
        static List<EquipKind> StyleKinds(SerializedProperty p)
        {
            List<EquipKind> list = new List<EquipKind>();
            SerializedProperty s = p.FindPropertyRelative("styles");
            if (s == null || !s.isArray) return list;
            for (int i = 0; i < s.arraySize; i++)
            {
                SerializedProperty k = s.GetArrayElementAtIndex(i).FindPropertyRelative("kind");
                if (k != null) list.Add((EquipKind)k.enumValueIndex);
            }
            return list;
        }

        static string KeyOf(SerializedProperty p, ItemScriptGroup g)
        {
            return p.serializedObject.targetObject.GetInstanceID() + "/" + g.title;
        }

        static bool IsOpen(SerializedProperty p, ItemScriptGroup g)
        {
            if (!g.collapsible) return true;
            bool v;
            return Open.TryGetValue(KeyOf(p, g), out v) ? v : g.openByDefault;
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight + Pad;
            float h = line * 2f;                                   // tipo + botões de modelo
            EquipKind kind = KindOf(property);
            h += line * 1.6f;                                      // resumo do script escolhido (ou a dica do tipo Nenhum)
            if (kind == EquipKind.None)
            {
                if (IsCarried(property))
                {
                    h += line + Heights(property, ItemScriptCatalog.InHand.fields);      // item carregado sem tipo: ainda aparece na mão
                    h += line + (IsOpen(property, ItemScriptCatalog.Arms) ? Heights(property, ItemScriptCatalog.Arms.fields) : 0f);
                }
                return h;
            }

            List<ItemScriptGroup> groups = ItemScriptCatalog.GroupsFor(kind, StyleKinds(property));
            for (int i = 0; i < groups.Count; i++)
            {
                h += line;                                         // título do bloco
                if (IsOpen(property, groups[i])) h += Heights(property, groups[i].fields);
            }
            if (HasStyleSection(kind))
            {
                h += line;                                         // subtítulo "Estilos de uso"
                if (CanAddButtStroke(property, kind)) h += line;   // botão "Adicionar coronhada"
                h += Heights(property, Styles);
            }
            return h;
        }

        static float Heights(SerializedProperty p, string[] names)
        {
            float h = 0f;
            for (int i = 0; i < names.Length; i++)
            {
                SerializedProperty c = p.FindPropertyRelative(names[i]);
                if (c != null) h += EditorGUI.GetPropertyHeight(c, true) + Pad;
            }
            return h;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            float line = EditorGUIUtility.singleLineHeight;
            Rect r = new Rect(position.x, position.y, position.width, line);

            SerializedProperty kindProp = property.FindPropertyRelative("kind");
            EditorGUI.PropertyField(r, kindProp, new GUIContent("Tipo (script)", "O que este item faz quando equipado. É o mesmo que a lista \"Script do item\" do Item Studio."));
            r.y += line + Pad;

            DrawPresets(r, property);
            r.y += line + Pad;

            EquipKind kind = KindOf(property);
            ItemScriptInfo info = ItemScriptCatalog.Of(kind);
            bool carriedItem = IsCarried(property);
            Rect help = new Rect(r.x, r.y, r.width, line * 1.6f);
            if (kind == EquipKind.None)
                EditorGUI.HelpBox(help, carriedItem
                    ? "Item carregado sem tipo: só fica na mão (o botão da mão usa a ação principal, se houver). Ajuste a pose abaixo."
                    : "Sem comportamento próprio: vale a ação principal do item. Escolha um modelo acima ou mude o Tipo.", MessageType.None);
            else
                EditorGUI.HelpBox(help, info.summary, MessageType.None);
            r.y += line * 1.6f + Pad;

            if (kind == EquipKind.None)
            {
                if (carriedItem)
                {
                    r = Section(r, "Na mão");
                    r = Fields(r, property, ItemScriptCatalog.InHand.fields);
                    r = Group(r, property, ItemScriptCatalog.Arms);
                }
                EditorGUI.EndProperty();
                return;
            }

            List<ItemScriptGroup> groups = ItemScriptCatalog.GroupsFor(kind, StyleKinds(property));
            for (int i = 0; i < groups.Count; i++) r = Group(r, property, groups[i]);

            if (HasStyleSection(kind))
            {
                r = Section(r, "Estilos de uso (V / segurar R): ex. espingarda vira coronhada");
                if (CanAddButtStroke(property, kind))
                {
                    if (GUI.Button(r, new GUIContent("Adicionar coronhada", "Cria o estilo de golpe nesta arma sem mudar os outros valores dela.")))
                        AddButtStroke(property);
                    r.y += line + Pad;
                }
                r = Fields(r, property, Styles);
            }
            EditorGUI.EndProperty();
        }

        /// <summary>Um bloco de campos: título (com seta se puder recolher) e, aberto, os campos.</summary>
        static Rect Group(Rect r, SerializedProperty p, ItemScriptGroup g)
        {
            float line = EditorGUIUtility.singleLineHeight;
            Rect title = new Rect(r.x, r.y, r.width, line);
            if (g.collapsible)
            {
                bool was = IsOpen(p, g);
                bool now = EditorGUI.Foldout(title, was, g.title, true);
                if (now != was) Open[KeyOf(p, g)] = now;
            }
            else EditorGUI.LabelField(title, g.title, EditorStyles.boldLabel);
            r.y += line + Pad;
            if (IsOpen(p, g)) r = Fields(r, p, g.fields);
            return r;
        }

        /// <summary>Arma de fogo ainda sem nenhum estilo: dá para criar a coronhada com um clique.</summary>
        static bool CanAddButtStroke(SerializedProperty p, EquipKind kind)
        {
            if (kind != EquipKind.Firearm) return false;
            SerializedProperty s = p.FindPropertyRelative("styles");
            return s != null && s.arraySize == 0;
        }

        static void AddButtStroke(SerializedProperty property)
        {
            Object[] targets = property.serializedObject.targetObjects;
            property.serializedObject.ApplyModifiedProperties();
            Undo.RecordObjects(targets, "Adicionar coronhada");
            for (int t = 0; t < targets.Length; t++)
            {
                ItemData d = targets[t] as ItemData;
                if (EquipPresets.AddButtStroke(d)) EditorUtility.SetDirty(d);
            }
            property.serializedObject.Update();
            GUI.changed = true;
        }

        static Rect Section(Rect r, string title)
        {
            EditorGUI.LabelField(new Rect(r.x, r.y, r.width, EditorGUIUtility.singleLineHeight), title, EditorStyles.boldLabel);
            r.y += EditorGUIUtility.singleLineHeight + Pad;
            return r;
        }

        static Rect Fields(Rect r, SerializedProperty p, string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                SerializedProperty c = p.FindPropertyRelative(names[i]);
                if (c == null) continue;
                float h = EditorGUI.GetPropertyHeight(c, true);
                EditorGUI.PropertyField(new Rect(r.x, r.y, r.width, h), c, true);
                r.y += h + Pad;
            }
            return r;
        }

        void DrawPresets(Rect r, SerializedProperty property)
        {
            int n = EquipPresets.Names.Length;
            float w = (r.width - EditorGUIUtility.labelWidth) / n;
            EditorGUI.LabelField(new Rect(r.x, r.y, EditorGUIUtility.labelWidth, r.height), new GUIContent("Modelos", "Preenche todos os valores do tipo escolhido (e o slot de equipar)."));
            for (int i = 0; i < n; i++)
            {
                Rect b = new Rect(r.x + EditorGUIUtility.labelWidth + w * i, r.y, w - 2f, r.height);
                if (!GUI.Button(b, EquipPresets.Names[i], EditorStyles.miniButton)) continue;

                Object[] targets = property.serializedObject.targetObjects;
                Undo.RecordObjects(targets, "Modelo de equipamento");
                for (int t = 0; t < targets.Length; t++)
                {
                    ItemData d = targets[t] as ItemData;
                    if (d == null) continue;
                    EquipPresets.Apply(d, (EquipPreset)i);
                    EditorUtility.SetDirty(d);
                }
                property.serializedObject.Update();
                GUI.changed = true;
                break;
            }
        }
    }
}
