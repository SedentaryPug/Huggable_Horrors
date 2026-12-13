using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Ajustes PESSOAIS de cada jogador do local multiplayer, guardados por posição (J1..J4) no PlayerPrefs:
    /// multiplicador de sensibilidade, inverter Y (seguir o global, ligado ou desligado) e deslocamento do campo de visão.
    /// Fica por cima das Opções globais: a sensibilidade final é a global x o multiplicador do jogador. Edite em
    /// Opções > Jogo e acessibilidade > Perfil do jogador. Não mexe em nada se ninguém mudar (multiplicador 1, Y global, FOV 0).
    /// </summary>
    public static class PerfilDeJogador
    {
        public const int MaxJogadores = 4;
        public const float SensMin = 0.25f, SensMax = 2f;
        public const float FovMin = -15f, FovMax = 25f;
        const string Prefixo = "HorrorFPS.Settings.Perfil.";

        public enum ModoInverterY { SeguirGlobal = 0, Ligado = 1, Desligado = 2 }

        static string Chave(int jogador, string campo) { return Prefixo + "J" + Mathf.Clamp(jogador, 0, MaxJogadores - 1) + "." + campo; }

        public static float Sensibilidade(int jogador)
        {
            return Mathf.Clamp(PlayerPrefs.GetFloat(Chave(jogador, "Sens"), 1f), SensMin, SensMax);
        }

        public static void SetSensibilidade(int jogador, float valor)
        {
            PlayerPrefs.SetFloat(Chave(jogador, "Sens"), Mathf.Clamp(valor, SensMin, SensMax));
        }

        public static ModoInverterY InverterYModo(int jogador)
        {
            return (ModoInverterY)Mathf.Clamp(PlayerPrefs.GetInt(Chave(jogador, "InvY"), 0), 0, 2);
        }

        public static void SetInverterYModo(int jogador, ModoInverterY modo)
        {
            PlayerPrefs.SetInt(Chave(jogador, "InvY"), (int)modo);
        }

        public static ModoInverterY ProximoModoInverterY(int jogador)
        {
            ModoInverterY atual = InverterYModo(jogador);
            ModoInverterY novo = atual == ModoInverterY.SeguirGlobal ? ModoInverterY.Ligado
                               : (atual == ModoInverterY.Ligado ? ModoInverterY.Desligado : ModoInverterY.SeguirGlobal);
            SetInverterYModo(jogador, novo);
            return novo;
        }

        /// <summary>Valor final de "inverter Y" para este jogador (o global quando ele não escolheu).</summary>
        public static bool InverteY(int jogador)
        {
            ModoInverterY m = InverterYModo(jogador);
            if (m == ModoInverterY.Ligado) return true;
            if (m == ModoInverterY.Desligado) return false;
            return GameSettings.InvertY;
        }

        /// <summary>Graus somados ao campo de visão da câmera deste jogador.</summary>
        public static float FovExtra(int jogador)
        {
            return Mathf.Clamp(PlayerPrefs.GetFloat(Chave(jogador, "Fov"), 0f), FovMin, FovMax);
        }

        public static void SetFovExtra(int jogador, float graus)
        {
            PlayerPrefs.SetFloat(Chave(jogador, "Fov"), Mathf.Clamp(graus, FovMin, FovMax));
        }

        // ------------------------------------------------------------------ campo de visão na imagem
        sealed class FovPorJogador : ICameraModifier
        {
            public void Contribute(Camera cam, ref CameraDelta delta)
            {
                if (cam == null) return;
                for (int i = 0; i < PlayerContext.All.Count; i++)
                {
                    PlayerContext p = PlayerContext.All[i];
                    if (p == null || p.Camera != cam) continue;
                    delta.fov += FovExtra(p.PlayerIndex);
                    return;
                }
            }
        }

        static FovPorJogador fov;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Registrar()
        {
            if (fov == null) fov = new FovPorJogador();
            CameraFx.Register(fov);
        }
    }
}
