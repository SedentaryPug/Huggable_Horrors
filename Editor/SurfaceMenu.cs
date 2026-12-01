using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Menus das superfícies (SurfaceProperties): poça de chão molhado, chão escorregadio, lama e painel de parede perigosa.
    /// Cada um cria uma caixa Trigger no ponto que a Scene View está olhando; o tipo se troca no componente (campo Preset).
    /// </summary>
    static class SurfaceMenu
    {
        const string Path = HorrorFPSMenu.Player + "Surfaces/";
        const int Order = HorrorFPSMenu.PlayerOrder + 9;

        static Vector3 ViewPoint()
        {
            SceneView sv = SceneView.lastActiveSceneView;
            return sv != null ? sv.pivot : Vector3.zero;
        }

        static GameObject CreateBox(string name, Vector3 offset, Vector3 size, SurfaceProperties.Preset preset, out SurfaceProperties surface)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.position = ViewPoint() + offset;
            BoxCollider box = Undo.AddComponent<BoxCollider>(go);
            box.isTrigger = true;
            box.size = size;
            surface = Undo.AddComponent<SurfaceProperties>(go);
            surface.ApplyPreset(preset);
            EditorUtility.SetDirty(surface);
            Selection.activeGameObject = go;
            return go;
        }

        static void AddFootsteps(GameObject go, NoiseSurface.Preset preset)
        {
            NoiseSurface noise = Undo.AddComponent<NoiseSurface>(go);
            noise.Kind = preset;
            noise.FootstepMultiplier = NoiseSurface.PresetValue(preset);
            EditorUtility.SetDirty(noise);
        }

        [MenuItem(Path + "Create Wet Floor", false, Order)]
        static void CreateWetFloor()
        {
            SurfaceProperties s;
            GameObject go = CreateBox("Wet Floor", Vector3.up * 0.1f, new Vector3(3f, 0.25f, 3f), SurfaceProperties.Preset.WetFloor, out s);
            AddFootsteps(go, NoiseSurface.Preset.Water);
            Debug.Log("[Surfaces] Chão molhado criado: correr nele tem chance de derrubar o jogador (e os monstros com o traço Surfaces que não ignoram 'molhado'). "
                + "Deite a caixa sobre o chão (até uns 0,3 m de altura). O NoiseSurface no mesmo objeto dá o som de água aos passos.", go);
        }

        [MenuItem(Path + "Create Slippery Floor (Ice)", false, Order + 1)]
        static void CreateSlipperyFloor()
        {
            SurfaceProperties s;
            GameObject go = CreateBox("Slippery Floor", Vector3.up * 0.1f, new Vector3(3f, 0.25f, 3f), SurfaceProperties.Preset.Ice, out s);
            Debug.Log("[Surfaces] Chão escorregadio criado (gelo): pouca aderência e chance de cair correndo, andando e ao pousar. "
                + "Troque o Preset para 'Oil' (óleo) ou ajuste 'Traction' e as chances.", go);
        }

        [MenuItem(Path + "Create Mud", false, Order + 2)]
        static void CreateMud()
        {
            SurfaceProperties s;
            GameObject go = CreateBox("Mud", Vector3.up * 0.1f, new Vector3(3f, 0.25f, 3f), SurfaceProperties.Preset.Mud, out s);
            AddFootsteps(go, NoiseSurface.Preset.Water);
            Debug.Log("[Surfaces] Lama criada: deixa mais lento quem anda nela (Speed Multiplier).", go);
        }

        [MenuItem(Path + "Create Hazard Wall (Electrified)", false, Order + 3)]
        static void CreateHazardWall()
        {
            SurfaceProperties s;
            GameObject go = CreateBox("Hazard Wall", Vector3.up * 1.25f, new Vector3(3f, 2.5f, 0.4f), SurfaceProperties.Preset.Electrified, out s);
            Debug.Log("[Surfaces] Painel de parede perigosa criado (cerca elétrica): encoste-o numa parede ou grade. Quem encosta leva dano, "
                + "é empurrado e faz barulho. Troque o Preset para 'Spikes' (espinhos), 'Rattling' (grade que chacoalha) ou 'Flesh' (parede de carne: tira sanidade).", go);
        }
    }
}
