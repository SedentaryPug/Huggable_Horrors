using UnityEditor;
using UnityEngine;

namespace HorrorFPS.ItemsEditor
{
    /// <summary>
    /// Campo "equip" do ItemData: escolhe o tipo (lanterna, arma branca, arma de fogo, arremessável), mostra só os campos daquele tipo e
    /// tem botões de modelo (Lanterna, Pistola, Garrafa, Sinalizador...) que preenchem tudo, inclusive o slot de equipar.
    /// </summary>
    [CustomPropertyDrawer(typeof(ItemEquip))]
    public class ItemEquipDrawer : PropertyDrawer
    {
        const float Pad = 2f;

        static readonly string[] Held = { "heldPrefab", "heldPosition", "heldEuler", "heldScale" };
        static readonly string[] Lamp = { "lightRange", "lightAngle", "lightIntensity", "lightColor", "batterySeconds", "useSound" };
        static readonly string[] Melee = { "grip", "damage", "range", "noise", "swingSeconds", "hitRadius", "durability",
        "heavyAttack", "heavyHoldSeconds", "heavyDamageMultiplier", "heavySwingMultiplier", "heavyNoiseMultiplier", "heavyDurabilityCost", "useSound" };
        static readonly string[] Gun =
        {
            "grip", "damage", "range", "noise", "shotsPerSecond", "automatic", "pellets", "spread", "magazineSize",
            "ammoItem", "reloadSeconds", "recoil", "useSound", "emptySound", "reloadSound"
        };

        static readonly string[] Throwable =
        {
            "throwEffect", "throwPrefab", "throwSpeed", "throwChargeSeconds", "throwMinPower", "throwArc",
            "throwNoise", "throwImpactSound", "lureSeconds", "lureNoise", "lureInterval", "lureSound",
            "lureAlwaysInvestigate", "lureKey", "flareColor", "flareRange", "flareIntensity"
        };

        // Fase 3: só arma de fogo (segunda seção)
        static readonly string[] GunPrecision =
        {
            "aimSpreadMultiplier", "bloomPerShot", "bloomMax", "bloomRecover", "moveSpread",
            "oneHandSpreadMultiplier", "oneHandRecoilMultiplier", "oneHandDropChance"
        };

        // estilos de uso (tecla V): arma branca e arma de fogo
        static readonly string[] Styles = { "baseStyleLabel", "styleSwitchSeconds", "styles" };

        static bool HasStyleSection(EquipKind k) { return k == EquipKind.Melee || k == EquipKind.Firearm; }

        static string[] FieldsOf(EquipKind k)
        {
            switch (k)
            {
                case EquipKind.Flashlight: return Lamp;
                case EquipKind.Melee: return Melee;
                case EquipKind.Firearm: return Gun;
                case EquipKind.Throwable: return Throwable;
            }
            return new string[0];
        }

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

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float line = EditorGUIUtility.singleLineHeight + Pad;
            float h = line * 2f;                                   // tipo + botões de modelo
            EquipKind kind = KindOf(property);
            if (kind == EquipKind.None)
            {
                h += line * 1.6f;                                  // dica
                if (IsCarried(property)) h += line + Heights(property, Held);      // item carregado sem tipo: ainda aparece na mão
                return h;
            }

            h += line;                                             // subtítulo "Na mão"
            h += Heights(property, Held);
            h += line;                                             // subtítulo do tipo
            h += Heights(property, FieldsOf(kind));
            if (kind == EquipKind.Firearm)
            {
                h += line;                                         // subtítulo "Precisão e arma pesada"
                h += Heights(property, GunPrecision);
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
            EditorGUI.PropertyField(r, kindProp, new GUIContent("Tipo", "O que este item faz quando equipado."));
            r.y += line + Pad;

            DrawPresets(r, property);
            r.y += line + Pad;

            EquipKind kind = KindOf(property);
            if (kind == EquipKind.None)
            {
                Rect help = new Rect(r.x, r.y, r.width, line * 1.6f);
                bool carriedItem = IsCarried(property);
                EditorGUI.HelpBox(help, carriedItem
                    ? "Item carregado sem tipo: só fica na mão (o botão da mão usa a ação principal, se houver). Ajuste a pose abaixo."
                    : "Sem comportamento próprio: vale a ação principal do item. Escolha um modelo acima ou mude o Tipo.", MessageType.None);
                r.y += line * 1.6f + Pad;
                if (carriedItem)
                {
                    r = Section(r, "Na mão");
                    Fields(r, property, Held);
                }
                EditorGUI.EndProperty();
                return;
            }

            r = Section(r, "Na mão");
            r = Fields(r, property, Held);
            r = Section(r, kind == EquipKind.Flashlight ? "Lanterna" : kind == EquipKind.Melee ? "Arma branca" : kind == EquipKind.Throwable ? "Arremessável (isca)" : "Arma de fogo");
            r = Fields(r, property, FieldsOf(kind));
            if (kind == EquipKind.Firearm)
            {
                r = Section(r, "Precisão e arma pesada (uma mão só)");
                r = Fields(r, property, GunPrecision);
            }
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
