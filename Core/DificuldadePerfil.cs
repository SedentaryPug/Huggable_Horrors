using System;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Os números de um nível de dificuldade. 1 = como o jogo foi desenhado.</summary>
    [Serializable]
    public class PresetDeDificuldade
    {
        public string nome = "Normal";
        [Tooltip("Multiplica o raio de TODO ruído (passos, portas, objetos que caem). Menor = os monstros ouvem menos de longe.")]
        [Range(0.3f, 2f)] public float ruido = 1f;
        [Tooltip("Multiplica o dano que os JOGADORES levam (monstros, quedas, superfícies). Não mexe no dano que os monstros levam.")]
        [Range(0.2f, 3f)] public float danoRecebido = 1f;
        [Tooltip("Multiplica a sanidade que os jogadores PERDEM (sustos, zonas, drenos). Ganhar sanidade não muda.")]
        [Range(0.2f, 3f)] public float perdaDeSanidade = 1f;
        [Tooltip("Soma ao número máximo de perseguidores em cena ao mesmo tempo (nunca fica abaixo de 1).")]
        [Range(-1, 3)] public int monstrosExtras;
        [Tooltip("Multiplica o tempo que um jogador caído aguenta antes de morrer. Maior = mais tempo para ser reanimado.")]
        [Range(0.3f, 3f)] public float sangramento = 1f;

        public PresetDeDificuldade() { }

        public PresetDeDificuldade(string nome, float ruido, float danoRecebido, float perdaDeSanidade, int monstrosExtras, float sangramento)
        {
            this.nome = nome;
            this.ruido = ruido;
            this.danoRecebido = danoRecebido;
            this.perdaDeSanidade = perdaDeSanidade;
            this.monstrosExtras = monstrosExtras;
            this.sangramento = sangramento;
        }
    }

    /// <summary>
    /// Presets da dificuldade central do jogo (Fácil, Normal, Difícil, Pesadelo). É OPCIONAL: sem este asset o jogo usa os valores
    /// padrão do código. Para ajustar os números, crie com Create > Huggable Horrors > Dificuldade (presets) e salve em
    /// Assets/Resources/HorrorFPS/Dificuldade. O jogador escolhe o nível em Opções > Jogo e acessibilidade; o jogo só lê o resultado
    /// pela classe estática <see cref="Dificuldade"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Huggable Horrors/Dificuldade (presets)", fileName = "Dificuldade")]
    public class DificuldadePerfil : ScriptableObject
    {
        public const string ResourcePath = "HorrorFPS/Dificuldade";

        [Tooltip("Nível usado na primeira vez que o jogo abre (depois vale o que o jogador escolheu).")]
        public NivelDeDificuldade nivelInicial = NivelDeDificuldade.Normal;
        public PresetDeDificuldade facil = new PresetDeDificuldade("Fácil", 0.75f, 0.6f, 0.7f, -1, 1.4f);
        public PresetDeDificuldade normal = new PresetDeDificuldade("Normal", 1f, 1f, 1f, 0, 1f);
        public PresetDeDificuldade dificil = new PresetDeDificuldade("Difícil", 1.2f, 1.3f, 1.25f, 1, 0.8f);
        public PresetDeDificuldade pesadelo = new PresetDeDificuldade("Pesadelo", 1.5f, 1.8f, 1.6f, 2, 0.6f);

        public PresetDeDificuldade Get(NivelDeDificuldade nivel)
        {
            PresetDeDificuldade p;
            switch (nivel)
            {
                case NivelDeDificuldade.Facil: p = facil; break;
                case NivelDeDificuldade.Dificil: p = dificil; break;
                case NivelDeDificuldade.Pesadelo: p = pesadelo; break;
                default: p = normal; break;
            }
            return p != null ? p : normal;
        }
    }
}
