using System.Text;
using HorrorFPS.ItemsEditor;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Menus de missões e memória: criar missão e catálogo, pôr os componentes em objetos e ver o estado no Play.</summary>
    static class QuestMenu
    {
        static string Folder { get { return ProjectPaths.Folder("Resources/HorrorFPS"); } }
        public static string QuestFolder { get { return ProjectPaths.Folder("Resources/HorrorFPS/Quests"); } }

        public static MemoryCatalog FindOrCreateCatalog(out bool created)
        {
            created = false;
            string[] guids = AssetDatabase.FindAssets("t:MemoryCatalog");
            if (guids.Length > 0)
            {
                MemoryCatalog found = AssetDatabase.LoadAssetAtPath<MemoryCatalog>(AssetDatabase.GUIDToAssetPath(guids[0]));
                if (found != null) return found;
            }
            WizardUtil.EnsureFolder(Folder);
            MemoryCatalog c = ScriptableObject.CreateInstance<MemoryCatalog>();
            AssetDatabase.CreateAsset(c, Folder + "/MemoryCatalog.asset");
            AssetDatabase.SaveAssets();
            created = true;
            return c;
        }

        [MenuItem(HorrorFPSMenu.Quests + "Create Quest", false, HorrorFPSMenu.QuestsOrder + 0)]
        static void CreateQuest()
        {
            WizardUtil.EnsureFolder(QuestFolder);
            string path = AssetDatabase.GenerateUniqueAssetPath(QuestFolder + "/NovaMissao.asset");
            QuestData q = ScriptableObject.CreateInstance<QuestData>();
            QuestStage stage = new QuestStage();
            stage.goals.Add(new QuestGoal());
            q.stages.Add(stage);
            AssetDatabase.CreateAsset(q, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = q;
            EditorGUIUtility.PingObject(q);
            Debug.Log("[Quests] Missão criada em " + path + ". Preencha o título, as etapas e a recompensa. Renomeie o asset (ou preencha 'Id') antes de usar nos diálogos.", q);
        }

        [MenuItem(HorrorFPSMenu.Quests + "Create Memory Catalog", false, HorrorFPSMenu.QuestsOrder + 0)]
        static void CreateCatalog()
        {
            bool created;
            MemoryCatalog c = FindOrCreateCatalog(out created);
            Selection.activeObject = c;
            EditorGUIUtility.PingObject(c);
            Debug.Log("[Memory] " + (created ? "Catálogo criado em " : "O catálogo já existia em ") + AssetDatabase.GetAssetPath(c)
                + ". Liste as ações que os NPCs podem lembrar.", c);
        }

        // ------------------------------------------------------------------ componentes nos selecionados

        [MenuItem(HorrorFPSMenu.Quests + "Add Quest Actions To Selected", false, HorrorFPSMenu.QuestsOrder + 1)]
        static void AddQuestActions() { AddToSelected<QuestActions>(); }

        [MenuItem(HorrorFPSMenu.Quests + "Add NPC Witness To Selected", false, HorrorFPSMenu.QuestsOrder + 1)]
        static void AddWitness() { AddToSelected<NpcWitness>(); }

        [MenuItem(HorrorFPSMenu.Quests + "Add Memory Reporter To Selected", false, HorrorFPSMenu.QuestsOrder + 1)]
        static void AddReporter() { AddToSelected<MemoryReporter>(); }

        [MenuItem(HorrorFPSMenu.Quests + "Add Quest Actions To Selected", true)]
        static bool CanAddQuestActions() { return HasSelection(); }

        [MenuItem(HorrorFPSMenu.Quests + "Add NPC Witness To Selected", true)]
        static bool CanAddWitness() { return HasSelection(); }

        [MenuItem(HorrorFPSMenu.Quests + "Add Memory Reporter To Selected", true)]
        static bool CanAddReporter() { return HasSelection(); }

        static bool HasSelection() { return Selection.gameObjects.Length > 0; }

        static void AddToSelected<T>() where T : Component
        {
            GameObject[] selected = Selection.gameObjects;
            int added = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i].GetComponent<T>() != null) continue;
                Undo.AddComponent<T>(selected[i]);
                added++;
            }
            Debug.Log("[Quests] " + typeof(T).Name + " adicionado a " + added + " objeto(s).");
        }

        // ------------------------------------------------------------------ depuração

        [MenuItem(HorrorFPSMenu.Quests + "Log Quest And Memory State", false, HorrorFPSMenu.QuestsOrder + 2)]
        static void LogState()
        {
            if (!Application.isPlaying) { Debug.Log("[Quests] Aperte Play para ver o andamento das missões e a memória dos NPCs."); return; }
            StringBuilder sb = new StringBuilder("[Quests] Moedas: ").Append(Wallet.Get());
            for (int i = 0; i < Quests.All.Count; i++)
            {
                QuestData q = Quests.All[i];
                sb.Append("\n  ").Append(q.Id).Append(": ").Append(Quests.StateOf(q.Id));
                if (Quests.IsActive(q.Id)) sb.Append(" (etapa ").Append(Quests.StageIndex(q.Id) + 1).Append('/').Append(q.StageCount).Append(')');
            }
            NpcWitness[] witnesses = HorrorUtil.FindAll<NpcWitness>();
            for (int i = 0; i < witnesses.Length; i++)
            {
                string npc = witnesses[i].NpcId;
                sb.Append("\n  ").Append(npc).Append(": impressão ").Append(NpcMemory.Impression(npc)).Append("; lembra de:");
                for (int d = 0; d < NpcMemory.All.Count; d++)
                {
                    int times = NpcMemory.TimesRemembered(npc, NpcMemory.All[d].id);
                    if (times > 0) sb.Append(' ').Append(NpcMemory.All[d].id).Append(" x").Append(times);
                }
            }
            Debug.Log(sb.ToString());
        }
    }
}
