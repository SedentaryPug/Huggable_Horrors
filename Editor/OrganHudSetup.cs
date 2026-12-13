using System.IO;
using UnityEditor;
using UnityEngine;

namespace HorrorFPS.OrganEditor
{
    /// <summary>
    /// Prepara a HUD de órgãos sem nenhum menu: ao importar os FBX de Assets/_Jogo/Modelos/Orgaos (Coracao, Pulmao, Cerebro) ou o
    /// shader OrganHud, cria/completa sozinho o asset Resources/HorrorFPS/OrganHudSet, que o módulo OrganHud lê em jogo.
    /// Também ajusta a importação desses modelos (blend shapes ligados, sem material, UV1 da máscara preservada).
    /// </summary>
    [InitializeOnLoad]
    public static class OrganHudSetup
    {
        const string ModelFolder = "/Modelos/Orgaos/";
        const string FallbackFolder = "Assets/Huggable_Horrors/Resources/HorrorFPS";
        const string AssetName = "OrganHudSet.asset";

        static OrganHudSetup()
        {
            EditorApplication.delayCall += Ensure;
        }

        internal static bool IsOrganAsset(string path)
        {
            return !string.IsNullOrEmpty(path) && path.Replace('\\', '/').Contains(ModelFolder);
        }

        internal static bool IsOrganModel(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string p = path.Replace('\\', '/');
            return p.Contains(ModelFolder) && p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);
        }

        // ---------------------------------------------------------------- criação do asset
        internal static void RequestEnsure() { EditorApplication.delayCall += Ensure; }

        static void Ensure()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Ensure;
                return;
            }

            GameObject heart = FindModel("Coracao");
            GameObject lung = FindModel("Pulmao");
            GameObject brain = FindModel("Cerebro");
            Shader shader = FindShader();
            if (heart == null && lung == null && brain == null && shader == null) return;
            bool texDirty = false;

            string[] existing = AssetDatabase.FindAssets("t:OrganHudSet");
            OrganHudSet set = null;
            if (existing.Length > 0) set = AssetDatabase.LoadAssetAtPath<OrganHudSet>(AssetDatabase.GUIDToAssetPath(existing[0]));
            bool created = false;
            if (set == null)
            {
                string folder = ResourcesFolder();
                if (!AssetDatabase.IsValidFolder(folder)) EnsureFolders(folder);
                set = ScriptableObject.CreateInstance<OrganHudSet>();
                AssetDatabase.CreateAsset(set, folder + "/" + AssetName);
                created = true;
            }

            bool dirty = created;
            if (set.heart == null && heart != null) { set.heart = heart; dirty = true; }
            if (set.lung == null && lung != null) { set.lung = lung; dirty = true; }
            if (set.brain == null && brain != null) { set.brain = brain; dirty = true; }
            if (set.shader == null && shader != null) { set.shader = shader; dirty = true; }
            texDirty |= FillTextures(set.heartTextures, "Coracao");
            texDirty |= FillTextures(set.lungTextures, "Pulmao");
            texDirty |= FillTextures(set.brainTextures, "Cerebro");
            dirty |= texDirty;

            if (dirty)
            {
                EditorUtility.SetDirty(set);
                AssetDatabase.SaveAssets();
                Debug.Log("[OrganHud] OrganHudSet " + (created ? "criado" : "atualizado") + " em " + AssetDatabase.GetAssetPath(set)
                          + (set.IsComplete ? "." : " (ainda falta algum modelo ou o shader)."));
            }
        }

        static bool FillTextures(OrganHudSet.Textures t, string organ)
        {
            bool changed = false;
            if (t.albedo == null) { t.albedo = FindTexture(organ + "_Albedo"); changed |= t.albedo != null; }
            if (t.normal == null) { t.normal = FindTexture(organ + "_Normal"); changed |= t.normal != null; }
            if (t.mask == null) { t.mask = FindTexture(organ + "_Mask"); changed |= t.mask != null; }
            return changed;
        }

        static Texture2D FindTexture(string name)
        {
            string[] guids = AssetDatabase.FindAssets(name + " t:Texture2D");
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!IsOrganAsset(p)) continue;
                if (!string.Equals(Path.GetFileNameWithoutExtension(p), name, System.StringComparison.OrdinalIgnoreCase)) continue;
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                if (tex != null) return tex;
            }
            return null;
        }

        static string ResourcesFolder()
        {
            // junto dos outros catálogos do jogo, onde quer que a pasta do framework esteja
            string[] guids = AssetDatabase.FindAssets("GameCatalog t:ScriptableObject");
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (p.Contains("/Resources/HorrorFPS/")) return Path.GetDirectoryName(p).Replace('\\', '/');
            }
            return FallbackFolder;
        }

        static void EnsureFolders(string folder)
        {
            string[] parts = folder.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        static GameObject FindModel(string name)
        {
            string[] guids = AssetDatabase.FindAssets(name + " t:Model");
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!IsOrganModel(p)) continue;
                if (!string.Equals(Path.GetFileNameWithoutExtension(p), name, System.StringComparison.OrdinalIgnoreCase)) continue;
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) return go;
            }
            return null;
        }

        static Shader FindShader()
        {
            string[] guids = AssetDatabase.FindAssets("OrganHud t:Shader");
            for (int i = 0; i < guids.Length; i++)
            {
                Shader s = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (s != null && s.name == "Huggable Horrors/Organ") return s;
            }
            return null;
        }

    }

    /// <summary>Quando um FBX de órgão ou o shader é importado, refaz o OrganHudSet.</summary>
    public class OrganHudWatcher : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool touch = false;
            for (int i = 0; i < imported.Length && !touch; i++)
            {
                string p = imported[i].Replace('\\', '/');
                if (OrganHudSetup.IsOrganAsset(p) || p.EndsWith("/OrganHud.shader")) touch = true;
            }
            if (touch) OrganHudSetup.RequestEnsure();
        }
    }

    /// <summary>
    /// Roda depois de qualquer outro postprocessador de modelos (ordem alta): os órgãos têm regras próprias.
    /// UV0 = esférica, UV1 = máscara (região e cavidade), cor de vértice = realista. O material vem do shader, não do FBX.
    /// </summary>
    public class OrganHudModelRules : AssetPostprocessor
    {
        public override int GetPostprocessOrder() { return 100; }

        void OnPreprocessModel()
        {
            if (!OrganHudSetup.IsOrganModel(assetPath)) return;
            ModelImporter m = (ModelImporter)assetImporter;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = false;
            m.importBlendShapes = true;
            m.importBlendShapeNormals = ModelImporterNormals.Calculate;
            m.normalSmoothingAngle = 180f;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk;   // o relevo assado no Blender usa MikkTSpace
            m.generateSecondaryUV = false;          // a UV1 do FBX é a máscara: não pode ser sobrescrita
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.importCameras = false;
            m.importLights = false;
            m.importVisibility = false;
            m.isReadable = false;
            m.optimizeMeshPolygons = false;         // não reordena os vértices (os blend shapes dependem da ordem)
            m.optimizeMeshVertices = false;
        }
    }

    /// <summary>Texturas assadas dos órgãos (Assets/_Jogo/Modelos/Orgaos/**): cada uma tem a importação que o shader espera.</summary>
    public class OrganHudTextureRules : AssetPostprocessor
    {
        public override int GetPostprocessOrder() { return 100; }

        void OnPreprocessTexture()
        {
            if (!OrganHudSetup.IsOrganAsset(assetPath)) return;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            TextureImporter t = (TextureImporter)assetImporter;
            t.textureShape = TextureImporterShape.Texture2D;
            t.wrapMode = TextureWrapMode.Clamp;
            t.maxTextureSize = 1024;
            t.isReadable = false;
            t.alphaSource = TextureImporterAlphaSource.None;
            t.npotScale = TextureImporterNPOTScale.None;
            if (name.EndsWith("_Normal"))
            {
                t.textureType = TextureImporterType.NormalMap;
                t.mipmapEnabled = true;
                t.filterMode = FilterMode.Bilinear;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (name.EndsWith("_Mask"))
            {
                // região e cavidade: nada de filtro, mip ou compressão, senão as cores das regiões se misturam nas bordas
                t.textureType = TextureImporterType.Default;
                t.sRGBTexture = false;
                t.mipmapEnabled = false;
                t.filterMode = FilterMode.Point;
                t.textureCompression = TextureImporterCompression.Uncompressed;
            }
            else if (name.EndsWith("_Albedo"))
            {
                t.textureType = TextureImporterType.Default;
                t.sRGBTexture = true;
                t.mipmapEnabled = true;
                t.filterMode = FilterMode.Bilinear;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
