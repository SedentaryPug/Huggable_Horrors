using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Liga e desliga os efeitos visuais explicativos. Guardado neste computador (PlayerPrefs). Menu: Tools > Horror FPS > Effects.</summary>
    public static class FxSettings
    {
        const string GlintKey = "HorrorFPS.Fx.ItemGlint";
        const string RingsKey = "HorrorFPS.Fx.NoiseRings";

        static int glint = -1;
        static int rings = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { glint = -1; rings = -1; }

        /// <summary>Brilho nos itens que estão no chão. Ligado por padrão.</summary>
        public static bool ItemGlint
        {
            get { if (glint < 0) glint = PlayerPrefs.GetInt(GlintKey, 1); return glint == 1; }
            set { glint = value ? 1 : 0; PlayerPrefs.SetInt(GlintKey, glint); PlayerPrefs.Save(); }
        }

        /// <summary>Anéis no chão mostrando até onde cada barulho chega. Ligados por padrão no Editor e desligados na build.</summary>
        public static bool NoiseRings
        {
            get { if (rings < 0) rings = PlayerPrefs.GetInt(RingsKey, Application.isEditor ? 1 : 0); return rings == 1; }
            set { rings = value ? 1 : 0; PlayerPrefs.SetInt(RingsKey, rings); PlayerPrefs.Save(); }
        }
    }
}
