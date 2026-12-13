using System;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Propriedades de uma superfície (chão ou parede) que mudam o jeito de andar nela ou de encostar nela.
    ///
    /// CHÃO (vale para quem está EM CIMA, lido por um raio curto para baixo, que também enxerga Triggers):
    /// - Molhado: correr tem chance de fazer escorregar e cair (por passo).
    /// - Escorregadio (gelo, óleo): pouca aderência (o jogador demora para acelerar, frear e virar) e chance de cair correndo,
    ///   andando e ao pousar de um pulo.
    /// - Velocidade: lama, água funda, teia e piche deixam mais lento (multiplicador abaixo de 1).
    ///
    /// CONTATO (chão ou parede: vale para quem pisa, esbarra num collider sólido ou está dentro de um Trigger):
    /// - Dano por segundo (espinhos, cerca elétrica, ácido), empurrão (choque), perda de sanidade (parede de carne, símbolos)
    ///   e barulho ao encostar (grade solta, latas, correntes: denuncia quem esbarra correndo).
    ///
    /// Jogador: o PlayerSurfaceReactor (instalado sozinho em cada jogador) aplica tudo isso.
    /// Inimigos: só são afetados se tiverem o traço StalkerTraitSurfaces, onde se marca o que cada monstro ignora.
    ///
    /// Como usar: ponha no objeto do piso/parede (ou num pai do collider). Para uma poça ou mancha sobre um piso comum, crie uma
    /// caixa BAIXA (até uns 0,3 m) deitada no chão com um Collider marcado como Trigger e este componente
    /// (Tools > Horror FPS > Player > Surfaces). Trocar o 'Preset' preenche os campos; depois ajuste à vontade.
    /// O SOM do passo e o raio de barulho dos passos continuam no NoiseSurface (pode ficar no mesmo objeto).
    /// </summary>
    [AddComponentMenu("Huggable Horrors/World/Surface Properties")]
    [DisallowMultipleComponent]
    public class SurfaceProperties : MonoBehaviour
    {
        public enum Preset
        {
            Custom,
            WetFloor,
            Ice,
            Oil,
            Mud,
            ShallowWater,
            Sticky,
            Spikes,
            Electrified,
            Rattling,
            Flesh
        }

        /// <summary>Categorias de uma superfície. Os inimigos escolhem quais ignorar (StalkerTraitSurfaces).</summary>
        [Flags]
        public enum Trait
        {
            None = 0,
            Wet = 1,
            Slippery = 2,
            Slow = 4,
            Harmful = 8,
            Disturbing = 16,
            Noisy = 32
        }

        [Tooltip("Atalho com valores prontos. Trocar aqui preenche os campos abaixo; depois pode ajustar. 'Custom' não mexe em nada.")]
        [SerializeField] Preset preset = Preset.Custom;
        [SerializeField, HideInInspector] Preset appliedPreset = Preset.Custom;

        [Header("Chão: molhado")]
        [Tooltip("Chão molhado: CORRER tem chance de fazer escorregar e cair. Andar e agachar são seguros.")]
        [SerializeField] bool wet;
        [Tooltip("Chance de cair a cada passo correndo (0,12 = 12% por passo; um passo correndo é ~2 m).")]
        [SerializeField, Range(0f, 1f)] float wetSlipChance = 0.12f;

        [Header("Chão: escorregadio")]
        [Tooltip("Gelo, óleo, sabão: pouca aderência e chance de cair até andando.")]
        [SerializeField] bool slippery;
        [Tooltip("Aderência: 1 = normal; 0,1 = gelo (demora para acelerar, frear e virar).")]
        [SerializeField, Range(0.03f, 1f)] float traction = 0.15f;
        [Tooltip("Chance de cair a cada passo correndo.")]
        [SerializeField, Range(0f, 1f)] float slipChanceRunning = 0.2f;
        [Tooltip("Chance de cair a cada passo andando (agachado nunca cai).")]
        [SerializeField, Range(0f, 1f)] float slipChanceWalking = 0.03f;
        [Tooltip("Chance de cair ao pousar de um pulo ou queda.")]
        [SerializeField, Range(0f, 1f)] float slipChanceLanding = 0.35f;

        [Header("Chão: velocidade")]
        [Tooltip("Multiplica a velocidade de quem anda aqui: 0,6 = lama; 1 = normal.")]
        [SerializeField, Range(0.1f, 1.5f)] float speedMultiplier = 1f;

        [Header("Contato (pisar, esbarrar ou estar dentro do Trigger)")]
        [Tooltip("Dano por segundo enquanto encosta (0 = nenhum). Aplicado em pedaços (ver 'Contact Tick').")]
        [SerializeField, Min(0f)] float damagePerSecond;
        [SerializeField] DamageType damageType = DamageType.Physical;
        [Tooltip("Empurrão ao encostar (m/s; 0 = nenhum). Afasta da superfície, como um choque.")]
        [SerializeField, Min(0f)] float pushForce;
        [Tooltip("Sanidade perdida por segundo enquanto encosta (0 = nenhuma). Só vale para jogadores.")]
        [SerializeField, Min(0f)] float sanityLossPerSecond;
        [Tooltip("Barulho (raio em m, para a IA) ao começar a encostar. Correndo vale inteiro; andando 60%; agachado 25%. 0 = silencioso.")]
        [SerializeField, Min(0f)] float contactNoiseRadius;
        [Tooltip("De quanto em quanto tempo o dano e a sanidade são aplicados (s).")]
        [SerializeField, Range(0.1f, 2f)] float contactTick = 0.5f;

        [Header("Aviso")]
        [Tooltip("Texto mostrado ao jogador a primeira vez que ele pisa ou encosta aqui (vazio = nenhum).")]
        [SerializeField, TextArea(1, 3)] string hintText = "";

        static readonly RaycastHit[] hits = new RaycastHit[12];

        public Preset Kind { get { return preset; } }
        /// <summary>Chão molhado (pode ligar e desligar em jogo: uma poça que seca, um cano que estoura).</summary>
        public bool Wet { get { return wet; } set { wet = value; } }
        public bool Slippery { get { return slippery; } set { slippery = value; } }
        public float WetSlipChance { get { return wetSlipChance; } set { wetSlipChance = Mathf.Clamp01(value); } }
        /// <summary>Aderência efetiva (1 se não é escorregadio).</summary>
        public float Traction { get { return slippery ? traction : 1f; } }
        public float SlipChanceRunning { get { return slippery ? slipChanceRunning : 0f; } }
        public float SlipChanceWalking { get { return slippery ? slipChanceWalking : 0f; } }
        public float SlipChanceLanding { get { return slippery ? slipChanceLanding : 0f; } }
        public float SpeedMultiplier { get { return speedMultiplier; } set { speedMultiplier = Mathf.Clamp(value, 0.1f, 1.5f); } }
        public float DamagePerSecond { get { return damagePerSecond; } set { damagePerSecond = Mathf.Max(0f, value); } }
        public DamageType DamageKind { get { return damageType; } }
        public float PushForce { get { return pushForce; } set { pushForce = Mathf.Max(0f, value); } }
        public float SanityLossPerSecond { get { return sanityLossPerSecond; } set { sanityLossPerSecond = Mathf.Max(0f, value); } }
        public float ContactNoiseRadius { get { return contactNoiseRadius; } set { contactNoiseRadius = Mathf.Max(0f, value); } }
        public float ContactTick { get { return contactTick; } }
        public string HintText { get { return hintText; } }

        /// <summary>Tem algo que só vale ao pisar (molhado, escorregadio, velocidade)?</summary>
        public bool HasFloorEffect { get { return wet || slippery || !Mathf.Approximately(speedMultiplier, 1f); } }
        /// <summary>Tem algo que vale ao encostar (dano, empurrão, sanidade, barulho)?</summary>
        public bool HasContactEffect { get { return damagePerSecond > 0f || pushForce > 0f || sanityLossPerSecond > 0f || contactNoiseRadius > 0f; } }

        /// <summary>As categorias desta superfície agora (a partir dos valores).</summary>
        public Trait Traits
        {
            get
            {
                Trait t = Trait.None;
                if (wet) t |= Trait.Wet;
                if (slippery) t |= Trait.Slippery;
                if (speedMultiplier < 0.99f) t |= Trait.Slow;
                if (damagePerSecond > 0f || pushForce > 0f) t |= Trait.Harmful;
                if (sanityLossPerSecond > 0f) t |= Trait.Disturbing;
                if (contactNoiseRadius > 0f) t |= Trait.Noisy;
                return t;
            }
        }

        /// <summary>Seca a superfície: tira o molhado e o escorregadio (o resto continua).</summary>
        public void Dry()
        {
            wet = false;
            slippery = false;
        }

        // ------------------------------------------------------------------ presets

        void OnValidate()
        {
            if (preset != appliedPreset)
            {
                if (preset != Preset.Custom) ApplyPreset(preset);
                appliedPreset = preset;
            }
        }

        /// <summary>Preenche os campos com os valores prontos de um tipo de superfície.</summary>
        public void ApplyPreset(Preset p)
        {
            preset = p;
            appliedPreset = p;
            if (p == Preset.Custom) return;

            wet = false; wetSlipChance = 0.12f;
            slippery = false; traction = 0.15f; slipChanceRunning = 0.2f; slipChanceWalking = 0.03f; slipChanceLanding = 0.35f;
            speedMultiplier = 1f;
            damagePerSecond = 0f; damageType = DamageType.Physical; pushForce = 0f; sanityLossPerSecond = 0f; contactNoiseRadius = 0f;

            switch (p)
            {
                case Preset.WetFloor:
                    wet = true; wetSlipChance = 0.12f;
                    break;
                case Preset.Ice:
                    slippery = true; traction = 0.12f; slipChanceRunning = 0.18f; slipChanceWalking = 0.03f; slipChanceLanding = 0.35f;
                    break;
                case Preset.Oil:
                    slippery = true; traction = 0.2f; slipChanceRunning = 0.3f; slipChanceWalking = 0.06f; slipChanceLanding = 0.5f;
                    break;
                case Preset.Mud:
                    speedMultiplier = 0.6f;
                    break;
                case Preset.ShallowWater:
                    wet = true; wetSlipChance = 0.06f; speedMultiplier = 0.8f;
                    break;
                case Preset.Sticky:
                    speedMultiplier = 0.45f;
                    break;
                case Preset.Spikes:
                    damagePerSecond = 8f; damageType = DamageType.Physical;
                    break;
                case Preset.Electrified:
                    damagePerSecond = 12f; damageType = DamageType.Generic; pushForce = 5f; contactNoiseRadius = 6f;
                    break;
                case Preset.Rattling:
                    contactNoiseRadius = 9f;
                    break;
                case Preset.Flesh:
                    sanityLossPerSecond = 3f; speedMultiplier = 0.85f;
                    break;
            }
        }

        // ------------------------------------------------------------------ busca

        /// <summary>A SurfaceProperties ativa de um collider (no próprio objeto ou num pai); nula se não há.</summary>
        public static SurfaceProperties Of(Collider c)
        {
            if (c == null) return null;
            SurfaceProperties s = c.GetComponentInParent<SurfaceProperties>();
            return s != null && s.isActiveAndEnabled ? s : null;
        }

        /// <summary>
        /// A superfície mais próxima sob 'feet' (nula se não há). Dispara um raio curto para baixo que também enxerga Triggers,
        /// como o NoiseSurface: vale a mais próxima dos pés. Uma caixa Trigger precisa ser baixa (até uns 0,3 m).
        /// </summary>
        public static SurfaceProperties Under(Vector3 feet, int mask)
        {
            Vector3 origin = feet + Vector3.up * 0.4f;
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 1f, mask, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            SurfaceProperties result = null;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].distance >= best) continue;
                SurfaceProperties s = Of(hits[i].collider);
                if (s == null) continue;
                best = hits[i].distance;
                result = s;
            }
            return result;
        }

        void OnDrawGizmosSelected()
        {
            Collider c = GetComponent<Collider>();
            if (c == null) return;
            Color col = slippery ? new Color(0.5f, 0.85f, 1f, 0.35f)
                : wet ? new Color(0.2f, 0.45f, 1f, 0.35f)
                : (damagePerSecond > 0f || pushForce > 0f) ? new Color(1f, 0.25f, 0.2f, 0.35f)
                : new Color(0.8f, 0.8f, 0.3f, 0.3f);
            Gizmos.color = col;
            Bounds b = c.bounds;
            Gizmos.DrawCube(b.center, b.size);
        }
    }
}
