using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    [Serializable]
    class OwnerSave
    {
        public string[] containerIds;
        public string[] containerStates;
        public string[] equipSlots;
        public string[] equipUids;
        public int twoHand;          // 0 = uma mão, 1 = direita nas duas mãos, 2 = esquerda nas duas mãos (HandSide)
        public ItemSave[] carriedItems;   // itens carregados (sem mochila): o item inteiro vai aqui, com estado
        public string[] carriedSlots;     // a mão de cada um ("mao" / "mao_esq")
    }

    [Serializable]
    class TransferSave
    {
        public ItemSave[] items;
        public string[] equipSlots;
        public string[] equipUids;
        public int twoHand;
        public ItemSave[] carriedItems;
        public string[] carriedSlots;
    }

    /// <summary>
    /// Quem possui inventários: jogador, NPC ou objeto. Reúne todos os ItemContainer do próprio objeto e dos filhos e oferece
    /// a API de alto nível: adicionar/remover, usar, equipar, descartar no cenário e eventos.
    /// Nos jogadores, o inventário inteiro vai para o save sozinho (variáveis da partida).
    /// Em NPC/objeto, coloque SaveableEntity no mesmo objeto (os contêineres e o equipamento se salvam sozinhos).
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Inventory/Inventory Owner")]
    [PlayerModule("Inventário", 0)]
    public class InventoryOwner : MonoBehaviour, ISaveable
    {
        [Tooltip("Nome mostrado nas telas de troca (ex.: 'Baú', 'Cadáver').")]
        [SerializeField] string displayName = "Mochila";
        [Tooltip("De onde o item sai ao ser jogado fora. Vazio = na frente da câmera do jogador (ou do próprio objeto).")]
        [SerializeField] Transform dropAnchor;
        [SerializeField] float dropDistance = 1.1f;

        [Header("Tamanho da mochila")]
        [Tooltip("Colunas da mochila DESTE dono (a grade principal). 0 = usa o tamanho escrito no GridContainer da mochila.")]
        [SerializeField, Min(0)] int bagColumns = 0;
        [Tooltip("Fileiras da mochila DESTE dono. 0 = usa o tamanho escrito no GridContainer da mochila.")]
        [SerializeField, Min(0)] int bagRows = 0;

        bool bagSizeDirty;
        readonly List<ItemContainer> containers = new List<ItemContainer>();
        readonly Dictionary<string, ItemInstance> equipped = new Dictionary<string, ItemInstance>();
        readonly List<ItemInstance> overflowBuffer = new List<ItemInstance>();
        bool sessionSaved;
        bool restoredOnce;
        bool restoring;
        bool equipDirty;

        public event Action<InventoryOwner> Changed;
        public event Action<InventoryOwner> Restored;
        public event Action<ItemInstance> Picked;
        public event Action<ItemInstance> Dropped;
        public event Action<ItemInstance> Equipped;
        public event Action<ItemInstance> Unequipped;
        public event Action<ItemUseContext> Used;
        public event Action<ItemInstance> EquippedActivated;
        public event Action<ItemInstance> InspectRequested;

        public string DisplayName { get { return displayName; } set { displayName = value; } }
        public IReadOnlyList<ItemContainer> Containers { get { return containers; } }
        public bool IsPlayer { get { return PlayerRef.ContextOf(this) != null; } }

        // ------------------------------------------------------------------ ciclo de vida
        void Awake()
        {
            RefreshContainers();
            ApplyBagSize();
            sessionSaved = IsPlayer && GetComponentInParent<SaveableEntity>() == null;
        }

        /// <summary>Mexeu em "Bag Columns" / "Bag Rows" com o jogo rodando: aplica no fim do quadro (jogar itens no chão não pode acontecer dentro do OnValidate).</summary>
        void OnValidate()
        {
            if (Application.isPlaying) bagSizeDirty = true;
        }

        // ------------------------------------------------------------------ tamanho da mochila
        /// <summary>Grade principal (aba Mochila) deste dono, ou nula se ele não tem uma.</summary>
        public GridContainer Bag
        {
            get
            {
                for (int i = 0; i < containers.Count; i++)
                {
                    GridContainer g = containers[i] as GridContainer;
                    if (g != null && !g.ManualOnly && g.Tab == InventoryTab.Bag) return g;
                }
                return null;
            }
        }

        /// <summary>
        /// Muda o tamanho da mochila (colunas x fileiras) e grava nos campos do inspetor. O que não couber mais é realocado e,
        /// se não houver lugar, jogado no chão (itens com atalho na hotbar são os últimos a sair). Devolve false se não há mochila.
        /// </summary>
        public bool SetBagSize(int columns, int rows)
        {
            bagColumns = Mathf.Max(0, columns);
            bagRows = Mathf.Max(0, rows);
            return ApplyBagSize();
        }

        bool ApplyBagSize()
        {
            bagSizeDirty = false;
            GridContainer g = Bag;
            if (g == null) return false;
            if (bagColumns <= 0 && bagRows <= 0) return true;               // sem override: vale o GridContainer
            int c = bagColumns > 0 ? bagColumns : g.Width;
            int r = bagRows > 0 ? bagRows : g.Height;
            g.SetSize(c, r);
            return true;
        }

        void Start()
        {
            if (sessionSaved && !restoredOnce) RestoreFromSession();
        }

        void OnEnable()
        {
            FrameworkBridge.BeforeSave += OnBeforeSave;
            FrameworkBridge.AfterLoad += OnAfterLoad;
        }

        void OnDisable()
        {
            FrameworkBridge.BeforeSave -= OnBeforeSave;
            FrameworkBridge.AfterLoad -= OnAfterLoad;
        }

        void OnDestroy()
        {
            for (int i = 0; i < containers.Count; i++)
                if (containers[i] != null) { containers[i].Changed -= OnContainerChanged; containers[i].Overflowed -= OnOverflow; }
        }

        /// <summary>Procura de novo os contêineres (chame se adicionar um por código).</summary>
        public void RefreshContainers()
        {
            for (int i = 0; i < containers.Count; i++)
                if (containers[i] != null) { containers[i].Changed -= OnContainerChanged; containers[i].Overflowed -= OnOverflow; }
            containers.Clear();
            ItemContainer[] found = GetComponentsInChildren<ItemContainer>(true);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i].Owner != this) continue;       // pertence a outro dono mais perto
                containers.Add(found[i]);
                found[i].Changed += OnContainerChanged;
                found[i].Overflowed += OnOverflow;
            }
        }

        void OnContainerChanged(ItemContainer c)
        {
            equipDirty = true;      // validado no fim do quadro: mover um item entre contêineres remove e re-adiciona
            Action<InventoryOwner> h = Changed; if (h != null) h(this);
        }

        void LateUpdate()
        {
            if (bagSizeDirty) ApplyBagSize();
            if (!equipDirty) return;
            equipDirty = false;
            // equipamento some se o item saiu do inventário
            List<string> gone = null;
            foreach (KeyValuePair<string, ItemInstance> kv in equipped)
            {
                if (kv.Value != null && carried.Contains(kv.Value)) continue;     // item carregado não mora em contêiner nenhum
                if (kv.Value == null || kv.Value.container == null || !containers.Contains(kv.Value.container))
                { if (gone == null) gone = new List<string>(); gone.Add(kv.Key); }
            }
            if (gone != null) for (int i = 0; i < gone.Count; i++) ForceUnequip(gone[i]);
        }

        void OnOverflow(ItemContainer from, ItemInstance item)
        {
            if (restoring) { overflowBuffer.Add(item); return; }   // espera todos os contêineres restaurarem antes de realocar
            RelocateOverflow(item);
        }

        void RelocateOverflow(ItemInstance item)
        {
            AddInstance(item);                          // tenta os outros contêineres
            if (item.container != null || item.stack <= 0) return;
            if (item.data != null && item.data.canDrop) { Drop(item, true); return; }      // não coube em lugar nenhum: vai para o chão
            ListContainer tray = EnsureTray();          // item que não pode ser jogado espera na bandeja, nunca some
            if (tray == null || !tray.TryAdd(item)) Debug.LogWarning("[HorrorFPS] Sem lugar para '" + item + "' e ele não pode ser jogado fora.");
        }

        /// <summary>
        /// Confere o tamanho de cada contêiner (a mochila encolheu, a grade foi editada...). O que não couber mais é realocado e,
        /// se não houver lugar, jogado no chão; itens com atalho na hotbar são os últimos a sair. A tela de inventário chama ao abrir e ao fechar.
        /// </summary>
        public void EnforceSizes()
        {
            for (int i = 0; i < containers.Count; i++)
                if (containers[i] != null) containers[i].Revalidate();
        }

        // ------------------------------------------------------------------ consulta
        public ItemContainer GetContainer(string id)
        {
            for (int i = 0; i < containers.Count; i++) if (containers[i].ContainerId == id) return containers[i];
            return null;
        }

        /// <summary>Este dono tem algum contêiner na aba dada?</summary>
        public bool HasTab(InventoryTab tab) { return FindTabContainer(tab) != null; }

        /// <summary>Primeiro contêiner da aba dada (ou nulo).</summary>
        public ItemContainer FindTabContainer(InventoryTab tab)
        {
            for (int i = 0; i < containers.Count; i++) if (containers[i] != null && !containers[i].ManualOnly && containers[i].Tab == tab) return containers[i];
            return null;
        }

        public GridContainer FirstGrid()
        {
            for (int i = 0; i < containers.Count; i++) { GridContainer g = containers[i] as GridContainer; if (g != null) return g; }
            return null;
        }

        public ListContainer FirstList()
        {
            for (int i = 0; i < containers.Count; i++) { ListContainer l = containers[i] as ListContainer; if (l != null && !l.ManualOnly) return l; }
            return null;
        }

        public int CountOf(string itemId)
        {
            int n = 0;
            for (int i = 0; i < containers.Count; i++) n += containers[i].CountOf(itemId);
            return n;
        }

        public bool Has(string itemId, int count = 1) { return CountOf(itemId) >= count; }

        /// <summary>True se pelo menos 1 unidade do item cabe em algum contêiner (usado para bloquear "Pegar" com mochila cheia).</summary>
        public bool CanFitAny(ItemData data)
        {
            if (data == null) return false;
            if (data.IsCarryOnly) return false;                 // item carregado nunca cabe na mochila: vai para a mão (BeginCarry)
            if (BlocksDuplicate(data)) return false;
            if (data.IsSpecialTab && FindTabContainer(data.ResolvedTab) == null && CanCreateTab()) return true;   // a lista da aba nasce ao guardar
            ItemInstance probe = new ItemInstance(data, 1);
            for (int i = 0; i < containers.Count; i++)
                if (!containers[i].ManualOnly && containers[i].Accepts(data) && containers[i].CanFit(probe)) return true;
            return false;
        }

        /// <summary>True se o item não pode repetir (regra do ItemData) e este dono já tem uma unidade dele.</summary>
        public bool BlocksDuplicate(ItemData data)
        {
            return data != null && !data.AllowsDuplicates && CountOf(data.Id) > 0;
        }

        bool CanCreateTab() { return GetComponentInParent<PlayerContext>() != null; }

        /// <summary>
        /// Lista da aba especial do dono. Só o jogador cria a lista que falta (ilimitada, não ocupa espaço da mochila);
        /// assim chaves, registros e mapas nunca caem na mochila por falta da aba.
        /// </summary>
        ItemContainer EnsureTabContainer(InventoryTab tab)
        {
            ItemContainer c = FindTabContainer(tab);
            if (c != null || tab == InventoryTab.Bag || !CanCreateTab()) return c;

            GameObject go = new GameObject("[" + InventoryTabs.Label(tab) + "]");
            go.transform.SetParent(transform, false);
            ListContainer list = go.AddComponent<ListContainer>();
            list.ContainerId = tab == InventoryTab.Keys ? "keys" : (tab == InventoryTab.Records ? "records" : "maps");
            list.DisplayName = InventoryTabs.Label(tab);
            list.Tab = tab;
            list.Unlimited = true;
            RefreshContainers();
            return list;
        }

        const string TrayId = "tray";
        /// <summary>Prefixo dos contêineres de passagem criados pelas lojas.</summary>
        public const string ShopContainerPrefix = "loja_";

        /// <summary>
        /// Bandeja de remanejo do jogador: lista ilimitada onde o inventário deixa peças soltas enquanto você reorganiza a mochila.
        /// Não entra em coleta automática (ManualOnly) e é esvaziada ao fechar a tela (FlushManualContainers).
        /// </summary>
        public ListContainer EnsureTray()
        {
            for (int i = 0; i < containers.Count; i++)
            {
                ListContainer found = containers[i] as ListContainer;
                if (found != null && found.ManualOnly && found.ContainerId == TrayId) return found;
            }
            return EnsureManualContainer(TrayId, "Bandeja");
        }

        /// <summary>
        /// Lista ilimitada de passagem do jogador (bandeja, mesa de troca, retirada de compra): não entra em coleta automática
        /// e é esvaziada quando a tela fecha ou o jogo salva. Cria na primeira vez.
        /// </summary>
        public ListContainer EnsureManualContainer(string id, string label)
        {
            ListContainer existing = GetContainer(id) as ListContainer;
            if (existing != null) return existing;
            if (!CanCreateTab()) return null;

            GameObject go = new GameObject("[" + label + "]");
            go.transform.SetParent(transform, false);
            ListContainer list = go.AddComponent<ListContainer>();
            list.ContainerId = id;
            list.DisplayName = label;
            list.Tab = InventoryTab.Bag;
            list.Unlimited = true;
            list.ManualOnly = true;
            RefreshContainers();
            return list;
        }

        /// <summary>
        /// Devolve ao inventário o que estiver em contêineres ManualOnly (bandeja): o item vai para a aba/contêiner onde couber;
        /// se não couber em lugar nenhum e puder ser jogado, cai no chão. O que não pode ser jogado continua na bandeja.
        /// Com 'dropInstead' (ao FECHAR o inventário) o que está na bandeja é jogado no chão em vez de voltar para a mochila.
        /// </summary>
        public void FlushManualContainers(bool dropInstead = false)
        {
            for (int i = 0; i < containers.Count; i++)
            {
                ItemContainer c = containers[i];
                if (c == null || !c.ManualOnly || c.Count == 0) continue;
                List<ItemInstance> list = new List<ItemInstance>(c.Items);
                for (int k = 0; k < list.Count; k++)
                {
                    ItemInstance it = list[k];
                    if (it == null || it.data == null || it.container != c) continue;
                    if (dropInstead && it.data.canDrop) { Drop(it, true); continue; }
                    ItemContainer dest = FindAutoDestination(it);
                    if (dest != null && ItemTransfer.Ok(ItemTransfer.Move(it, dest))) continue;
                    if (it.data.canDrop) Drop(it, true);
                }
            }
        }

        ItemContainer FindAutoDestination(ItemInstance it)
        {
            ItemContainer tabC = FindTabContainer(it.data.ResolvedTab);
            if (tabC != null && tabC.Accepts(it.data) && tabC.CanFit(it)) return tabC;
            for (int i = 0; i < containers.Count; i++)
            {
                ItemContainer c = containers[i];
                if (c == null || c.ManualOnly || !c.Accepts(it.data)) continue;
                if (c.CanFit(it)) return c;
            }
            return null;
        }

        /// <summary>True se há um item equipado que bloqueia o arrastar objetos (ItemEquip.blocksGrab): o botão passa a ser do item.</summary>
        public bool BlocksGrab
        {
            get
            {
                if (HandPickBlocksInput) return true;       // o clique está escolhendo a mão: não pode agarrar o objeto que estiver na mira
                foreach (KeyValuePair<string, ItemInstance> kv in equipped)
                {
                    ItemInstance it = kv.Value;
                    if (it == null || it.data == null) continue;
                    if (it.data.equip == null || it.data.equip.blocksGrab || it.data.equip.kind == EquipKind.Flashlight) return true;     // a lanterna usa o botão da mão para ligar
                }
                return false;
            }
        }

        /// <summary>True se há qualquer item equipado (mão ou lanterna).</summary>
        public bool HasAnyEquipped
        {
            get
            {
                foreach (KeyValuePair<string, ItemInstance> kv in equipped)
                    if (kv.Value != null) return true;
                return false;
            }
        }

        public ItemInstance FindFirst(string itemId)
        {
            for (int i = 0; i < containers.Count; i++) { ItemInstance it = containers[i].FindFirst(itemId); if (it != null) return it; }
            return null;
        }

        public ItemInstance FindByUid(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return null;
            for (int i = 0; i < containers.Count; i++) { ItemInstance it = containers[i].FindByUid(uid); if (it != null) return it; }
            return null;
        }

        public void GetAllItems(List<ItemInstance> buffer)
        {
            buffer.Clear();
            for (int i = 0; i < containers.Count; i++)
                for (int j = 0; j < containers[i].Items.Count; j++) buffer.Add(containers[i].Items[j]);
        }

        // ------------------------------------------------------------------ adicionar / remover
        /// <summary>Cria e guarda 'count' unidades do item. Devolve quantas couberam (o resto você decide: jogar fora, avisar...).</summary>
        public int AddItem(ItemData data, int count = 1, string preferContainerId = null)
        {
            if (data == null || count <= 0) return 0;
            ItemInstance inst = new ItemInstance(data, count);
            int added = AddInstance(inst, preferContainerId);
            return added;
        }

        /// <summary>Guarda a instância no primeiro contêiner que a aceitar. Devolve quantas unidades entraram (item.stack = o que sobrou).</summary>
        public int AddInstance(ItemInstance inst, string preferContainerId = null)
        {
            if (inst == null || inst.data == null || inst.stack <= 0) return 0;
            if (inst.data.IsCarryOnly)
            {
                // item carregado não entra em contêiner: quem chamou (diálogo, código) decide o que fazer com ele (ex.: WorldItem.Spawn no chão)
                Debug.LogWarning("[HorrorFPS] '" + inst.data.name + "' é um item carregado (ItemData.carry): não entra no inventário. Use InventoryOwner.CarryToHand ou deixe-o no chão.");
                return 0;
            }
            if (BlocksDuplicate(inst.data)) return 0;               // já tem e não pode repetir: nada entra, a instância fica como está

            // sem repetição, só 1 unidade entra; o excedente volta para a instância no fim
            int extra = 0;
            if (!inst.data.AllowsDuplicates && inst.stack > 1) { extra = inst.stack - 1; inst.stack = 1; }

            int total = inst.stack, added = 0;

            if (inst.data.IsSpecialTab) EnsureTabContainer(inst.data.ResolvedTab);

            ItemContainer preferred = string.IsNullOrEmpty(preferContainerId) ? null : GetContainer(preferContainerId);
            if (preferred != null) added += preferred.AddPartial(inst);

            // ordem: 0) contêiner da aba certa que já tem o mesmo item (completa pilhas) • 1) qualquer contêiner da aba certa
            //        • 2) qualquer outro que aceite (ex.: chave sem lista de Chaves vai para a mochila)
            InventoryTab want = inst.data.ResolvedTab;
            // 'added < total' e não 'inst.stack > 0': quando a instância inteira entra num contêiner ela mesma é o item guardado e
            // continua com stack > 0; o laço então a colocava de novo em outro contêiner (item duplicado na lista e células fantasmas)
            for (int pass = 0; pass < 3 && added < total; pass++)
                for (int i = 0; i < containers.Count && added < total; i++)
                {
                    ItemContainer c = containers[i];
                    if (c == preferred || c.ManualOnly || !c.Accepts(inst.data)) continue;
                    bool right = c.Tab == want;
                    if (pass == 2 && want != InventoryTab.Bag && c.Tab == InventoryTab.Bag && CanCreateTab()) continue;   // chave/registro/mapa do jogador nunca vai para a mochila
                    if (pass == 0 && !(right && c.FindFirst(inst.data.Id) != null)) continue;
                    if (pass == 1 && !right) continue;
                    added += c.AddPartial(inst);
                }

            inst.stack += extra;
            if (added > 0)
            {
                Action<ItemInstance> h = Picked; if (h != null) h(inst);
                ItemEvents.RaisePicked(this, inst);
            }
            return Mathf.Min(added, total);
        }

        /// <summary>Avisa que um item passou a ser deste dono sem entrar por AddItem/AddInstance (ex.: o que um NPC deixa numa troca).</summary>
        public void NotifyAcquired(ItemInstance item)
        {
            if (item == null) return;
            Action<ItemInstance> h = Picked; if (h != null) h(item);
            ItemEvents.RaisePicked(this, item);
        }

        /// <summary>
        /// Guarda um item que já é deste dono (numa bandeja, numa retirada) no melhor lugar: a aba dele ou um contêiner onde caiba.
        /// Falso se não coube: o item fica onde estava. Não dispara os avisos de item pego.
        /// </summary>
        public bool StowItem(ItemInstance item)
        {
            if (item == null || item.data == null || item.data.IsCarryOnly) return false;
            if (item.data.IsSpecialTab) EnsureTabContainer(item.data.ResolvedTab);
            ItemContainer dest = FindAutoDestination(item);
            return dest != null && ItemTransfer.Ok(ItemTransfer.Move(item, dest));
        }

        /// <summary>Tira 'count' unidades (de qualquer contêiner). Devolve quantas saíram.</summary>
        public int RemoveItem(string itemId, int count = 1)
        {
            int removed = 0;
            for (int i = 0; i < containers.Count && removed < count; i++) removed += containers[i].RemoveUnits(itemId, count - removed);
            return removed;
        }

        // ------------------------------------------------------------------ usar
        public struct UseResult
        {
            public bool ok;
            public string message;
        }

        public UseResult UseItem(ItemInstance item, ItemAction action = null)
        {
            UseResult r = new UseResult();
            if (item == null || item.data == null) { r.message = ""; return r; }
            if (action == null)
            {
                // equipável: o atalho/uso rápido só EQUIPA (ou guarda). A ação do item vem depois, com UseEquipped (botão de usar equipado)
                if (item.data.IsEquippable)
                {
                    ToggleEquip(item);
                    r.ok = true;
                    r.message = (IsEquipped(item) ? "Equipado: " : "Guardado: ") + item.GetName(this);
                    return r;
                }
                action = item.data.PrimaryAction;
            }
            if (action == null)
            {
                r.message = "Não dá para usar isto.";
                return r;
            }

            ItemViewContext view = ItemViewContext.For(item, this);
            if (!action.IsAvailable(view)) { r.message = string.IsNullOrEmpty(action.blockedReason) ? "Agora não." : action.blockedReason; return r; }

            ItemUseContext ctx = new ItemUseContext { owner = this, item = item, action = action };
            IItemUseHandler[] handlers = Handlers();
            for (int i = 0; i < handlers.Length; i++)
                if (handlers[i].OnBeforeUse(ctx)) { r.message = ""; return r; }

            if (action.effects != null)
                for (int i = 0; i < action.effects.Length; i++) if (action.effects[i] != null) action.effects[i].Execute(ctx);

            if (action.sound != null)
                AudioCategoryFilter.PlayClipAtPoint(action.sound, transform.position, 1f, AudioCategory.Effects);

            if (action.consume > 0 && item.container != null)
            {
                if (item.stack <= action.consume) item.container.Remove(item);
                else { item.stack -= action.consume; item.NotifyModified(); }
            }
            else if (action.consume > 0 && carried.Contains(item))
            {
                // item carregado: gasta a pilha na mão; acabou, ele some (não há mochila para voltar)
                if (item.stack <= action.consume) ConsumeHeld(item);
                else { item.stack -= action.consume; item.NotifyModified(); }
            }

            Action<ItemUseContext> h = Used; if (h != null) h(ctx);
            ItemEvents.RaiseUsed(ctx);
            r.ok = true;
            return r;
        }

        /// <summary>
        /// Aciona o item EQUIPADO (botão de usar equipado). Com 'slot' nulo escolhe o equipado que tem ação principal (arma, ferramenta);
        /// se nenhum tiver, o primeiro equipado. Executa a ação principal do item, se houver, e SEMPRE avisa EquippedActivated
        /// (é o gancho para lanterna, mira, golpe corpo a corpo...).
        /// </summary>
        public UseResult UseEquipped(string slot = null)
        {
            UseResult r = new UseResult();
            ItemInstance it = null;
            if (slot != null) it = GetEquipped(slot);
            else
                foreach (KeyValuePair<string, ItemInstance> kv in equipped)
                {
                    if (kv.Value == null) continue;
                    if (kv.Value.data.PrimaryAction != null) { it = kv.Value; break; }
                    if (it == null) it = kv.Value;
                }
            if (it == null) { r.message = "Nada equipado."; return r; }

            ItemAction action = it.data.PrimaryAction;
            if (action != null) { r = UseItem(it, action); if (!r.ok) return r; }
            else r.ok = true;

            Action<ItemInstance> h = EquippedActivated; if (h != null) h(it);
            ItemEvents.RaiseEquippedActivated(this, it);
            return r;
        }

        public void SendItemMessage(ItemUseContext ctx, string key)
        {
            IItemUseHandler[] handlers = Handlers();
            for (int i = 0; i < handlers.Length; i++) handlers[i].OnItemMessage(ctx, key);
        }

        IItemUseHandler[] Handlers()
        {
            PlayerContext p = PlayerRef.ContextOf(this);
            Transform root = p != null ? p.transform : transform;
            return root.GetComponentsInChildren<IItemUseHandler>(true);
        }

        // ------------------------------------------------------------------ equipar
        public bool IsEquipped(ItemInstance item)
        {
            if (item == null || item.data == null || !item.data.IsEquippable) return false;
            if (IsHandItem(item)) return HandOf(item) != HandSide.None;
            return GetEquipped(item.data.equipSlot) == item;
        }

        // ---- mãos: o slot "mao" é a mão DIREITA (compatível com saves e itens antigos) e "mao_esq" é a esquerda
        public const string RightHandSlot = "mao";
        public const string LeftHandSlot = "mao_esq";

        HandSide twoHandSide;
        ItemInstance handPickItem;
        float handPickUntil;
        int handPickFrame = -1;

        /// <summary>Disparado quando muda o modo de duas mãos (a troca de item de mão avisa por Equipped/Unequipped).</summary>
        public event Action HandsChanged;

        public static string SlotOf(HandSide side) { return side == HandSide.Left ? LeftHandSlot : RightHandSlot; }

        /// <summary>
        /// True se o item vai nas mãos: é nele que o jogador escolhe esquerda ou direita. Vale o slot "mao" e também a LANTERNA,
        /// mesmo nos itens antigos que ainda têm o slot "lanterna": ela é segurada e ligada como qualquer outro item de mão.
        /// </summary>
        public bool IsHandItem(ItemInstance item)
        {
            if (item == null || item.data == null) return false;
            if (item.data.equipSlot == RightHandSlot) return true;
            if (item.data.IsCarryOnly) return true;             // item carregado só existe na mão
            return item.data.IsEquippable && IsFlashlight(item);
        }

        static bool IsFlashlight(ItemInstance item)
        {
            return item != null && item.data != null && item.data.equip != null && item.data.equip.kind == EquipKind.Flashlight;
        }

        public ItemInstance GetHandItem(HandSide side)
        {
            return side == HandSide.None ? null : GetEquipped(SlotOf(side));
        }

        /// <summary>Em qual mão o item está (None = guardado ou não é item de mão).</summary>
        public HandSide HandOf(ItemInstance item)
        {
            if (!IsHandItem(item)) return HandSide.None;
            if (GetEquipped(RightHandSlot) == item) return HandSide.Right;
            if (GetEquipped(LeftHandSlot) == item) return HandSide.Left;
            return HandSide.None;
        }

        /// <summary>Mão cujo item está sendo segurado com as duas mãos (None = cada mão segura o seu).</summary>
        public HandSide TwoHandSide { get { return twoHandSide; } }

        void RaiseHandsChanged()
        {
            Action h = HandsChanged; if (h != null) h();
            Action<InventoryOwner> c = Changed; if (c != null) c(this);
        }

        /// <summary>Equipa o item na mão escolhida. Se já estava na outra mão, muda de mão; o que estava nessa mão volta para a mochila.</summary>
        public bool EquipToHand(ItemInstance item, HandSide side)
        {
            if (!IsHandItem(item) || side == HandSide.None) return false;
            handPickItem = null; handPickFrame = Time.frameCount;
            HandSide current = HandOf(item);
            if (current == side) return true;
            if (carried.Contains(item) && item.data.carry == CarryMode.TwoHands) return false;     // carregado com as duas mãos não troca de mão

            DropTwoHandCarry();                 // segurando algo carregado com as duas mãos: ele vai para o chão para a mão ficar livre
            twoHandSide = HandSide.None;
            if (current != HandSide.None) { ForceUnequip(SlotOf(current), false); }        // trocando de mão: o item não é largado
            ForceUnequip(SlotOf(side));         // o que estava nessa mão volta para a mochila (ou, se era carregado, para o chão)
            equipped[SlotOf(side)] = item;
            Action<ItemInstance> h = Equipped; if (h != null) h(item);
            ItemEvents.RaiseEquipped(this, item);
            Action<InventoryOwner> c = Changed; if (c != null) c(this);
            return true;
        }

        /// <summary>Tira o item da mão (ou do slot dele), em qualquer mão.</summary>
        public void Unequip(ItemInstance item)
        {
            if (item == null || item.data == null || !item.data.IsEquippable) return;
            HandSide side = HandOf(item);
            if (side != HandSide.None) { ForceUnequip(SlotOf(side)); Action<InventoryOwner> c = Changed; if (c != null) c(this); return; }
            if (GetEquipped(item.data.equipSlot) == item) ForceUnequip(item.data.equipSlot);
        }

        /// <summary>
        /// Segura o item da mão 'side' com as duas mãos (a outra mão guarda o seu); chamar de novo volta para uma mão só.
        /// Devolve o aviso para mostrar ao jogador.
        /// </summary>
        public string ToggleTwoHanded(HandSide side)
        {
            if (side == HandSide.None) return "";
            ItemInstance it = GetHandItem(side);
            if (it == null) return side == HandSide.Left ? "Mão esquerda vazia." : "Mão direita vazia.";
            if (IsFlashlight(it)) return "A lanterna se segura com uma mão só.";
            if (NeedsBothHands(it)) return it.GetName(this) + " precisa das duas mãos.";
            ItemInstance other = GetHandItem(side == HandSide.Left ? HandSide.Right : HandSide.Left);
            if (twoHandSide != side && other != null && carried.Contains(other))
                return "Solte " + other.GetName(this) + " primeiro (Q).";      // item carregado não dá para guardar: a outra mão está ocupada
            if (twoHandSide == side)
            {
                twoHandSide = HandSide.None;
                RaiseHandsChanged();
                return "Uma mão: " + it.GetName(this);
            }
            twoHandSide = side;
            RaiseHandsChanged();
            return "Duas mãos: " + it.GetName(this);
        }

        // ---- escolher a mão ao equipar pelo atalho: o item fica "pendente" até o jogador clicar (esquerdo = mão esquerda, direito = mão direita)
        /// <summary>Item esperando o jogador escolher a mão (some sozinho depois de alguns segundos).</summary>
        public ItemInstance HandPickItem
        {
            get
            {
                if (handPickItem != null && Time.unscaledTime > handPickUntil) { handPickItem = null; carryPickWorld = null; }
                // escolhendo a mão de um item carregado e o objeto sumiu do chão (outro jogador pegou): a escolha acaba
                if (handPickItem != null && handPickItem.data != null && handPickItem.data.IsCarryOnly && !carried.Contains(handPickItem) && carryPickWorld == null)
                    handPickItem = null;
                return handPickItem;
            }
        }

        /// <summary>True enquanto a escolha está aberta e no quadro em que foi resolvida: quem lê esses cliques (ataque, arrastar) deve ignorá-los.</summary>
        public bool HandPickBlocksInput { get { return HandPickItem != null || handPickFrame == Time.frameCount; } }

        public void BeginHandPick(ItemInstance item, float seconds = 5f)
        {
            if (!IsHandItem(item)) return;
            handPickItem = item;
            carryPickWorld = null;
            handPickUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
        }

        public void CancelHandPick()
        {
            if (handPickItem == null) return;
            handPickItem = null;
            carryPickWorld = null;
            handPickFrame = Time.frameCount;
        }

        /// <summary>Equipa o item pendente na mão escolhida. False se não havia nada pendente.</summary>
        public bool ResolveHandPick(HandSide side)
        {
            ItemInstance it = HandPickItem;
            if (it == null) return false;
            if (it.data.IsCarryOnly && !carried.Contains(it))
            {
                WorldItem w = carryPickWorld;
                return CarryToHand(it, side, w);
            }
            return EquipToHand(it, side);
        }

        public ItemInstance GetEquipped(string slot)
        {
            ItemInstance it;
            return slot != null && equipped.TryGetValue(slot, out it) ? it : null;
        }

        public void ToggleEquip(ItemInstance item)
        {
            if (item == null || item.data == null || !item.data.IsEquippable) return;
            if (IsHandItem(item))
            {
                HandSide now = HandOf(item);
                if (now != HandSide.None) { ForceUnequip(SlotOf(now)); Action<InventoryOwner> cc = Changed; if (cc != null) cc(this); return; }
                // sem escolha de mão (código, menu antigo): a direita se estiver livre, senão a esquerda se estiver livre, senão troca a direita
                HandSide pick = GetHandItem(HandSide.Right) == null ? HandSide.Right : (GetHandItem(HandSide.Left) == null ? HandSide.Left : HandSide.Right);
                EquipToHand(item, pick);
                return;
            }
            string slot = item.data.equipSlot;
            if (GetEquipped(slot) == item) { ForceUnequip(slot); return; }
            ForceUnequip(slot);
            equipped[slot] = item;
            Action<ItemInstance> h = Equipped; if (h != null) h(item);
            ItemEvents.RaiseEquipped(this, item);
            Action<InventoryOwner> c = Changed; if (c != null) c(this);
        }

        /// <summary>
        /// Tira o item do slot. Item CARREGADO que sai da mão não tem mochila para onde ir: com 'dropCarried' ele cai no chão na frente
        /// do jogador (é o que acontece ao trocar a mão por outro item ou pegar outro item carregado).
        /// </summary>
        void ForceUnequip(string slot, bool dropCarried = true)
        {
            ItemInstance old;
            if (!equipped.TryGetValue(slot, out old)) return;
            equipped.Remove(slot);
            bool resetTwo = twoHandSide != HandSide.None && slot == SlotOf(twoHandSide);
            if (resetTwo) twoHandSide = HandSide.None;
            bool loose = old != null && dropCarried && carried.Remove(old);
            if (old != null)
            {
                if (loose) DroppingItem = old;          // quem ouve Unequipped (EquipmentController) sabe que ele vai para o chão, não para a mochila
                try
                {
                    Action<ItemInstance> h = Unequipped; if (h != null) h(old);
                    ItemEvents.RaiseUnequipped(this, old);
                }
                finally { if (loose) DroppingItem = null; }
            }
            if (resetTwo) { Action hc = HandsChanged; if (hc != null) hc(); }
            if (loose) DropLoose(old);
        }

        // ------------------------------------------------------------------ itens carregados (temporários: sem mochila, direto na mão)
        readonly HashSet<ItemInstance> carried = new HashSet<ItemInstance>();
        WorldItem carryPickWorld;           // o objeto no chão cujo item espera o jogador escolher a mão

        /// <summary>True se o item está sendo carregado na mão sem estar no inventário (ItemData.carry).</summary>
        public bool IsCarried(ItemInstance item) { return item != null && carried.Contains(item); }

        /// <summary>True se o item é carregado e ocupa as duas mãos.</summary>
        public bool NeedsBothHands(ItemInstance item)
        {
            return item != null && item.data != null && item.data.carry == CarryMode.TwoHands && carried.Contains(item);
        }

        /// <summary>Itens carregados agora (nas mãos).</summary>
        public void GetCarried(List<ItemInstance> buffer)
        {
            buffer.Clear();
            foreach (ItemInstance it in carried) buffer.Add(it);
        }

        /// <summary>O jogador pode pegar um item carregado agora? (vivo; o resto se resolve largando o que estiver na mão)</summary>
        public bool CanCarry(ItemData data)
        {
            if (data == null || !data.IsCarryOnly) return false;
            PlayerContext p = PlayerRef.ContextOf(this);
            return p == null || !p.IsDead;
        }

        /// <summary>
        /// Começa a pegar um item carregado do chão ('world' é o objeto dele). Duas mãos: vai direto para as mãos. Uma mão: o jogador
        /// escolhe a mão com o clique (esquerdo = mão esquerda, direito = mão direita; LT / RT), como no atalho de equipar; o objeto só sai
        /// do chão depois da escolha. Devolve true se já foi para as mãos; false se está esperando a escolha (ou não deu).
        /// </summary>
        public bool BeginCarry(ItemInstance item, WorldItem world, float seconds = 5f)
        {
            if (item == null || item.data == null || !item.data.IsCarryOnly || !CanCarry(item.data)) return false;
            if (item.data.carry == CarryMode.TwoHands) return CarryToHand(item, HandSide.Right, world);
            handPickItem = item;
            carryPickWorld = world;
            handPickUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
            return false;
        }

        /// <summary>
        /// Põe o item carregado na mão 'side' (com as duas mãos, se o item pede). O que estava nessa mão volta para a mochila (item normal)
        /// ou cai no chão (outro item carregado). 'world' (opcional) é o objeto do chão, removido quando o item chega à mão.
        /// </summary>
        public bool CarryToHand(ItemInstance item, HandSide side, WorldItem world = null)
        {
            if (item == null || item.data == null || !item.data.IsCarryOnly || side == HandSide.None) return false;
            if (world != null && world.Instance != item) return false;
            handPickItem = null; carryPickWorld = null; handPickFrame = Time.frameCount;
            bool two = item.data.carry == CarryMode.TwoHands;
            HandSide otherSide = side == HandSide.Left ? HandSide.Right : HandSide.Left;

            DropTwoHandCarry();                                 // um carregado de duas mãos sai antes de qualquer outro
            ForceUnequip(SlotOf(side));                         // a mão escolhida fica livre
            if (two)
            {
                ItemInstance other = GetHandItem(otherSide);
                if (other != null && carried.Contains(other)) ForceUnequip(SlotOf(otherSide));     // outro carregado não pode ficar "guardado": vai para o chão
            }
            twoHandSide = HandSide.None;

            EquipState.Ensure(item);
            item.hotkey = -1;
            carried.Add(item);
            equipped[SlotOf(side)] = item;
            if (two) twoHandSide = side;
            if (world != null) world.CompleteCarry();          // sai do chão (e do save do nível)

            Action<ItemInstance> h = Equipped; if (h != null) h(item);
            ItemEvents.RaiseEquipped(this, item);
            RaiseHandsChanged();
            return true;
        }

        /// <summary>Se uma das mãos segura um item carregado com as duas mãos, larga-o no chão.</summary>
        void DropTwoHandCarry()
        {
            ItemInstance r = GetHandItem(HandSide.Right), l = GetHandItem(HandSide.Left);
            if (NeedsBothHands(r)) ForceUnequip(RightHandSlot);
            if (NeedsBothHands(l)) ForceUnequip(LeftHandSlot);
        }

        /// <summary>
        /// O item acabou (quebrou, foi jogado, foi gasto): sai da mão e some de vez. Item da mochila sai do contêiner; item carregado só some
        /// (não vai para o chão). Use isto em vez de Unequip + Remove, que com um item carregado o jogaria no chão.
        /// </summary>
        public void ConsumeHeld(ItemInstance item)
        {
            if (item == null || item.data == null) return;
            carried.Remove(item);
            HandSide side = HandOf(item);
            if (side != HandSide.None) ForceUnequip(SlotOf(side), false);
            else if (item.data.IsEquippable && GetEquipped(item.data.equipSlot) == item) ForceUnequip(item.data.equipSlot, false);
            if (item.container != null) item.container.Remove(item);
            Action<InventoryOwner> c = Changed; if (c != null) c(this);
        }

        /// <summary>Joga no chão um item que já saiu da mão e não tem contêiner (item carregado). Nunca o devolve à mochila.</summary>
        WorldItem DropLoose(ItemInstance item)
        {
            if (item == null || item.data == null) return null;
            item.hotkey = -1;
            WorldItem w = null;
            DroppingItem = item;
            try
            {
                Vector3 origin, dir; Transform ownRoot;
                ComputeDropOrigin(out origin, out dir, out ownRoot);
                w = WorldItem.SpawnDropped(item, origin, dir, dropDistance, ownRoot);
                if (w == null) w = WorldItem.Spawn(item, ownRoot.position + Vector3.up * 0.5f, Quaternion.identity, Vector3.zero);     // último caso: no pé do jogador
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { DroppingItem = null; }

            if (w == null) { Debug.LogWarning("[HorrorFPS] Não consegui pôr '" + item + "' no chão: o item carregado se perdeu."); return null; }
            try
            {
                Action<ItemInstance> h = Dropped; if (h != null) h(item);
                ItemEvents.RaiseDropped(this, item);
            }
            catch (Exception e) { Debug.LogException(e); }
            Action<InventoryOwner> c = Changed; if (c != null) c(this);
            return w;
        }

        // ------------------------------------------------------------------ inspecionar
        public void RequestInspect(ItemInstance item)
        {
            if (item == null || item.data == null || !item.data.canInspect) return;
            Action<ItemInstance> h = InspectRequested; if (h != null) h(item);
        }

        // ------------------------------------------------------------------ descartar no cenário
        /// <summary>
        /// O item que está sendo jogado fora agora (só durante Drop). Quem reage a Unequipped (EquipmentController) usa isto para saber que o item
        /// NÃO vai para a mochila e, portanto, deve manter o estado (lanterna acesa, munição, bateria, durabilidade).
        /// </summary>
        public ItemInstance DroppingItem { get; private set; }

        /// <summary>
        /// Joga o item (ou 'amount' unidades; 0 = tudo) no cenário. Fica no chão, interagível, e entra no save.
        /// O estado do item vai junto (flags e contadores: lanterna acesa, munição no carregador, bateria, durabilidade): a mesma
        /// instância vira o item do chão e volta inteira para quem a pegar.
        /// </summary>
        public WorldItem Drop(ItemInstance item, bool wholeStack = true, int amount = 0)
        {
            if (item == null || item.data == null) return null;
            if (carried.Contains(item))
            {
                // item carregado: sai da mão e vai inteiro para o chão (sempre pode, mesmo com 'canDrop' desligado: não há mochila para voltar)
                HandSide side = HandOf(item);
                carried.Remove(item);
                DroppingItem = item;
                try { if (side != HandSide.None) ForceUnequip(SlotOf(side), false); }
                finally { DroppingItem = null; }
                return DropLoose(item);
            }
            if (!item.data.canDrop) return null;
            DroppingItem = item;
            try { return DropCore(item, wholeStack, amount); }
            finally { DroppingItem = null; }
        }

        WorldItem DropCore(ItemInstance item, bool wholeStack, int amount)
        {

            ItemInstance toDrop = item;
            int units = wholeStack || amount <= 0 || amount >= item.stack ? item.stack : amount;
            if (units < item.stack)
            {
                toDrop = item.Clone(units);
                item.stack -= units;
                item.NotifyModified();
            }
            else if (item.container != null)
            {
                Unequip(item);
                item.container.Remove(item);
            }
            toDrop.hotkey = -1;

            WorldItem w = null;
            try
            {
                Vector3 origin, dir; Transform ownRoot;
                ComputeDropOrigin(out origin, out dir, out ownRoot);
                w = WorldItem.SpawnDropped(toDrop, origin, dir, dropDistance, ownRoot);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            if (w == null)
            {
                // não conseguiu criar o objeto no cenário: o item volta para a mochila em vez de sumir
                if (toDrop != item) { item.stack += units; item.NotifyModified(); }
                else if (item.container == null) AddInstance(item);
                return null;
            }

            try
            {
                Action<ItemInstance> h = Dropped; if (h != null) h(toDrop);
                ItemEvents.RaiseDropped(this, toDrop);
            }
            catch (Exception e) { Debug.LogException(e); }      // erro num ouvinte não desfaz o descarte nem trava o inventário
            return w;
        }

        /// <summary>De onde e para onde o item é jogado: dos olhos do jogador, para onde ele olha (sem enterrar no chão ao olhar para baixo).</summary>
        void ComputeDropOrigin(out Vector3 origin, out Vector3 dir, out Transform ownRoot)
        {
            Transform t = dropAnchor;
            Camera cam = IsPlayer ? PlayerRef.CameraOf(this) : null;
            Vector3 forward;
            if (t != null) { origin = t.position; forward = t.forward; }
            else if (cam != null) { origin = cam.transform.position; forward = cam.transform.forward; }
            else { origin = transform.position + Vector3.up * 0.8f; forward = transform.forward; }

            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude < 0.0001f) flat = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (flat.sqrMagnitude < 0.0001f) flat = Vector3.forward;
            flat.Normalize();
            dir = (flat + Vector3.up * Mathf.Clamp(forward.y, -0.4f, 0.6f)).normalized;

            PlayerContext ctx = PlayerRef.ContextOf(this);
            ownRoot = ctx != null ? ctx.transform : transform;
        }

        // ------------------------------------------------------------------ save
        // Equipamento (ISaveable: usado quando há SaveableEntity no mesmo objeto)
        public string SaveKey { get { return "inventory_owner"; } }

        public string CaptureState()
        {
            OwnerSave s = new OwnerSave();
            List<string> slots = new List<string>(), uids = new List<string>();
            List<ItemSave> carriedSaves = new List<ItemSave>();
            List<string> carriedSlotList = new List<string>();
            foreach (KeyValuePair<string, ItemInstance> kv in equipped)
            {
                if (kv.Value == null) continue;
                if (carried.Contains(kv.Value))
                {
                    // item carregado não está em contêiner nenhum: vai inteiro (com estado) para o save
                    ItemSave cs = kv.Value.ToSave();
                    if (string.IsNullOrEmpty(cs.id) && kv.Value.data != null) cs.id = kv.Value.data.Id;
                    carriedSaves.Add(cs);
                    carriedSlotList.Add(kv.Key);
                    continue;
                }
                slots.Add(kv.Key); uids.Add(kv.Value.uid);
            }
            s.equipSlots = slots.ToArray(); s.equipUids = uids.ToArray();
            s.carriedItems = carriedSaves.ToArray(); s.carriedSlots = carriedSlotList.ToArray();
            s.twoHand = (int)twoHandSide;
            return JsonUtility.ToJson(s);
        }

        public void RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            OwnerSave s = JsonUtility.FromJson<OwnerSave>(json);
            ApplyEquipment(s);
        }

        void ApplyEquipment(OwnerSave s)
        {
            if (s == null) return;
            carried.Clear();                    // o que estava sendo carregado é substituído pelo save (não vai para o chão)
            List<string> keys = new List<string>(equipped.Keys);
            for (int i = 0; i < keys.Count; i++) ForceUnequip(keys[i], false);
            RestoreCarried(s.carriedItems, s.carriedSlots);
            if (s.equipSlots == null || s.equipUids == null) { RestoreTwoHand(s.twoHand); return; }
            for (int i = 0; i < s.equipSlots.Length && i < s.equipUids.Length; i++)
            {
                ItemInstance it = FindByUid(s.equipUids[i]);
                if (it == null || !it.data.IsEquippable) continue;
                string slot = s.equipSlots[i];
                if (IsHandItem(it) && slot != RightHandSlot && slot != LeftHandSlot)
                {
                    // save antigo: a lanterna ficava no slot "lanterna", à parte das mãos. Agora ela ocupa uma mão (a direita, senão a esquerda).
                    if (!equipped.ContainsKey(RightHandSlot)) slot = RightHandSlot;
                    else if (!equipped.ContainsKey(LeftHandSlot)) slot = LeftHandSlot;
                    else continue;
                }
                if (equipped.ContainsKey(slot)) continue;      // a mão já tem um item carregado (save inconsistente)
                equipped[slot] = it;
                Action<ItemInstance> h = Equipped; if (h != null) h(it);
                ItemEvents.RaiseEquipped(this, it);
            }
            RestoreTwoHand(s.twoHand);
        }

        void RestoreTwoHand(int saved)
        {
            HandSide two = (HandSide)Mathf.Clamp(saved, 0, 2);
            if (two != HandSide.None && GetHandItem(two) != null) { twoHandSide = two; RaiseHandsChanged(); }
        }

        /// <summary>Recria os itens carregados do save, cada um na mão em que estava.</summary>
        void RestoreCarried(ItemSave[] items, string[] slots)
        {
            if (items == null || slots == null) return;
            for (int i = 0; i < items.Length && i < slots.Length; i++)
            {
                string slot = slots[i];
                if (slot != RightHandSlot && slot != LeftHandSlot) continue;
                ItemInstance it = ItemInstance.FromSave(items[i]);
                if (it == null || it.data == null || equipped.ContainsKey(slot)) continue;
                if (!it.data.IsCarryOnly)
                {
                    // o item deixou de ser "carregado" desde o save: tenta a mochila; sem lugar, volta para a mão como carregado mesmo
                    AddInstance(it);
                    if (it.container != null) continue;
                }
                carried.Add(it);
                equipped[slot] = it;
                Action<ItemInstance> h = Equipped; if (h != null) h(it);
                ItemEvents.RaiseEquipped(this, it);
            }
        }

        /// <summary>
        /// Chave da mochila nas variáveis da partida. Se o jogador é um personagem com mochila própria (CharacterIdentity),
        /// a chave inclui o id do personagem: cada personagem lembra o que carregava.
        /// </summary>
        string SessionKey
        {
            get
            {
                string key = "inv_player_" + PlayerRef.IndexOf(this);
                CharacterIdentity who = GetComponentInParent<CharacterIdentity>();
                if (who != null && who.SeparateInventory && !string.IsNullOrEmpty(who.CharacterId)) key += "_" + who.CharacterId;
                return key;
            }
        }

        /// <summary>Grava agora a mochila nas variáveis da partida (usado antes de trocar de personagem).</summary>
        public void SaveToSession() { OnBeforeSave(); }

        // ------------------------------------------------------------------ troca de personagem (mochila acompanha o jogador)
        /// <summary>Foto de todos os itens (com estado) e do equipamento, para outro InventoryOwner receber com ImportTransfer.</summary>
        public string ExportTransfer()
        {
            TransferSave t = new TransferSave();
            List<ItemInstance> all = new List<ItemInstance>();
            GetAllItems(all);
            t.items = new ItemSave[all.Count];
            for (int i = 0; i < all.Count; i++) t.items[i] = all[i].ToSave();
            OwnerSave eq = JsonUtility.FromJson<OwnerSave>(CaptureState());
            t.equipSlots = eq != null ? eq.equipSlots : null;
            t.equipUids = eq != null ? eq.equipUids : null;
            t.twoHand = eq != null ? eq.twoHand : 0;
            t.carriedItems = eq != null ? eq.carriedItems : null;
            t.carriedSlots = eq != null ? eq.carriedSlots : null;
            return JsonUtility.ToJson(t);
        }

        /// <summary>Recebe os itens exportados por outro dono, encaixando onde couber (grandes primeiro). Itens que não couberem são avisados no Console.</summary>
        public void ImportTransfer(string json, bool clearFirst = true)
        {
            if (string.IsNullOrEmpty(json)) return;
            TransferSave t = JsonUtility.FromJson<TransferSave>(json);
            if (t == null) return;

            RefreshContainers();
            if (clearFirst)
                for (int i = 0; i < containers.Count; i++) containers[i].ClearAll();

            List<ItemInstance> incoming = new List<ItemInstance>();
            if (t.items != null)
                for (int i = 0; i < t.items.Length; i++)
                {
                    ItemInstance it = ItemInstance.FromSave(t.items[i]);
                    if (it != null) incoming.Add(it);
                }
            incoming.Sort((a, b) => b.data.shape.CellCount.CompareTo(a.data.shape.CellCount));

            for (int i = 0; i < incoming.Count; i++)
            {
                AddInstance(incoming[i]);
                if (incoming[i].stack > 0)
                    Debug.LogWarning("[HorrorFPS] Mochila nova sem espaço para '" + incoming[i] + "' ao trocar de personagem.");
            }

            OwnerSave eq = new OwnerSave();
            eq.equipSlots = t.equipSlots; eq.equipUids = t.equipUids; eq.twoHand = t.twoHand;
            eq.carriedItems = t.carriedItems; eq.carriedSlots = t.carriedSlots;
            ApplyEquipment(eq);

            Action<InventoryOwner> h = Restored; if (h != null) h(this);
            Action<InventoryOwner> ch = Changed; if (ch != null) ch(this);
        }

        void OnBeforeSave()
        {
            if (!sessionSaved) return;
            FlushManualContainers();        // nada fica "no ar" (bandeja) dentro do save
            OwnerSave s = new OwnerSave();
            s.containerIds = new string[containers.Count];
            s.containerStates = new string[containers.Count];
            for (int i = 0; i < containers.Count; i++) { s.containerIds[i] = containers[i].ContainerId; s.containerStates[i] = containers[i].CaptureState(); }
            OwnerSave eq = JsonUtility.FromJson<OwnerSave>(CaptureState());
            s.equipSlots = eq.equipSlots; s.equipUids = eq.equipUids; s.twoHand = eq.twoHand;
            s.carriedItems = eq.carriedItems; s.carriedSlots = eq.carriedSlots;
            FrameworkBridge.SetString(SessionKey, JsonUtility.ToJson(s));
        }

        void OnAfterLoad()
        {
            if (sessionSaved) RestoreFromSession();
        }

        void RestoreFromSession()
        {
            restoredOnce = true;
            string json = FrameworkBridge.GetString(SessionKey);
            if (string.IsNullOrEmpty(json)) return;
            OwnerSave s = JsonUtility.FromJson<OwnerSave>(json);
            if (s == null || s.containerIds == null) return;
            restoring = true;
            for (int i = 0; i < s.containerIds.Length && i < s.containerStates.Length; i++)
            {
                string id = s.containerIds[i];
                ItemContainer c = GetContainer(id);
                // salvou com algo numa bandeja que ainda não existe nesta sessão: recria para o item não se perder
                if (c == null && (id == TrayId || id.StartsWith(ShopContainerPrefix, StringComparison.Ordinal))) c = EnsureManualContainer(id, "Bandeja");
                if (c != null) c.RestoreState(s.containerStates[i]);
            }
            restoring = false;
            for (int i = 0; i < overflowBuffer.Count; i++) RelocateOverflow(overflowBuffer[i]);
            overflowBuffer.Clear();
            FlushManualContainers();            // o que estava numa bandeja volta para a mochila
            ApplyEquipment(s);
            Action<InventoryOwner> h = Restored; if (h != null) h(this);
            Action<InventoryOwner> ch = Changed; if (ch != null) ch(this);
        }
    }
}
