using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Menus de desempenho: montar LODGroup nos objetos selecionados, relatório da cena aberta e medidor na tela.</summary>
    public static class PerformanceMenu
    {
        const string AddLod = HorrorFPSMenu.Performance + "Add LOD To Selected";
        const string Report = HorrorFPSMenu.Performance + "Scene Performance Report";
        const string Meter = HorrorFPSMenu.Performance + "Show Performance Meter";

        /// <summary>Altura na tela (fração) abaixo da qual o objeto deixa de ser desenhado.</summary>
        const float CullHeight = 0.015f;

        static readonly Regex LodSuffix = new Regex(@"_LOD(\d+)$", RegexOptions.IgnoreCase);

        [MenuItem(AddLod, false, HorrorFPSMenu.PerformanceOrder)]
        static void AddLodToSelected()
        {
            int added = 0, skipped = 0;
            foreach (GameObject go in Selection.gameObjects)
            {
                if (EditorUtility.IsPersistent(go) || go.GetComponentInChildren<LODGroup>(true) != null || go.GetComponentInParent<LODGroup>() != null) { skipped++; continue; }
                LOD[] lods = BuildLods(go);
                if (lods == null) { skipped++; continue; }
                LODGroup group = Undo.AddComponent<LODGroup>(go);
                group.SetLODs(lods);
                group.RecalculateBounds();
                EditorUtility.SetDirty(group);
                added++;
            }
            Debug.Log("[Performance] LODGroup criado em " + added + " objeto(s); " + skipped +
                      " pulado(s) (sem malha, já com LODGroup ou asset do Project: abra o prefab ou selecione na cena).");
        }

        [MenuItem(AddLod, true)]
        static bool CanAddLod() { return Selection.gameObjects.Length > 0; }

        /// <summary>Filhos com sufixo _LOD0, _LOD1... viram níveis. Sem sufixo, um nível só que some quando fica minúsculo.</summary>
        static LOD[] BuildLods(GameObject root)
        {
            SortedDictionary<int, List<Renderer>> levels = new SortedDictionary<int, List<Renderer>>();
            List<Renderer> always = new List<Renderer>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                int level = LevelOf(r.transform, root.transform);
                if (level < 0) { always.Add(r); continue; }
                List<Renderer> list;
                if (!levels.TryGetValue(level, out list)) { list = new List<Renderer>(); levels.Add(level, list); }
                list.Add(r);
            }
            if (levels.Count == 0 && always.Count == 0) return null;
            if (levels.Count == 0) return new[] { new LOD(CullHeight, always.ToArray()) };

            List<LOD> lods = new List<LOD>();
            int i = 0;
            foreach (List<Renderer> list in levels.Values)
            {
                // cada nível seguinte entra quando o objeto ocupa metade da altura do anterior
                float height = i == levels.Count - 1 ? CullHeight : 0.5f / (1 << i);
                list.AddRange(always);   // o que não tem sufixo aparece em todos os níveis
                lods.Add(new LOD(Mathf.Max(height, CullHeight * (levels.Count - i)), list.ToArray()));
                i++;
            }
            return lods.ToArray();
        }

        static int LevelOf(Transform t, Transform root)
        {
            for (; t != null; t = t.parent)
            {
                Match m = LodSuffix.Match(t.name);
                int level;
                if (m.Success && int.TryParse(m.Groups[1].Value, out level)) return level;
                if (t == root) break;
            }
            return -1;
        }

        [MenuItem(Report, false, HorrorFPSMenu.PerformanceOrder + 1)]
        static void SceneReport()
        {
            int renderers = 0, noLod = 0, notStatic = 0;
            long triangles = 0;
            List<KeyValuePair<long, GameObject>> heavy = new List<KeyValuePair<long, GameObject>>();
            foreach (Renderer r in HorrorUtil.FindAll<Renderer>())
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer) mesh = ((SkinnedMeshRenderer)r).sharedMesh;
                else if (r is MeshRenderer) { MeshFilter f = r.GetComponent<MeshFilter>(); if (f != null) mesh = f.sharedMesh; }
                if (mesh == null) continue;
                long t = 0;
                for (int s = 0; s < mesh.subMeshCount; s++) t += (long)mesh.GetIndexCount(s) / 3;
                renderers++;
                triangles += t;
                if (r.GetComponentInParent<LODGroup>() == null) { noLod++; heavy.Add(new KeyValuePair<long, GameObject>(t, r.gameObject)); }
                if (r is MeshRenderer && !r.gameObject.isStatic) notStatic++;
            }

            int lights = 0, shadowed = 0;
            foreach (Light l in HorrorUtil.FindAll<Light>())
            {
                lights++;
                if (l.shadows != LightShadows.None) shadowed++;
            }

            StringBuilder sb = new StringBuilder("[Performance] Cena(s) aberta(s)\n");
            sb.AppendLine("Malhas: " + renderers + " (" + triangles.ToString("N0") + " triângulos, contando todos os níveis de LOD)");
            sb.AppendLine("Sem LODGroup: " + noLod + "   |   MeshRenderer não estático: " + notStatic);
            sb.AppendLine("Luzes: " + lights + " (" + shadowed + " com sombra)");
            Debug.Log(sb.ToString());

            heavy.Sort((a, b) => b.Key.CompareTo(a.Key));
            for (int i = 0; i < heavy.Count && i < 5; i++)
                Debug.Log("[Performance] Malha pesada sem LOD: " + heavy[i].Value.name + " (" + heavy[i].Key.ToString("N0") + " triângulos)", heavy[i].Value);
        }

        [MenuItem(Meter, false, HorrorFPSMenu.PerformanceOrder + 2)]
        static void ToggleMeter() { PerfDirector.OverlayEnabled = !PerfDirector.OverlayEnabled; }

        [MenuItem(Meter, true)]
        static bool MeterCheck()
        {
            Menu.SetChecked(Meter, PerfDirector.OverlayEnabled);
            return true;
        }
    }
}
