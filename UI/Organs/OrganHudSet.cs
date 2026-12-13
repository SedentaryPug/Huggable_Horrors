using UnityEngine;

namespace HorrorFPS
{
    public enum OrganKind { Heart = 0, Lung = 1, Brain = 2 }

    /// <summary>
    /// Os modelos e o shader da HUD de órgãos. Fica em Resources/HorrorFPS/OrganHudSet.asset (referências em Resources entram na build
    /// sozinhas). O Editor monta e completa este asset sozinho quando os FBX de Assets/_Jogo/Modelos/Orgaos são importados
    /// (OrganHudSetup); dá para trocar os modelos aqui à mão.
    /// </summary>
    public class OrganHudSet : ScriptableObject
    {
        public const string ResourcePath = "HorrorFPS/OrganHudSet";

        [Tooltip("Coracao.fbx: blend shape \"Desenho\".")]
        public GameObject heart;
        [Tooltip("Pulmao.fbx: blend shapes \"Desenho\" e \"Respirar\".")]
        public GameObject lung;
        [Tooltip("Cerebro.fbx: blend shape \"Desenho\".")]
        public GameObject brain;
        [Tooltip("Huggable Horrors/Organ (OrganHud.shader).")]
        public Shader shader;

        [System.Serializable]
        public class Textures
        {
            [Tooltip("<Órgão>_Albedo.png (sRGB).")] public Texture2D albedo;
            [Tooltip("<Órgão>_Normal.png (tipo Normal map).")] public Texture2D normal;
            [Tooltip("<Órgão>_Mask.png: R = região, G = cavidade. Filtro Point, sem sRGB.")] public Texture2D mask;
            public bool IsComplete { get { return albedo != null && normal != null && mask != null; } }
        }

        [Header("Texturas assadas (poucos polígonos + textura)")]
        public Textures heartTextures = new Textures();
        public Textures lungTextures = new Textures();
        public Textures brainTextures = new Textures();

        public Textures TexturesOf(OrganKind kind)
        {
            switch (kind)
            {
                case OrganKind.Heart: return heartTextures;
                case OrganKind.Lung: return lungTextures;
                default: return brainTextures;
            }
        }

        public GameObject ModelOf(OrganKind kind)
        {
            switch (kind)
            {
                case OrganKind.Heart: return heart;
                case OrganKind.Lung: return lung;
                default: return brain;
            }
        }

        public bool IsComplete { get { return heart != null && lung != null && brain != null && shader != null; } }
        public bool HasTextures { get { return heartTextures.IsComplete && lungTextures.IsComplete && brainTextures.IsComplete; } }
    }
}
