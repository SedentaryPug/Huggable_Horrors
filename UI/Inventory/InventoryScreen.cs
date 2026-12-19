using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Tela de inventário de UM jogador (cada jogador do split-screen tem a sua, na própria metade da tela, controlada só pelos
    /// dispositivos dele). Cursor virtual (mouse ou analógico), sem depender do EventSystem. O mundo NÃO pausa enquanto aberta:
    /// em jogo local não dá para pausar os outros, e a tensão faz parte do jogo.
    ///
    /// Teclado/mouse: Tab/I abre e fecha • toque rápido no botão de pegar (clique/Enter/A) abre o menu do item; segurar (ou mover com ele apertado) arrasta, e aí aparecem a lixeira e as mãos • R gira (Q anti-horário) • botão direito (ou E) = menu • F inspeciona • G joga fora • O organiza.
    /// Com o menu do item aberto: setas movem o foco e E / Enter / Espaço escolhem a opção em foco (o clique escolhe a linha sob o ponteiro).
    /// Sem mouse: setas/WASD movem o cursor célula a célula (como o D-pad do controle). Controle: Back abre • A pega/solta • D-pad move •
    /// RT gira (LT anti-horário, com o item na mão) • X = menu • Y inspeciona • L3 organiza • B volta. Fora do inventário, o botão de "usar equipado" aciona o item equipado.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/UI/Inventory/Inventory Screen")]
    [DefaultExecutionOrder(500)]    // depois dos outros: o estado do cursor do mouse (liberado enquanto a mochila está aberta) é decidido por último a cada quadro
    [PlayerModule("Inventário", 2)]
    [RequireComponent(typeof(PlayerOverlay), typeof(ItemInput))]
    public partial class InventoryScreen : MonoBehaviour
    {
        [Tooltip("Trava o movimento do jogador enquanto o inventário está aberto (o mundo continua rodando).")]
        [SerializeField] bool lockMovementWhileOpen = true;
        [Tooltip("Só usado se o mouse não der posição absoluta. Com mouse normal o cursor é o ponteiro de verdade do sistema (mesma velocidade e aceleração de qualquer menu).")]
        [SerializeField] float mouseSensitivity = 1f;
        [SerializeField] float stickSpeed = 650f;
        [Tooltip("Mouse: segurar o botão por este tempo (ou arrastar um pouco) pega o item. Um clique mais rápido abre o menu do item.")]
        [SerializeField] float dragHoldSeconds = 0.4f;
        [Tooltip("Mouse: a barrinha que enche só aparece depois de segurar o botão por este tempo, para não piscar num clique rápido. " +
                 "Ela enche entre este tempo e 'Drag Hold Seconds' (se o segundo for menor que este + 0,15 s, vale este + 0,15 s).")]
        [SerializeField, Min(0f)] float dragChargeDelay = 0.18f;
        [Tooltip("Mouse: quantos pixels (em tela de 1080p) o ponteiro precisa andar com o botão apertado para o arrasto começar na hora.")]
        [SerializeField] float dragMovePixels = 10f;
        [SerializeField] float maxCell = 48f;

        PlayerContext player;
        PlayerOverlay overlay;
        ItemInput input;
        InventoryOwner owner, other;
        Hotbar hotbar;
        HotbarHUD hud;
        EquipmentController equipment;
        InspectPanel inspect;
        readonly ItemMenu menu = new ItemMenu();
        readonly List<ContainerView> views = new List<ContainerView>();

        RectTransform layer;
        bool ready, open, dirty, subscribed;

        ItemInstance held;
        int heldRot;
        Vector2Int grabCell;      // célula da peça (na rotação atual) pela qual o jogador a pegou
        bool hasGrab;
        ItemInstance hoverItem;
        Vector2 cursor, pressCursor;
        Vector2 lastMouse;                      // última posição do ponteiro do mouse vista (para saber se o mouse andou)
        bool pointerOwned;                      // a tela liberou o cursor do mouse e precisa devolvê-lo ao fechar
        CursorLockMode prevLock;
        bool prevVisible;
        bool keyCursor;                         // o cursor virtual (teclado/analógico) está valendo; o ponteiro do mouse fica onde está (escondido)
        Vector2 lastViewPoint;                  // último ponto do cursor sobre uma grade/lista: para onde a navegação por teclado/D-pad volta se o cursor se perder em outro elemento
        bool hasViewPoint;
        bool menuWasOpen;                       // o menu do item estava aberto no quadro anterior (para devolver o cursor ao item quando ele fechar)
        Vector2 menuOrigin;                     // onde o cursor estava quando o menu abriu
        float scrollCooldown;
        ItemInstance pressItem;                 // mouse: item sob o botão apertado, ainda sem decidir se é clique ou arrasto
        ContainerView pressView;
        float pressTime;
        bool mouseDragging;                     // o item está sendo arrastado com o botão apertado (ainda não soltou depois de pegar)
        bool stickyDrag;                        // pegou com E / Enter / A / teclado / controle: ao soltar o botão o item continua na mão até o próximo clique
        bool pressByMouse;                      // o aperto em andamento começou com o botão esquerdo do mouse (o arrasto acaba quando ele é solto)
        float popT = 1f;                        // animação de "levantar" do item quando o arrasto começa

        /// <summary>True se o cursor é o ponteiro real do mouse (e não o cursor virtual do analógico/teclado).</summary>
        bool RealPointer { get { return input != null && input.UsesMouse && Mouse.current != null; } }

        public bool IsOpen { get { return open; } }
        public ItemInstance Held { get { return held; } }
        public InventoryOwner Owner { get { return owner; } }
        public InventoryOwner Other { get { return other; } }

        public string InspectHint
        {
            get
            {
                return input != null && input.UsesMouse
                    ? "Arraste ou setas: girar  •  Roda: aproximar  •  Clique nos destaques: interagir  •  Botão direito / Tab: fechar"
                    : "Analógico dir. ou D-pad: girar  •  RT/LT: zoom  •  A: interagir  •  B: fechar";
            }
        }

        // ------------------------------------------------------------------ ciclo de vida
        bool Init()
        {
            if (ready) return true;
            player = PlayerRef.ContextOf(this);
            overlay = PlayerRef.Find<PlayerOverlay>(this);
            input = PlayerRef.Find<ItemInput>(this);
            owner = PlayerRef.Find<InventoryOwner>(this);
            hotbar = PlayerRef.Find<Hotbar>(this);
            hud = PlayerRef.Find<HotbarHUD>(this);
            equipment = PlayerRef.Find<EquipmentController>(this);
            if (overlay == null || input == null || owner == null) return false;
            layer = overlay.NewLayer("Inventory");
            inspect = new InspectPanel(this, PlayerRef.IndexOf(this));
            owner.InspectRequested += OnInspectRequested;
            menu.Sound = Play;
            ready = true;
            return true;
        }

        void OnEnable()
        {
            FrameworkBridge.LevelChanging += OnLevelChanging;
        }

        void OnDisable()
        {
            FrameworkBridge.LevelChanging -= OnLevelChanging;
            Close();
        }

        void OnDestroy()
        {
            if (owner != null) owner.InspectRequested -= OnInspectRequested;
        }

        void OnLevelChanging() { Close(); }

        void OnInspectRequested(ItemInstance item)
        {
            if (open && !inspect.IsOpen) OpenInspect(item);
        }

        void MarkDirty(InventoryOwner o) { dirty = true; }

        // ------------------------------------------------------------------ abrir / fechar
        public bool Open(InventoryOwner otherOwner = null)
        {
            if (!Init() || open) return false;
            if (input.Paused || FrameworkBridge.IsLockedByOthers(player)) return false;
            open = true;
            other = otherOwner != owner ? otherOwner : null;
            prevLock = Cursor.lockState;            // antes de travar os controles: é o estado de jogo que será devolvido ao fechar
            prevVisible = Cursor.visible;
            if (lockMovementWhileOpen) FrameworkBridge.LockControls(player);
            owner.EnforceSizes();                   // mochila encolheu? o que não cabe mais é realocado ou jogado antes de desenhar
            owner.Changed += MarkDirty;
            if (other != null) other.Changed += MarkDirty;
            subscribed = true;
            BuildWindow();
            cursor = overlay.ViewportCenter;
            keyCursor = true;                       // começa no centro; o ponteiro real volta quando o mouse se mexer
            hasViewPoint = false;
            menuWasOpen = false;
            lastMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            dirty = true;
            Play(InvSound.Open);
            UpdateFocusCamera();
            return true;
        }

        /// <summary>Enquadramento da câmera conforme a aba. Com um baú aberto a câmera fica onde está.</summary>
        void UpdateFocusCamera()
        {
            PlayerFocusCamera focus = PlayerFocusCamera.For(player);
            if (focus == null || !open || other != null) return;
            if (activeTab == InventoryTab.Records || activeTab == InventoryTab.Objectives) focus.ShowRecords(this);
            else focus.ShowInventory(this);
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            PlayerFocusCamera focus = PlayerFocusCamera.For(player);
            if (focus != null) focus.Release(this);
            Play(InvSound.Close);
            CancelPress();
            mouseDragging = false;
            ClearHold();
            if (mode != null) CloseMode(mode);      // loja etc.: devolve o que está nas bandejas dela antes da limpeza geral
            if (owner != null) { owner.FlushManualContainers(true); owner.EnforceSizes(); }    // peças soltas na bandeja são jogadas no chão ao fechar
            menu.CloseAll();
            if (inspect != null) inspect.Close();
            if (subscribed)
            {
                owner.Changed -= MarkDirty;
                if (other != null) other.Changed -= MarkDirty;
                subscribed = false;
            }
            DestroyWindow();
            messageUntil = 0f;                      // o aviso desta vez não volta quando a tela abrir de novo
            ReleasePointer();
            FrameworkBridge.UnlockControls(player);
            other = null;
            mode = null;
            relayout = false;
        }

        void ReleasePointer()
        {
            if (!pointerOwned) return;
            pointerOwned = false;
            Cursor.lockState = prevLock;
            Cursor.visible = prevVisible;
        }

        /// <summary>
        /// Mouse: libera o cursor do sistema enquanto a mochila está aberta e leva o ponteiro real para onde o teclado/analógico
        /// moveu o cursor. Roda no fim do quadro para valer por cima de qualquer trava de cursor do jogo.
        /// </summary>
        void LateUpdate()
        {
            if (!open || input == null || input.Paused) return;
            TickMessage();
            if (RealPointer)
            {
                // o ponteiro do mouse NUNCA é arrastado pelo teclado/analógico: com o cursor virtual valendo ele só fica escondido
                pointerOwned = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = !keyCursor;
            }
            else
            {
                ReleasePointer();
            }
        }

        public void Toggle() { if (open) Close(); else Open(); }

        /// <summary>Abre o inventário já na aba pedida (se ela existir). Aberto, só troca de aba.</summary>
        public bool OpenTab(InventoryTab tab)
        {
            if (!open && !Open()) return false;
            if (tabList.Contains(tab)) SwitchTab(tab);
            return true;
        }

        /// <summary>Mensagem curta na tela do jogador.</summary>
        public void Notify(string text)
        {
            if (open)
            {
                if (mode == null || !mode.ShowMessage(text)) ShowMessage(text);     // a faixa do HUD fica escondida com a tela aberta
                return;
            }
            if (hud != null) hud.Notify(text);
        }

        // ------------------------------------------------------------------ laço principal
        void Update()
        {
            if (!Init()) return;
            bool paused = input.Paused;
            if (layer != null) layer.gameObject.SetActive(!paused);
            if (paused) return;

            if (!open) HandleClosed();
            else HandleOpen(Time.unscaledDeltaTime);
        }

        void HandleClosed()
        {
            if (FrameworkBridge.IsLockedByOthers(player)) return;
            if (KeypadFocusInput.IsTyping(player)) return;      // digitando: números e D-pad são do teclado do cenário
            if (ItemInput.Pressed(input.Toggle)) { owner.CancelHandPick(); Open(); return; }                 // Tab / Y: na última aba usada
            if (ItemInput.Pressed(input.ToggleBag)) { owner.CancelHandPick(); OpenTab(InventoryTab.Bag); return; }   // I: na mochila
            if ((ItemInput.Pressed(input.Objectives) || ItemInput.Pressed(input.OpenDiary)) && !HidingSpot.IsHidden(player))       // J / D-pad baixo: abre direto nos Registros (o diário)
            {
                owner.CancelHandPick();
                OpenTab(InventoryTab.Records);
                return;
            }
            HandleHandPick();
            if (ItemInput.Pressed(input.UseEquipped) && !owner.HandPickBlocksInput && owner.HasAnyEquipped
                && (equipment == null || !equipment.OwnsPrimary))      // com equipamento, o EquipmentController cuida dos botões
            {
                InventoryOwner.UseResult er = owner.UseEquipped();
                if (hud != null && !string.IsNullOrEmpty(er.message)) hud.Flash(er.message);
            }
            if (hotbar == null) return;
            for (int i = 0; i < hotbar.Slots; i++)
                if (ItemInput.Pressed(input.HotbarKeys[i])) UseHotbar(i);
            if (ItemInput.Pressed(input.HotbarPrev)) { hotbar.Cycle(-1); if (hud != null) hud.Flash(); }
            if (ItemInput.Pressed(input.HotbarNext)) { hotbar.Cycle(1); if (hud != null) hud.Flash(); }
            if (ItemInput.Pressed(input.HotbarUse)) UseHotbar(hotbar.Selected);
        }

        void UseHotbar(int slot)
        {
            ItemInstance it = hotbar.GetItem(slot);
            if (it != null && owner.IsHandItem(it) && owner.HandOf(it) == HandSide.None)
            {
                // item de mão que ainda não está equipado: o jogador escolhe a mão com o clique (esquerdo = mão esquerda, direito = mão direita)
                if (owner.HandPickItem == it) { owner.CancelHandPick(); if (hud != null) hud.Flash("Escolha cancelada."); return; }
                hotbar.Select(slot);
                owner.BeginHandPick(it, 5f);
                if (hud != null) hud.Flash(input.UsesMouse
                    ? it.GetName(this) + ": clique ESQUERDO = mão esquerda  •  clique DIREITO = mão direita"
                    : it.GetName(this) + ": LT = mão esquerda  •  RT = mão direita");
                return;
            }
            owner.CancelHandPick();
            InventoryOwner.UseResult r = hotbar.UseSlot(slot);
            if (hud != null) hud.Flash(r.message);
        }

        /// <summary>Com um item de mão pendente (atalho apertado): o clique esquerdo / LT escolhe a mão esquerda e o direito / RT a mão direita.</summary>
        void HandleHandPick()
        {
            ItemInstance pending = owner.HandPickItem;
            if (pending == null) return;
            HandSide side = HandSide.None;
            if (ItemInput.Pressed(input.UseLeft)) side = HandSide.Left;
            else if (ItemInput.Pressed(input.UseRight)) side = HandSide.Right;
            if (side != HandSide.None)
            {
                if (owner.ResolveHandPick(side) && hud != null)
                    hud.Flash((side == HandSide.Left ? "Mão esquerda: " : "Mão direita: ") + pending.GetName(this));
                return;
            }
            if (ItemInput.Pressed(input.Cancel))
            {
                owner.CancelHandPick();
                if (hud != null) hud.Flash("Escolha cancelada.");
            }
        }

        void MoveCursor(float dt)
        {
            Vector2 before = cursor;
            MoveCursorRaw(dt);
            Vector2 v = (cursor - before) / Mathf.Max(dt, 0.0001f);
            CursorVelocity = Vector2.Lerp(CursorVelocity, v, 0.4f);
        }

        void MoveCursorRaw(float dt)
        {
            if (RealPointer)
            {
                // o ponteiro real manda: a velocidade é a do sistema, como em qualquer UI
                Vector2 mp = Mouse.current.position.ReadValue();
                if ((mp - lastMouse).sqrMagnitude > 0.25f) { cursor = mp; keyCursor = false; }
                lastMouse = mp;
            }
            else if (input.UsesMouse) cursor += ItemInput.Vec(input.CursorDelta) * mouseSensitivity;
            Vector2 st = ItemInput.Vec(input.Stick);
            if (st.sqrMagnitude > 0.04f) { cursor += st * stickSpeed * (Screen.height / 1080f) * dt; keyCursor = true; }
            cursor = overlay.ClampToViewport(cursor);
        }

        void HandleOpen(float dt)
        {
            if (mode != null)
            {
                if (mode.ShouldClose) { Close(); return; }
                if (relayout) Relayout();
            }
            MoveCursor(dt);
            UpdateCursorVisual();
            TickFx(dt);

            if (HubMode) { HandleHubInput(); return; }          // mochila 3D: só escolhe objetos, a janela ainda não está à vista (InventoryScreen.Hub.cs)

            if (CapturingText) { TickMapEditor(); return; }     // digitando (anotação de ponto do mapa ou da escrivaninha): nenhum atalho (Tab, I, J, M, Q, R...) vale

            if (inspect.IsOpen) { inspect.Tick(input, cursor, dt); return; }

            bool select = ItemInput.Pressed(input.Select);
            if (menu.IsOpen)
            {
                HandleMenu(select);
                return;
            }
            if (menuWasOpen)
            {
                // o menu fechou (escolheu, cancelou ou clicou fora): sem mouse, o cursor virtual estava sobre uma linha do menu, que some e deixa
                // o cursor em cima de outra coisa. Ele volta para onde estava quando o menu abriu (o item), e a navegação continua dali.
                menuWasOpen = false;
                if (!RealPointer) { cursor = overlay.ClampToViewport(menuOrigin); UpdateCursorVisual(); }
            }

            // J: com a janela aberta vai para os Registros; já estando neles, fecha
            if (mode == null && ItemInput.Pressed(input.Objectives) && held == null && !HidingSpot.IsHidden(player))
            {
                if (activeTab == InventoryTab.Records) Close();
                else if (tabList.Contains(InventoryTab.Records)) SwitchTab(InventoryTab.Records);
                return;
            }

            // aba Registros com uma categoria aberta: Voltar/Backspace/B só volta para a lista de categorias (a tecla do inventário fecha)
            if (held == null && records != null && ItemInput.Pressed(input.Cancel) && !ItemInput.Pressed(input.Toggle) && !ItemInput.Pressed(input.ToggleBag) && records.Back()) return;

            if (ItemInput.Pressed(input.Toggle) || ItemInput.Pressed(input.ToggleBag) || ItemInput.Pressed(input.Cancel))
            {
                if (held != null) ReturnHeld();
                else if (BackIntercept != null && BackIntercept()) return;      // mochila 3D: dentro de uma seção, toque volta ao centro e segurar fecha
                else if (mode == null || !ItemInput.Pressed(input.Cancel) || !mode.Back()) Close();
                return;
            }

            if (dirty) { dirty = false; RefreshAll(); }

            // abas: Z/X (ou LB/RB) trocam, e o clique numa aba também
            if (tabList.Count > 1 && TabNavigation)
            {
                int step = ItemInput.Pressed(input.TabPrev) ? -1 : (ItemInput.Pressed(input.TabNext) ? 1 : 0);
                if (step != 0) { StepTab(step); return; }
                int clicked = select ? TabAt(cursor) : -1;
                if (clicked >= 0) { SwitchTab(tabList[clicked]); return; }
            }

            // teclado / D-pad: move o cursor uma célula
            Vector2Int nav = Vector2Int.zero;
            if (ItemInput.Pressed(input.NavLeft)) nav.x = -1; else if (ItemInput.Pressed(input.NavRight)) nav.x = 1;
            if (ItemInput.Pressed(input.NavUp)) nav.y = -1; else if (ItemInput.Pressed(input.NavDown)) nav.y = 1;
            if (nav != Vector2Int.zero)
            {
                keyCursor = true;
                if (records != null)
                {
                    Vector2 to;
                    if (records.Navigate(nav, cursor, out to)) cursor = overlay.ClampToViewport(to);
                }
                else if (objectivesView != null)
                {
                    Vector2 to;
                    if (objectivesView.Navigate(nav, cursor, out to)) cursor = overlay.ClampToViewport(to);
                }
                else Navigate(nav);
                UpdateCursorVisual();
            }

            UpdateDragZones(dt);        // a lixeira aparece só com um item na mão; os quadros das mãos mostram o que está em cada uma

            // o que está sob o cursor
            ContainerView hv = null;
            for (int i = 0; i < views.Count; i++) if (!ViewsBlocked && views[i].Contains(cursor)) hv = views[i];
            if (hv != null) { lastViewPoint = cursor; hasViewPoint = true; }
            int slot = SlotIndexAt(cursor);
            hoverItem = hv != null ? hv.PickAt(cursor) : (slot >= 0 && hotbar != null ? hotbar.GetItem(slot) : null);
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] == hv) views[i].UpdateHover(cursor, held, heldRot);
                else views[i].ClearHover();
            }
            ItemInstance info = held != null ? held : (hoverItem != null ? hoverItem : HandItemAt(cursor));     // sobre um quadro de mão: o item daquela mão
            if (mode == null || !mode.WriteInfo(info, hv)) UpdateInfo(info);
            UpdateGhost();
            UpdateSlotHover(slot);
            if (tray != null) tray.Tick(dt);
            if (mode != null) mode.Tick(dt);

            // rolar listas
            scrollCooldown -= dt;
            float sy = ItemInput.Vec(input.Scroll).y;
            if (Mathf.Abs(sy) < 0.01f)
            {
                float rs = ItemInput.Vec(input.RightStick).y;
                if (Mathf.Abs(rs) > 0.5f && scrollCooldown <= 0f) { sy = rs; scrollCooldown = 0.14f; }
            }
            if (hv != null && Mathf.Abs(sy) > 0.01f) hv.Scroll(sy);
            TickTabs(hv == null ? sy : 0f);       // leitor de registros e mapa (roda/analógico direito e arrastar)

            // girar: só com o item na mão (R / RT = horário • Q / LT = anti-horário)
            if (held != null && held.data.allowRotation)
            {
                if (ItemInput.Pressed(input.RotateBack)) RotateHeld(-1);
                else if (ItemInput.Pressed(input.Rotate)) RotateHeld(1);
            }

            // atalhos de teclado
            if (held == null && hoverItem != null)
            {
                if (ItemInput.Pressed(input.Inspect)) { OpenInspect(hoverItem); return; }
                if (ItemInput.Pressed(input.Drop)) { DropToWorld(hoverItem); return; }
            }

            // organizar: a grade sob o cursor (ou a mochila, se o cursor não está numa grade)
            if (held == null && ItemInput.Pressed(input.Organize) && (mode == null || mode.ShowsInventory))
            {
                GridContainer grid = hv != null ? hv.Container as GridContainer : null;
                if (grid == null && owner != null) grid = owner.FirstGrid();
                if (grid != null)
                {
                    bool organized = grid.Organize();
                    Notify(organized ? "Organizado." : "Não coube tudo; nada foi movido.");
                    dirty = true;
                    if (organized) FxOrganized(grid);
                    else { Play(InvSound.DropReject); }
                }
                return;
            }

            // botão de pegar (clique, Enter, A): toque rápido = menu do item • segurar (ou mover com ele apertado) = arrastar
            bool consumed = false;
            if (mode != null && (select || ItemInput.Pressed(input.MenuPick)) && held == null && mode.Click(hv, cursor))
            {
                if (!open) return;          // o modo fechou a tela
                consumed = true;
            }
            else if ((select || ItemInput.Pressed(input.MenuPick)) && held == null && slot >= 0 && hotbar != null && hotbar.GetItem(slot) != null)
            {
                // clicar num item da coluna de atalhos tira o atalho dele
                ItemInstance cleared = hotbar.GetItem(slot);
                hotbar.Clear(slot);
                Play(InvSound.HotbarClear);
                Notify("Atalho removido: " + cleared.GetName(this));
                dirty = true;
                consumed = true;
            }
            else consumed = HandleGesture(hv, slot, dt);
            if ((select || ItemInput.Pressed(input.MenuPick)) && !consumed && held != null) TryDrop(hv, slot);

            // botão secundário
            if (ItemInput.Pressed(input.Secondary))
            {
                if (held != null)
                {
                    if (held.stack > 1 && hv != null) DropOneHeld(hv);        // pilha na mão: deixa 1 unidade aqui e continua com o resto
                    else ReturnHeld();
                }
                else if (hoverItem != null && hv != null && RealPointer && Mouse.current.rightButton.wasPressedThisFrame) OpenMenu(hoverItem);   // E / X: toque abre o menu, mas pelo gesto acima (segurar arrasta)
            }
        }

        // ------------------------------------------------------------------ menu do item aberto
        /// <summary>
        /// Com o menu aberto ele consome TODA a entrada: nada chega ao item que está por baixo. Funciona como a navegação por foco da UI:
        /// setas/D-pad movem o foco; E, Enter, Espaço e X escolhem a opção em foco; o clique do mouse escolhe a linha sob o ponteiro
        /// (e clicar fora fecha); botão direito, Backspace e B fecham.
        /// </summary>
        void HandleMenu(bool select)
        {
            menu.UpdatePointer(cursor);

            bool mouseClick = RealPointer && Mouse.current.leftButton.wasPressedThisFrame;
            bool rightClick = RealPointer && Mouse.current.rightButton.wasPressedThisFrame;

            if (ItemInput.Pressed(input.NavUp)) MoveMenuFocus(-1);
            else if (ItemInput.Pressed(input.NavDown)) MoveMenuFocus(1);

            if (ItemInput.Pressed(input.Cancel) || rightClick) menu.Dismiss(false);
            else if (RealPointer ? mouseClick : select) menu.Click(cursor);          // clique de mouse ou botão A com o cursor virtual: a linha sob o cursor
            else if (ItemInput.Pressed(input.MenuPick) || select) menu.PickFocused();   // E / X / Enter / Espaço: a opção em foco
        }

        void MoveMenuFocus(int dir)
        {
            if (menu.MoveFocus(dir) && !RealPointer) cursor = overlay.ClampToViewport(menu.FocusPoint());     // o cursor virtual acompanha o foco
        }

        // ------------------------------------------------------------------ navegação sem mouse
        static Vector2 CenterOf(ContainerView v)
        {
            Vector3[] c = new Vector3[4];
            v.Root.GetWorldCorners(c);
            return new Vector2((c[0].x + c[2].x) * 0.5f, (c[0].y + c[2].y) * 0.5f);
        }

        Vector2 SlotCenter(int i)
        {
            RectTransform rt = slotRects[i];
            return InvUI.TopLeftToScreen(rt, new Vector2(rt.rect.width * 0.5f, rt.rect.height * 0.5f));
        }

        /// <summary>O contêiner (grade, lista, bandeja) sob o ponto, ou null. O último da lista vence, igual ao hover; sem nada se as grades estão bloqueadas.</summary>
        ContainerView ViewAt(Vector2 point)
        {
            if (ViewsBlocked) return null;
            ContainerView found = null;
            for (int i = 0; i < views.Count; i++) if (views[i].Contains(point)) found = views[i];
            return found;
        }

        /// <summary>
        /// O cursor está em cima de outra coisa que não uma grade/lista (atalho, mão, lixeira, aba, painel de informações, sobra de menu, espaço vazio):
        /// qualquer direção apertada o traz de volta. Vai para o último ponto de grade onde ele esteve (se ainda é grade) e, senão, para o
        /// contêiner mais perto. Assim o teclado/D-pad nunca fica preso fora da grade, aconteça o que acontecer com o cursor.
        /// </summary>
        void ReturnToViews()
        {
            if (ViewsBlocked || views.Count == 0) return;
            if (hasViewPoint && ViewAt(lastViewPoint) != null)
            {
                cursor = overlay.ClampToViewport(lastViewPoint);
                return;
            }
            ContainerView best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < views.Count; i++)
            {
                float d = (views[i].EntryPoint(cursor) - cursor).sqrMagnitude;
                if (d < bestD) { bestD = d; best = views[i]; }
            }
            if (best != null) cursor = overlay.ClampToViewport(best.EntryPoint(cursor));
        }

        void Navigate(Vector2Int dir)
        {
            // as grades têm prioridade sobre as áreas de atalho/zonas (como no hover e no clique): na mochila 3D essas áreas ficam sobre os
            // chaveiros 3D e podem cair em cima da janela, e com a prioridade invertida o cursor "entrava num atalho" sem sair mais
            ContainerView cur = ViewAt(cursor);
            if (cur == null)
            {
                // dentro da coluna de atalhos: cima/baixo trocam de slot; qualquer outra direção volta para a grade
                int inSlot = SlotIndexAt(cursor);
                if (inSlot >= 0 && hotbar != null && dir.y != 0)
                {
                    int n = inSlot + dir.y;
                    if (n >= 0 && n < hotbar.Slots && n < slotRects.Length && slotRects[n] != null) { cursor = overlay.ClampToViewport(SlotCenter(n)); return; }
                    if (!Slots3D) return;           // ponta da coluna 2D: fica
                }
                ReturnToViews();                    // atalho (outra direção), mão, lixeira, aba, painel...: de volta à grade
                return;
            }
            Vector2 to;
            if (cur.Step(cursor, dir, out to)) { cursor = overlay.ClampToViewport(to); return; }

            // bateu na borda: pula para o contêiner vizinho nessa direção (ex.: da mochila para o baú ao lado)
            Vector2 sdir = new Vector2(dir.x, -dir.y);          // y da tela cresce para cima
            Vector2 side = new Vector2(-sdir.y, sdir.x);
            Vector2 c0 = CenterOf(cur);
            ContainerView best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] == cur) continue;
                Vector2 d = CenterOf(views[i]) - c0;
                float along = Vector2.Dot(d, sdir);
                if (along <= 1f) continue;
                float score = along + Mathf.Abs(Vector2.Dot(d, side)) * 2f;
                if (score < bestScore) { bestScore = score; best = views[i]; }
            }
            if (best != null) cursor = overlay.ClampToViewport(best.EntryPoint(cursor));
            else if (dir.x < 0 && hotbar != null && slotRects.Length > 0 && slotRects[0] != null && !Slots3D)
            {
                // passou da borda esquerda: vai para a coluna de atalhos (o slot mais perto na altura)
                int near = 0; float bestD = float.MaxValue;
                for (int i = 0; i < hotbar.Slots && i < slotRects.Length; i++)
                {
                    if (slotRects[i] == null) continue;
                    float d = Mathf.Abs(SlotCenter(i).y - cursor.y);
                    if (d < bestD) { bestD = d; near = i; }
                }
                cursor = overlay.ClampToViewport(SlotCenter(near));
            }
        }

        // ------------------------------------------------------------------ item na mão
        /// <summary>Célula da peça na mão que está sob o cursor (para o arrasto "começar" de onde foi pega).</summary>
        /// <summary>Velocidade do cursor em pixels de tela por segundo, suavizada (usada para "arremessar" a peça na bandeja).</summary>
        public Vector2 CursorVelocity { get; private set; }

        public bool TryGetGrab(ItemInstance item, out Vector2Int cell)
        {
            cell = grabCell;
            return hasGrab && item != null && item == held;
        }

        /// <summary>
        /// O gesto do botão de pegar (mouse, Enter ou A): apertar e soltar rápido abre o menu do item; segurar por um tempo ou mexer o cursor
        /// com ele apertado pega o item (arrastar); soltar o botão larga onde o cursor está. Igual para mouse, teclado e controle.
        /// Devolve true no quadro em que o aperto foi tratado aqui (o código de soltar não deve tratá-lo de novo).
        /// </summary>
        bool HandleGesture(ContainerView hv, int slot, float dt)
        {
            // o botão de pegar é o clique / Enter / A e também o E (X no controle): toque = menu, segurar = arrastar
            bool down = ItemInput.Held(input.Select) || ItemInput.Held(input.MenuPick);
            if (mouseDragging && held == null) mouseDragging = false;     // cancelado (botão direito, Esc...)

            if ((ItemInput.Pressed(input.Select) || ItemInput.Pressed(input.MenuPick)) && held == null && hoverItem != null && hv != null)
            {
                pressItem = hoverItem; pressView = hv; pressTime = 0f; pressCursor = cursor;
                pressByMouse = RealPointer && Mouse.current.leftButton.wasPressedThisFrame;
                return true;
            }

            if (pressItem != null)
            {
                if (pressItem.container == null) { CancelPress(); return false; }      // o item sumiu (usado, jogado...)
                if (!down)
                {
                    ItemInstance it = pressItem;
                    bool browse = IsBrowse(pressView);
                    CancelPress();
                    if (browse) SelectBrowse(it);                                      // Registros/Mapa: o clique escolhe (menu: botão direito)
                    else OpenMenu(it);                                                 // toque rápido
                    return false;
                }
                if (IsBrowse(pressView)) return false;                                 // nessas listas não se arrasta item
                pressTime += dt;
                bool moved = (cursor - pressCursor).magnitude > dragMovePixels * (Screen.height / 1080f);
                float chargeFrom = Mathf.Max(0f, dragChargeDelay);                          // a barrinha só aparece depois disto
                float holdTime = Mathf.Max(dragHoldSeconds, chargeFrom + 0.15f);            // e enche até aqui (pelo menos 0,15 s de enchimento)
                if (pressTime >= holdTime || moved)
                {
                    ItemInstance it = pressItem;
                    ContainerView from = pressView;
                    Vector2 at = pressCursor;
                    // começou com o botão esquerdo do mouse (arrastou ou segurou parado): é arrasto de verdade, soltar o botão larga o item
                    // onde o cursor estiver. Nos outros casos (E, Enter, A, teclado, controle) o item continua na mão até o próximo clique
                    bool mouseDrag = pressByMouse && RealPointer && Mouse.current.leftButton.isPressed;
                    CancelPress();
                    BeginHold(it, from, at);                                           // pega pela célula onde o botão foi apertado
                    stickyDrag = !mouseDrag;
                    mouseDragging = true;
                    popT = 0f;
                }
                else if (pressTime >= chargeFrom) ShowCharge(Mathf.Clamp01((pressTime - chargeFrom) / (holdTime - chargeFrom)));
                else ShowCharge(-1f);                                                  // toque rápido: nada de barrinha piscando
                return false;
            }

            ShowCharge(-1f);
            if (mouseDragging && !down)
            {
                mouseDragging = false;
                if (held != null && stickyDrag) return false;       // continua carregando: o próximo clique (ou E) solta
                if (held != null)
                {
                    TryDrop(hv, slot);
                    if (held != null)
                    {
                        // não coube / soltou fora: vai para a bandeja (sem bandeja, volta ao lugar de onde saiu)
                        bool rejected = lastDropRejected;
                        if (rejected) FxRejectEcho(); else FxFlyHeldToTray();
                        if (SendHeldToTray()) Play(InvSound.DropTray);
                        else if (rejected) ClearHold();
                        else ReturnHeld();
                    }
                }
            }
            return false;
        }

        /// <summary>Gira o item da mão em torno da célula que o jogador segura: dir = 1 horário, -1 anti-horário.</summary>
        void RotateHeld(int dir)
        {
            if (held == null || !held.data.allowRotation) return;
            if (hasGrab)
            {
                Vector2Int sz = held.data.shape.GetSize(heldRot);
                grabCell = dir > 0 ? new Vector2Int(sz.y - 1 - grabCell.y, grabCell.x)
                                   : new Vector2Int(grabCell.y, sz.x - 1 - grabCell.x);
            }
            heldRot = (heldRot + (dir > 0 ? 1 : 3)) % 4;
            RebuildGhost();
            rotDir = dir > 0 ? 1f : -1f;
            rotT = 0f;              // começa o giro suave (PositionGhost aplica)
            PositionGhost();
            Play(InvSound.Rotate);
        }

        void CancelPress()
        {
            if (pressItem == null) return;
            pressItem = null; pressView = null; pressTime = 0f; pressByMouse = false;
            ShowCharge(-1f);
        }

        /// <summary>Botão direito com uma pilha na mão: solta UMA unidade onde o cursor está (como no Minecraft e no Terraria).</summary>
        void DropOneHeld(ContainerView hv)
        {
            ItemInstance it = held;
            int rot = heldRot;
            int stackBefore = it.stack;
            if (!ModeAllowsDrop(hv)) return;
            FxCapture(hv);
            TransferResult r = hv.DropOne(it, heldRot, cursor);
            if (ItemTransfer.Ok(r))
            {
                RefreshAll();
                FxPlaced(hv, it, rot, r, stackBefore);
                Play(r == TransferResult.Merged ? InvSound.DropMerge : InvSound.DropFit);
                return;
            }
            if (r == TransferResult.Rejected) Notify("Isto não cabe aqui.");
            else if (r == TransferResult.NoSpace) Notify("Sem espaço.");
            else if (r == TransferResult.Blocked) Notify("Lugar ocupado.");
            FxRejected(hv);
        }

        /// <summary>Largou a peça fora de qualquer lugar (ou não coube): ela fica solta na bandeja, que é a área de remanejo.</summary>
        bool SendHeldToTray()
        {
            if (tray == null || held == null) return false;
            ItemInstance it = held;
            TransferResult r = tray.Receive(it, heldRot, cursor, CursorVelocity, true);
            if (!ItemTransfer.Ok(r)) return false;
            ClearHold();
            return true;
        }

        void BeginHold(ItemInstance item, ContainerView from)
        {
            BeginHold(item, from, cursor);
        }

        void BeginHold(ItemInstance item, ContainerView from, Vector2 at)
        {
            held = item;
            heldRot = item.rotation;
            hasGrab = from != null && from.TryGetGrabCell(at, item, out grabCell);
            if (!hasGrab) grabCell = Vector2Int.zero;
            ghostSmoothValid = false;
            shakeT = 1f;
            RebuildGhost();
            RefreshAll();
            Play(InvSound.PickUp);
        }

        void ClearHold()
        {
            held = null;
            hasGrab = false;
            ghostSmoothValid = false;
            DestroyGhost();
            if (open) RefreshAll();
        }

        /// <summary>
        /// Solta a peça da mão onde o cursor está. Cada resultado tem a sua animação e o seu som: encaixou / juntou / trocou
        /// (flash verde, anel, peça assentando), não coube (flash vermelho, peça balançando), atalho (a peça voa até o número),
        /// jogar fora (a peça cai na zona). 'lastDropRejected' diz se foi recusado (o chamador usa para decidir o que fazer com a peça).
        /// </summary>
        void TryDrop(ContainerView hv, int slot)
        {
            if (held == null) return;
            ItemInstance it = held;
            lastDropRejected = false;

            if (slot >= 0)
            {
                if (hotbar != null && it.container != null && it.container.Owner == owner)
                {
                    FxFlyHeldToSlot(slot);          // antes de largar a peça: a cópia nasce da posição dela
                    hotbar.Assign(slot, it);
                    ClearHold();
                    FxSlot(slot, true);
                    Play(InvSound.DropHotbar);
                }
                else
                {
                    Notify("Só dá para atalhar itens seus.");
                    FxSlot(slot, false);
                    FxShakeHeld();
                }
                return;
            }
            int handZone = HandZoneAt(cursor);
            if (handZone >= 0) { DropOnHand(it, handZone); return; }
            if (OverTrash(cursor))
            {
                if (!it.data.canDrop)
                {
                    Notify("Não dá para jogar isto fora.");
                    FxZone(false);
                    FxShakeHeld();
                    return;
                }
                FxFlyHeldToZone();
                FxZone(true);
                ClearHold();
                owner.Drop(it);
                RefreshAll();           // redesenha já: a grade não espera o próximo quadro
                Play(InvSound.DropWorld);
                return;
            }
            if (OverProjector(cursor)) { DropOnProjector(it); return; }       // mochila 3D: soltar no projetor inspeciona o item
            if (hv == null) return;       // clicou fora: continua com o item na mão
            if (!ModeAllowsDrop(hv)) return;

            // item de aba especial solto na mochila: vai para a aba dele (Chaves, Registros, Mapa), que não ocupa espaço
            ItemContainer hc = hv.Container;
            if (hc != null && hc.Owner == owner && hc.Tab == InventoryTab.Bag && it.data.ResolvedTab != InventoryTab.Bag
                && !(mode != null && hc.ManualOnly))        // numa bandeja de loja a chave fica onde foi posta
            {
                ItemContainer tabC = owner.FindTabContainer(it.data.ResolvedTab);
                if (tabC != null)
                {
                    if (tabC == it.container) { ClearHold(); return; }
                    if (ItemTransfer.Ok(ItemTransfer.Move(it, tabC)))
                    {
                        ClearHold();
                        Notify("Guardado em " + tabC.DisplayName + ".");
                        Play(InvSound.DropFit);
                        return;
                    }
                }
            }

            int rot = heldRot;
            int stackBefore = it.stack;
            FxCapture(hv);                  // onde a peça cairia: guardado ANTES, a grade é redesenhada depois de soltar
            TransferResult r = hv.DropHeld(it, heldRot, cursor);
            if (ItemTransfer.Ok(r))
            {
                ClearHold();
                FxPlaced(hv, it, rot, r, stackBefore);
                if (r == TransferResult.Merged) Play(InvSound.DropMerge);
                else if (r == TransferResult.Swapped) Play(InvSound.DropSwap);
                else Play(hv is TrayView ? InvSound.DropTray : InvSound.DropFit);
                return;
            }

            if (r == TransferResult.Rejected) Notify("Isto não cabe aqui.");
            else if (r == TransferResult.NoSpace) Notify("Sem espaço.");
            else Notify("Lugar ocupado.");
            FxRejected(hv);
        }

        void RotateInPlace(ItemInstance item)
        {
            GridContainer g = item.container as GridContainer;
            if (g != null && !g.TryRotateInPlace(item)) Notify("Não dá para girar aqui.");
        }

        void DropToWorld(ItemInstance item)
        {
            if (!item.data.canDrop) { Notify("Não dá para jogar isto fora."); return; }
            try { owner.Drop(item); }
            catch (System.Exception e) { Debug.LogException(e); }      // um ouvinte com erro não pode deixar o desenho velho na tela
            RefreshAll();
            dirty = false;
            Play(InvSound.DropWorld);
        }

        void OpenInspect(ItemInstance item)
        {
            if (item == null || item.data == null || !item.data.canInspect) return;
            menu.Close();
            inspect.Open(popupLayer, item);
        }
    }
}
