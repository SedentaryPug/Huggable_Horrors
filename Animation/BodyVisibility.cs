using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>O que o próprio jogador enxerga do seu corpo (ver <see cref="BodyVisibility.ownerView"/>).</summary>
    public enum OwnerBodyView
    {
        /// <summary>
        /// Braços de primeira pessoa (FirstPersonArms, presos à câmera) e o item na frente da câmera. O corpo inteiro some para o dono,
        /// mas continua projetando sombra. Sem FirstPersonArms instalado, cai em <see cref="FullBodyNoHead"/>.
        /// </summary>
        ArmsOnly = 0,
        /// <summary>O corpo inteiro menos a cabeça (o dono olha para baixo e vê torso, braços e pernas do corpo de verdade).</summary>
        FullBodyNoHead = 1,
        /// <summary>Usa as máscaras <see cref="BodyVisibility.ownerSees"/> e <see cref="BodyVisibility.othersSee"/> como estão.</summary>
        Custom = 2
    }

    /// <summary>
    /// Decide quem enxerga cada região do corpo deste jogador.
    ///  • DONO (qualquer câmera embaixo do jogador): por padrão (<see cref="OwnerBodyView.ArmsOnly"/>) só os braços de primeira pessoa e o
    ///    item na frente da câmera; o corpo inteiro fica só como sombra.
    ///  • OUTROS (as câmeras dos outros jogadores no split-screen, cutscenes, câmera de morte): o corpo inteiro, com o item na mão do
    ///    corpo, e NUNCA os braços de primeira pessoa (região <see cref="BodyRegion.FirstPerson"/>).
    ///  • A Scene View do editor vê tudo (para dar para ajustar os braços com o jogo rodando).
    /// Fica no objeto raiz do jogador; os BodyPart podem estar em qualquer filho.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Huggable Horrors/Animation/Body Visibility")]
    public class BodyVisibility : MonoBehaviour
    {
        /// <summary>Qual visão aplicar aos BodyPart (BodyViewHook escolhe por câmera).</summary>
        internal enum View { Rest, Owner, Others }

        [Tooltip("O que o PRÓPRIO jogador enxerga do seu corpo.\n" +
                 "Arms Only: só os braços de primeira pessoa e o item (o corpo vira só sombra). Sem braços instalados, vale o Full Body No Head.\n" +
                 "Full Body No Head: o corpo inteiro menos a cabeça.\n" +
                 "Custom: usa as duas máscaras abaixo.")]
        public OwnerBodyView ownerView = OwnerBodyView.ArmsOnly;
        [Tooltip("(Custom) Regiões que o PRÓPRIO jogador enxerga na sua câmera.")]
        public BodyRegion ownerSees = BodyRegion.FirstPerson;
        [Tooltip("(Custom) Regiões que as câmeras dos OUTROS jogadores (e cutscenes) enxergam.")]
        public BodyRegion othersSee = BodyRegion.All;
        [Tooltip("As regiões escondidas do dono continuam projetando sombra para ele (no modo Arms Only, a sombra do corpo inteiro).")]
        public bool hiddenKeepShadow = true;
        [Tooltip("Avisa no Console quando há Renderers no corpo sem BodyPart (eles ficam visíveis para o dono).")]
        public bool warnUnmarked = true;

        readonly List<BodyPart> parts = new List<BodyPart>();
        Transform root;
        View current = View.Rest;
        bool warned;
        bool hasArms;
        bool warnedNoArms;

        /// <summary>Regiões que o dono vê agora (resolvido a partir de <see cref="ownerView"/>).</summary>
        public BodyRegion OwnerMask
        {
            get
            {
                switch (EffectiveView)
                {
                    case OwnerBodyView.ArmsOnly: return BodyRegion.FirstPerson;
                    case OwnerBodyView.FullBodyNoHead:
                        return BodyRegion.Torso | BodyRegion.Arms | BodyRegion.Hands | BodyRegion.Legs | BodyRegion.Feet | BodyRegion.Accessory | BodyRegion.FirstPerson;
                    default: return ownerSees;
                }
            }
        }

        /// <summary>Regiões que as outras câmeras veem agora.</summary>
        public BodyRegion OthersMask { get { return ownerView == OwnerBodyView.Custom ? othersSee : BodyRegion.All; } }

        /// <summary>O modo valendo agora: Arms Only sem braços instalados vira Full Body No Head.</summary>
        public OwnerBodyView EffectiveView
        {
            get { return ownerView == OwnerBodyView.ArmsOnly && !hasArms ? OwnerBodyView.FullBodyNoHead : ownerView; }
        }

        void Awake()
        {
            PlayerContext pc = GetComponentInParent<PlayerContext>();
            root = pc != null ? pc.transform : transform;
        }

        void OnEnable()
        {
            Refresh();
            BodyViewHook.Register(this);
        }

        void OnDisable()
        {
            BodyViewHook.Unregister(this);
        }

        /// <summary>Recolhe os BodyPart de novo (chame depois de trocar o modelo, anexar um item ou instalar os braços).</summary>
        public void Refresh()
        {
            parts.Clear();
            GetComponentsInChildren(true, parts);
            hasArms = GetComponentInChildren<FirstPersonArms>(false) != null;      // só braços ativos (os antigos ficam desativados)
            if (ownerView == OwnerBodyView.ArmsOnly && !hasArms && !warnedNoArms && Application.isPlaying)
            {
                warnedNoArms = true;
                Debug.Log("[Anim] Body Visibility em 'Arms Only', mas o jogador não tem braços de primeira pessoa (FirstPersonArms): o dono vê o corpo sem a cabeça. " +
                          "Use Tools > Horror FPS > Animation > Setup Selected Model As First Person Arms.", this);
            }

            View was = current;
            current = View.Rest;
            for (int i = 0; i < parts.Count; i++) parts[i].Apply(PartView.Normal);
            if (was != View.Rest) ApplyView(was);
            if (warnUnmarked && !warned)
            {
                warned = true;
                Renderer[] rs = GetComponentsInChildren<Renderer>(true);
                int unmarked = 0;
                for (int i = 0; i < rs.Length; i++)
                    if (rs[i].GetComponent<BodyPart>() == null && !(rs[i] is ParticleSystemRenderer) && !(rs[i] is TrailRenderer) && !(rs[i] is LineRenderer)
                        && rs[i].GetComponentInParent<Camera>() == null) unmarked++;
                if (unmarked > 0)
                    Debug.Log("[Anim] " + unmarked + " Renderer(s) do jogador sem BodyPart: ficam visíveis também para o dono (ex.: um modelo único com a cabeça junto). Marque-os ou divida o mesh por região.", this);
            }
        }

        /// <summary>A câmera pertence a este jogador?</summary>
        public bool IsOwnerCamera(Camera cam)
        {
            if (cam == null) return false;
            if (root == null) root = transform;
            return cam.transform.IsChildOf(root);
        }

        /// <summary>Aplica a visão pedida a todos os BodyPart. Chamado pelo BodyViewHook antes (Owner/Others) e depois (Rest) de cada câmera.</summary>
        internal void ApplyView(View view)
        {
            if (view == current) return;
            current = view;
            BodyRegion mask = view == View.Owner ? OwnerMask : view == View.Others ? OthersMask : (BodyRegion)~0;
            bool keepShadow = view == View.Owner && hiddenKeepShadow;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPart p = parts[i];
                if (p == null) continue;
                if ((mask & p.region) != 0) p.Apply(PartView.Normal);
                // a sombra que fica é a do corpo: os braços de primeira pessoa (e o item da câmera) nunca projetam sombra
                else p.Apply(keepShadow && (p.region & BodyRegion.FirstPerson) == 0 ? PartView.ShadowOnly : PartView.Hidden);
            }
        }
    }
}
