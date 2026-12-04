using System;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Botão dentro da tela de inventário. É uma "vista" sem contêiner: o cursor do mouse, o cursor virtual e o D-pad chegam
    /// nele do mesmo jeito que chegam numa grade. Quem aperta é o modo da tela (InventoryScreenMode.Click).
    /// </summary>
    public class ScreenButtonView : ContainerView
    {
        static readonly Color Primary = new Color(0.45f, 0.34f, 0.11f, 1f);
        static readonly Color PrimaryHover = new Color(0.64f, 0.49f, 0.16f, 1f);
        static readonly Color Plain = new Color(0.2f, 0.21f, 0.21f, 1f);
        static readonly Color PlainHover = new Color(0.31f, 0.32f, 0.31f, 1f);
        static readonly Color Warning = new Color(0.52f, 0.13f, 0.1f, 1f);
        static readonly Color WarningHover = new Color(0.68f, 0.18f, 0.13f, 1f);
        static readonly Color Off = new Color(0.12f, 0.125f, 0.13f, 0.95f);

        readonly Image back;
        readonly Text label;
        readonly float height;
        readonly bool primary;
        readonly Action onPress;
        bool enabled = true, hover, warning;
        string blockedReason = "";

        public override float Height { get { return height; } }
        public bool Enabled { get { return enabled; } }

        public ScreenButtonView(InventoryScreen screen, RectTransform parent, float x, float y, float width, float height, string text, bool primary, Action onPress)
            : base(screen, null)
        {
            this.height = height;
            this.primary = primary;
            this.onPress = onPress;
            Root = InvUI.Rect(parent, "Button");
            InvUI.TopLeft(Root, x, y, width, height);
            back = InvUI.Img(Root, "back", Plain);
            InvUI.Stretch(back.rectTransform);
            label = InvUI.Label(Root, "label", text, height >= 36f ? 15 : 12, TextAnchor.MiddleCenter, InvUI.TextColor);
            InvUI.Stretch(label.rectTransform, 4f, 0f, 4f, 0f);
            Rebuild();
        }

        /// <summary>Atualiza o botão. 'reason' é o aviso quando apertam um botão desligado; 'isWarning' pinta de vermelho.</summary>
        public void Set(string text, bool isEnabled, string reason = "", bool isWarning = false)
        {
            label.text = text;
            enabled = isEnabled;
            blockedReason = reason;
            warning = isWarning;
            Rebuild();
        }

        public void Press()
        {
            if (!enabled)
            {
                screen.ModeSound(InvSound.DropReject);
                screen.FxControl(Root, false);
                if (!string.IsNullOrEmpty(blockedReason)) screen.Notify(blockedReason);
                return;
            }
            screen.ModeSound(InvSound.MenuPick);
            screen.FxControl(Root, true);
            if (onPress != null) onPress();
        }

        public override void Rebuild()
        {
            if (!enabled) back.color = Off;
            else if (warning) back.color = hover ? WarningHover : Warning;
            else if (primary) back.color = hover ? PrimaryHover : Primary;
            else back.color = hover ? PlainHover : Plain;
            label.color = enabled ? InvUI.TextColor : InvUI.TextDim;
        }

        public override ItemInstance PickAt(Vector2 screenPoint) { return null; }

        public override void UpdateHover(Vector2 screenPoint, ItemInstance held, int heldRotation)
        {
            bool over = held == null && Contains(screenPoint);
            if (over == hover) return;
            hover = over;
            Rebuild();
        }

        public override void ClearHover()
        {
            if (!hover) return;
            hover = false;
            Rebuild();
        }

        public override TransferResult DropHeld(ItemInstance held, int heldRotation, Vector2 screenPoint) { return TransferResult.Invalid; }

        public override Vector2 EntryPoint(Vector2 from)
        {
            return InvUI.TopLeftToScreen(Root, new Vector2(Root.rect.width * 0.5f, Root.rect.height * 0.5f));
        }
    }
}
