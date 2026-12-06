using UnityEditor;

namespace HorrorFPS
{
    /// <summary>Liga e desliga os efeitos explicativos (vale também durante o Play).</summary>
    public static class EffectsMenu
    {
        const string GlintPath = "Tools/Horror FPS/Effects/Brilho nos itens";
        const string RingsPath = "Tools/Horror FPS/Effects/Anéis de barulho";

        [MenuItem(GlintPath)]
        static void ToggleGlint() { FxSettings.ItemGlint = !FxSettings.ItemGlint; }

        [MenuItem(GlintPath, true)]
        static bool CheckGlint() { Menu.SetChecked(GlintPath, FxSettings.ItemGlint); return true; }

        [MenuItem(RingsPath)]
        static void ToggleRings() { FxSettings.NoiseRings = !FxSettings.NoiseRings; }

        [MenuItem(RingsPath, true)]
        static bool CheckRings() { Menu.SetChecked(RingsPath, FxSettings.NoiseRings); return true; }
    }
}
