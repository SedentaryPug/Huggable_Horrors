using System;
using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Algo que pede um ITEM-CHAVE para ser usado (porta, gaveta, fechadura, máquina...). Em vez de usar o item sozinho, a interação
    /// abre o SeletorDeItemChave com os itens-chave do jogador; ele escolhe um e o objeto diz se serve.
    /// Implementado pelo ExigeItemChave (qualquer objeto) e pela Drawer (campo requiredItemId).
    /// </summary>
    public interface IPedeItemChave
    {
        /// <summary>True enquanto o item ainda não foi usado (a interação abre o seletor).</summary>
        bool PrecisaDeItemChave(PlayerContext p);
        /// <summary>O item escolhido serve aqui?</summary>
        bool AceitaItemChave(ItemData item);
        /// <summary>O jogador escolheu um item que serve (o seletor já fechou).</summary>
        void UsarItemChave(PlayerContext p, ItemInstance item);
        /// <summary>O jogador escolheu um item que NÃO serve (o seletor continua aberto).</summary>
        void ItemChaveErrado(PlayerContext p, ItemInstance item);
        /// <summary>Texto da dica de interação enquanto o item não foi usado (ex.: "Usar item").</summary>
        string DicaDoItemChave(PlayerContext p);
        /// <summary>Nome mostrado no alto do seletor (ex.: "Porta do porão"). Vazio = sem subtítulo.</summary>
        string NomeNoSeletor { get; }
    }

    /// <summary>
    /// Ponte entre o PlayerInteractor e o seletor: se o alvo tem um IPedeItemChave pendente, apertar o botão de interagir abre o
    /// seletor em vez de interagir (ou de chacoalhar a porta trancada), e a dica vira "Usar item".
    /// </summary>
    public static class ItemChaveGate
    {
        static readonly System.Collections.Generic.List<MonoBehaviour> buffer = new System.Collections.Generic.List<MonoBehaviour>();

        /// <summary>O pedido pendente do alvo para este jogador (nulo = nenhum).</summary>
        public static IPedeItemChave Pedido(Interactable alvo, PlayerContext p)
        {
            if (alvo == null || p == null) return null;
            alvo.GetComponents(buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                MonoBehaviour mb = buffer[i];
                IPedeItemChave pedido = mb as IPedeItemChave;
                if (pedido != null && mb.isActiveAndEnabled && pedido.PrecisaDeItemChave(p)) { buffer.Clear(); return pedido; }
            }
            buffer.Clear();
            return null;
        }

        /// <summary>Chamado pelo PlayerInteractor quando o botão de interagir é apertado. True = abriu o seletor (não interaja).</summary>
        public static bool Interceptar(Interactable alvo, PlayerContext p)
        {
            IPedeItemChave pedido = Pedido(alvo, p);
            if (pedido == null) return false;
            SeletorDeItemChave.Abrir(p, pedido, alvo);
            return true;
        }

        /// <summary>Chamado pelo PlayerInteractor ao montar a dica: com pedido pendente a dica é "Usar item" e não aparece bloqueada.</summary>
        public static void AjustarDica(Interactable alvo, PlayerContext p, ref PromptData dica)
        {
            if (!dica.visible) return;
            IPedeItemChave pedido = Pedido(alvo, p);
            if (pedido == null) return;
            string texto = pedido.DicaDoItemChave(p);
            if (!string.IsNullOrEmpty(texto)) dica.label = texto;
            dica.blocked = false;
            dica.hintOnly = false;
            dica.holdHint = null;
            dica.progress = -1f;
        }
    }

    /// <summary>
    /// Ponha no MESMO objeto de qualquer Interactable (Door, Shortcut, ContainerInteractable, Lever, UnityEventInteractable...) para
    /// ele pedir um item-chave. A interação abre o seletor com os itens-chave do jogador; com o item certo:
    /// destranca a Door do objeto (opcional), liga uma variável (opcional), consome o item (opcional) e interage na hora (opcional).
    /// Fica usado para todos os jogadores. Com SaveableEntity no objeto, "já usado" entra no save (ou use 'Ligar Variável').
    /// </summary>
    [AddComponentMenu("HorrorFPS/Exige Item-Chave")]
    [DisallowMultipleComponent]
    public class ExigeItemChave : MonoBehaviour, IPedeItemChave, ISaveable
    {
        [Header("Itens que servem")]
        [Tooltip("Ids dos ItemData que servem aqui (qualquer um deles). Ex.: 'chave_porao'.")]
        [SerializeField] string[] itensAceitos = new string[0];
        [Tooltip("O item some do inventário ao ser usado.")]
        [SerializeField] bool consumirItem = true;

        [Header("Ao usar o item certo")]
        [Tooltip("Chama Door.Unlock() na Door deste objeto (se houver).")]
        [SerializeField] bool destrancarPorta = true;
        [Tooltip("Variável do jogo (GameSession) ligada ao usar. Serve para a Door.unlockVariable, Shortcut, baús, objetivos... Vazio = nenhuma.")]
        [SerializeField] string ligarVariavel = "";
        [Tooltip("Depois de usar, interage com o objeto na hora (a porta já abre, a gaveta já abre).")]
        [SerializeField] bool interagirDepois = true;

        [Header("Textos")]
        [Tooltip("Dica de interação enquanto o item não foi usado. {nome} = nome do objeto.")]
        [SerializeField] string textoDaDica = "Usar item";
        [Tooltip("Subtítulo do seletor. Vazio = nome do objeto (Interactable > Object Name) ou nome do GameObject.")]
        [SerializeField] string nomeNoSeletor = "";
        [Tooltip("Mensagem ao usar. {item} = nome do item. Vazio = sem mensagem.")]
        [SerializeField] string textoAoUsar = "Usou: {item}";

        [Header("Eventos")]
        public UnityEvent onItemCerto = new UnityEvent();
        public UnityEvent onItemErrado = new UnityEvent();

        [Serializable] class State { public bool usado; }

        bool usado;

        public bool Usado
        {
            get { return usado || (!string.IsNullOrEmpty(ligarVariavel) && GameSession.GetBool(ligarVariavel)); }
        }

        public string NomeNoSeletor
        {
            get
            {
                if (!string.IsNullOrEmpty(nomeNoSeletor)) return nomeNoSeletor;
                return gameObject.name;
            }
        }

        public bool PrecisaDeItemChave(PlayerContext p)
        {
            if (Usado || itensAceitos == null || itensAceitos.Length == 0) return false;
            if (destrancarPorta)
            {
                Door door = GetComponent<Door>();
                if (door != null && !door.IsLocked) return false;       // a porta já está destrancada (variável, outro jogador, save)
            }
            return true;
        }

        public bool AceitaItemChave(ItemData item)
        {
            if (item == null || itensAceitos == null) return false;
            for (int i = 0; i < itensAceitos.Length; i++)
                if (!string.IsNullOrEmpty(itensAceitos[i]) && string.Equals(itensAceitos[i].Trim(), item.Id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public string DicaDoItemChave(PlayerContext p) { return textoDaDica.Replace("{nome}", NomeNoSeletor); }

        public void UsarItemChave(PlayerContext p, ItemInstance item)
        {
            string nomeDoItem = item != null && item.data != null ? item.GetName(p) : "";
            usado = true;
            if (consumirItem && item != null && item.data != null) PropsBridge.RemoveItem(p, item.data.Id, 1);
            if (!string.IsNullOrEmpty(ligarVariavel)) GameSession.SetBool(ligarVariavel, true);
            if (destrancarPorta)
            {
                Door door = GetComponent<Door>();
                if (door != null) door.Unlock();
            }
            if (!string.IsNullOrEmpty(textoAoUsar)) PropsBridge.Hint(p, textoAoUsar.Replace("{item}", nomeDoItem), 2.5f);
            onItemCerto.Invoke();

            if (!interagirDepois) return;
            Interactable alvo = GetComponent<Interactable>();
            if (alvo != null && alvo.CanInteract(p)) alvo.Interact(p);
        }

        public void ItemChaveErrado(PlayerContext p, ItemInstance item) { onItemErrado.Invoke(); }

        /// <summary>Por código/evento: marca como usado sem item (ex.: o outro lado abriu).</summary>
        public void MarcarComoUsado() { usado = true; }

        // ------------------------------------------------------------ save
        public string SaveKey { get { return "itemchave"; } }

        public string CaptureState() { return JsonUtility.ToJson(new State { usado = usado }); }

        public void RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            State s = JsonUtility.FromJson<State>(json);
            if (s != null) usado = s.usado;
        }
    }
}
