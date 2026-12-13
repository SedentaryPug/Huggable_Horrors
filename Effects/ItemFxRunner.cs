using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Criado sozinho ao entrar em Play: põe o brilho nos itens do chão, mostra efeitos ao usar itens e os anéis de barulho.
    /// Não precisa colocar nada na cena.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Effects/Item Fx Runner")]
    public class ItemFxRunner : MonoBehaviour
    {
        static ItemFxRunner instance;

        readonly Dictionary<WorldItem, ItemGlint> glints = new Dictionary<WorldItem, ItemGlint>();
        readonly List<WorldItem> gone = new List<WorldItem>();
        float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            GameObject go = new GameObject("[HorrorFPS] Item FX");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ItemFxRunner>();
        }

        void OnEnable()
        {
            ItemEvents.Used += OnItemUsed;
            NoiseSystem.Emitted += OnNoise;
        }

        void OnDisable()
        {
            ItemEvents.Used -= OnItemUsed;
            NoiseSystem.Emitted -= OnNoise;
        }

        void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 1f;

            gone.Clear();
            foreach (KeyValuePair<WorldItem, ItemGlint> pair in glints)
                if (pair.Key == null || pair.Value == null) gone.Add(pair.Key);
            for (int i = 0; i < gone.Count; i++) glints.Remove(gone[i]);

            if (!FxSettings.ItemGlint) return;
            WorldItem[] items = HorrorUtil.FindAll<WorldItem>();
            for (int i = 0; i < items.Length; i++)
            {
                WorldItem item = items[i];
                if (item == null || glints.ContainsKey(item) || item.gameObject.layer == 31) continue;      // 31 = inspeção 3D
                // itens que só aparecem conforme a sanidade ficam sem brilho: o brilho entregaria o segredo
                if (item.GetComponentInParent<SanityVisibility>() != null || item.GetComponentInChildren<SanityVisibility>() != null) continue;
                GameObject go = new GameObject("ItemGlint");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, item.gameObject.scene);
                ItemGlint glint = go.AddComponent<ItemGlint>();
                glint.Bind(item);
                glints.Add(item, glint);
            }
        }

        void OnItemUsed(ItemUseContext ctx)
        {
            if (ctx == null || ctx.action == null || ctx.action.effects == null) return;
            PlayerContext player = ctx.Player;
            if (player == null) return;

            bool health = false, mind = false, other = false;
            for (int i = 0; i < ctx.action.effects.Length; i++)
            {
                ItemEffect e = ctx.action.effects[i];
                if (e == null) continue;
                if (e.kind == ItemEffectKind.RestoreStat && e.amount > 0f)
                {
                    if (e.stat == StatType.Health) health = true;
                    else if (e.stat == StatType.Sanity) mind = true;
                    else other = true;
                }
                else if (e.kind == ItemEffectKind.Sanity && e.amount > 0f) mind = true;
                else if (e.kind == ItemEffectKind.HeartRate && e.amount < 0f) mind = true;
                else if (e.kind == ItemEffectKind.StatModifier && e.amount > 0f) other = true;
            }

            Vector3 feet = player.transform.position;
            CharacterController body = player.GetComponent<CharacterController>();
            if (body != null) feet = body.bounds.center - Vector3.up * body.bounds.extents.y;

            if (health) ItemFx.Rise(feet, new Color(0.35f, 1f, 0.45f, 0.9f));       // vida: verde
            if (mind) ItemFx.Rise(feet, new Color(0.45f, 0.7f, 1f, 0.9f));          // mente e calma: azul
            if (other) ItemFx.Rise(feet, new Color(1f, 0.85f, 0.35f, 0.9f));        // outros bônus: amarelo
        }

        void OnNoise(NoiseEvent noise)
        {
            if (!FxSettings.NoiseRings) return;
            Color c;
            switch (noise.kind)
            {
                case NoiseKind.Gunshot:
                case NoiseKind.Explosion: c = new Color(1f, 0.35f, 0.2f, 0.85f); break;
                case NoiseKind.Distraction: c = new Color(1f, 0.85f, 0.25f, 0.85f); break;
                case NoiseKind.Impact:
                case NoiseKind.Item:
                case NoiseKind.Land: c = new Color(0.55f, 0.8f, 1f, 0.7f); break;
                case NoiseKind.Voice:
                case NoiseKind.Gasp:
                case NoiseKind.Custom: c = new Color(0.8f, 0.6f, 1f, 0.7f); break;
                default: return;        // passos, respiração e coração: frequentes demais para virar anel
            }
            NoiseRingFx.Show(noise.position, noise.radius, c);
        }
    }
}
