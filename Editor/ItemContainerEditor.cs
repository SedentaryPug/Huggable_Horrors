using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS.ItemsEditor
{
    /// <summary>
    /// Inspector dos inventários (GridContainer e ListContainer): os campos de sempre mais o editor visual dos itens iniciais
    /// (lista, seletor, arrastar-e-soltar e prévia da grade). Vale para o jogador, baús, armários, NPCs...
    /// Durante o Play aparece também o quadro "Adicionar agora": põe um item direto neste inventário, em tempo de jogo (para testar).
    /// </summary>
    [CustomEditor(typeof(ItemContainer), true)]
    public class ItemContainerEditor : Editor
    {
        StartingItemsView view;

        // quadro "Adicionar agora" (só em Play)
        ItemData runtimeItem;
        int runtimeCount = 1;
        string runtimeMessage;
        MessageType runtimeMessageType = MessageType.Info;

        void OnEnable()
        {
            view = null;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

            DrawPropertiesExcluding(serializedObject, "m_Script", "startingItems");

            if (Application.isPlaying)
            {
                EditorGUILayout.Space(6);
                DrawRuntimeAdd();
            }

            EditorGUILayout.Space(6);
            if (view == null) view = new StartingItemsView(serializedObject);
            view.OnGUI();

            serializedObject.ApplyModifiedProperties();
        }

        // ------------------------------------------------------------------ adicionar em tempo de jogo
        void DrawRuntimeAdd()
        {
            ItemContainer container = target as ItemContainer;
            if (container == null) return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Adicionar agora (em jogo)", EditorStyles.boldLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    runtimeItem = (ItemData)EditorGUILayout.ObjectField(runtimeItem, typeof(ItemData), false);
                    if (GUILayout.Button("Escolher…", GUILayout.Width(80))) ShowRuntimePicker();
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    runtimeCount = Mathf.Max(1, EditorGUILayout.IntField(new GUIContent("Quantidade",
                        "Itens empilháveis viram pilhas de 'Max Stack'; os outros entram um por um."), runtimeCount));
                    using (new EditorGUI.DisabledScope(runtimeItem == null))
                    {
                        if (GUILayout.Button("Adicionar", GUILayout.Width(90))) Give(container, runtimeItem, runtimeCount);
                    }
                }

                EditorGUILayout.LabelField("Também dá para arrastar um ItemData do Project para este quadro.", EditorStyles.miniLabel);

                if (!string.IsNullOrEmpty(runtimeMessage)) EditorGUILayout.HelpBox(runtimeMessage, runtimeMessageType);
            }
            // o quadro inteiro aceita soltar
            HandleRuntimeDrop(GUILayoutUtility.GetLastRect(), container);
        }

        void HandleRuntimeDrop(Rect area, ItemContainer container)
        {
            Event ev = Event.current;
            if (ev.type != EventType.DragUpdated && ev.type != EventType.DragPerform) return;
            if (!area.Contains(ev.mousePosition)) return;

            bool any = false;
            Object[] refs = DragAndDrop.objectReferences;
            for (int i = 0; i < refs.Length; i++) if (refs[i] is ItemData) any = true;
            if (!any) return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (ev.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                for (int i = 0; i < refs.Length; i++)
                {
                    ItemData d = refs[i] as ItemData;
                    if (d == null) continue;
                    runtimeItem = d;
                    Give(container, d, runtimeCount);
                }
            }
            ev.Use();
        }

        void ShowRuntimePicker()
        {
            string[] guids = AssetDatabase.FindAssets("t:ItemData");
            List<ItemData> all = new List<ItemData>();
            for (int i = 0; i < guids.Length; i++)
            {
                ItemData d = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (d != null) all.Add(d);
            }
            all.Sort((a, b) =>
            {
                int c = string.Compare(a.category.ToString(), b.category.ToString(), System.StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase);
            });

            GenericMenu menu = new GenericMenu();
            if (all.Count == 0) menu.AddDisabledItem(new GUIContent("Nenhum ItemData no projeto"));
            for (int i = 0; i < all.Count; i++)
            {
                ItemData d = all[i];
                menu.AddItem(new GUIContent(d.category + "/" + d.name), d == runtimeItem, () => { runtimeItem = d; Repaint(); });
            }
            menu.ShowAsContext();
        }

        /// <summary>
        /// Põe 'count' unidades no inventário. Com dono (jogador, NPC): pelo InventoryOwner, preferindo ESTE contêiner (o que não couber
        /// aqui pode ir para outro do mesmo dono, como no jogo). Item carregado (ItemData.carry) vai direto para a mão direita.
        /// Sem dono (baú solto): direto neste contêiner.
        /// </summary>
        void Give(ItemContainer container, ItemData data, int count)
        {
            if (data == null || count <= 0) return;
            InventoryOwner owner = container.Owner;

            if (data.IsCarryOnly)
            {
                if (owner != null && owner.CarryToHand(new ItemInstance(data, 1), HandSide.Right))
                    SetMessage("'" + data.name + "' é um item carregado: foi direto para a mão.", MessageType.Info);
                else
                    SetMessage("'" + data.name + "' é um item carregado (não entra em inventário) e este contêiner não tem jogador para segurá-lo.", MessageType.Warning);
                return;
            }

            int per = data.stackable ? Mathf.Max(1, data.maxStack) : 1;
            int remaining = count, added = 0;
            while (remaining > 0)
            {
                int n = Mathf.Min(per, remaining);
                int got;
                if (owner != null) got = owner.AddItem(data, n, container.ContainerId);
                else got = container.AddPartial(new ItemInstance(data, n));
                added += got;
                remaining -= n;
                if (got < n) break;         // não coube mais: para aqui
            }

            if (added >= count) SetMessage("Adicionado: " + data.name + " ×" + added + ".", MessageType.Info);
            else if (added > 0) SetMessage("Só couberam " + added + " de " + count + " (" + data.name + "). Falta espaço ou a categoria não é aceita.", MessageType.Warning);
            else SetMessage("Não coube: " + data.name + ". Sem espaço, categoria não aceita ou o item não pode repetir.", MessageType.Warning);
        }

        void SetMessage(string text, MessageType type)
        {
            runtimeMessage = text;
            runtimeMessageType = type;
            Repaint();
        }
    }
}
