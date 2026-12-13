using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS.ItemsEditor
{
    /// <summary>
    /// Tools > Horror FPS > Items > Item Studio
    /// Janela de itens: lista de todos os ItemData, edição dos campos e um estúdio de fotografia 3D.
    /// Mostra o modelo do item (modelo de inspeção ou do mundo), você gira/aproxima/arrasta até achar um bom ângulo e
    /// clica em "Tirar foto": o PNG com fundo transparente é salvo, vira Sprite e é ligado ao campo Icon do item.
    /// A foto sai exatamente com a proporção da caixa da forma do item (ex.: 2×1 células = imagem 2:1), então encaixa
    /// perfeito na grade do inventário. O ângulo/zoom/luz ficam guardados no item para refazer a foto depois.
    ///
    /// Controles no modelo:  botão esquerdo = girar • botão direito/meio (ou Alt+esquerdo) = mover • roda = zoom • duplo clique = enquadrar.
    /// Extras: Brilho e Contorno por item, "Testar foto" (prévia real, sem salvar) e "Refazer todos" na barra de cima.
    /// Deletar item (barra de cima, tecla Delete ou botão direito na lista): apaga o ItemData e a foto do estúdio, mantém o modelo 3D.
    /// Criar rápido: arraste modelos (prefab, FBX ou objeto da cena) para a lista → um item novo para cada, com nome, forma, ângulo e foto.
    /// </summary>
    public class ItemStudioWindow : EditorWindow
    {
        const string SelKey = "HorrorFPS.ItemStudio.Selected";
        const string FolderKey = "HorrorFPS.ItemStudio.IconsFolder";
        const string BgKey = "HorrorFPS.ItemStudio.Bg";
        const string TabKey = "HorrorFPS.ItemStudio.Tab";
        const float LeftW = 230f;
        const float RightW = 340f;
        const float TopH = 22f;
        const float BarH = 40f;
        const int MaxPixels = 2048;

        static readonly string[] SourceNames = { "Inspeção (ou mundo)", "Mundo (ou inspeção)" };
        static readonly string[] BgNames = { "Escuro", "Cinza", "Claro", "Verde (chroma)" };
        static readonly Color[] BgColors =
        {
            new Color(0.13f, 0.13f, 0.14f, 1f), new Color(0.38f, 0.38f, 0.40f, 1f),
            new Color(0.82f, 0.82f, 0.84f, 1f), new Color(0.1f, 0.55f, 0.2f, 1f)
        };
        static readonly int[] PixelOptions = { 32, 48, 64, 96, 128, 192, 256 };
        static readonly string[] PixelNames = { "32 px", "48 px", "64 px", "96 px", "128 px", "192 px", "256 px" };

        // ---------------------------------------------------------------- estado
        List<ItemData> all = new List<ItemData>();
        ItemData item;
        string search = "";
        Vector2 listScroll, panelScroll;
        int tab;                       // 0 = Foto, 1 = Item
        int bg;
        string iconsFolder;
        bool showGrid = true;
        int invRot;                    // rotação da prévia "no inventário"

        // prévia 3D
        PreviewRenderUtility preview;
        GameObject loadedPrefab;
        GameObject instance;
        readonly List<Vector3> points = new List<Vector3>();
        Vector3 center;
        float radius = 0.5f;
        int dragButton;
        bool dragAlt;
        bool shotDirty;

        // prévia da foto final (renderizada de verdade, com transparência e contorno, sem salvar)
        Texture2D testShot;
        bool testStale;

        // modelos soltos na janela esperando virar item (processados no próximo OnGUI)
        readonly List<GameObject> pendingModels = new List<GameObject>();
        static readonly Color BaseAmbient = new Color(0.32f, 0.32f, 0.34f, 1f);

        Editor itemEditor;

        [MenuItem(HorrorFPSMenu.Items + "Item Studio", false, HorrorFPSMenu.ItemsOrder + 0)]
        static void Open()
        {
            ItemStudioWindow w = GetWindow<ItemStudioWindow>("Item Studio");
            w.minSize = new Vector2(980f, 560f);
            w.Show();
        }

        /// <summary>Abre o estúdio já com este item selecionado.</summary>
        public static void OpenFor(ItemData data)
        {
            ItemStudioWindow w = GetWindow<ItemStudioWindow>("Item Studio");
            w.minSize = new Vector2(980f, 560f);
            w.Show();
            if (data != null) w.Select(data);
        }

        // ---------------------------------------------------------------- ciclo de vida
        void OnEnable()
        {
            tab = SessionState.GetInt(TabKey, 0);
            bg = Mathf.Clamp(EditorPrefs.GetInt(BgKey, 0), 0, BgColors.Length - 1);
            iconsFolder = EditorPrefs.GetString(FolderKey, "");
            if (string.IsNullOrEmpty(iconsFolder)) iconsFolder = DefaultIconsFolder();
            RefreshList();
            string guid = SessionState.GetString(SelKey, "");
            if (!string.IsNullOrEmpty(guid))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path)) item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            }
            if (item == null && all.Count > 0) item = all[0];
            Undo.undoRedoPerformed += OnUndo;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo;
            SaveNow();
            DestroyModel();
            if (preview != null) { preview.Cleanup(); preview = null; }
            if (itemEditor != null) { DestroyImmediate(itemEditor); itemEditor = null; }
            ClearTestShot();
        }

        void ClearTestShot()
        {
            if (testShot != null) DestroyImmediate(testShot);
            testShot = null;
            testStale = false;
        }

        void OnLostFocus() { SaveNow(); }
        void OnProjectChange() { RefreshList(); Repaint(); }
        void OnFocus() { RefreshList(); }
        void OnUndo() { Repaint(); }

        void SaveNow()
        {
            if (!shotDirty) return;
            shotDirty = false;
            AssetDatabase.SaveAssets();
        }

        string DefaultIconsFolder()
        {
            try
            {
                MonoScript ms = MonoScript.FromScriptableObject(this);
                string p = ms != null ? AssetDatabase.GetAssetPath(ms) : null;
                if (!string.IsNullOrEmpty(p))
                {
                    string root = Path.GetDirectoryName(Path.GetDirectoryName(p));
                    if (!string.IsNullOrEmpty(root)) return root.Replace('\\', '/') + "/Generated/ItemIcons";
                }
            }
            catch (Exception) { }
            return ProjectPaths.Folder("Generated/ItemIcons");
        }

        void RefreshList()
        {
            all.Clear();
            string[] guids = AssetDatabase.FindAssets("t:ItemData");
            for (int i = 0; i < guids.Length; i++)
            {
                ItemData d = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (d != null) all.Add(d);
            }
            all.Sort((a, b) => string.Compare(a.DisplayNameBase, b.DisplayNameBase, StringComparison.OrdinalIgnoreCase));
        }

        void Select(ItemData d)
        {
            if (d == item) return;
            SaveNow();
            item = d;
            invRot = 0;
            ClearTestShot();
            if (itemEditor != null) { DestroyImmediate(itemEditor); itemEditor = null; }
            SessionState.SetString(SelKey, d != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(d)) : "");
            GUI.FocusControl(null);
            Repaint();
        }

        // ---------------------------------------------------------------- modelo e prévia
        GameObject SourcePrefab(ItemData d)
        {
            if (d == null) return null;
            if (d.iconShot == null) d.iconShot = new ItemIconShot();
            GameObject a = d.inspectPrefab, b = d.worldPrefab;
            return d.iconShot.modelSource == 0 ? (a != null ? a : b) : (b != null ? b : a);
        }

        void EnsurePreview()
        {
            if (preview != null) return;
            preview = new PreviewRenderUtility();
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.nearClipPlane = 0.01f;
            preview.camera.farClipPlane = 100f;
            preview.ambientColor = BaseAmbient;
        }

        static float Brightness(ItemIconShot s)
        {
            return s.brightness > 0.01f ? s.brightness : 1f;
        }

        /// <summary>O ambiente é aplicado pelo BeginPreview, então precisa ser ajustado ANTES dele.</summary>
        void ApplyAmbient(ItemIconShot s)
        {
            float b = Brightness(s);
            preview.ambientColor = new Color(BaseAmbient.r * b, BaseAmbient.g * b, BaseAmbient.b * b, 1f);
        }

        void DestroyModel()
        {
            if (instance != null) DestroyImmediate(instance);
            instance = null;
            loadedPrefab = null;
            points.Clear();
        }

        void LoadModel(GameObject prefab)
        {
            if (prefab == loadedPrefab && (prefab == null || instance != null)) return;
            DestroyModel();
            loadedPrefab = prefab;
            if (prefab == null) return;
            EnsurePreview();

            instance = Instantiate(prefab);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.position = Vector3.zero;
            preview.AddSingleGO(instance);

            // só visual: scripts do prefab não rodam no estúdio
            Behaviour[] bs = instance.GetComponentsInChildren<Behaviour>(true);
            for (int i = 0; i < bs.Length; i++) if (bs[i] != null && !(bs[i] is Light)) bs[i].enabled = false;

            CollectPoints();
        }

        void CollectPoints()
        {
            points.Clear();
            if (instance == null) return;

            Renderer[] rs = instance.GetComponentsInChildren<Renderer>(false);
            int total = 0;
            for (int i = 0; i < rs.Length; i++)
            {
                MeshFilter mf = rs[i].GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable) total += mf.sharedMesh.vertexCount;
            }
            int stride = Mathf.Max(1, total / 20000);

            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null || !r.enabled) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                if (mesh != null && mesh.isReadable && !(r is SkinnedMeshRenderer))
                {
                    Vector3[] v = mesh.vertices;
                    Matrix4x4 m = r.transform.localToWorldMatrix;
                    for (int k = 0; k < v.Length; k += stride) points.Add(m.MultiplyPoint3x4(v[k]));
                }
                else if (mesh != null && !(r is SkinnedMeshRenderer))
                {
                    AddBoxCorners(mesh.bounds, r.transform.localToWorldMatrix);
                }
                else
                {
                    Bounds b = r.bounds;     // alinhada ao mundo: serve para skinned, partículas etc.
                    AddBoxCorners(new Bounds(b.center, b.size), Matrix4x4.identity);
                }
            }

            if (points.Count == 0) { center = Vector3.zero; radius = 0.5f; points.Add(Vector3.one * 0.5f); points.Add(-Vector3.one * 0.5f); }

            Vector3 min = points[0], max = points[0];
            for (int i = 1; i < points.Count; i++) { min = Vector3.Min(min, points[i]); max = Vector3.Max(max, points[i]); }
            center = (min + max) * 0.5f;
            radius = 0.0001f;
            for (int i = 0; i < points.Count; i++) radius = Mathf.Max(radius, (points[i] - center).magnitude);
        }

        void AddBoxCorners(Bounds b, Matrix4x4 m)
        {
            Vector3 c = b.center, e = b.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                points.Add(m.MultiplyPoint3x4(p));
            }
        }

        /// <summary>Posiciona a câmera e as luzes para o enquadramento 's' numa imagem com a proporção 'aspect' (largura/altura).</summary>
        void SetupCamera(Camera cam, float aspect, ItemIconShot s, Color background)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.orthographic = s.orthographic;
            cam.fieldOfView = Mathf.Clamp(s.fov, 5f, 90f);
            cam.aspect = aspect;

            Quaternion rot = Quaternion.Euler(s.pitch, s.yaw + 180f, s.roll);
            Quaternion inv = Quaternion.Inverse(rot);
            float k = Mathf.Clamp(1f - 2f * s.padding, 0.2f, 1f);
            float zoom = Mathf.Max(0.05f, s.zoom);
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * aspect;

            float dist = 0f, ortho = 0.0001f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 p = inv * (points[i] - center);          // z > 0 = mais longe da câmera
                float ax = Mathf.Abs(p.x), ay = Mathf.Abs(p.y);
                if (s.orthographic)
                {
                    ortho = Mathf.Max(ortho, ay / k, ax / (aspect * k));
                }
                else
                {
                    dist = Mathf.Max(dist, ax / (tanH * k) - p.z, ay / (tanV * k) - p.z);
                }
            }

            float halfH;
            if (s.orthographic)
            {
                halfH = ortho / zoom;
                dist = radius * 3f;
                cam.orthographicSize = halfH;
            }
            else
            {
                dist = Mathf.Max(dist, radius * 0.2f) / zoom;
                halfH = dist * tanV;
            }

            Vector3 pan = rot * Vector3.right * (s.pan.x * halfH) + rot * Vector3.up * (s.pan.y * halfH);
            cam.transform.rotation = rot;
            cam.transform.position = center + pan - rot * Vector3.forward * dist;
            cam.nearClipPlane = Mathf.Max(0.005f, dist - radius * 1.5f);
            cam.farClipPlane = dist + radius * 3f + 1f;
            if (!s.orthographic) cam.nearClipPlane = Mathf.Max(0.005f, Mathf.Min(cam.nearClipPlane, dist * 0.5f));

            // luzes presas à câmera: o modelo fica com a mesma iluminação em qualquer ângulo
            if (preview.lights != null && preview.lights.Length > 0)
            {
                preview.lights[0].transform.rotation = rot * Quaternion.Euler(s.lightPitch, s.lightYaw, 0f);
                preview.lights[0].intensity = 1.15f * Brightness(s);
                preview.lights[0].color = Color.white;
            }
            if (preview.lights != null && preview.lights.Length > 1)
            {
                preview.lights[1].transform.rotation = rot * Quaternion.Euler(-s.lightPitch * 0.5f, -s.lightYaw, 0f);
                preview.lights[1].intensity = 0.5f * Brightness(s);
                preview.lights[1].color = new Color(0.85f, 0.9f, 1f, 1f);
            }
        }

        // ---------------------------------------------------------------- foto
        static Vector2Int FrameCells(ItemData d)
        {
            return d.shape != null ? d.shape.GetSize(0) : new Vector2Int(1, 1);
        }

        static Vector2Int PhotoPixels(ItemData d, ItemIconShot s)
        {
            Vector2Int c = FrameCells(d);
            int ppc = Mathf.Clamp(s.pixelsPerCell, 16, 512);
            int w = c.x * ppc, h = c.y * ppc;
            float over = Mathf.Max(w, h) / (float)MaxPixels;
            if (over > 1f) { w = Mathf.Max(8, Mathf.RoundToInt(w / over)); h = Mathf.Max(8, Mathf.RoundToInt(h / over)); }
            return new Vector2Int(w, h);
        }

        /// <summary>
        /// Renderiza o modelo duas vezes (fundo preto e branco) e calcula a transparência pela diferença: bordas suaves e sem halo.
        /// Usa exatamente o mesmo caminho da prévia do palco (BeginPreview → Render → EndPreview), que aplica a iluminação
        /// própria do estúdio e funciona no URP/DX12. Renderiza em 2× e reduz para ter bordas antisserrilhadas.
        /// Devolve null e preenche 'problem' se a foto saiu vazia ou inválida (nesse caso nada é salvo).
        /// </summary>
        Texture2D Render(ItemData d, ItemIconShot s, out string problem)
        {
            problem = null;
            EnsurePreview();
            Vector2Int px = PhotoPixels(d, s);
            int W = px.x, H = px.y;
            int ss = Mathf.Max(W, H) <= 1024 ? 2 : 1;      // supersampling
            int SW = W * ss, SH = H * ss;

            Color32[] black = Shoot(SW, SH, s, Color.black);
            Color32[] white = Shoot(SW, SH, s, Color.white);
            if (ss > 1) { black = Downsample(black, SW, SH, ss); white = Downsample(white, SW, SH, ss); }

            Color32[] outp = new Color32[W * H];
            int visible = 0, opaque = 0;
            for (int i = 0; i < outp.Length; i++)
            {
                Color32 b = black[i], w = white[i];
                float diff = ((w.r - b.r) + (w.g - b.g) + (w.b - b.b)) / (3f * 255f);
                float a = Mathf.Clamp01(1f - diff);
                if (a < 0.004f) { outp[i] = new Color32(0, 0, 0, 0); continue; }
                float inv = 1f / a;
                byte ab = (byte)Mathf.RoundToInt(a * 255f);
                outp[i] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b.r * inv), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b.g * inv), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b.b * inv), 0, 255),
                    ab);
                if (ab > 8) visible++;
                if (ab == 255) opaque++;
            }

            if (visible == 0)
            {
                problem = "O modelo não apareceu na foto (ficou tudo transparente).\nClique em \"Enquadrar\" ou diminua o Zoom e tente de novo.";
                return null;
            }
            if (opaque == outp.Length)
            {
                problem = "A câmera do estúdio devolveu uma imagem sem transparência (o fundo não mudou entre as duas fotos).\n" +
                          "Nada foi salvo. Se isso continuar, veja o Console e me mande o erro.";
                return null;
            }

            ApplyOutline(outp, W, H, Mathf.Clamp(s.outline, 0, 6), s.outlineColor);

            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixels32(outp);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Uma renderização com o fundo dado, lida de volta para a CPU.</summary>
        Color32[] Shoot(int w, int h, ItemIconShot s, Color background)
        {
            RenderTexture dst = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1);
            Texture2D read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            RenderTexture prevActive = RenderTexture.active;
            try
            {
                // mesmo caminho do palco: o BeginPreview liga a iluminação do estúdio (e não a da cena aberta)
                float ppp = Mathf.Max(0.01f, EditorGUIUtility.pixelsPerPoint);
                ApplyAmbient(s);
                preview.BeginPreview(new Rect(0f, 0f, w / ppp, h / ppp), GUIStyle.none);
                Texture src = null;
                try
                {
                    SetupCamera(preview.camera, (float)w / h, s, background);
                    preview.camera.Render();
                }
                finally { src = preview.EndPreview(); }

                // copia para uma textura simples (sem MSAA) do tamanho exato antes de ler: ler direto de
                // uma RenderTexture com MSAA devolve tudo preto no DX12 — era isso que deixava o ícone preto
                Graphics.Blit(src, dst);
                RenderTexture.active = dst;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                read.Apply(false);
                return read.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(dst);
                DestroyImmediate(read);
            }
        }

        static Color32[] Downsample(Color32[] src, int sw, int sh, int f)
        {
            int w = sw / f, h = sh / f, n = f * f;
            Color32[] o = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int dy = 0; dy < f; dy++)
                    {
                        int row = (y * f + dy) * sw + x * f;
                        for (int dx = 0; dx < f; dx++) { Color32 c = src[row + dx]; r += c.r; g += c.g; b += c.b; a += c.a; }
                    }
                    o[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
                }
            return o;
        }

        /// <summary>Desenha um contorno de 'radius' px por trás do item (dilatação da transparência).</summary>
        static void ApplyOutline(Color32[] px, int w, int h, int radius, Color color)
        {
            if (radius <= 0 || color.a <= 0.001f) return;
            float[] a = new float[px.Length];
            for (int i = 0; i < px.Length; i++) a[i] = px[i].a / 255f;

            List<Vector2Int> offs = new List<Vector2Int>();
            float lim = radius * radius + radius * 0.8f;
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                    if (dx * dx + dy * dy <= lim) offs.Add(new Vector2Int(dx, dy));

            float cr = color.r * 255f, cg = color.g * 255f, cb = color.b * 255f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    float ai = a[i];
                    if (ai >= 0.999f) continue;
                    float m = 0f;
                    for (int k = 0; k < offs.Count && m < 1f; k++)
                    {
                        int nx = x + offs[k].x, ny = y + offs[k].y;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        float v = a[ny * w + nx];
                        if (v > m) m = v;
                    }
                    float ao = m * color.a * (1f - ai);
                    if (ao <= 0.002f) continue;
                    float aOut = ai + ao;
                    Color32 c = px[i];
                    px[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((c.r * ai + cr * ao) / aOut), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((c.g * ai + cg * ao) / aOut), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((c.b * ai + cb * ao) / aOut), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(aOut * 255f), 0, 255));
                }
        }

        static string SafeFileName(string id)
        {
            char[] bad = Path.GetInvalidFileNameChars();
            string s = id;
            for (int i = 0; i < bad.Length; i++) s = s.Replace(bad[i], '_');
            return string.IsNullOrEmpty(s) ? "item" : s;
        }

        /// <summary>Tira a foto do item com o enquadramento guardado nele, salva o PNG e liga o Sprite ao campo Icon. Devolve false se não deu.</summary>
        bool TakePhoto(ItemData d, bool quiet)
        {
            if (d == null) return false;
            if (d.iconShot == null) d.iconShot = new ItemIconShot();
            GameObject prefab = SourcePrefab(d);
            if (prefab == null)
            {
                if (!quiet) EditorUtility.DisplayDialog("Item Studio", "Este item não tem modelo 3D (Inspect Prefab ou World Prefab).", "OK");
                return false;
            }

            LoadModel(prefab);
            if (instance == null) return false;

            Texture2D tex = null;
            try
            {
                string problem;
                tex = Render(d, d.iconShot, out problem);
                if (tex == null)
                {
                    Debug.LogWarning("[ItemStudio] Foto de " + d.Id + " não foi salva: " + problem);
                    if (!quiet) EditorUtility.DisplayDialog("Item Studio", problem, "OK");
                    return false;
                }
                byte[] png = tex.EncodeToPNG();

                WizardUtil.EnsureFolder(iconsFolder);
                string assetPath = iconsFolder + "/" + SafeFileName(d.Id) + ".png";
                string root = Directory.GetParent(Application.dataPath).FullName;
                File.WriteAllBytes(Path.Combine(root, assetPath), png);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

                TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti != null)
                {
                    bool changed = ti.textureType != TextureImporterType.Sprite
                                   || ti.spriteImportMode != SpriteImportMode.Single
                                   || !ti.alphaIsTransparency || ti.mipmapEnabled
                                   || ti.textureCompression != TextureImporterCompression.Uncompressed
                                   || ti.maxTextureSize < MaxPixels;
                    if (changed)
                    {
                        ti.textureType = TextureImporterType.Sprite;
                        ti.spriteImportMode = SpriteImportMode.Single;
                        ti.alphaIsTransparency = true;
                        ti.mipmapEnabled = false;
                        ti.textureCompression = TextureImporterCompression.Uncompressed;
                        ti.filterMode = FilterMode.Bilinear;
                        ti.wrapMode = TextureWrapMode.Clamp;
                        ti.maxTextureSize = 2048;
                        ti.spritePixelsPerUnit = Mathf.Max(16, d.iconShot.pixelsPerCell);
                        ti.SaveAndReimport();
                    }
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp == null)
                {
                    if (!quiet) EditorUtility.DisplayDialog("Item Studio", "O PNG foi salvo em " + assetPath + " mas não virou Sprite. Veja o Import Settings dele.", "OK");
                    return false;
                }
                Undo.RecordObject(d, "Item icon photo");
                d.icon = sp;
                EditorUtility.SetDirty(d);
                shotDirty = true;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[ItemStudio] Falha ao tirar a foto de " + d.Id + ": " + ex);
                if (!quiet) EditorUtility.DisplayDialog("Item Studio", "Não foi possível tirar a foto:\n" + ex.Message, "OK");
                return false;
            }
            finally
            {
                if (tex != null) DestroyImmediate(tex);
            }
        }

        /// <summary>Fotografa em lote: só os itens sem ícone, ou todos (refaz com o enquadramento guardado em cada um).</summary>
        void Batch(bool redoAll)
        {
            List<ItemData> todo = new List<ItemData>();
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && SourcePrefab(all[i]) != null && (redoAll || all[i].icon == null)) todo.Add(all[i]);
            if (todo.Count == 0)
            {
                EditorUtility.DisplayDialog("Item Studio", redoAll ? "Nenhum item tem modelo 3D para fotografar." : "Todos os itens que têm modelo 3D já têm ícone.", "OK");
                return;
            }
            string msg = redoAll
                ? todo.Count + " item(ns) com modelo 3D.\nVou refazer a foto de TODOS com o enquadramento guardado em cada um (os PNGs atuais são substituídos)."
                : todo.Count + " item(ns) sem ícone e com modelo 3D.\nVou fotografar cada um com o enquadramento padrão (ou o que já estiver guardado nele). Depois você pode refinar o ângulo de cada um.";
            if (!EditorUtility.DisplayDialog("Item Studio", msg, redoAll ? "Refazer todos" : "Gerar", "Cancelar")) return;

            int ok = 0;
            List<string> failed = new List<string>();
            try
            {
                for (int i = 0; i < todo.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Item Studio", todo[i].DisplayNameBase, (float)i / todo.Count)) break;
                    if (TakePhoto(todo[i], true)) ok++; else failed.Add(todo[i].DisplayNameBase);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();
            shotDirty = false;
            ClearTestShot();
            Debug.Log("[ItemStudio] " + ok + " ícone(s) gerado(s) em " + iconsFolder);
            if (failed.Count > 0)
                EditorUtility.DisplayDialog("Item Studio", ok + " ícone(s) gerado(s).\nNão deu para: " + string.Join(", ", failed) + "\n(o motivo de cada um está no Console).", "OK");
            Repaint();
        }

        // ---------------------------------------------------------------- novo item
        void NewItem()
        {
            WizardUtil.EnsureFolder(WizardUtil.ItemsFolder);
            string path = AssetDatabase.GenerateUniqueAssetPath(WizardUtil.ItemsFolder + "/NewItem.asset");
            ItemData d = CreateInstance<ItemData>();
            d.name = Path.GetFileNameWithoutExtension(path);
            d.id = d.name.ToLowerInvariant();
            d.displayName = new ItemTextSet { text = "Novo item" };
            AssetDatabase.CreateAsset(d, path);
            AssetDatabase.SaveAssets();
            RefreshList();
            Select(d);
            tab = 1;
            SessionState.SetInt(TabKey, tab);
            EditorGUIUtility.PingObject(d);
        }

        // ---------------------------------------------------------------- criar item a partir de um modelo (arrastar e soltar)
        /// <summary>Pega os modelos que estão sendo arrastados (prefabs, FBX ou objetos da cena), sem repetir.</summary>
        static List<GameObject> DraggedModels()
        {
            List<GameObject> list = new List<GameObject>();
            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            for (int i = 0; i < refs.Length; i++)
            {
                GameObject go = refs[i] as GameObject;
                if (go != null && !list.Contains(go)) list.Add(go);
            }
            return list;
        }

        /// <summary>Área que aceita modelos soltos e cria um item novo para cada um. Desenha o destaque enquanto arrasta.</summary>
        void HandleCreateDrop(Rect area, string hint)
        {
            Event e = Event.current;
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && area.Contains(e.mousePosition) && HasPrefabDrag())
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    QueueNewItems(DraggedModels());
                }
                e.Use();
                Repaint();
            }
            if (e.type == EventType.Repaint && DragAndDrop.objectReferences.Length > 0 && area.Contains(e.mousePosition) && HasPrefabDrag())
            {
                EditorGUI.DrawRect(area, new Color(0.25f, 0.6f, 0.3f, 0.22f));
                GUI.Label(area, hint, CenteredBold());
            }
        }

        static GUIStyle centeredBold;
        static GUIStyle CenteredBold()
        {
            if (centeredBold == null) centeredBold = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            return centeredBold;
        }

        void QueueNewItems(List<GameObject> models)
        {
            if (models == null || models.Count == 0) return;
            if (models.Count > 12 && !EditorUtility.DisplayDialog("Item Studio", "Criar " + models.Count + " itens novos, um para cada modelo?", "Criar", "Cancelar")) return;
            for (int i = 0; i < models.Count; i++) if (!pendingModels.Contains(models[i])) pendingModels.Add(models[i]);
            Repaint();
        }

        /// <summary>Roda no começo do próximo OnGUI: cria cada item, escolhe forma e ângulo e tira a foto.</summary>
        void ProcessPendingModels()
        {
            List<GameObject> models = new List<GameObject>(pendingModels);
            pendingModels.Clear();
            ItemData last = null;
            int made = 0, photos = 0;
            List<string> noPhoto = new List<string>();
            try
            {
                for (int i = 0; i < models.Count; i++)
                {
                    string label = models[i] != null ? models[i].name : "?";
                    if (EditorUtility.DisplayCancelableProgressBar("Item Studio", "Criando item: " + label, (float)i / models.Count)) break;
                    GameObject model = ResolveModelAsset(models[i]);
                    if (model == null) continue;
                    ItemData d = CreateItemFromModel(model);
                    if (d == null) continue;
                    made++;
                    last = d;
                    if (TakePhoto(d, true)) photos++; else noPhoto.Add(d.DisplayNameBase);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[ItemStudio] Falha ao criar item a partir do modelo: " + ex);
            }
            finally { EditorUtility.ClearProgressBar(); }

            AssetDatabase.SaveAssets();
            shotDirty = false;
            RefreshList();
            if (last != null)
            {
                Select(last);
                tab = 0;
                SessionState.SetInt(TabKey, tab);
                EditorGUIUtility.PingObject(last);
            }
            if (made == 1 && last != null)
                ShowNotification(new GUIContent("\"" + last.DisplayNameBase + "\" criado" + (photos == 1 ? " com foto" : "")));
            else if (made > 1)
                ShowNotification(new GUIContent(made + " itens criados (" + photos + " com foto)"));
            if (noPhoto.Count > 0)
                Debug.LogWarning("[ItemStudio] Itens criados sem foto (veja o motivo acima): " + string.Join(", ", noPhoto));
            Repaint();
        }

        /// <summary>Asset usável como modelo: prefab/FBX como está; objeto da cena vira prefab em Generated/ItemModels.</summary>
        GameObject ResolveModelAsset(GameObject go)
        {
            if (go == null) return null;
            if (EditorUtility.IsPersistent(go)) return go.transform.root.gameObject;

            // objeto da cena: se for um prefab sem mudanças, usa o prefab original
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go) && !PrefabUtility.HasPrefabInstanceAnyOverrides(go, false))
            {
                GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(go);
                if (src != null) return src;
            }
            string folder = WizardUtil.ModelsFolder;
            WizardUtil.EnsureFolder(folder);
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + SafeFileName(go.name) + ".prefab");
            bool ok;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, path, out ok);
            if (!ok || saved == null)
            {
                Debug.LogWarning("[ItemStudio] Não consegui salvar \"" + go.name + "\" como prefab em " + path);
                return null;
            }
            Debug.Log("[ItemStudio] \"" + go.name + "\" (da cena) salvo como prefab em " + path, saved);
            return saved;
        }

        static readonly string[] NamePrefixes = { "inspect_", "prefab_", "pf_", "sm_", "prop_", "item_", "mdl_", "mesh_", "m_" };

        /// <summary>"Inspect_PeDeCabra" → "Pe de cabra", "flashlight_01" → "Flashlight".</summary>
        static string NiceName(string raw)
        {
            string s = (raw ?? "").Trim();
            string low = s.ToLowerInvariant();
            for (int i = 0; i < NamePrefixes.Length; i++)
                if (low.StartsWith(NamePrefixes[i], StringComparison.Ordinal) && s.Length > NamePrefixes[i].Length) { s = s.Substring(NamePrefixes[i].Length); break; }

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '_' || c == '-' || c == '.') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && char.IsLower(s[i - 1])) sb.Append(' ');
                sb.Append(c);
            }
            string[] words = sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> keep = new List<string>();
            for (int i = 0; i < words.Length; i++)
            {
                bool number = true;
                for (int k = 0; k < words[i].Length; k++) if (!char.IsDigit(words[i][k])) { number = false; break; }
                if (number && keep.Count > 0) continue;            // tira "_01", "_002" do fim
                keep.Add(keep.Count == 0 ? words[i] : words[i].ToLowerInvariant());
            }
            string r = string.Join(" ", keep.ToArray());
            if (r.Length == 0) return "Novo item";
            return char.ToUpperInvariant(r[0]) + (r.Length > 1 ? r.Substring(1).ToLowerInvariant() : "");
        }

        /// <summary>"Pé de cabra" → "pe_de_cabra".</summary>
        static string MakeId(string nice)
        {
            string n = nice.Normalize(System.Text.NormalizationForm.FormD);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                c = char.ToLowerInvariant(c);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
            }
            string id = sb.ToString().Trim('_');
            return id.Length > 0 ? id : "item";
        }

        string UniqueId(string id)
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < all.Count; i++) if (all[i] != null) ids.Add(all[i].Id);
            string r = id;
            for (int n = 2; ids.Contains(r); n++) r = id + "_" + n;
            return r;
        }

        ItemData CreateItemFromModel(GameObject model)
        {
            string nice = NiceName(model.name);
            string id = UniqueId(MakeId(nice));
            WizardUtil.EnsureFolder(WizardUtil.ItemsFolder);
            string path = AssetDatabase.GenerateUniqueAssetPath(WizardUtil.ItemsFolder + "/" + id + ".asset");

            ItemData d = CreateInstance<ItemData>();
            d.name = Path.GetFileNameWithoutExtension(path);
            d.id = id;
            d.displayName = new ItemTextSet { text = nice };
            d.inspectPrefab = model;
            d.worldPrefab = model;            // o jogo põe colisor e Rigidbody sozinho se faltar
            d.iconShot = new ItemIconShot();

            LoadModel(model);
            if (instance == null) { DestroyImmediate(d); return null; }
            Vector2Int cells = GuessCells();
            d.shape = ItemShape.Rect(cells.x, cells.y);
            AutoAngle(d.iconShot, (float)cells.x / cells.y);

            AssetDatabase.CreateAsset(d, path);
            all.Add(d);                        // para o próximo UniqueId do mesmo lote enxergar este
            Debug.Log("[ItemStudio] Item \"" + nice + "\" (" + id + ") criado com o modelo " + model.name + ", forma " + cells.x + "×" + cells.y + ".", d);
            return d;
        }

        /// <summary>Tamanho na grade pelo tamanho real do modelo (1 célula ≈ 12 cm). Com escala estranha, usa só a proporção.</summary>
        Vector2Int GuessCells()
        {
            if (points.Count < 2) return new Vector2Int(1, 1);
            Vector3 mn = points[0], mx = points[0];
            for (int i = 1; i < points.Count; i++) { mn = Vector3.Min(mn, points[i]); mx = Vector3.Max(mx, points[i]); }
            Vector3 sz = mx - mn;
            float[] dims = { sz.x, sz.y, sz.z };
            Array.Sort(dims);
            float a = dims[2], b = dims[1];
            if (a <= 1e-5f) return new Vector2Int(1, 1);

            const float cell = 0.12f;
            int w, h;
            if (a >= 0.02f && a <= 3f)
            {
                w = Mathf.Clamp(Mathf.RoundToInt(a / cell), 1, 6);
                h = Mathf.Clamp(Mathf.RoundToInt(b / cell), 1, 4);
            }
            else
            {
                float r = a / Mathf.Max(b, 1e-5f);
                w = Mathf.Clamp(Mathf.RoundToInt(r), 1, 4);
                h = 1;
            }
            if (h > w) { int t = w; w = h; h = t; }
            return new Vector2Int(w, h);
        }

        /// <summary>Testa alguns ângulos e fica com o que mais preenche a moldura (prefere 3/4 e o modelo em pé).</summary>
        void AutoAngle(ItemIconShot s, float aspect)
        {
            float[] yaws = { -35f, 55f, 145f, -125f, 0f, 90f };
            float[] rolls = { 0f, 90f };
            float best = -1f, by = -35f, bp = 22f, br = 0f;
            for (int yi = 0; yi < yaws.Length; yi++)
                for (int ri = 0; ri < rolls.Length; ri++)
                {
                    float pitch = yi < 4 ? 22f : 12f;
                    Quaternion inv = Quaternion.Inverse(Quaternion.Euler(pitch, yaws[yi] + 180f, rolls[ri]));
                    float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                    for (int i = 0; i < points.Count; i++)
                    {
                        Vector3 p = inv * (points[i] - center);
                        if (p.x < minX) minX = p.x; if (p.x > maxX) maxX = p.x;
                        if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y;
                    }
                    float w = Mathf.Max(1e-5f, maxX - minX), h = Mathf.Max(1e-5f, maxY - minY);
                    float fill = Mathf.Min(aspect / w, 1f / h);
                    if (yi >= 4) fill *= 0.93f;          // vistas retas ficam menos bonitas
                    if (ri == 1) fill *= 0.9f;           // deitar o modelo só se ajudar bastante
                    if (fill > best) { best = fill; by = yaws[yi]; bp = pitch; br = rolls[ri]; }
                }
            s.yaw = by; s.pitch = bp; s.roll = br;
            s.zoom = 1f; s.pan = Vector2.zero;
        }

        // ---------------------------------------------------------------- duplicar / deletar item
        /// <summary>Cria uma cópia do item com id novo. Mantém modelo e enquadramento; o ícone fica vazio para a cópia ter a própria foto.</summary>
        void DuplicateItem(ItemData d)
        {
            if (d == null) return;
            string path = AssetDatabase.GetAssetPath(d);
            if (string.IsNullOrEmpty(path)) return;
            string newPath = AssetDatabase.GenerateUniqueAssetPath(path);
            if (!AssetDatabase.CopyAsset(path, newPath))
            {
                EditorUtility.DisplayDialog("Item Studio", "Não consegui duplicar " + path + ".", "OK");
                return;
            }
            ItemData c = AssetDatabase.LoadAssetAtPath<ItemData>(newPath);
            if (c == null) return;

            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < all.Count; i++) if (all[i] != null) ids.Add(all[i].Id);
            string baseId = d.Id + "_copia", newId = baseId;
            for (int n = 2; ids.Contains(newId); n++) newId = baseId + n;

            c.id = newId;
            c.icon = null;
            if (c.displayName != null) c.displayName.text = d.DisplayNameBase + " (cópia)";
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            RefreshList();
            Select(c);
            ShowNotification(new GUIContent("Cópia criada: " + newId));
        }

        bool IsStudioIcon(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;
            string p = assetPath.Replace('\\', '/');
            string folder = (iconsFolder ?? "").Replace('\\', '/').TrimEnd('/');
            return (folder.Length > 0 && p.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase))
                   || p.IndexOf("/Generated/ItemIcons/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        bool IconUsedByOthers(ItemData d, string iconPath)
        {
            for (int i = 0; i < all.Count; i++)
            {
                ItemData o = all[i];
                if (o == null || o == d || o.icon == null) continue;
                if (AssetDatabase.GetAssetPath(o.icon) == iconPath) return true;
            }
            return false;
        }

        /// <summary>
        /// Procura no projeto (arquivos de texto do Unity e scripts) quem usa o item: pela referência (GUID) ou pelo id escrito.
        /// Devolve false se você cancelou a busca.
        /// </summary>
        static bool FindReferences(string guid, string id, string selfPath, List<string> hits)
        {
            string data = Application.dataPath.Replace('\\', '/');
            string[] files;
            try { files = Directory.GetFiles(Application.dataPath, "*", SearchOption.AllDirectories); }
            catch (Exception) { return true; }

            string quotedId = "\"" + id + "\"";
            try
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string f = files[i];
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    bool yaml = ext == ".asset" || ext == ".prefab" || ext == ".unity" || ext == ".controller";
                    bool code = ext == ".cs";
                    if (!yaml && !code) continue;
                    if (i % 40 == 0 && EditorUtility.DisplayCancelableProgressBar("Item Studio", "Procurando onde \"" + id + "\" é usado…", (float)i / files.Length))
                        return false;

                    string rel = "Assets" + f.Replace('\\', '/').Substring(data.Length);
                    if (rel == selfPath) continue;
                    FileInfo fi = new FileInfo(f);
                    if (fi.Length > 64L * 1024 * 1024) continue;

                    string text;
                    try { text = File.ReadAllText(f); } catch (Exception) { continue; }

                    if (yaml && text.IndexOf(guid, StringComparison.Ordinal) >= 0) hits.Add(rel);
                    else if (yaml && HasYamlValue(text, id)) hits.Add(rel + "   (pelo id \"" + id + "\")");
                    else if (code && text.IndexOf(quotedId, StringComparison.Ordinal) >= 0) hits.Add(rel + "   (script, pelo id \"" + id + "\")");
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            return true;
        }

        /// <summary>true se algum campo do YAML tem exatamente esse valor (ex.: "key: chave_x" ou "ammoItemId: 'municao'").</summary>
        static bool HasYamlValue(string text, string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            int at = 0;
            while ((at = text.IndexOf(value, at, StringComparison.Ordinal)) >= 0)
            {
                int s = at, e = at + value.Length;
                at = e;
                char q = '\0';
                if (s > 0 && (text[s - 1] == '\'' || text[s - 1] == '"')) { q = text[s - 1]; s--; }
                if (s < 2 || text[s - 1] != ' ' || text[s - 2] != ':') continue;
                if (q != '\0') { if (e >= text.Length || text[e] != q) continue; e++; }
                if (e < text.Length && text[e] != '\n' && text[e] != '\r') continue;
                int ls = text.LastIndexOf('\n', s) + 1;
                string key = text.Substring(ls, s - ls).Trim();
                if (key == "m_Name:" || key == "- m_Name:") continue;   // nome de objeto/asset, não referência
                return true;
            }
            return false;
        }

        /// <summary>
        /// Apaga o item: o asset do ItemData e a foto que o estúdio gerou para ele (se nenhum outro item usar).
        /// O modelo 3D (Inspect/World Prefab) e imagens suas ficam no projeto. Tudo vai para a Lixeira, dá para recuperar.
        /// </summary>
        void DeleteItem(ItemData d)
        {
            if (d == null) return;
            string itemPath = AssetDatabase.GetAssetPath(d);
            if (string.IsNullOrEmpty(itemPath)) return;
            string guid = AssetDatabase.AssetPathToGUID(itemPath);
            string id = d.Id, nm = d.DisplayNameBase;

            string iconPath = d.icon != null ? AssetDatabase.GetAssetPath(d.icon) : null;
            bool deleteIcon = !string.IsNullOrEmpty(iconPath) && IsStudioIcon(iconPath) && !IconUsedByOthers(d, iconPath);

            List<string> keep = new List<string>();
            if (d.inspectPrefab != null) keep.Add(d.inspectPrefab.name);
            if (d.worldPrefab != null && d.worldPrefab != d.inspectPrefab) keep.Add(d.worldPrefab.name);
            if (d.equip != null && d.equip.heldPrefab != null && d.equip.heldPrefab != d.inspectPrefab && d.equip.heldPrefab != d.worldPrefab) keep.Add(d.equip.heldPrefab.name);
            if (d.equip != null && d.equip.throwPrefab != null && !keep.Contains(d.equip.throwPrefab.name)) keep.Add(d.equip.throwPrefab.name);
            if (!string.IsNullOrEmpty(iconPath) && !deleteIcon) keep.Add(Path.GetFileName(iconPath) + (IconUsedByOthers(d, iconPath) ? " (outro item usa)" : " (imagem sua)"));

            List<string> refs = new List<string>();
            bool searched = FindReferences(guid, id, itemPath, refs);

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("Deletar o item \"").Append(nm).Append("\" (id: ").Append(id).Append(")?\n\n");
            sb.Append("Vai para a Lixeira (dá para recuperar):\n");
            sb.Append("• ").Append(itemPath).Append("\n");
            if (deleteIcon) sb.Append("• ").Append(iconPath).Append("  (foto do estúdio)\n");
            sb.Append("\nFica no projeto:\n");
            if (keep.Count == 0) sb.Append("• (o item não tem modelo 3D)\n");
            for (int i = 0; i < keep.Count; i++) sb.Append("• ").Append(keep[i]).Append("\n");

            if (!searched) sb.Append("\n⚠ A busca de uso foi cancelada: não sei onde mais o item aparece.\n");
            else if (refs.Count > 0)
            {
                sb.Append("\n⚠ Usado em ").Append(refs.Count).Append(" lugar(es) — esses campos ficam vazios (Missing) e o id some do jogo:\n");
                int show = Mathf.Min(8, refs.Count);
                for (int i = 0; i < show; i++) sb.Append("• ").Append(refs[i]).Append("\n");
                if (refs.Count > show) sb.Append("• … e mais ").Append(refs.Count - show).Append(" (lista completa no Console)\n");
            }
            else sb.Append("\nNenhum outro arquivo do projeto usa este item.\n");
            sb.Append("\nSaves antigos que tinham este item vão perdê-lo.");

            for (int i = 0; i < refs.Count; i++)
            {
                string p = refs[i];
                int cut = p.IndexOf("   (", StringComparison.Ordinal);
                UnityEngine.Object ctx = AssetDatabase.LoadMainAssetAtPath(cut > 0 ? p.Substring(0, cut) : p);
                Debug.Log("[ItemStudio] \"" + id + "\" é usado em: " + p, ctx);
            }

            if (!EditorUtility.DisplayDialog("Item Studio — deletar item", sb.ToString(), "Deletar", "Cancelar")) return;

            // escolhe o próximo da lista antes de apagar
            int idx = all.IndexOf(d);
            ItemData next = null;
            for (int i = idx + 1; i < all.Count && next == null; i++) if (all[i] != null && all[i] != d) next = all[i];
            for (int i = idx - 1; i >= 0 && next == null; i--) if (all[i] != null && all[i] != d) next = all[i];

            if (item == d)
            {
                if (itemEditor != null) { DestroyImmediate(itemEditor); itemEditor = null; }
                ClearTestShot();
                DestroyModel();
                item = null;
            }
            shotDirty = false;

            bool okItem = AssetDatabase.MoveAssetToTrash(itemPath);
            bool okIcon = !deleteIcon || AssetDatabase.MoveAssetToTrash(iconPath);
            AssetDatabase.Refresh();

            RefreshList();
            if (next != null && all.Contains(next)) Select(next);
            else { item = all.Count > 0 ? all[0] : null; SessionState.SetString(SelKey, item != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(item)) : ""); }

            if (!okItem || !okIcon)
                EditorUtility.DisplayDialog("Item Studio", "Não consegui mandar para a Lixeira:\n" + (!okItem ? itemPath + "\n" : "") + (!okIcon ? iconPath : "") + "\nO arquivo pode estar aberto em outro programa.", "OK");
            else
                ShowNotification(new GUIContent("\"" + nm + "\" deletado (modelo mantido)"));
            Debug.Log("[ItemStudio] Item \"" + id + "\" deletado" + (deleteIcon ? " junto com o ícone " + iconPath : "") + ". Modelo mantido.");
            Repaint();
        }

        void ShowItemMenu(ItemData d)
        {
            GenericMenu m = new GenericMenu();
            m.AddItem(new GUIContent("Mostrar no Project"), false, () => EditorGUIUtility.PingObject(d));
            m.AddItem(new GUIContent("Duplicar item"), false, () => DuplicateItem(d));
            m.AddSeparator("");
            m.AddItem(new GUIContent("Deletar item… (mantém o modelo)"), false, () => DeleteItem(d));
            m.ShowAsContext();
        }

        // ---------------------------------------------------------------- interface
        void OnGUI()
        {
            if (pendingModels.Count > 0 && Event.current.type == EventType.Layout)
            {
                ProcessPendingModels();
                GUIUtility.ExitGUI();
            }

            Event ke = Event.current;
            if (ke.type == EventType.KeyDown && item != null && !EditorGUIUtility.editingTextField
                && (ke.keyCode == KeyCode.Delete || (ke.command && ke.keyCode == KeyCode.Backspace)))
            {
                ke.Use();
                DeleteItem(item);
                GUIUtility.ExitGUI();
            }

            DrawToolbar();

            Rect left = new Rect(0f, TopH, LeftW, position.height - TopH);
            Rect right = new Rect(position.width - RightW, TopH, RightW, position.height - TopH);
            Rect middle = new Rect(LeftW, TopH, Mathf.Max(100f, position.width - LeftW - RightW), position.height - TopH);

            EditorGUI.DrawRect(new Rect(left.xMax - 1f, left.y, 1f, left.height), new Color(0f, 0f, 0f, 0.35f));
            EditorGUI.DrawRect(new Rect(right.x, right.y, 1f, right.height), new Color(0f, 0f, 0f, 0.35f));

            DrawList(left);
            if (item == null)
            {
                GUI.Label(middle, "Escolha ou crie um item na lista.\nOu arraste um modelo 3D para cá: vira um item novo, já com foto.", EditorStyles.centeredGreyMiniLabel);
                HandleCreateDrop(middle, "Solte para criar item(ns) com este modelo");
                return;
            }
            if (item.iconShot == null) item.iconShot = new ItemIconShot();

            DrawStage(middle);
            DrawRightPanel(right);
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Item Studio", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(new GUIContent("Gerar ícones que faltam", "Fotografa todos os itens com modelo 3D e sem ícone."), EditorStyles.toolbarButton, GUILayout.Width(160)))
                {
                    Batch(false);
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button(new GUIContent("Refazer todos", "Refaz a foto de todos os itens com modelo 3D, usando o enquadramento guardado em cada um."), EditorStyles.toolbarButton, GUILayout.Width(100)))
                {
                    Batch(true);
                    GUIUtility.ExitGUI();
                }
                if (GUILayout.Button("＋ Novo item", EditorStyles.toolbarButton, GUILayout.Width(90)))
                    NewItem();
                using (new EditorGUI.DisabledScope(item == null))
                {
                    if (GUILayout.Button(new GUIContent("🗑 Deletar item", "Apaga o item selecionado e a foto dele. O modelo 3D fica. (tecla Delete; ou botão direito na lista)"), EditorStyles.toolbarButton, GUILayout.Width(100)))
                    {
                        DeleteItem(item);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        // ---------------------------------------------------------------- lista de itens
        void DrawList(Rect area)
        {
            GUILayout.BeginArea(area);
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
            listScroll = EditorGUILayout.BeginScrollView(listScroll);
            string q = (search ?? "").Trim().ToLowerInvariant();
            int shown = 0;
            for (int i = 0; i < all.Count; i++)
            {
                ItemData d = all[i];
                if (d == null) continue;
                string nm = d.DisplayNameBase;
                if (q.Length > 0 && nm.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0 && d.Id.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0) continue;
                shown++;

                Rect r = GUILayoutUtility.GetRect(1f, 38f, GUILayout.ExpandWidth(true));
                bool sel = d == item;
                if (Event.current.type == EventType.Repaint)
                {
                    if (sel) EditorGUI.DrawRect(r, new Color(0.17f, 0.36f, 0.58f, 0.9f));
                    else if (r.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(r, new Color(1f, 1f, 1f, 0.06f));
                }
                Rect thumb = new Rect(r.x + 3f, r.y + 3f, 32f, 32f);
                EditorGUI.DrawRect(thumb, new Color(0f, 0f, 0f, 0.35f));
                if (d.icon != null) DrawSprite(thumb, d.icon);
                else GUI.Label(thumb, "—", EditorStyles.centeredGreyMiniLabel);

                GUI.Label(new Rect(r.x + 40f, r.y + 3f, r.width - 44f, 18f), nm, sel ? EditorStyles.whiteLabel : EditorStyles.label);
                string sub = d.icon == null ? (SourcePrefab(d) != null ? "sem ícone — pronto p/ foto" : "sem ícone e sem modelo") : d.Id;
                if (d.equip != null && d.equip.kind != EquipKind.None) sub += "  ·  " + ItemScriptCatalog.Of(d.equip.kind).label;
                GUI.Label(new Rect(r.x + 40f, r.y + 19f, r.width - 44f, 16f), sub, EditorStyles.miniLabel);

                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                {
                    Select(d);
                    if (Event.current.button == 1) ShowItemMenu(d);
                    Event.current.Use();
                }
            }
            if (shown == 0) EditorGUILayout.HelpBox(all.Count == 0 ? "Nenhum item no projeto. Use \"＋ Novo item\" ou arraste um modelo 3D para esta lista." : "Nada encontrado.", MessageType.None);
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            HandleCreateDrop(area, "Solte para criar\num item novo\npara cada modelo");
        }

        static void DrawSprite(Rect r, Sprite s)
        {
            if (s == null || s.texture == null) return;
            Rect tr = s.textureRect;
            Texture2D t = s.texture;
            Rect uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
            float aspect = tr.width / Mathf.Max(1f, tr.height);
            Rect fit = r;
            if (aspect > r.width / r.height) { fit.height = r.width / aspect; fit.y += (r.height - fit.height) * 0.5f; }
            else { fit.width = r.height * aspect; fit.x += (r.width - fit.width) * 0.5f; }
            GUI.DrawTextureWithTexCoords(fit, t, uv, true);
        }

        // ---------------------------------------------------------------- palco 3D
        void DrawStage(Rect area)
        {
            Rect stage = new Rect(area.x, area.y, area.width, area.height - BarH);
            Rect bar = new Rect(area.x, stage.yMax, area.width, BarH);
            ItemIconShot s = item.iconShot;

            GameObject prefab = SourcePrefab(item);
            LoadModel(prefab);

            EditorGUI.DrawRect(stage, new Color(0.1f, 0.1f, 0.11f, 1f));

            Vector2Int cells = FrameCells(item);
            Rect frame = FitFrame(stage, (float)cells.x / cells.y, 16f);

            if (prefab == null || instance == null)
            {
                GUI.Label(stage, "Este item não tem modelo 3D.\nArraste um modelo para cá: vira o modelo deste item ou um item novo.", EditorStyles.centeredGreyMiniLabel);
            }
            else if (Event.current.type == EventType.Repaint)
            {
                EnsurePreview();
                ApplyAmbient(s);
                preview.BeginPreview(frame, GUIStyle.none);
                SetupCamera(preview.camera, frame.width / Mathf.Max(1f, frame.height), s, BgColors[bg]);
                preview.camera.Render();
                Texture t = preview.EndPreview();
                GUI.DrawTexture(frame, t, ScaleMode.StretchToFill, false);
            }

            if (Event.current.type == EventType.Repaint)
            {
                DrawFrameOverlay(frame, cells);
                Vector2Int px = PhotoPixels(item, s);
                GUI.Label(new Rect(stage.x + 8f, stage.y + 4f, stage.width - 16f, 18f),
                    "Moldura da foto: " + cells.x + "×" + cells.y + " células  →  " + px.x + "×" + px.y + " px", EditorStyles.miniLabel);
            }

            HandleStageInput(stage, frame, s);
            DrawBar(bar);
        }

        static Rect FitFrame(Rect stage, float aspect, float margin)
        {
            float availW = Mathf.Max(10f, stage.width - margin * 2f);
            float availH = Mathf.Max(10f, stage.height - margin * 2f - 14f);
            float w = availW, h = w / aspect;
            if (h > availH) { h = availH; w = h * aspect; }
            return new Rect(stage.x + (stage.width - w) * 0.5f, stage.y + 16f + (stage.height - 16f - h) * 0.5f, w, h);
        }

        void DrawFrameOverlay(Rect frame, Vector2Int cells)
        {
            Color line = new Color(1f, 1f, 1f, 0.9f);
            // células da forma que ficam vazias (item em L, etc.) escurecidas
            if (showGrid && item.shape != null)
            {
                float cw = frame.width / cells.x, ch = frame.height / cells.y;
                for (int y = 0; y < cells.y; y++)
                    for (int x = 0; x < cells.x; x++)
                        if (!item.shape.Contains(0, x, y))
                            EditorGUI.DrawRect(new Rect(frame.x + x * cw, frame.y + y * ch, cw, ch), new Color(0f, 0f, 0f, 0.55f));
                Color g = new Color(1f, 1f, 1f, 0.18f);
                for (int x = 1; x < cells.x; x++) EditorGUI.DrawRect(new Rect(frame.x + x * cw - 0.5f, frame.y, 1f, frame.height), g);
                for (int y = 1; y < cells.y; y++) EditorGUI.DrawRect(new Rect(frame.x, frame.y + y * ch - 0.5f, frame.width, 1f), g);
            }
            EditorGUI.DrawRect(new Rect(frame.x - 1f, frame.y - 1f, frame.width + 2f, 1f), line);
            EditorGUI.DrawRect(new Rect(frame.x - 1f, frame.yMax, frame.width + 2f, 1f), line);
            EditorGUI.DrawRect(new Rect(frame.x - 1f, frame.y, 1f, frame.height), line);
            EditorGUI.DrawRect(new Rect(frame.xMax, frame.y, 1f, frame.height), line);
        }

        void HandleStageInput(Rect stage, Rect frame, ItemIconShot s)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (stage.Contains(e.mousePosition) && e.button <= 2)
                    {
                        GUIUtility.hotControl = id;
                        dragButton = e.button;
                        dragAlt = e.alt;
                        if (e.clickCount == 2) { s.zoom = 1f; s.pan = Vector2.zero; MarkShot(); }
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        if (dragButton == 1 || dragButton == 2 || dragAlt)
                        {
                            float unit = Mathf.Max(1f, frame.height * 0.5f);
                            s.pan.x -= e.delta.x / unit;
                            s.pan.y += e.delta.y / unit;
                        }
                        else
                        {
                            s.yaw = Wrap(s.yaw - e.delta.x * 0.5f);
                            s.pitch = Mathf.Clamp(s.pitch + e.delta.y * 0.5f, -89f, 89f);
                        }
                        Repaint();
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        MarkShot();
                        e.Use();
                    }
                    break;
                case EventType.ScrollWheel:
                    if (stage.Contains(e.mousePosition))
                    {
                        s.zoom = Mathf.Clamp(s.zoom * (1f - e.delta.y * 0.04f), 0.2f, 6f);
                        MarkShot();
                        Repaint();
                        e.Use();
                    }
                    break;
                case EventType.DragUpdated:
                case EventType.DragPerform:
                    if (stage.Contains(e.mousePosition) && HasPrefabDrag())
                    {
                        DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                        if (e.type == EventType.DragPerform)
                        {
                            DragAndDrop.AcceptDrag();
                            List<GameObject> models = DraggedModels();
                            if (models.Count > 1) QueueNewItems(models);
                            else if (models.Count == 1) ShowStageDropMenu(models[0]);
                        }
                        e.Use();
                    }
                    break;
            }
        }

        static float Wrap(float a)
        {
            while (a > 180f) a -= 360f;
            while (a < -180f) a += 360f;
            return a;
        }

        static bool HasPrefabDrag()
        {
            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            for (int i = 0; i < refs.Length; i++) if (refs[i] is GameObject) return true;
            return false;
        }

        /// <summary>Um modelo solto no palco: criar item novo ou trocar o modelo do item aberto.</summary>
        void ShowStageDropMenu(GameObject go)
        {
            GenericMenu m = new GenericMenu();
            m.AddItem(new GUIContent("Criar item novo com \"" + go.name + "\" (já tira a foto)"), false, () => QueueNewItems(new List<GameObject> { go }));
            if (item != null)
                m.AddItem(new GUIContent("Usar como modelo de \"" + item.DisplayNameBase + "\""), false, () => AssignModel(go));
            m.ShowAsContext();
        }

        void AssignModel(GameObject go)
        {
            if (item == null || go == null) return;
            GameObject model = ResolveModelAsset(go);
            if (model == null) return;
            Undo.RecordObject(item, "Item model");
            if (item.iconShot.modelSource == 1) item.worldPrefab = model; else item.inspectPrefab = model;
            EditorUtility.SetDirty(item);
            shotDirty = true;
            DestroyModel();
            ClearTestShot();
            Repaint();
        }

        void MarkShot()
        {
            if (item == null) return;
            EditorUtility.SetDirty(item);
            shotDirty = true;
            if (testShot != null) testStale = true;
        }

        // ---------------------------------------------------------------- barra de baixo do palco
        void DrawBar(Rect bar)
        {
            ItemIconShot s = item.iconShot;
            GUILayout.BeginArea(new Rect(bar.x + 6f, bar.y + 6f, bar.width - 12f, bar.height - 8f));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (Preset("Frente", 0f, 0f, s)) { }
                if (Preset("Trás", 180f, 0f, s)) { }
                if (Preset("Esquerda", -90f, 0f, s)) { }
                if (Preset("Direita", 90f, 0f, s)) { }
                if (Preset("Topo", 0f, 89f, s)) { }
                if (Preset("3/4", -35f, 22f, s)) { }
                if (GUILayout.Button(new GUIContent("Enquadrar", "Zoom 1× e centralizado (duplo clique no modelo)"), GUILayout.Width(74)))
                {
                    s.zoom = 1f; s.pan = Vector2.zero; MarkShot();
                }
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(SourcePrefab(item) == null))
                {
                    Color oldBg = GUI.backgroundColor;
                    GUI.backgroundColor = new Color(0.55f, 0.85f, 0.55f);
                    bool shoot = GUILayout.Button(new GUIContent("📷  Tirar foto e usar como ícone", "Salva o PNG transparente, cria o Sprite e liga ao campo Icon do item."), GUILayout.Width(230), GUILayout.Height(26));
                    GUI.backgroundColor = oldBg;
                    if (shoot)
                    {
                        if (TakePhoto(item, false))
                        {
                            AssetDatabase.SaveAssets();
                            shotDirty = false;
                            ClearTestShot();
                            ShowNotification(new GUIContent("Ícone de \"" + item.DisplayNameBase + "\" atualizado"));
                        }
                        GUIUtility.ExitGUI();
                    }
                }
            }
            GUILayout.EndArea();
        }

        bool Preset(string label, float yaw, float pitch, ItemIconShot s)
        {
            if (!GUILayout.Button(label, GUILayout.Width(label.Length > 4 ? 62 : 48))) return false;
            s.yaw = yaw; s.pitch = pitch; s.roll = 0f;
            MarkShot();
            Repaint();
            return true;
        }

        // ---------------------------------------------------------------- painel da direita
        void DrawRightPanel(Rect area)
        {
            GUILayout.BeginArea(area);
            int newTab = GUILayout.Toolbar(tab, new[] { "📷 Foto", "Item" }, GUILayout.Height(24));
            if (newTab != tab) { tab = newTab; SessionState.SetInt(TabKey, tab); GUI.FocusControl(null); }

            panelScroll = EditorGUILayout.BeginScrollView(panelScroll);
            if (tab == 0) DrawPhotoTab(); else DrawItemTab();
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawItemTab()
        {
            EditorGUILayout.Space(4);
            DrawScriptBar();
            if (itemEditor == null || itemEditor.target != item) itemEditor = Editor.CreateEditor(item);
            if (itemEditor != null)
            {
                EditorGUI.BeginChangeCheck();
                itemEditor.OnInspectorGUI();
                if (EditorGUI.EndChangeCheck()) { shotDirty = true; }
            }
        }

        /// <summary>
        /// "Script do item": a lista de comportamentos que o item pode ter equipado (Nenhum, Lanterna, Arma branca, Arma de fogo, Arremessável,
        /// Jato). Escolher um muda o Tipo do item e o Inspector abaixo passa a mostrar só as opções daquele script.
        /// </summary>
        void DrawScriptBar()
        {
            if (item == null) return;
            if (item.equip == null) { item.equip = new ItemEquip(); EditorUtility.SetDirty(item); }
            ItemScriptInfo[] list = ItemScriptCatalog.All;
            int cur = ItemScriptCatalog.IndexOf(item.equip.kind);

            EditorGUILayout.LabelField("Script do item", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            int sel = GUILayout.SelectionGrid(cur, ItemScriptCatalog.Labels, 2, GUILayout.Height(24f * ((list.Length + 1) / 2)));
            if (EditorGUI.EndChangeCheck() && sel != cur)
            {
                Undo.RecordObject(item, "Script do item");
                item.equip.kind = list[sel].kind;
                if (list[sel].kind != EquipKind.None && string.IsNullOrEmpty(item.equipSlot)) item.equipSlot = "mao";     // sem slot o item não equipa
                EditorUtility.SetDirty(item);
                itemEditor = null;                      // o Inspector reconstrói com as opções do script novo
                GUI.FocusControl(null);
                shotDirty = true;
                Repaint();
                GUIUtility.ExitGUI();
            }

            ItemScriptInfo info = list[cur];
            EditorGUILayout.HelpBox(info.summary + "\nExecutado por: " + info.runner + ".", MessageType.None);
            EditorGUILayout.LabelField("Um item tem um script principal; outros jeitos de usar o mesmo item (ex.: espingarda + coronhada) entram em \"Estilos de uso\".", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(2);
        }

        void DrawPhotoTab()
        {
            ItemIconShot s = item.iconShot;
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField(item.DisplayNameBase, EditorStyles.boldLabel);

            // modelo
            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("Modelo", EditorStyles.miniBoldLabel);
            s.modelSource = EditorGUILayout.Popup("Usar", s.modelSource, SourceNames);
            using (EditorGUI.ChangeCheckScope cc = new EditorGUI.ChangeCheckScope())
            {
                if (s.modelSource == 0)
                {
                    GameObject g = (GameObject)EditorGUILayout.ObjectField("Inspect Prefab", item.inspectPrefab, typeof(GameObject), false);
                    if (cc.changed) { Undo.RecordObject(item, "Item model"); item.inspectPrefab = g; DestroyModel(); }
                    if (item.inspectPrefab == null && item.worldPrefab != null) EditorGUILayout.LabelField("   (vazio: usando o World Prefab)", EditorStyles.miniLabel);
                }
                else
                {
                    GameObject g = (GameObject)EditorGUILayout.ObjectField("World Prefab", item.worldPrefab, typeof(GameObject), false);
                    if (cc.changed) { Undo.RecordObject(item, "Item model"); item.worldPrefab = g; DestroyModel(); }
                    if (item.worldPrefab == null && item.inspectPrefab != null) EditorGUILayout.LabelField("   (vazio: usando o Inspect Prefab)", EditorStyles.miniLabel);
                }
            }

            // câmera
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Câmera", EditorStyles.miniBoldLabel);
            s.yaw = EditorGUILayout.Slider("Giro", s.yaw, -180f, 180f);
            s.pitch = EditorGUILayout.Slider("Inclinação", s.pitch, -89f, 89f);
            s.roll = EditorGUILayout.Slider("Rolagem", s.roll, -180f, 180f);
            s.zoom = EditorGUILayout.Slider("Zoom", s.zoom, 0.2f, 6f);
            s.orthographic = EditorGUILayout.Toggle(new GUIContent("Ortográfica", "Sem perspectiva: bom para ícones 'chapados'."), s.orthographic);
            using (new EditorGUI.DisabledScope(s.orthographic))
                s.fov = EditorGUILayout.Slider("Campo de visão", s.fov, 8f, 70f);
            s.padding = EditorGUILayout.Slider(new GUIContent("Margem", "Folga entre o modelo e a borda da imagem."), s.padding, 0f, 0.3f);

            // luz
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Luz e fundo", EditorStyles.miniBoldLabel);
            s.lightYaw = EditorGUILayout.Slider("Luz: lado", s.lightYaw, -180f, 180f);
            s.lightPitch = EditorGUILayout.Slider("Luz: altura", s.lightPitch, -80f, 80f);
            if (s.brightness <= 0.01f) s.brightness = 1f;
            s.brightness = EditorGUILayout.Slider(new GUIContent("Brilho", "Força das luzes e do ambiente da foto. Itens escuros ficam mais legíveis no inventário com 1.2–1.6."), s.brightness, 0.2f, 3f);
            int nbg = EditorGUILayout.Popup(new GUIContent("Fundo da prévia", "Só para visualizar; a foto sempre sai transparente."), bg, BgNames);
            if (nbg != bg) { bg = nbg; EditorPrefs.SetInt(BgKey, bg); }
            showGrid = EditorGUILayout.Toggle(new GUIContent("Mostrar células", "Grade das células e partes vazias da forma sobre a moldura."), showGrid);

            // saída
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Saída", EditorStyles.miniBoldLabel);
            int idx = Mathf.Max(0, Array.IndexOf(PixelOptions, s.pixelsPerCell));
            int nidx = EditorGUILayout.Popup(new GUIContent("Resolução por célula"), idx, PixelNames);
            s.pixelsPerCell = PixelOptions[nidx];
            Vector2Int px = PhotoPixels(item, s);
            EditorGUILayout.LabelField("Imagem final", px.x + " × " + px.y + " px (PNG transparente)");
            s.outline = EditorGUILayout.IntSlider(new GUIContent("Contorno (px)", "Borda em volta do item no PNG. Ajuda a ler o ícone no fundo escuro do inventário. 0 = sem contorno. Se cortar nas bordas, aumente a Margem."), s.outline, 0, 6);
            if (s.outline > 0)
                s.outlineColor = EditorGUILayout.ColorField(new GUIContent("Cor do contorno"), s.outlineColor, true, true, false);

            using (new EditorGUILayout.HorizontalScope())
            {
                iconsFolder = EditorGUILayout.TextField("Pasta dos ícones", iconsFolder);
                if (GUILayout.Button("…", GUILayout.Width(26)))
                {
                    string abs = EditorUtility.OpenFolderPanel("Pasta dos ícones", Application.dataPath, "");
                    if (!string.IsNullOrEmpty(abs))
                    {
                        abs = abs.Replace('\\', '/');
                        string data = Application.dataPath.Replace('\\', '/');
                        if (abs.StartsWith(data, StringComparison.Ordinal)) { iconsFolder = "Assets" + abs.Substring(data.Length); GUI.FocusControl(null); }
                        else EditorUtility.DisplayDialog("Item Studio", "Escolha uma pasta dentro de Assets.", "OK");
                    }
                }
            }
            if (GUI.changed) EditorPrefs.SetString(FolderKey, iconsFolder);

            if (EditorGUI.EndChangeCheck())
            {
                MarkShot();
                Repaint();
            }

            // ícone atual + como fica no inventário
            // prévia real da foto (com transparência e contorno), sem salvar nada
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Prévia da foto", EditorStyles.miniBoldLabel);
            using (new EditorGUI.DisabledScope(SourcePrefab(item) == null))
            {
                if (GUILayout.Button(new GUIContent(testShot == null ? "👁  Testar foto (não salva)" : "👁  Testar de novo",
                        "Renderiza a foto final do jeito que vai ser salva (fundo transparente, contorno), sem mexer no ícone do item.")))
                {
                    string problem = null;
                    LoadModel(SourcePrefab(item));
                    Texture2D t = instance != null ? Render(item, s, out problem) : null;
                    if (instance == null) problem = "Não consegui carregar o modelo deste item.";
                    ClearTestShot();
                    if (t != null) testShot = t;
                    else if (!string.IsNullOrEmpty(problem)) EditorUtility.DisplayDialog("Item Studio", problem, "OK");
                    Repaint();
                    GUIUtility.ExitGUI();
                }
            }
            if (testShot != null)
            {
                Rect tb = GUILayoutUtility.GetRect(1f, 120f, GUILayout.ExpandWidth(true));
                if (Event.current.type == EventType.Repaint)
                {
                    DrawChecker(tb, 8f);
                    GUI.DrawTexture(tb, testShot, ScaleMode.ScaleToFit, true);
                }
                EditorGUILayout.LabelField(testStale ? "Desatualizada: você mexeu no enquadramento. Teste de novo." : testShot.width + " × " + testShot.height + " px  (xadrez = transparente)", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Ícone atual", EditorStyles.miniBoldLabel);
            DrawInventoryPreview();

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(item.icon == null))
                {
                    if (GUILayout.Button("Mostrar no Project")) EditorGUIUtility.PingObject(item.icon);
                    if (GUILayout.Button("Remover ícone"))
                    {
                        Undo.RecordObject(item, "Remove item icon");
                        item.icon = null;
                        EditorUtility.SetDirty(item);
                        shotDirty = true;
                    }
                }
            }
            EditorGUILayout.Space(2);
            EditorGUILayout.HelpBox("O ícone gira junto com o item quando você rotaciona a peça no inventário. Se quiser uma imagem sua em vez da foto, é só arrastar um Sprite para o campo Icon na aba \"Item\".", MessageType.None);
        }

        static void DrawChecker(Rect r, float size)
        {
            EditorGUI.DrawRect(r, new Color(0.30f, 0.30f, 0.32f, 1f));
            Color c = new Color(0.20f, 0.20f, 0.22f, 1f);
            int nx = Mathf.CeilToInt(r.width / size), ny = Mathf.CeilToInt(r.height / size);
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                    if (((x + y) & 1) == 0)
                    {
                        float w = Mathf.Min(size, r.xMax - (r.x + x * size)), h = Mathf.Min(size, r.yMax - (r.y + y * size));
                        EditorGUI.DrawRect(new Rect(r.x + x * size, r.y + y * size, w, h), c);
                    }
        }

        /// <summary>Desenha a peça como aparece na grade (células escurecidas + ícone), com botão para girar.</summary>
        void DrawInventoryPreview()
        {
            const float cell = 44f;
            Vector2Int maxSize = item.shape.GetSize(0);
            float boxW = Mathf.Max(maxSize.x, maxSize.y) * cell + 16f;
            float boxH = boxW;
            Rect box = GUILayoutUtility.GetRect(1f, Mathf.Min(boxH, 240f), GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(box, new Color(0.08f, 0.08f, 0.09f, 1f));
                float scale = Mathf.Min(1f, (box.height - 12f) / (Mathf.Max(maxSize.x, maxSize.y) * cell));
                float c = cell * scale;
                int rot = ((invRot % 4) + 4) % 4;
                Vector2Int size = item.shape.GetSize(rot);
                Vector2 origin = new Vector2(box.x + (box.width - size.x * c) * 0.5f, box.y + (box.height - size.y * c) * 0.5f);

                Color baseColor = item.icon != null ? Color.Lerp(item.color, Color.black, 0.45f) : item.color;
                Vector2Int[] cells = item.shape.GetCells(rot);
                for (int i = 0; i < cells.Length; i++)
                {
                    Rect cr = new Rect(origin.x + cells[i].x * c, origin.y + cells[i].y * c, c, c);
                    EditorGUI.DrawRect(cr, new Color(0f, 0f, 0f, 0.85f));
                    EditorGUI.DrawRect(new Rect(cr.x + 1f, cr.y + 1f, cr.width - 2f, cr.height - 2f), baseColor);
                }
                if (item.icon != null)
                {
                    Vector2Int s0 = item.shape.GetSize(0);
                    Vector2 mid = new Vector2(origin.x + size.x * c * 0.5f, origin.y + size.y * c * 0.5f);
                    Rect ir = new Rect(mid.x - s0.x * c * 0.5f, mid.y - s0.y * c * 0.5f, s0.x * c, s0.y * c);
                    Matrix4x4 m = GUI.matrix;
                    GUIUtility.RotateAroundPivot(90f * rot, mid);
                    DrawSprite(ir, item.icon);
                    GUI.matrix = m;
                }
                else
                {
                    GUI.Label(box, "sem ícone", EditorStyles.centeredGreyMiniLabel);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("↻ Girar peça", GUILayout.Width(100))) invRot = (invRot + 1) % 4;
                GUILayout.FlexibleSpace();
            }
        }
    }
}
