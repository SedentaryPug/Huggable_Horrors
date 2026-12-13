using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Chaves de capacidade publicadas pelas características de sinais e de barricada (quem não as publica usa o padrão).</summary>
    public static class StalkerSignalCap
    {
        public const string Fright = "signal.fright";          // 0..1: força do susto ao avistar alguém (padrão 1)
        public const string Heart = "signal.heart";            // multiplicador do quanto o coração do jogador reage a ele (padrão 1)
        public const string Tension = "signal.tension";        // peso dele no Diretor de Tensão e na música (0 = não conta; padrão 1)
        public const string BarricadeMode = "barricade.mode";  // 0 = quebra a barricada, 1 = não consegue quebrar (padrão 0)
        public const string BarricadePower = "barricade.power";// multiplicador do dano que ele faz na barricada (padrão 1)
        public const string BarricadeNoise = "barricade.noise";// multiplicador do barulho das batidas (0 = silencioso; padrão 1)
    }

    /// <summary>
    /// SINAIS DA PERSEGUIÇÃO: o quanto este monstro AVISA o jogador de que está por perto. Cada monstro pode ser diferente: um que
    /// anuncia tudo (susto forte, coração disparado, música apertando) e outro que caça em silêncio, sem nenhum sinal, e o jogador
    /// só descobre quando já é tarde. Os números são multiplicadores/valores de 0 para cima; o padrão (tudo 1) é o comportamento de antes.
    /// </summary>
    [Serializable]
    [StalkerTraitMenu("Presença/Sinais da perseguição", "O quanto ele avisa que está caçando: susto ao avistar, batimento do jogador e peso na música e no ritmo do Diretor de Tensão. Tudo em 0 = caça sem nenhum sinal.")]
    [StalkerPublishes(StalkerSignalCap.Fright, "Força do susto ao avistar (0..1)")]
    [StalkerPublishes(StalkerSignalCap.Heart, "Multiplicador do batimento do jogador")]
    [StalkerPublishes(StalkerSignalCap.Tension, "Peso no Diretor de Tensão e na música")]
    public class StalkerTraitSinais : StalkerTrait
    {
        [Tooltip("Susto em quem está perto quando ele avista alguém pela primeira vez (0 = nenhum, 1 = o normal).")]
        [Range(0f, 1f)] public float susto = 1f;
        [Tooltip("Quanto o coração do jogador dispara por causa dele (0 = nunca, 1 = o normal, 1,5 = mais que o normal).")]
        [Range(0f, 1.5f)] public float coracao = 1f;
        [Tooltip("Peso dele no Diretor de Tensão e na música de tensão (0 = a caçada dele NÃO conta: sem música apertando, sem fase de Pico, sem Alívio).")]
        [Range(0f, 1.5f)] public float tensao = 1f;

        public override string Summary()
        {
            if (susto <= 0f && coracao <= 0f && tensao <= 0f) return "caça sem sinal nenhum";
            return "susto " + susto.ToString("0.##") + ", coração x" + coracao.ToString("0.##") + ", tensão x" + tensao.ToString("0.##");
        }

        public override void Validate(List<string> report, string who)
        {
            if (susto < 0f || coracao < 0f || tensao < 0f) report.Add(who + ": valores negativos de sinal viram 0.");
            if (tensao <= 0f && coracao > 0f)
                report.Add(who + ": o coração reage mas a música não: o jogador ouve o batimento sem a música acompanhar (pode ser o efeito que você quer).");
        }

        public override void Publish(StalkerCapabilities caps, StalkerProfile profile)
        {
            caps.SetFloat(StalkerSignalCap.Fright, Mathf.Clamp01(susto));
            caps.SetFloat(StalkerSignalCap.Heart, Mathf.Max(0f, coracao));
            caps.SetFloat(StalkerSignalCap.Tension, Mathf.Max(0f, tensao));
        }
    }

    /// <summary>Como um monstro lida com uma barricada.</summary>
    public enum StalkerBarricadeMode
    {
        Quebra = 0,       // ataca e quebra
        NaoQuebra = 1     // não consegue (ou não sabe) quebrar: fica na frente dela, sem bater
    }

    /// <summary>
    /// BARRICADAS: como ESTE monstro reage a uma porta barricada. Um brutamontes quebra em poucos golpes e faz um estrondo; um frágil
    /// leva muito tempo; outro quebra em silêncio (o jogador não ouve a barricada cair); outro nem sabe quebrar. Sem esta característica,
    /// o monstro quebra com a força e o barulho padrão da Barricada.
    /// </summary>
    [Serializable]
    [StalkerTraitMenu("Mundo/Barricadas", "Se ele quebra barricadas, com que força e com que barulho. Cada monstro pode ter um jeito único.")]
    [StalkerPublishes(StalkerSignalCap.BarricadeMode, "0 = quebra, 1 = não quebra")]
    [StalkerPublishes(StalkerSignalCap.BarricadePower, "Multiplicador do dano na barricada")]
    [StalkerPublishes(StalkerSignalCap.BarricadeNoise, "Multiplicador do barulho das batidas")]
    public class StalkerTraitBarricada : StalkerTrait
    {
        public StalkerBarricadeMode modo = StalkerBarricadeMode.Quebra;
        [Tooltip("Multiplicador do dano por segundo (1 = o padrão da Barricada; 3 = quebra em um terço do tempo; 0,3 = demora muito).")]
        [Range(0.05f, 6f)] public float forca = 1f;
        [Tooltip("Multiplicador do barulho de cada batida (0 = quebra em silêncio; 1 = o padrão; 2 = estrondo).")]
        [Range(0f, 3f)] public float barulho = 1f;

        public override string Summary()
        {
            if (modo == StalkerBarricadeMode.NaoQuebra) return "não quebra barricadas";
            return "quebra: força x" + forca.ToString("0.##") + ", barulho x" + barulho.ToString("0.##");
        }

        public override void Validate(List<string> report, string who)
        {
            if (modo == StalkerBarricadeMode.Quebra && forca <= 0f) report.Add(who + ": a força é zero, então ele nunca quebra (use o modo 'Não quebra').");
        }

        public override void Publish(StalkerCapabilities caps, StalkerProfile profile)
        {
            caps.SetFloat(StalkerSignalCap.BarricadeMode, modo == StalkerBarricadeMode.NaoQuebra ? 1f : 0f);
            caps.SetFloat(StalkerSignalCap.BarricadePower, Mathf.Max(0f, forca));
            caps.SetFloat(StalkerSignalCap.BarricadeNoise, Mathf.Max(0f, barulho));
        }
    }
}
