using System;
using UnityEngine;

namespace HorrorFPS
{
    public enum NivelDeDificuldade { Facil = 0, Normal = 1, Dificil = 2, Pesadelo = 3 }

    /// <summary>
    /// Dificuldade central do jogo: UM lugar para regular o quanto o jogo é duro, em vez de mexer em cada sistema.
    /// O nível fica salvo nas preferências do jogador (vale para todos os saves) e os números vêm do asset opcional
    /// <see cref="DificuldadePerfil"/> (Resources/HorrorFPS/Dificuldade) ou dos valores padrão.
    ///
    /// Quem lê estes números hoje:
    ///   Ruido           -> NoiseSystem.GlobalScale (aplicado aqui mesmo).
    ///   MonstrosExtras  -> StalkerManager.MaxActive (aplicado aqui e quando o StalkerManager nasce).
    ///   DanoRecebido    -> StatsComponent.ApplyDamage (só em corpos de jogador).
    ///   PerdaDeSanidade -> SanityComponent.Add e dreno contínuo.
    ///   Sangramento     -> ReviveDownable ao cair.
    /// Para ligar outro sistema, leia a propriedade onde ele calcula o valor (e escute <see cref="Changed"/> se precisar reagir na hora).
    /// </summary>
    public static class Dificuldade
    {
        const string Chave = "HorrorFPS.Settings.Difficulty";

        static DificuldadePerfil perfil;
        static bool carregado;
        static NivelDeDificuldade nivel = NivelDeDificuldade.Normal;
        static int extrasAplicados;

        /// <summary>O nível mudou (opções) ou os globais foram reaplicados.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            perfil = null;
            carregado = false;
            extrasAplicados = 0;
            nivel = NivelDeDificuldade.Normal;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Iniciar()
        {
            Garantir();
            AplicarGlobais();
        }

        static void Garantir()
        {
            if (carregado) return;
            carregado = true;
            perfil = Resources.Load<DificuldadePerfil>(DificuldadePerfil.ResourcePath);
            if (perfil == null)
            {
                perfil = ScriptableObject.CreateInstance<DificuldadePerfil>();
                perfil.hideFlags = HideFlags.HideAndDontSave;
            }
            int salvo = PlayerPrefs.GetInt(Chave, (int)perfil.nivelInicial);
            nivel = (NivelDeDificuldade)Mathf.Clamp(salvo, 0, 3);
        }

        public static NivelDeDificuldade Nivel
        {
            get { Garantir(); return nivel; }
            set
            {
                Garantir();
                NivelDeDificuldade novo = (NivelDeDificuldade)Mathf.Clamp((int)value, 0, 3);
                if (novo == nivel) return;
                nivel = novo;
                PlayerPrefs.SetInt(Chave, (int)nivel);
                AplicarGlobais();
            }
        }

        /// <summary>Passa para o próximo nível (Fácil, Normal, Difícil, Pesadelo e volta ao Fácil).</summary>
        public static void Proximo()
        {
            Nivel = (NivelDeDificuldade)(((int)Nivel + 1) % 4);
        }

        public static PresetDeDificuldade Atual { get { Garantir(); return perfil.Get(nivel); } }
        public static string Nome { get { return Atual.nome; } }

        public static float Ruido { get { return Atual.ruido; } }
        public static float DanoRecebido { get { return Atual.danoRecebido; } }
        public static float PerdaDeSanidade { get { return Atual.perdaDeSanidade; } }
        public static int MonstrosExtras { get { return Atual.monstrosExtras; } }
        public static float Sangramento { get { return Atual.sangramento; } }

        /// <summary>Reaplica o que é estado global (ruído e limite de monstros) e avisa os ouvintes.</summary>
        public static void AplicarGlobais()
        {
            Garantir();
            NoiseSystem.GlobalScale = Mathf.Max(0.05f, Atual.ruido);
            AplicarMonstros();
            if (Changed != null) Changed();
        }

        /// <summary>
        /// Soma os monstros extras ao StalkerManager.MaxActive atual, desfazendo antes o que já tinha somado (trocar de nível no meio
        /// do jogo não acumula).
        /// </summary>
        static void AplicarMonstros()
        {
            int baseValue = StalkerManager.MaxActive - extrasAplicados;
            int novo = Mathf.Max(1, baseValue + Atual.monstrosExtras);
            extrasAplicados = novo - baseValue;
            StalkerManager.MaxActive = novo;
        }

        /// <summary>O StalkerManager acabou de ler o limite do inspetor: esqueça o que foi somado antes e some de novo.</summary>
        public static void AoCriarStalkerManager()
        {
            Garantir();
            extrasAplicados = 0;
            AplicarMonstros();
        }
    }
}
