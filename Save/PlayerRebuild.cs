using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorrorFPS
{
    /// <summary>
    /// Troca os jogadores por objetos novos quando um save é carregado NO MEIO do jogo (pausa ou Game Over).
    /// O save guarda posição, olhar, status, efeitos, sanidade, mochila e reanimação. Todo o resto (tremor de câmera, batimento
    /// acelerado, fôlego, desmaio, travas de controle, velocidade reduzida, cena de morte...) vive nos componentes do jogador:
    /// com um jogador novo nada disso sobra, igual a carregar pelo menu principal. Cada um mantém o índice, a parte da tela e
    /// os dispositivos (split-screen).
    /// </summary>
    public static class PlayerRebuild
    {
        /// <summary>
        /// Recria todos os jogadores. Chame DEPOIS de GameSession.Import (o personagem e a mochila de cada um saem da sessão)
        /// e ANTES de posicioná-los. Devolve quantos foram recriados.
        /// </summary>
        public static int RebuildAll()
        {
            List<PlayerContext> players = new List<PlayerContext>(PlayerContext.All);
            players.Sort(ByIndex); // na ordem dos índices: o jogador 1 volta a ser o primeiro da lista (é quem tem o AudioListener)

            int count = 0;
            for (int i = 0; i < players.Count; i++)
                if (players[i] != null && Rebuild(players[i])) count++;
            return count;
        }

        static int ByIndex(PlayerContext a, PlayerContext b) { return a.PlayerIndex.CompareTo(b.PlayerIndex); }

        static bool Rebuild(PlayerContext old)
        {
            PlayerInput input = PlayerRef.InputOf(old);
            CharacterDefinition character = null;
            GameObject prefab = input != null ? ChoosePrefab(old, input.playerIndex, out character) : null;
            if (prefab == null)
            {
                Debug.LogWarning("[HorrorFPS] Load: não sei recriar o jogador '" + old.name + "' (sem PlayerInput ou sem prefab no " +
                                 "PlayerInputManager). Ele continua com o estado que tinha.", old);
                return false;
            }

            int index = input.playerIndex;
            int split = input.splitScreenIndex;
            string scheme = input.currentControlScheme;
            if (string.IsNullOrEmpty(scheme)) scheme = null;
            InputDevice[] devices = DevicesOf(input);
            GameObject oldObject = input.gameObject;

            // libera os dispositivos e a vaga antes de criar o novo (desativar já solta tudo o que o antigo ligou)
            if (input.user.valid) input.user.UnpairDevices();
            oldObject.SetActive(false);

            PlayerInput created = null;
            PlayerContext fresh = null;
            try
            {
                created = PlayerInput.Instantiate(prefab, index, scheme, split, devices);
                if (created != null) fresh = created.GetComponentInChildren<PlayerContext>(true);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            if (fresh == null)
            {
                // não deu: devolve o jogador antigo, para ninguém ficar sem personagem
                Debug.LogWarning("[HorrorFPS] Load: não consegui recriar o jogador " + (index + 1) + ". Ele continua com o estado que tinha.");
                if (created != null)
                {
                    created.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(created.gameObject);
                }
                oldObject.SetActive(true);
                if (devices.Length > 0)
                {
                    try { input.SwitchCurrentControlScheme(devices); }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
                return false;
            }

            if (character != null) CharacterManager.Tag(fresh, character); // antes do Start: o inventário usa a mochila deste personagem
            if (PlayerModules.AutoInstall) PlayerModules.Install(fresh);
            fresh.AddControlLock(SceneDirector.LockKey);                    // quem destrava é o fim do carregamento
            UnityEngine.Object.Destroy(oldObject);
            return true;
        }

        /// <summary>O personagem que a sessão carregada diz que o jogador é; sem catálogo de personagens, o prefab do PlayerInputManager.</summary>
        static GameObject ChoosePrefab(PlayerContext old, int index, out CharacterDefinition character)
        {
            character = CharacterManager.Enabled ? CharacterManager.GetSelected(index) : CharacterManager.CurrentOf(old);
            if (character != null && IsPlayerPrefab(character.prefab)) return character.prefab;
            character = null;

            PlayerInputManager manager = PlayerInputManager.instance;
            GameObject prefab = manager != null ? manager.playerPrefab : null;
            return IsPlayerPrefab(prefab) ? prefab : null;
        }

        static bool IsPlayerPrefab(GameObject prefab)
        {
            return prefab != null && prefab.GetComponentInChildren<PlayerContext>(true) != null
                   && prefab.GetComponentInChildren<PlayerInput>(true) != null;
        }

        static InputDevice[] DevicesOf(PlayerInput input)
        {
            List<InputDevice> list = new List<InputDevice>();
            foreach (InputDevice device in input.devices) list.Add(device);
            return list.ToArray();
        }
    }
}
