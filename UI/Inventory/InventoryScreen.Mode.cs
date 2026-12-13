using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    // Parte "modos" da tela de inventário: uma janela própria (loja de troca, loja de compra...) que reaproveita cursor, arrasto,
    // menu e efeitos. Quem escreve um modo usa só os métodos daqui. Veja InventoryScreenMode.
    public partial class InventoryScreen
    {
        InventoryScreenMode mode;
        bool relayout;

        public InventoryScreenMode Mode { get { return mode; } }

        /// <summary>Abre a tela num modo (ex.: uma loja). Falso se ela já está aberta ou não pode abrir agora.</summary>
        public bool OpenMode(InventoryScreenMode newMode)
        {
            if (newMode == null || open || !Init()) return false;
            mode = newMode;
            mode.Attach(this);
            relayout = false;
            if (Open()) return true;
            mode = null;
            return false;
        }

        // ------------------------------------------------------------------ janela do modo
        void BuildModeWindow()
        {
            CreateDim();
            tabList.Clear();
            activeTab = InventoryTab.Bag;
            trayColW = 0f;                  // sem a bandeja de remanejo: o modo cria as que quiser
            Vector2 size = mode.WindowSize;
            winW = size.x; winH = size.y;
            CreateWindowFrame();

            titleText = InvUI.Label(window, "title", mode.Title, 16, TextAnchor.MiddleLeft, InvUI.Accent);
            InvUI.TopLeft(titleText.rectTransform, 16f, 6f, winW - 32f, 28f);

            content = InvUI.Rect(window, "content");
            InvUI.Stretch(content);
            mode.Build();

            BuildFx();
            popupLayer = InvUI.Rect(layer, "popup");
            InvUI.Stretch(popupLayer);
            BuildCursor();
        }

        /// <summary>Monta a janela de novo (o modo mudou de leiaute).</summary>
        void Relayout()
        {
            relayout = false;
            CancelPress();
            mouseDragging = false;
            ClearHold();
            menu.CloseAll();
            if (inspect != null) inspect.Close();
            mode.Teardown();
            DestroyWindow();
            BuildWindow();
            openT = 1f;                     // sem repetir a animação de abrir
            ApplyOpenFade();
            dirty = false;
            RefreshAll();
        }

        void CloseMode(InventoryScreenMode closing)
        {
            try { closing.Closing(); }
            catch (Exception e) { Debug.LogException(e); }      // o que ficar para trás é recolhido por FlushManualContainers
            try { closing.Teardown(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        bool ModeAllowsDrop(ContainerView hv)
        {
            if (mode == null || hv == null || held == null) return true;
            string reason;
            if (!mode.CanDrop(held, hv, out reason))
            {
                if (!string.IsNullOrEmpty(reason)) Notify(reason);
                FxShakeHeld();
                return false;
            }
            mode.BeforeDrop(held, hv);
            return true;
        }

        void OpenModeMenu(ItemInstance item)
        {
            List<ItemMenu.Entry> entries = new List<ItemMenu.Entry>();
            mode.BuildMenu(item, entries);
            if (entries.Count > 0) ShowMenu(item.GetName(this), entries);
        }

        // ------------------------------------------------------------------ o que um modo pode usar
        /// <summary>Pai dos elementos da janela (origem no canto superior esquerdo).</summary>
        internal RectTransform ModeRoot { get { return Host; } }
        internal ItemInput ModeInput { get { return input; } }
        /// <summary>Posição do cursor (virtual ou do mouse), em pixels de tela.</summary>
        public Vector2 CursorPoint { get { return cursor; } }

        internal T AddView<T>(T view) where T : ContainerView
        {
            views.Add(view);
            return view;
        }

        /// <summary>Os contêineres do jogador numa aba, empilhados numa coluna. Devolve a altura usada.</summary>
        internal float AddOwnerColumn(float x, float y, float width, float maxHeight, float cell, InventoryTab tab, int listRows)
        {
            return LayoutColumn(owner, x, y, width, maxHeight, cell, false, (int)tab, listRows);
        }

        internal TrayView AddTray(ListContainer list, float x, float y, float width, float height, float cell, string caption, string emptyHint)
        {
            TrayView t = new TrayView(this, list, Host, x, y, width, height, cell);
            t.SetTexts(caption, emptyHint);
            return AddView(t);
        }

        internal void AddInfoPanel(float x, float y, float w, float h) { BuildInfoPanel(x, y, w, h); }

        internal void ShowItemInfo(ItemInstance item) { UpdateInfo(item); }

        internal void SetInfo(string title, string meta, string body)
        {
            if (infoName == null) return;
            infoName.text = title;
            infoMeta.text = meta;
            infoDesc.text = body;
        }

        /// <summary>Redesenha tudo no próximo quadro.</summary>
        internal void Invalidate() { dirty = true; }

        /// <summary>Pede para a janela ser montada de novo no próximo quadro.</summary>
        internal void RequestRelayout() { relayout = true; }

        internal void ModeSound(InvSound sound) { Play(sound); }

        internal void FxControl(RectTransform rt, bool good) { FxTarget(rt, good); }

        /// <summary>Opções comuns a qualquer item do jogador: inspecionar, dividir a pilha, jogar fora.</summary>
        internal void AddItemEntries(List<ItemMenu.Entry> entries, ItemInstance item)
        {
            if (item.data.canInspect) entries.Add(new ItemMenu.Entry("Inspecionar", () => OpenInspect(item)));
            if (item.stack > 1) entries.Add(new ItemMenu.Entry("Dividir pilha", () => SplitStack(item)));
            if (item.container != null && item.container.Owner == owner) CombinarItens.AddEntries(entries, owner, item, AoCombinar);
            if (item.data.canDrop) entries.Add(new ItemMenu.Entry("Jogar fora", () => DropToWorld(item)));
        }
    }
}
