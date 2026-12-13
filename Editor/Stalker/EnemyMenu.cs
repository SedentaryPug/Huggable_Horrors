using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorrorFPS
{
    /// <summary>
    /// Os dois menus de entrada do inimigo (Tools > Horror FPS > Enemy):
    ///  • New Enemy: transforma o modelo selecionado na cena em um inimigo completo (perseguidor, árvore de comportamento, perfil em grafo,
    ///    rotas e, se você quiser, zonas de dano e a Definição que o liga ao sistema entre cenas).
    ///  • Create Example Enemy: monta uma arena de teste com um inimigo já completo (finalizador, rádio isca, pontos de ronda e de aparição),
    ///    para ver todas as peças funcionando e copiar o que precisar.
    /// O resto do menu (editor da árvore, canvas, rotas, conferir árvores) trabalha em cima de um inimigo que já existe.
    /// </summary>
    public static class EnemyMenu
    {
        // ------------------------------------------------------------------ New Enemy
        [MenuItem(HorrorFPSMenu.Stalker + "New Enemy (From Selected Model)", false, HorrorFPSMenu.StalkerOrder + 0)]
        static void NewEnemy()
        {
            GameObject go = Selection.activeGameObject;
            if (go == null || EditorUtility.IsPersistent(go))
            {
                EditorUtility.DisplayDialog("New Enemy",
                    "Arraste o modelo do monstro para a cena e selecione-o na Hierarquia (o objeto que tem o modelo).", "OK");
                return;
            }

            int choice = EditorUtility.DisplayDialogComplex("New Enemy",
                "'" + go.name + "' vai virar um inimigo: NavMeshAgent, Stalker Senses, Stalker Brain, árvore de comportamento padrão, perfil em grafo e Route Runner.\n\n"
                + "Completo: também cria as zonas de dano (hurtboxes) e a Stalker Definition (salva o prefab em Assets/Prefabs/Stalkers e liga o inimigo ao sistema entre cenas: seguir os jogadores e ser chamado).\n\n"
                + "Só o essencial: deixa de fora as zonas de dano e a Definição (dá para criar depois).",
                "Completo", "Só o essencial", "Cancelar");
            if (choice == 2) return;

            Build(go, choice == 0, false);

            EditorUtility.DisplayDialog("New Enemy",
                "'" + go.name + "' agora é um inimigo.\n\n"
                + "1) Em Stalker Senses confira o campo 'Eyes' (se havia um filho chamado Head, ele já foi ligado).\n"
                + "2) Coloque PatrolPoints na cena (Add Component > HorrorFPS > Stalker > Patrol Point).\n"
                + "3) Garanta que a cena tem NavMesh e que o monstro está sobre ele.\n"
                + "4) Para o monstro e o estado dele irem para o save: SaveableEntity + SaveableTransform no mesmo objeto.\n"
                + "5) Traços opcionais (Add Component > HorrorFPS > Stalker > Traits): Finisher (último golpe com cutscene), Sprint Burst.\n"
                + "6) Para editar a lógica: Enemy > Stalker Tree Editor, Open Stalker Tree Canvas e Open Stalker Profile Graph Canvas.",
                "OK");
        }

        [MenuItem(HorrorFPSMenu.Stalker + "New Enemy (From Selected Model)", true)]
        static bool NewEnemyValid()
        {
            GameObject go = Selection.activeGameObject;
            return go != null && !EditorUtility.IsPersistent(go);
        }

        // ------------------------------------------------------------------ Create Example Enemy
        [MenuItem(HorrorFPSMenu.Stalker + "Create Example Enemy", false, HorrorFPSMenu.StalkerOrder + 1)]
        static void CreateExample()
        {
            Vector3 origin = Vector3.zero;
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                origin = view.pivot;
                origin.y = 0f;
            }

            StalkerMenu.DemoResult demo = StalkerMenu.BuildDemo(origin, false);
            Build(demo.monster, false, true);
            Selection.activeGameObject = demo.root;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

            Debug.Log("[Enemy] Inimigo de exemplo criado em " + origin + ": arena com 4 salas, pontos de ronda e de aparição, o monstro (com finalizador, árvore com rugido, perfil em grafo, Route Runner e zonas de dano) e um rádio isca. "
                + (demo.baked ? "NavMesh gerado." : "Sem NavMesh: Window > AI > Navigation > Bake.") + " " + demo.finisherNote
                + " Ele não recebe Stalker Definition, para não aparecer sozinho nos seus níveis. Para jogar, a cena precisa de um SpawnPoint (id 'start') e do Core nos Build Settings.", demo.root);
        }

        // ------------------------------------------------------------------ AI Test Dummy
        /// <summary>
        /// Cria um jogador de mentira (AiTestDummy) para testar o inimigo sem usar o player de verdade: o inimigo o vê, ouve, ataca e persegue,
        /// mas ele não abre game over, não divide a tela e não entra no save. Se você selecionou 2 ou mais objetos da cena, eles viram os
        /// pontos de ronda do dummy (modo Patrol); senão ele começa no modo Keyboard (setas).
        /// </summary>
        [MenuItem(HorrorFPSMenu.Stalker + "Create AI Test Dummy", false, HorrorFPSMenu.StalkerOrder + 17)]
        static void CreateAiTestDummy()
        {
            Vector3 pos = Vector3.zero;
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                pos = view.pivot;
                RaycastHit hit;
                if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out hit, 200f)) pos = hit.point;
                else pos.y = 0f;
            }

            System.Collections.Generic.List<Transform> points = new System.Collections.Generic.List<Transform>();
            foreach (GameObject g in Selection.gameObjects)
                if (g != null && !EditorUtility.IsPersistent(g) && g.GetComponent<StalkerBrain>() == null) points.Add(g.transform);

            GameObject root = new GameObject("AI Test Dummy");
            Undo.RegisterCreatedObjectUndo(root, "Create AI Test Dummy");
            root.transform.position = pos;

            // corpo visível: cápsula + "nariz" para ver para onde ele olha (sem colisores: quem colide é o CharacterController)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Visual";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Nose";
            nose.transform.SetParent(body.transform, false);
            nose.transform.localPosition = new Vector3(0f, 0.65f, 0.5f);
            nose.transform.localScale = new Vector3(0.35f, 0.25f, 0.35f);
            Object.DestroyImmediate(nose.GetComponent<Collider>());

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0f, 0.9f, 0f);
            AiTestDummy dummy = root.AddComponent<AiTestDummy>();

            SerializedObject so = new SerializedObject(dummy);
            so.FindProperty("visual").objectReferenceValue = body.transform;
            Renderer[] rs = root.GetComponentsInChildren<Renderer>();
            SerializedProperty tint = so.FindProperty("tint");
            tint.arraySize = rs.Length;
            for (int i = 0; i < rs.Length; i++) tint.GetArrayElementAtIndex(i).objectReferenceValue = rs[i];
            if (points.Count >= 2)
            {
                SerializedProperty wp = so.FindProperty("waypoints");
                wp.arraySize = points.Count;
                for (int i = 0; i < points.Count; i++) wp.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
                so.FindProperty("mode").enumValueIndex = (int)DummyMode.Patrol;
            }
            else so.FindProperty("mode").enumValueIndex = (int)DummyMode.Keyboard;
            so.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("[Enemy] AI Test Dummy criado. Dê Play: o inimigo passa a ver, ouvir e atacar só o dummy (Only Target ligado; a tecla End alterna). "
                + "Setas movem, Right Shift corre, Right Ctrl agacha, H esconde, Backspace revive, Home traz o dummy para a frente do player. "
                + "Em Mortal você escolhe se ele morre; sem isso ele só conta os golpes.", root);
        }

        // ------------------------------------------------------------------ montagem comum
        /// <summary>
        /// Acrescenta ao monstro tudo o que um inimigo completo tem. 'withDefinition' cria também a StalkerDefinition (e o prefab);
        /// 'roarTree' usa a árvore com rugido em vez da padrão. As zonas de dano entram quando é o exemplo ou o modo completo.
        /// </summary>
        static void Build(GameObject go, bool withDefinition, bool roarTree)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("New Enemy");

            StalkerMenu.AddComponents(go);
            LinkEyes(go);
            if (go.GetComponent<StalkerRouteRunner>() == null) Undo.AddComponent<StalkerRouteRunner>(go);

            // a árvore e o perfil se ligam sozinhos ao objeto selecionado (campo vazio)
            Selection.activeGameObject = go;
            StalkerTreeMenu.Create(roarTree ? StalkerTreeTemplates.RoarOnSpot() : StalkerTreeTemplates.Default(), (roarTree ? "StalkerTree_Rugido_" : "StalkerTree_") + go.name, false);
            Selection.activeGameObject = go;
            StalkerProfileGraphMenu.CreateDefault();
            Selection.activeGameObject = go;

            if (withDefinition || roarTree) AddHurtboxes(go);

            if (withDefinition) StalkerMenu.CreateDefinitionFor(go, false);

            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = go;
            if (go.scene.IsValid()) EditorSceneManager.MarkSceneDirty(go.scene);
        }

        /// <summary>Liga 'Eyes' do Stalker Senses a um filho chamado "Head"/"Cabeça" (se houver e o campo estiver vazio).</summary>
        static void LinkEyes(GameObject go)
        {
            StalkerSenses senses = go.GetComponent<StalkerSenses>();
            if (senses == null || senses.eyes != null) return;
            foreach (Transform t in go.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLowerInvariant();
                if (t == go.transform || !(n.Contains("head") || n.Contains("cabe"))) continue;
                Undo.RecordObject(senses, "Link Eyes");
                senses.eyes = t;
                EditorUtility.SetDirty(senses);
                return;
            }
        }

        /// <summary>Zonas de dano: humanoide quando o modelo tem avatar humanoide, senão as três zonas simples (cabeça, tronco, pernas).</summary>
        static void AddHurtboxes(GameObject go)
        {
            Selection.activeGameObject = go;
            Animator anim = go.GetComponentInChildren<Animator>();
            bool human = anim != null && anim.avatar != null && anim.avatar.isHuman;
            string path = HorrorFPSMenu.Hurtbox + (human ? "Add Humanoid Hurtboxes To Selected" : "Add Simple Hurtbox Zones (Head/Torso/Legs) To Selected");
            if (!EditorApplication.ExecuteMenuItem(path))
                Debug.LogWarning("[Enemy] Não consegui criar as zonas de dano sozinho. Selecione o inimigo e use o menu Hurtbox.");
            Selection.activeGameObject = go;
        }
    }
}
