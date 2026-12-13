using System.Reflection;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Co-op local: dar o item que está na mão para o colega. Olhe para o outro jogador (até ~2 m) com um item da mochila na mão
    /// e SEGURE o botão de interagir (X / E): o item passa para a mochila dele, com o estado que tinha (munição, bateria, durabilidade).
    /// Um jogador criado sozinho em cada PlayerContext; não precisa estar em cena.
    ///
    ///   - Dá o item da mão DIREITA; se ela estiver vazia, o da esquerda. Pilha: passa 1 unidade por vez.
    ///   - Não dá item carregado (tábua, galão): ele não entra em mochila.
    ///   - Mochila cheia (ou item que ele já tem e não pode repetir): a dica diz o motivo e nada acontece.
    ///   - Não aparece para colega morto ou caído (aí o botão é de reanimar).
    ///   - Segurar (e não tocar) evita dar a arma sem querer quando você só queria recarregar perto do colega.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public class PassarItem : Interactable
    {
        /// <summary>Segundos segurando o botão para dar o item.</summary>
        public const float SegurarSegundos = 0.7f;
        const float DistanciaMaxima = 2.2f;

        PlayerContext dono;

        // ------------------------------------------------------------------ instalação automática
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            PlayerContext.PlayerSpawned -= Instalar;
            PlayerContext.PlayerSpawned += Instalar;
        }

        static void Instalar(PlayerContext p)
        {
            if (p != null && p.GetComponent<PassarItem>() == null) p.gameObject.AddComponent<PassarItem>();
        }

        void Awake()
        {
            dono = GetComponent<PlayerContext>();
            // os campos do Interactable são privados (serializados): o tempo de segurar e o alcance vêm daqui, sem Inspector
            Ajustar("holdDuration", SegurarSegundos);
            Ajustar("maxDistance", DistanciaMaxima);
        }

        void Ajustar(string campo, float valor)
        {
            FieldInfo f = typeof(Interactable).GetField(campo, BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(float)) f.SetValue(this, valor);
        }

        // ------------------------------------------------------------------ escolha do item
        static bool Entregavel(ItemInstance item)
        {
            return item != null && item.data != null && !item.data.IsCarryOnly;
        }

        /// <summary>O item que seria dado por este jogador: mão direita, senão esquerda. Null se não tem nada para dar.</summary>
        static ItemInstance Escolher(PlayerContext quem, out InventoryOwner inv)
        {
            inv = quem != null ? PlayerRef.Find<InventoryOwner>(quem) : null;
            if (inv == null) return null;
            ItemInstance direita = inv.GetHandItem(HandSide.Right);
            if (Entregavel(direita)) return direita;
            ItemInstance esquerda = inv.GetHandItem(HandSide.Left);
            return Entregavel(esquerda) ? esquerda : null;
        }

        string Nome(PlayerContext p) { return "J" + (p.PlayerIndex + 1); }

        bool ColegaDisponivel
        {
            get { return dono != null && !dono.IsDead && !ReviveApi.IsDowned(dono); }
        }

        // ------------------------------------------------------------------ Interactable
        public override bool IsFocusable(PlayerContext viewer)
        {
            if (!base.IsFocusable(viewer) || viewer == null || viewer == dono || viewer.IsDead || !ColegaDisponivel) return false;
            if (ReviveApi.IsDowned(viewer)) return false;
            InventoryOwner inv;
            return Escolher(viewer, out inv) != null && PlayerRef.Find<InventoryOwner>(dono) != null;
        }

        public override string GetLabel(PlayerContext viewer)
        {
            InventoryOwner inv;
            ItemInstance item = Escolher(viewer, out inv);
            string nome = item != null && item.data != null ? item.data.DisplayNameBase : "item";
            return "Dar " + nome + " a " + Nome(dono);
        }

        public override bool CanInteract(PlayerContext viewer)
        {
            return Motivo(viewer) == null;
        }

        public override string GetBlockedReason(PlayerContext viewer)
        {
            return Motivo(viewer);
        }

        /// <summary>Null = pode dar. Senão, o texto do motivo.</summary>
        string Motivo(PlayerContext viewer)
        {
            InventoryOwner giver;
            ItemInstance item = Escolher(viewer, out giver);
            if (item == null) return "Nada para dar";
            InventoryOwner recv = PlayerRef.Find<InventoryOwner>(dono);
            if (recv == null) return "Não pode receber";
            if (recv.BlocksDuplicate(item.data)) return Nome(dono) + " já tem isto";
            if (!recv.CanFitAny(item.data)) return "Mochila de " + Nome(dono) + " cheia";
            return null;
        }

        public override void OnInteractBlocked(PlayerContext viewer)
        {
            string motivo = Motivo(viewer);
            if (motivo != null) Avisar(viewer, motivo);
        }

        public override void Interact(PlayerContext viewer)
        {
            InventoryOwner giver;
            ItemInstance item = Escolher(viewer, out giver);
            InventoryOwner recv = PlayerRef.Find<InventoryOwner>(dono);
            if (item == null || giver == null || recv == null) return;
            string motivo = Motivo(viewer);
            if (motivo != null) { Avisar(viewer, motivo); return; }

            string nome = item.data.DisplayNameBase;
            bool ok = item.stack > 1 ? DarUma(giver, recv, item) : DarInteiro(giver, recv, item);
            if (!ok) { Avisar(viewer, "Não coube"); return; }

            Avisar(viewer, "Você deu " + nome + " a " + Nome(dono));
            Avisar(dono, Nome(viewer) + " deu " + nome + " a você");
        }

        static bool DarUma(InventoryOwner giver, InventoryOwner recv, ItemInstance item)
        {
            ItemInstance parte = item.Clone(1);
            parte.hotkey = -1;
            item.stack -= 1;
            item.NotifyModified();
            if (recv.AddInstance(parte) > 0) return true;
            item.stack += 1;                    // não coube: desfaz
            item.NotifyModified();
            return false;
        }

        static bool DarInteiro(InventoryOwner giver, InventoryOwner recv, ItemInstance item)
        {
            HandSide mao = giver.HandOf(item);
            giver.ConsumeHeld(item);            // sai da mão e da mochila de quem dá, mantendo o mesmo item (com o estado dele)
            item.hotkey = -1;                   // o atalho era da barra de quem deu
            if (recv.AddInstance(item) > 0) return true;
            giver.AddInstance(item);            // não coube: volta para quem deu, na mesma mão
            if (mao != HandSide.None) giver.EquipToHand(item, mao);
            return false;
        }

        static void Avisar(PlayerContext p, string texto)
        {
            HotbarHUD hud = p != null ? PlayerRef.Find<HotbarHUD>(p) : null;
            if (hud != null) hud.Notify(texto);
        }
    }
}
