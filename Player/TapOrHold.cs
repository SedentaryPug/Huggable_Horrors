using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Em que deu um aperto de botão que pode ser um toque ou um "segurar".</summary>
    public enum PressOutcome { Waiting, Tap, Hold, Cancelled }

    /// <summary>
    /// Decide se um aperto foi um TOQUE (soltou antes do tempo) ou um SEGURAR (ficou apertado o tempo todo olhando para o objeto).
    /// Só faz as contas: quem lê o botão e a mira é o PlayerInteractor.
    /// </summary>
    public struct TapOrHold
    {
        /// <summary>A mira pode escorregar do objeto por este tempo (balanço da cabeça, analógico) sem perder o aperto.</summary>
        public const float AimSlack = 0.2f;
        /// <summary>A barra só aparece depois disto, para não piscar num toque.</summary>
        public const float BarDelay = 0.18f;

        float elapsed, away;

        public void Restart() { elapsed = 0f; away = 0f; }

        public PressOutcome Tick(float deltaTime, bool held, bool aimed, float holdSeconds)
        {
            elapsed += deltaTime;
            away = aimed ? 0f : away + deltaTime;
            if (away > AimSlack) return PressOutcome.Cancelled;
            if (!held) return PressOutcome.Tap;                // soltou antes de completar (um quadro lento não transforma toque em segurar)
            return aimed && elapsed >= holdSeconds ? PressOutcome.Hold : PressOutcome.Waiting;
        }

        /// <summary>0..1 para a barra de "segurar"; -1 = sem barra.</summary>
        public float Progress(float holdSeconds)
        {
            if (elapsed <= BarDelay) return -1f;
            return Mathf.Clamp01((elapsed - BarDelay) / Mathf.Max(0.05f, holdSeconds - BarDelay));
        }
    }
}
