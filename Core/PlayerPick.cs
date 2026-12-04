using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Escolhe um jogador quando um evento da cena não diz quem foi (UnityEvent não manda parâmetro): o mais perto de um ponto,
    /// o primeiro, ou o de um índice. Quem está vivo tem preferência.
    /// </summary>
    public static class PlayerPick
    {
        public static PlayerContext First()
        {
            PlayerContext any = null;
            for (int i = 0; i < PlayerContext.All.Count; i++)
            {
                PlayerContext p = PlayerContext.All[i];
                if (p == null) continue;
                if (!p.IsDead && (any == null || any.IsDead || p.PlayerIndex < any.PlayerIndex)) any = p;
                else if (any == null) any = p;
            }
            return any;
        }

        public static PlayerContext ByIndex(int index)
        {
            for (int i = 0; i < PlayerContext.All.Count; i++)
                if (PlayerContext.All[i] != null && PlayerContext.All[i].PlayerIndex == index) return PlayerContext.All[i];
            return null;
        }

        public static PlayerContext Nearest(Vector3 position)
        {
            PlayerContext best = null;
            float bestDistance = float.MaxValue;
            bool bestDead = true;
            for (int i = 0; i < PlayerContext.All.Count; i++)
            {
                PlayerContext p = PlayerContext.All[i];
                if (p == null) continue;
                float d = (p.transform.position - position).sqrMagnitude;
                bool dead = p.IsDead;
                if (best == null || (bestDead && !dead) || (dead == bestDead && d < bestDistance))
                {
                    best = p;
                    bestDistance = d;
                    bestDead = dead;
                }
            }
            return best;
        }
    }
}
