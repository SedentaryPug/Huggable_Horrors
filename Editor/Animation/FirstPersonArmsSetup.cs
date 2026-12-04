using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorFPS
{
    /// <summary>
    /// Tools > Horror FPS > Animation > Setup Selected Model As First Person Arms
    /// Instala um modelo SÓ DE BRAÇOS como braços de primeira pessoa do jogador:
    ///  • põe o FBX em Humanoid, se ainda não estiver (sem Humanoid funciona pelos nomes do Mixamo, sem dedos);
    ///  • instancia o modelo como filho da CÂMERA do prefab do jogador (ou reaproveita a instância que já estiver lá);
    ///  • corta dos meshes o que não é braço (juntas do tronco, pernas e pescoço de um modelo tirado do corpo inteiro), pelos pesos do skin;
    ///  • Animator sem root motion e sempre animando, FirstPersonArms, BodyPart = FirstPerson em todos os renderers, sem sombra;
    ///  • BodyVisibility em "Arms Only": o dono vê só os braços (e o corpo como sombra), os outros veem o corpo inteiro.
    /// Selecione o FBX/prefab dos braços no Project (ou um modelo que já está dentro da câmera do jogador na cena).
    /// </summary>
    public static class FirstPersonArmsSetup
    {
        // Sem menu próprio: a janela Player > Player Builder instala os braços (Setup).
        public static void Run()
        {
            GameObject sel = Selection.activeGameObject;
            if (sel == null)
            {
                EditorUtility.DisplayDialog("Selecione os braços",
                    "Selecione o modelo dos braços (FBX ou prefab no Project) ou um modelo que já está dentro da câmera do jogador na cena e rode o menu de novo.", "OK");
                return;
            }

            bool isAsset = EditorUtility.IsPersistent(sel);
            if (sel.GetComponentInChildren<PlayerContext>(true) != null || (!isAsset && sel.GetComponent<PlayerContext>() != null))
            {
                EditorUtility.DisplayDialog("Isso é o prefab do jogador", "Selecione o MODELO dos braços (o FBX na janela Project), não o jogador. O menu acha o prefab do jogador sozinho.", "OK");
                return;
            }

            GameObject payload = sel;
            if (isAsset)
            {
                string path = AssetDatabase.GetAssetPath(sel);
                ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi != null && mi.animationType != ModelImporterAnimationType.Human)
                {
                    bool convert = EditorUtility.DisplayDialog("Converter para Humanoid?",
                        "'" + sel.name + "' está importado como " + mi.animationType + ".\n\nCom Humanoid os ossos (inclusive os dos dedos) são achados pelo avatar. " +
                        "Sem Humanoid os braços ainda funcionam se os ossos tiverem os nomes do Mixamo (RightArm, RightForeArm, RightHand...), mas os dedos não fecham.",
                        "Converter", "Manter como está");
                    if (convert)
                    {
                        string problem;
                        MixamoClips.PrepareModel(path, out problem);
                        if (problem != null) Debug.LogWarning("[Anim] " + problem + " Os braços vão procurar os ossos pelo nome.");
                        GameObject reloaded = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        if (reloaded != null) payload = reloaded;
                    }
                }
            }
            // cortar o que não é braço lê vértices e pesos: o FBX precisa de Read/Write
            if (BodyMeshSplitter.EnsureReadable(payload) > 0 && isAsset)
            {
                GameObject reloaded = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(payload));
                if (reloaded != null) payload = reloaded;
            }
            AnimationEditorUtil.WithPlayer(delegate (GameObject player) { Setup(player, payload, isAsset); }, true);
        }

        /// <summary>Instala os braços no jogador (sem perguntas). Devolve o FirstPersonArms instalado, ou null se algo impediu.</summary>
        internal static FirstPersonArms Setup(GameObject player, GameObject payload, bool isAsset)
        {
            AnimationEditorUtil.InstallCore(player);

            Camera cam = PlayerCamera(player);
            if (cam == null)
            {
                Debug.LogError("[Anim] O jogador '" + player.name + "' não tem câmera: os braços de primeira pessoa ficam presos a ela.");
                return null;
            }

            GameObject arms;
            if (isAsset)
            {
                arms = FindInstanceOf(cam.transform, payload);
                if (arms != null) Debug.Log("[Anim] '" + payload.name + "' já está na câmera do jogador: reaproveitei a instância.");
                else arms = (GameObject)PrefabUtility.InstantiatePrefab(payload, cam.transform);
                if (arms == null)
                {
                    Debug.LogError("[Anim] Não consegui instanciar '" + payload.name + "' dentro da câmera do jogador.");
                    return null;
                }
            }
            else
            {
                arms = payload;
                if (!arms.transform.IsChildOf(cam.transform))
                {
                    Debug.LogError("[Anim] '" + payload.name + "' não está dentro da câmera do jogador. Arraste-o para dentro da câmera e rode de novo.");
                    return null;
                }
            }

            // outros braços de primeira pessoa (um modelo anterior) saem de cena
            FirstPersonArms[] old = player.GetComponentsInChildren<FirstPersonArms>(true);
            for (int i = 0; i < old.Length; i++)
                if (old[i].gameObject != arms && old[i].gameObject.activeSelf)
                {
                    old[i].gameObject.SetActive(false);
                    Debug.Log("[Anim] Braços anteriores '" + old[i].name + "' desativados.");
                }

            Transform t = arms.transform;
            t.localRotation = Quaternion.identity;

            Animator anim = AnimationEditorUtil.GetOrAdd<Animator>(arms);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bool human = anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman;
            bool generic = anim.avatar != null && anim.avatar.isValid && !anim.avatar.isHuman;
            if (!human && !generic)
                Debug.LogWarning("[Anim] Os braços '" + arms.name + "' não têm avatar válido (nem Humanoid nem Generic): os ossos serão procurados pelo nome (padrão do Mixamo) e o controller não anima.");

            // modelo "só de braços" tirado de um corpo inteiro (ex.: Y Bot): as juntas do tronco, pernas e pescoço ficariam flutuando embaixo da câmera
            Transform[] roots = ArmRoots(arms);
            if (roots.Length == 2) BodyMeshSplitter.KeepOnlySubtrees(arms, roots);
            else Debug.LogWarning("[Anim] Não achei os ossos dos ombros de '" + arms.name + "': não cortei o que não é braço. Se aparecerem pedaços do corpo embaixo da câmera, apague-os no Blender.");

            FirstPersonArms fp = AnimationEditorUtil.GetOrAdd<FirstPersonArms>(arms);
            fp.animator = anim;

            // Animator Controller dos braços: mesmo contrato do corpo, com clipes provisórios (Animation > Create First Person Arms Animator Controller)
            if (anim.runtimeAnimatorController == null)
            {
                UnityEditor.Animations.AnimatorController ac = FirstPersonArmsControllerBuilder.Create(false, human);
                if (ac != null && FirstPersonArmsControllerBuilder.Assign(fp, ac))
                    Debug.Log("[Anim] Animator dos braços ligado a " + FirstPersonArmsControllerBuilder.ControllerPath + " (segue os parâmetros e gatilhos do corpo).");
            }

            // posição inicial: ombros perto de 'shoulderOffset' (o Start refaz com os ossos do avatar)
            Vector3 shoulders;
            if (ShoulderMid(arms, out shoulders))
            {
                Vector3 want = cam.transform.TransformPoint(fp.shoulderOffset);
                t.position += want - shoulders;
            }
            else t.localPosition = fp.shoulderOffset + new Vector3(0f, -1.45f, 0f);       // humanoide de ~1,8 m: ombros a ~1,45 m da raiz

            Renderer[] rs = arms.GetComponentsInChildren<Renderer>(true);
            int count = 0;
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] is ParticleSystemRenderer || rs[i] is TrailRenderer || rs[i] is LineRenderer) continue;
                rs[i].shadowCastingMode = ShadowCastingMode.Off;
                BodyPart bp = AnimationEditorUtil.GetOrAdd<BodyPart>(rs[i].gameObject);
                bp.region = BodyRegion.FirstPerson;
                SkinnedMeshRenderer smr = rs[i] as SkinnedMeshRenderer;
                if (smr != null) smr.updateWhenOffscreen = true;
                count++;
            }

            BodyVisibility vis = AnimationEditorUtil.GetOrAdd<BodyVisibility>(player);
            vis.ownerView = OwnerBodyView.ArmsOnly;

            if (cam.nearClipPlane > 0.05f)
            {
                Debug.Log("[Anim] Near clip da câmera '" + cam.name + "': " + cam.nearClipPlane.ToString("0.00") + " -> 0.05 (os braços ficam perto da lente).");
                cam.nearClipPlane = 0.05f;
            }

            bool hasBody = HasVisibleBody(player);
            Debug.Log("[Anim] Braços de primeira pessoa '" + arms.name + "' instalados na câmera '" + cam.name + "' (" + count + " renderer(s), região FirstPerson, sem sombra). " +
                      "Body Visibility = Arms Only: você vê só os braços; os outros jogadores veem o corpo inteiro. Dê Play com 2 jogadores." +
                      (hasBody ? "" : " ATENÇÃO: o jogador não tem corpo ativo (Animation > Setup Selected Model As Player Body ou Add Animation Rig): os outros jogadores não vão ver nada."));
            return fp;
        }

        static Camera PlayerCamera(GameObject player)
        {
            Camera[] cams = player.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cams.Length; i++) if (cams[i].enabled && cams[i].gameObject.activeSelf) return cams[i];
            return cams.Length > 0 ? cams[0] : null;
        }

        static bool HasVisibleBody(GameObject player)
        {
            PlayerBodyPresenter[] bodies = player.GetComponentsInChildren<PlayerBodyPresenter>(false);
            return bodies.Length > 0;
        }

        /// <summary>Meio dos dois ombros (ossos do braço), pelo avatar Humanoid ou pelos nomes do Mixamo.</summary>
        static bool ShoulderMid(GameObject arms, out Vector3 mid)
        {
            mid = Vector3.zero;
            // no editor o Animator pode não estar inicializado: o mapa do avatar dá o NOME do osso
            Transform r = HumanBone(arms, "RightUpperArm"), l = HumanBone(arms, "LeftUpperArm");
            if (r == null) r = FindDeepSuffix(arms.transform, "rightarm");
            if (l == null) l = FindDeepSuffix(arms.transform, "leftarm");
            if (r == null || l == null) return false;
            mid = (r.position + l.position) * 0.5f;
            return true;
        }

        /// <summary>Raízes dos dois braços: os ombros (clavículas) do avatar, senão pelos nomes do Mixamo; sem ombro, o osso do braço.</summary>
        static Transform[] ArmRoots(GameObject arms)
        {
            Transform r = HumanBone(arms, "RightShoulder"), l = HumanBone(arms, "LeftShoulder");
            if (r == null) r = FindDeepSuffix(arms.transform, "rightshoulder");
            if (l == null) l = FindDeepSuffix(arms.transform, "leftshoulder");
            if (r == null) r = HumanBone(arms, "RightUpperArm") ?? FindDeepSuffix(arms.transform, "rightarm");
            if (l == null) l = HumanBone(arms, "LeftUpperArm") ?? FindDeepSuffix(arms.transform, "leftarm");
            if (r == null || l == null) return new Transform[0];
            return new[] { r, l };
        }

        static Transform HumanBone(GameObject arms, string humanName)
        {
            Animator a = arms.GetComponent<Animator>();
            if (a == null || a.avatar == null || !a.avatar.isHuman) return null;
            HumanDescription hd = a.avatar.humanDescription;
            for (int i = 0; i < hd.human.Length; i++)
                if (hd.human[i].humanName == humanName) return FindDeep(arms.transform, hd.human[i].boneName);
            return null;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        static Transform FindDeepSuffix(Transform root, string lowerName)
        {
            string n = root.name.ToLowerInvariant();
            int colon = n.LastIndexOf(':');
            if (colon >= 0) n = n.Substring(colon + 1);
            if (n == lowerName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform f = FindDeepSuffix(root.GetChild(i), lowerName);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>Filho da câmera que é uma instância do mesmo modelo (evita criar os braços duas vezes ao rodar de novo).</summary>
        static GameObject FindInstanceOf(Transform cam, GameObject asset)
        {
            for (int i = 0; i < cam.childCount; i++)
            {
                GameObject c = cam.GetChild(i).gameObject;
                GameObject src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(c);
                if (src == asset) return c;
            }
            return null;
        }
    }
}
