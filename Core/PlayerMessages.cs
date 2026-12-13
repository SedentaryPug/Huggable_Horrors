using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Avisos curtos para um jogador ("Missão concluída", "+15 moedas", "Ana vai se lembrar disso"). Vários avisos ao mesmo tempo
    /// entram numa fila e aparecem um depois do outro, em vez de um apagar o outro. Sai na tela da conversa se o jogador está
    /// num diálogo; senão na mensagem do HUD dele (com o inventário aberto, por cima da janela); sem jogador, no canto da tela
    /// (Toast). Com uma loja aberta a fila espera a tela fechar, para não apagar a mensagem da própria loja.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Core/Player Messages")]
    public class PlayerMessages : MonoBehaviour
    {
        const float Seconds = 2.8f;
        const int MaxQueued = 6;

        class Line
        {
            public PlayerContext player;
            public readonly Queue<string> pending = new Queue<string>();
            public float freeAt;
        }

        static PlayerMessages instance;
        readonly List<Line> lines = new List<Line>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        /// <summary>Mostra (ou põe na fila) um aviso para o jogador. 'player' nulo = aviso no canto da tela.</summary>
        public static void Show(PlayerContext player, string text)
        {
            if (string.IsNullOrEmpty(text) || !Application.isPlaying) return;
            if (instance == null)
            {
                GameObject go = new GameObject("[HorrorFPS] Messages");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<PlayerMessages>();
            }
            instance.Enqueue(player, text);
        }

        /// <summary>O mesmo aviso para todos os jogadores em cena.</summary>
        public static void ShowAll(string text)
        {
            if (PlayerContext.All.Count == 0) { Show(null, text); return; }
            for (int i = 0; i < PlayerContext.All.Count; i++) Show(PlayerContext.All[i], text);
        }

        void Enqueue(PlayerContext player, string text)
        {
            Line line = null;
            for (int i = 0; i < lines.Count; i++)
                if (lines[i].player == player) { line = lines[i]; break; }
            if (line == null)
            {
                line = new Line();
                line.player = player;
                lines.Add(line);
            }
            line.pending.Enqueue(text);
            while (line.pending.Count > MaxQueued) line.pending.Dequeue();
        }

        void LateUpdate()
        {
            float now = Time.unscaledTime;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                Line line = lines[i];
                if (now < line.freeAt) continue;
                if (line.pending.Count == 0) { lines.RemoveAt(i); continue; }
                if (IsHidden(line.player)) continue;
                Deliver(line.player, line.pending.Dequeue());
                line.freeAt = now + Seconds;
            }
        }

        static bool IsHidden(PlayerContext player)
        {
            if (player == null || DialogueManager.SessionOf(player) != null) return false;
            InventoryScreen screen = PlayerRef.Find<InventoryScreen>(player);
            return screen != null && screen.IsOpen && screen.Mode != null;
        }

        static void Deliver(PlayerContext player, string text)
        {
            if (player != null)
            {
                DialogueSession session = DialogueManager.SessionOf(player);
                if (session != null) { session.Notify(text); return; }
                HotbarHUD hud = PlayerRef.Find<HotbarHUD>(player);
                if (hud != null) { hud.Notify(text, Seconds); return; }
            }
            Toast.Show(text, Seconds);
        }
    }
}
