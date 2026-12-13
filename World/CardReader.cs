using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Leitor de cartão de acesso (porta, elevador, portão). Interagir com o cartão no inventário libera: destranca as portas da lista,
    /// liga uma variável do jogo (que também destranca portas com 'Unlock Variable' igual) e dispara 'On Granted' (chamar o elevador...).
    /// Sem o cartão: luz vermelha piscando, bipe e 'On Denied'. Com 'Unlock Variable' preenchida o estado entra no save sozinho.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/World/Card Reader")]
    public class CardReader : Interactable
    {
        [Header("Cartão")]
        [Tooltip("Id do item que abre (ex.: o id do 'Cartão de acesso'). Vazio = qualquer um passa.")]
        [SerializeField] string requiredItemId = "";
        [Tooltip("O cartão some do inventário ao usar.")]
        [SerializeField] bool consumeCard;
        [Tooltip("Pode passar de novo depois de liberado (ex.: chamar o elevador de novo). Desligado = libera uma vez só.")]
        [SerializeField] bool reusable;

        [Header("O que libera")]
        [Tooltip("Variável do jogo (GameSession) ligada ao liberar. Ex.: 'porta_laboratorio'. Também guarda o estado no save.")]
        [SerializeField] string unlockVariable = "";
        [SerializeField] Door[] unlockDoors;
        [Tooltip("Além de destrancar, abre as portas da lista.")]
        [SerializeField] bool openDoors;

        [Header("Luz e som")]
        [Tooltip("Lâmpadas (malhas) que mudam de cor. Vazio = nenhuma.")]
        [SerializeField] Renderer[] leds;
        [SerializeField] Color idleColor = new Color(0.55f, 0.08f, 0.05f);
        [SerializeField] Color deniedColor = new Color(1f, 0.1f, 0.05f);
        [SerializeField] Color grantedColor = new Color(0.1f, 1f, 0.25f);
        [SerializeField] AudioClip grantedSound;
        [SerializeField] AudioClip deniedSound;
        [SerializeField] string deniedHint = "Precisa de um cartão de acesso.";

        [Header("Eventos")]
        public UnityEvent onGranted = new UnityEvent();
        public UnityEvent onDenied = new UnityEvent();

        bool granted;
        Coroutine blink;

        public bool IsGranted { get { return granted; } }

        protected override string DefaultVerb { get { return "Passar cartão"; } }

        void Reset() { SetIcon(null, IconKind.Door); }

        void Start()
        {
            if (!string.IsNullOrEmpty(unlockVariable) && PropsBridge.GetBool(unlockVariable)) Grant(null, false);
            else PropsBridge.Glow(leds, idleColor);
        }

        public override bool IsFocusable(PlayerContext player)
        {
            return base.IsFocusable(player) && (reusable || !granted);
        }

        public override void Interact(PlayerContext player)
        {
            if (granted && !reusable) return;
            if (!HasCard(player)) { Deny(player); return; }
            if (consumeCard && !string.IsNullOrEmpty(requiredItemId)) PropsBridge.RemoveItem(player, requiredItemId, 1);
            Grant(player, true);
        }

        bool HasCard(PlayerContext player)
        {
            return string.IsNullOrEmpty(requiredItemId) || PropsBridge.CountItem(player, requiredItemId) > 0;
        }

        void Deny(PlayerContext player)
        {
            Play(deniedSound, ProceduralAudio.DryClick(), 0.8f);
            PropsBridge.Hint(player, deniedHint, 2.5f);
            if (blink != null) StopCoroutine(blink);
            blink = StartCoroutine(Blink(deniedColor, granted ? grantedColor : idleColor));
            onDenied.Invoke();
        }

        /// <summary>Libera por código (UnityEvent, cutscene). 'feedback' = toca som e pisca.</summary>
        public void Grant(PlayerContext player, bool feedback)
        {
            granted = true;
            if (!string.IsNullOrEmpty(unlockVariable)) PropsBridge.SetBool(unlockVariable, true);
            if (unlockDoors != null)
                for (int i = 0; i < unlockDoors.Length; i++)
                {
                    Door d = unlockDoors[i];
                    if (d == null) continue;
                    d.Unlock();
                    if (openDoors && feedback) d.SetOpen(true);
                }
            if (feedback)
            {
                Play(grantedSound, ProceduralAudio.ReloadClack(), 0.7f);
                if (blink != null) StopCoroutine(blink);
                blink = StartCoroutine(Blink(grantedColor, grantedColor));
                onGranted.Invoke();
            }
            else PropsBridge.Glow(leds, grantedColor);
        }

        /// <summary>Para UnityEvent: libera com som e luz.</summary>
        public void Grant() { Grant(null, true); }

        void Play(AudioClip custom, AudioClip fallback, float volume)
        {
            AudioClip clip = custom != null ? custom : fallback;
            if (clip != null) AudioCategoryFilter.PlayClipAtPoint(clip, transform.position, volume, AudioCategory.Effects);
        }

        IEnumerator Blink(Color color, Color end)
        {
            for (int i = 0; i < 3; i++)
            {
                PropsBridge.Glow(leds, color);
                yield return new WaitForSeconds(0.12f);
                PropsBridge.Glow(leds, color * 0.15f);
                yield return new WaitForSeconds(0.1f);
            }
            PropsBridge.Glow(leds, end);
            blink = null;
        }
    }
}
