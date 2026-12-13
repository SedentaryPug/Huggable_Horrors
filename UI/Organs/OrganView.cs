using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Um órgão vivo no palco da HUD: o modelo, o material próprio (shader Huggable Horrors/Organ) e os blend shapes.
    /// Realismo 0 = desenho, 1 = realista: o mesmo valor move a forma (blend shape "Desenho" em 1 - realismo) e o shader
    /// (cor, contorno, brilho), então a passagem é contínua, sem troca de modelo.
    /// </summary>
    public class OrganView
    {
        static readonly int Realism = Shader.PropertyToID("_Realism");
        static readonly int Tint = Shader.PropertyToID("_Tint");
        static readonly int Pallor = Shader.PropertyToID("_Pallor");
        static readonly int Pulse = Shader.PropertyToID("_Pulse");
        static readonly int PulseColor = Shader.PropertyToID("_PulseColor");
        static readonly int Blood = Shader.PropertyToID("_Blood");
        static readonly int DripSpeed = Shader.PropertyToID("_DripSpeed");
        static readonly int BloodSeed = Shader.PropertyToID("_BloodSeed");
        static readonly int HideA = Shader.PropertyToID("_HideA");
        static readonly int HideB = Shader.PropertyToID("_HideB");
        static readonly int InkWidth = Shader.PropertyToID("_InkWidth");

        public readonly OrganKind Kind;
        /// <summary>Raiz que recebe escala de batida, balanço e tremor (o modelo fica no centro dela).</summary>
        public readonly Transform Pivot;
        public readonly Material Mat;
        public readonly SkinnedMeshRenderer Skin;

        readonly int drawShape = -1;
        readonly int breathShape = -1;

        public bool IsValid { get { return Pivot != null && Mat != null; } }

        /// <param name="fitSize">lado do maior eixo do modelo, em unidades do palco</param>
        public OrganView(OrganKind kind, GameObject model, Shader shader, OrganHudSet.Textures textures, Transform parent, Vector3 localPosition, int layer, float fitSize)
        {
            Kind = kind;
            GameObject pivotGo = new GameObject("Organ " + kind);
            Pivot = pivotGo.transform;
            Pivot.SetParent(parent, false);
            Pivot.localPosition = localPosition;

            GameObject instance = Object.Instantiate(model, Pivot);
            instance.name = model.name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            // só o visual: sem animador, câmera ou luz que venham no FBX
            Animator[] anims = instance.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < anims.Length; i++) Object.Destroy(anims[i]);
            Camera[] cams = instance.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cams.Length; i++) Object.Destroy(cams[i].gameObject);
            Light[] lights = instance.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++) Object.Destroy(lights[i].gameObject);

            SetLayerRecursive(pivotGo, layer);

            Skin = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Renderer rend = Skin != null ? (Renderer)Skin : instance.GetComponentInChildren<MeshRenderer>(true);
            if (rend == null) { Debug.LogWarning("[OrganHud] O modelo '" + model.name + "' não tem malha."); return; }

            Mesh mesh = Skin != null ? Skin.sharedMesh : null;
            float maxExtent = 1f;
            if (mesh != null)
            {
                Vector3 s = mesh.bounds.size;
                maxExtent = Mathf.Max(0.0001f, Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
                drawShape = mesh.GetBlendShapeIndex("Desenho");
                breathShape = mesh.GetBlendShapeIndex("Respirar");
                // o ponto do meio da caixa vira a origem do pivô
                Vector3 c = mesh.bounds.center;
                instance.transform.localPosition = -c * (fitSize / maxExtent);
            }
            else
            {
                MeshFilter mf = instance.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null)
                {
                    Vector3 s = mf.sharedMesh.bounds.size;
                    maxExtent = Mathf.Max(0.0001f, Mathf.Max(s.x, Mathf.Max(s.y, s.z)));
                }
            }
            instance.transform.localScale = Vector3.one * (fitSize / maxExtent);

            if (Skin != null)
            {
                Skin.updateWhenOffscreen = true;
                Skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Skin.receiveShadows = false;
            }
            else
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            Mat = new Material(shader);
            Mat.name = "OrganHud " + kind;
            Mat.hideFlags = HideFlags.DontSave;
            ApplyPalette(kind);
            if (textures != null)
            {
                if (textures.albedo != null) Mat.SetTexture("_AlbedoTex", textures.albedo);
                if (textures.normal != null) Mat.SetTexture("_NormalTex", textures.normal);
                if (textures.mask != null) Mat.SetTexture("_MaskTex", textures.mask);
            }
            Material[] slots = new Material[Mathf.Max(1, rend.sharedMaterials.Length)];
            for (int i = 0; i < slots.Length; i++) slots[i] = Mat;
            rend.sharedMaterials = slots;
        }

        // ------------------------------------------------------------------ paletas do desenho (região = id gravado na textura _Mask do órgão)
        void ApplyPalette(OrganKind kind)
        {
            switch (kind)
            {
                case OrganKind.Heart:
                    // 0 músculo, 1 átrios, 2 artérias, 3 veias, 4 gordura, 5 e 6 coronárias (somem no desenho)
                    Mat.SetColor("_C0", new Color(0.88f, 0.13f, 0.17f));
                    Mat.SetColor("_C1", new Color(0.74f, 0.15f, 0.30f));
                    Mat.SetColor("_C2", new Color(0.97f, 0.62f, 0.62f));
                    Mat.SetColor("_C3", new Color(0.45f, 0.34f, 0.76f));
                    Mat.SetColor("_C4", new Color(0.99f, 0.82f, 0.36f));
                    Mat.SetColor("_C5", new Color(1.00f, 0.33f, 0.25f));
                    Mat.SetColor("_C6", new Color(0.45f, 0.34f, 0.76f));
                    Mat.SetFloat(HideA, 5f);
                    Mat.SetFloat(HideB, 6f);
                    Mat.SetFloat("_Gloss", 0.7f);
                    break;
                case OrganKind.Brain:
                    // 0 córtex, 1 sulcos, 2 cerebelo, 3 tronco, 4 artérias (somem no desenho)
                    Mat.SetColor("_C0", new Color(0.99f, 0.69f, 0.74f));
                    Mat.SetColor("_C1", new Color(0.84f, 0.43f, 0.54f));
                    Mat.SetColor("_C2", new Color(0.86f, 0.57f, 0.68f));
                    Mat.SetColor("_C3", new Color(0.99f, 0.86f, 0.78f));
                    Mat.SetColor("_C4", new Color(0.92f, 0.20f, 0.24f));
                    Mat.SetFloat(HideA, 4f);
                    Mat.SetFloat(HideB, -1f);
                    Mat.SetFloat("_Gloss", 0.5f);
                    Mat.SetColor("_PulseColor", new Color(0.75f, 0.35f, 1f));
                    break;
                default:
                    // 0 tecido, 1 fendas, 2 vias aéreas
                    Mat.SetColor("_C0", new Color(0.99f, 0.56f, 0.60f));
                    Mat.SetColor("_C1", new Color(0.82f, 0.33f, 0.45f));
                    Mat.SetColor("_C2", new Color(0.99f, 0.89f, 0.76f));
                    Mat.SetFloat(HideA, -1f);
                    Mat.SetFloat(HideB, -1f);
                    Mat.SetFloat("_Gloss", 0.45f);
                    Mat.SetColor("_PulseColor", new Color(0.45f, 0.65f, 1f));
                    break;
            }
        }

        // ------------------------------------------------------------------ controle
        /// <summary>0 = desenho ... 1 = realista (forma e shader juntos).</summary>
        public void SetRealism(float realism01)
        {
            if (!IsValid) return;
            float r = Mathf.Clamp01(realism01);
            Mat.SetFloat(Realism, r);
            if (Skin != null && drawShape >= 0) Skin.SetBlendShapeWeight(drawShape, (1f - r) * 100f);
        }

        /// <summary>Só pulmão: 0 = vazio ... 1 = cheio.</summary>
        public void SetInflate(float inflate01)
        {
            if (Skin != null && breathShape >= 0) Skin.SetBlendShapeWeight(breathShape, Mathf.Clamp01(inflate01) * 100f);
        }

        public void SetPulse(float pulse01) { if (IsValid) Mat.SetFloat(Pulse, Mathf.Clamp01(pulse01)); }
        public void SetPulseColor(Color c) { if (IsValid) Mat.SetColor(PulseColor, c); }
        public void SetPallor(float pallor01) { if (IsValid) Mat.SetFloat(Pallor, Mathf.Clamp01(pallor01)); }
        public void SetTint(Color c) { if (IsValid) Mat.SetColor(Tint, c); }
        public void SetBlood(float blood01, float dripSpeed) { if (!IsValid) return; Mat.SetFloat(Blood, Mathf.Clamp01(blood01)); Mat.SetFloat(DripSpeed, dripSpeed); }
        public void SetBloodSeed(float seed) { if (IsValid) Mat.SetFloat(BloodSeed, seed); }
        public void SetInkWidth(float width) { if (IsValid) Mat.SetFloat(InkWidth, width); }

        public void Destroy()
        {
            if (Mat != null) Object.Destroy(Mat);
            if (Pivot != null) Object.Destroy(Pivot.gameObject);
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i).gameObject, layer);
        }
    }
}
