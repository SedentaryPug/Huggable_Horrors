using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Os números do desempenho em um lugar só. Em tela dividida o mundo é desenhado uma vez por jogador, então os limites
    /// apertam conforme entra gente. Mude os valores aqui (ou por código, antes da partida) para ajustar ao seu PC alvo.
    /// </summary>
    public static class PerfBudget
    {
        /// <summary>Quantas luzes pontuais/spot podem ter sombra ao mesmo tempo, por quantidade de jogadores (1 a 4).</summary>
        public static readonly int[] ShadowLights = { 8, 7, 6, 6 };

        /// <summary>Multiplicador do LOD Bias do projeto por quantidade de jogadores: menor = troca para o LOD simples mais cedo.</summary>
        public static readonly float[] LodBiasScale = { 1f, 0.85f, 0.7f, 0.7f };

        /// <summary>Folga (m) além do alcance da luz: mais longe que isto de todas as câmeras, a luz fica sem sombra.</summary>
        public static float ShadowDistance = 20f;

        static int Index(int players, int length) { return Mathf.Clamp(players - 1, 0, length - 1); }

        public static int ShadowLightsFor(int players) { return ShadowLights[Index(players, ShadowLights.Length)]; }

        public static float LodBiasScaleFor(int players) { return LodBiasScale[Index(players, LodBiasScale.Length)]; }

        /// <summary>
        /// De quantos em quantos quadros um espelho redesenha o reflexo de um jogador: nunca mais vezes que o configurado no
        /// espelho; menos vezes com mais jogadores e quando quem olha está longe.
        /// </summary>
        public static int MirrorInterval(int configured, int players, float distance, float maxDistance)
        {
            int byPlayers = players >= 3 ? 3 : players == 2 ? 2 : 1;
            int interval = Mathf.Max(1, Mathf.Max(configured, byPlayers));
            if (distance > maxDistance * 0.6f) interval++;
            return interval;
        }
    }
}
