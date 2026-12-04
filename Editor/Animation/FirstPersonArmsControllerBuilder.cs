using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Tools > Horror FPS > Animation > Create First Person Arms Animator Controller
    /// Cria o FirstPersonArms.controller dos braços de primeira pessoa com o MESMO contrato do corpo (parâmetros, layers, estados e
    /// transições). Se o PlayerBody.controller existe, ele é copiado (os dois Animators ficam com o mesmo grafo e andam juntos: o
    /// FirstPersonArms copia os parâmetros e gatilhos do corpo a cada quadro). Senão, é montado com os clipes de locomoção do Mixamo
    /// achados no projeto. Os estados de ação (Attack, Fire, Reload, Equip, Interact) recebem a tag "ArmsClip" (o clipe manda no braço,
    /// o IK sai) e, se estiverem vazios, um clipe de corpo inteiro só para ver funcionando (placeholder). Depois é só trocar os clipes
    /// pelos de braço. No fim liga o controller a todos os FirstPersonArms da cena aberta.
    /// </summary>
    public static class FirstPersonArmsControllerBuilder
    {
        public static string ControllerPath { get { return AnimationEditorUtil.Dir + "/FirstPersonArms.controller"; } }

        /// <summary>Estado de ação -> papel do clipe de corpo inteiro usado como placeholder (em ordem de preferência).</summary>
        static readonly Dictionary<string, LocoRole[]> Placeholders = new Dictionary<string, LocoRole[]>
        {
            { "Attack",   new[] { LocoRole.Jump, LocoRole.TurnRight, LocoRole.Land } },
            { "Fire",     new[] { LocoRole.Land, LocoRole.Jump, LocoRole.TurnLeft } },
            { "Reload",   new[] { LocoRole.Land, LocoRole.RunToStop, LocoRole.Jump } },
            { "Equip",    new[] { LocoRole.RunToStop, LocoRole.TurnLeft, LocoRole.Land } },
            { "Interact", new[] { LocoRole.TurnRight, LocoRole.TurnLeft, LocoRole.RunToStop } },
        };

        // Sem menu próprio: a janela Player > Player Builder cria o controller dos braços (Create).
        public static void Run()
        {
            AnimatorController c = Create(true);
            if (c == null) return;
            int n = AssignInOpenScenes(c);
            Selection.activeObject = c;
            EditorGUIUtility.PingObject(c);
            Debug.Log("[Anim] FirstPersonArms.controller ligado a " + n + " braço(s) de primeira pessoa na cena aberta." +
                      (n == 0 ? " Nenhum achado: rode Animation > Setup Selected Model As First Person Arms, ou arraste o controller no Animator dos braços." : ""));
        }

        /// <summary>
        /// Cria (ou atualiza) o controller dos braços. Com <paramref name="interactive"/>, pergunta antes de recriar um que já existe;
        /// sem, reaproveita o existente. Devolve null se o usuário cancelar.
        /// </summary>
        public static AnimatorController Create(bool interactive, bool placeholders = true)
        {
            AnimationEditorUtil.EnsureFolder(AnimationEditorUtil.Dir);
            AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (existing != null)
            {
                int choice = interactive
                    ? EditorUtility.DisplayDialogComplex("FirstPersonArms.controller já existe",
                        "Recriar copia de novo o controller do corpo e apaga os clipes de braço que você já colocou nele. " +
                        "'Só completar' acrescenta os parâmetros que faltam, marca as tags e preenche só os estados vazios.",
                        "Só completar", "Cancelar", "Recriar")
                    : 0;
                if (choice == 1) return null;
                if (choice == 0)
                {
                    Finish(existing, placeholders);
                    return existing;
                }
                AssetDatabase.DeleteAsset(ControllerPath);
            }

            AnimatorController c = null;
            string body = PlayerAnimatorControllerBuilder.ControllerPath;
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(body) != null && AssetDatabase.CopyAsset(body, ControllerPath))
            {
                AssetDatabase.ImportAsset(ControllerPath);
                c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (c != null) Debug.Log("[Anim] FirstPersonArms.controller copiado de " + body + " (mesmos estados e transições do corpo).");
            }
            if (c == null)
            {
                List<string> notes = new List<string>();
                LocoClipSet clips = MixamoClips.Collect("Assets", notes);
                c = PlayerAnimatorControllerBuilder.BuildAt(ControllerPath, clips, 0f);
                Debug.Log("[Anim] Não há PlayerBody.controller: FirstPersonArms.controller montado com " + clips.Count +
                          " clipe(s) de locomoção achados no projeto. Crie o do corpo (Animation > Mixamo: Humanoid + Locomotion Controller) e recrie este para os dois ficarem iguais.");
            }

            Finish(c, placeholders);
            return c;
        }

        /// <param name="placeholders">Preenche estados vazios com clipes de corpo inteiro (só toca em braços Humanoid). Com braços Generic, false.</param>
        static void Finish(AnimatorController c, bool placeholders)
        {
            int added = PlayerAnimatorControllerBuilder.AddMissingParameters(c);
            LocoClipSet clips = KnownClips(c);

            List<string> tagged = new List<string>();
            List<string> filled = new List<string>();
            List<string> empty = new List<string>();
            AnimatorControllerLayer[] layers = c.layers;
            for (int l = 0; l < layers.Length; l++)
            {
                List<AnimatorState> states = new List<AnimatorState>();
                CollectStates(layers[l].stateMachine, states);
                for (int i = 0; i < states.Count; i++)
                {
                    AnimatorState st = states[i];
                    LocoRole[] roles;
                    if (!Placeholders.TryGetValue(st.name, out roles)) continue;

                    if (string.IsNullOrEmpty(st.tag))
                    {
                        st.tag = FirstPersonArms.TagArms;
                        tagged.Add(st.name);
                    }
                    if (st.motion != null) continue;
                    if (!placeholders) { empty.Add(st.name); continue; }

                    AnimationClip clip = Pick(clips, roles);
                    if (clip == null) { empty.Add(st.name); continue; }
                    st.motion = clip;
                    filled.Add(st.name + " <- " + clip.name);
                }
            }

            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();

            Debug.Log("[Anim] FirstPersonArms.controller: " + added + " parâmetro(s) acrescentado(s); tag '" + FirstPersonArms.TagArms + "' em: " +
                      (tagged.Count > 0 ? string.Join(", ", tagged.ToArray()) : "nenhum estado novo") + ".");
            if (filled.Count > 0)
                Debug.Log("[Anim] Clipes PROVISÓRIOS de corpo inteiro (só para ver os gatilhos chegando nos braços; troque pelos de braço): " +
                          string.Join("; ", filled.ToArray()) + ".");
            if (empty.Count > 0 && !placeholders)
                Debug.Log("[Anim] Estados de ação sem clipe (braços Generic: clipes Humanoid de corpo inteiro não tocam neles): " + string.Join(", ", empty.ToArray()) +
                          ". Arraste clipes Generic feitos no esqueleto dos braços (ex.: animações do próprio FBX dos braços).");
            else if (empty.Count > 0)
                Debug.LogWarning("[Anim] Sem clipe para pôr em: " + string.Join(", ", empty.ToArray()) +
                                 ". Não achei clipes do Mixamo no projeto (pulo, pouso, virar). Arraste qualquer clipe nesses estados.");
        }

        /// <summary>Clipes por papel: primeiro os que o controller já usa, depois os do projeto.</summary>
        static LocoClipSet KnownClips(AnimatorController c)
        {
            LocoClipSet set = new LocoClipSet();
            AnimationClip[] used = c.animationClips;
            for (int i = 0; i < used.Length; i++)
            {
                LocoRole role;
                if (used[i] != null && MixamoClips.TryRole(used[i].name, out role) && !set.Has(role)) set.Set(role, used[i]);
            }
            LocoClipSet all = MixamoClips.Collect("Assets", null);
            foreach (LocoRole role in System.Enum.GetValues(typeof(LocoRole)))
                if (!set.Has(role) && all.Has(role)) set.Set(role, all.Get(role));
            return set;
        }

        static AnimationClip Pick(LocoClipSet clips, LocoRole[] roles)
        {
            for (int i = 0; i < roles.Length; i++) if (clips.Has(roles[i])) return clips.Get(roles[i]);
            return clips.Get(LocoRole.Idle) ?? clips.Get(LocoRole.Walk);
        }

        static void CollectStates(AnimatorStateMachine sm, List<AnimatorState> into)
        {
            if (sm == null) return;
            ChildAnimatorState[] ss = sm.states;
            for (int i = 0; i < ss.Length; i++) into.Add(ss[i].state);
            ChildAnimatorStateMachine[] subs = sm.stateMachines;
            for (int i = 0; i < subs.Length; i++) CollectStates(subs[i].stateMachine, into);
        }

        /// <summary>Liga o controller ao Animator de todos os FirstPersonArms das cenas abertas. Devolve quantos.</summary>
        public static int AssignInOpenScenes(AnimatorController c)
        {
            int n = 0;
#if UNITY_2022_2_OR_NEWER
            FirstPersonArms[] arms = Object.FindObjectsByType<FirstPersonArms>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
            FirstPersonArms[] arms = Object.FindObjectsOfType<FirstPersonArms>(true);
#endif
            for (int i = 0; i < arms.Length; i++)
            {
                if (EditorUtility.IsPersistent(arms[i])) continue;
                if (Assign(arms[i], c)) n++;
            }
            return n;
        }

        /// <summary>Liga o controller ao Animator dos braços (Undo + cena marcada como alterada).</summary>
        public static bool Assign(FirstPersonArms arms, RuntimeAnimatorController c)
        {
            if (arms == null || c == null) return false;
            Animator a = arms.animator != null ? arms.animator : arms.GetComponentInChildren<Animator>(true);
            if (a == null) return false;
            UnityEngine.SceneManagement.Scene scene = a.gameObject.scene;
            bool inScene = scene.IsValid() && !EditorSceneManager.IsPreviewScene(scene);     // prefab aberto para edição = cena de preview
            if (inScene) Undo.RecordObject(a, "Assign First Person Arms Controller");
            a.runtimeAnimatorController = c;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(a);
            if (inScene) EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }
    }
}
