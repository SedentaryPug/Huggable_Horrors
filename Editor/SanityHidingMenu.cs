using UnityEditor;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Menus do gatilho de sanidade, da transformação do stalker por sanidade e dos esconderijos com propriedades (quebrável,
    /// inutilizável, perigoso, lento). Os objetos nascem no ponto que a Scene View está olhando.
    /// </summary>
    static class SanityHidingMenu
    {
        const int PlayerOrder = HorrorFPSMenu.PlayerOrder + 13;     // depois das superfícies (+9 a +12)
        const int StalkerOrder = HorrorFPSMenu.StalkerOrder + 17;

        static Vector3 ViewPoint()
        {
            SceneView sv = SceneView.lastActiveSceneView;
            return sv != null ? sv.pivot : Vector3.zero;
        }

        static GameObject NewObject(string name)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.position = ViewPoint();
            Selection.activeGameObject = go;
            return go;
        }

        [MenuItem(HorrorFPSMenu.Player + "Create Sanity Trigger", false, PlayerOrder)]
        static void CreateSanityTrigger()
        {
            GameObject go = NewObject("Sanity Trigger");
            Undo.AddComponent<SanityTrigger>(go);
            Debug.Log("[Sanity] Gatilho de sanidade criado. Escolha a condição (cai abaixo, sobe acima, diminuiu, aumentou, faixa) e ligue os eventos: "
                + "eles recebem o jogador cuja sanidade mexeu. Por código: SanityTrigger.Triggered, SanityEvents.Lowered e SanityEvents.Raised.", go);
        }

        [MenuItem(HorrorFPSMenu.Stalker + "Create Stalker Sanity Morph", false, StalkerOrder)]
        static void CreateStalkerSanityMorph()
        {
            GameObject go = NewObject("Stalker Sanity Morph");
            Undo.AddComponent<StalkerSanityMorph>(go);
            Debug.Log("[Stalker] Transformação por sanidade criada. Preencha 'From Id' (o stalker normal) e 'To Id' (o outro inimigo); as duas "
                + "StalkerDefinition precisam estar em Resources/HorrorFPS/Stalkers. Quando a sanidade cair abaixo de 'Morph Below' o primeiro vira o segundo.", go);
        }

        [MenuItem(HorrorFPSMenu.Player + "Hiding Spot Presets/Make Selected Breakable", false, PlayerOrder + 1)]
        static void MakeBreakable()
        {
            HidingSpot spot = Selected();
            if (spot == null) return;
            SerializedObject so = new SerializedObject(spot);
            so.FindProperty("breakable").boolValue = true;
            so.FindProperty("breakHealth").floatValue = 40f;
            so.FindProperty("breakWhenFoundChance").floatValue = 0.35f;
            so.ApplyModifiedProperties();
            Debug.Log("[Hiding] Esconderijo quebrável: 40 de vida e 35% de chance de quebrar quando um monstro acha quem está dentro. "
                + "Ligue 'Show When Broken' / 'Hide When Broken' para trocar o modelo. Ponha SaveableEntity para salvar.", spot);
        }

        [MenuItem(HorrorFPSMenu.Player + "Hiding Spot Presets/Make Selected Unusable", false, PlayerOrder + 2)]
        static void MakeUnusable()
        {
            HidingSpot spot = Selected();
            if (spot == null) return;
            SerializedObject so = new SerializedObject(spot);
            so.FindProperty("usable").boolValue = false;
            so.ApplyModifiedProperties();
            Debug.Log("[Hiding] Esconderijo inutilizável (aparece 'Bloqueado'). Preencha 'Usable When Variable' para liberar por uma variável, "
                + "ou chame SetUsable(true) de um evento.", spot);
        }

        [MenuItem(HorrorFPSMenu.Player + "Hiding Spot Presets/Make Selected Hurtful", false, PlayerOrder + 3)]
        static void MakeHurtful()
        {
            HidingSpot spot = Selected();
            if (spot == null) return;
            SerializedObject so = new SerializedObject(spot);
            so.FindProperty("damageOnEnter").floatValue = 5f;
            so.FindProperty("damagePerSecond").floatValue = 1.5f;
            so.ApplyModifiedProperties();
            Debug.Log("[Hiding] Esconderijo perigoso: 5 de dano ao entrar e 1,5 por segundo lá dentro. Ajuste 'Damage Kind' (fogo, físico...).", spot);
        }

        [MenuItem(HorrorFPSMenu.Player + "Hiding Spot Presets/Make Selected Slow To Enter", false, PlayerOrder + 4)]
        static void MakeSlow()
        {
            HidingSpot spot = Selected();
            if (spot == null) return;
            SerializedObject so = new SerializedObject(spot);
            so.FindProperty("extraHideTime").floatValue = 2.5f;
            so.FindProperty("extraHideNoiseRadius").floatValue = 5f;
            so.ApplyModifiedProperties();
            Debug.Log("[Hiding] Esconderijo lento: 2,5 s a mais para entrar, fazendo barulho (5 m) enquanto isso.", spot);
        }

        static HidingSpot Selected()
        {
            GameObject go = Selection.activeGameObject;
            HidingSpot spot = go != null ? go.GetComponent<HidingSpot>() : null;
            if (spot == null) Debug.LogWarning("[Hiding] Selecione um objeto com HidingSpot (Add Component > HorrorFPS > Props > Hiding Spot).");
            return spot;
        }
    }
}
