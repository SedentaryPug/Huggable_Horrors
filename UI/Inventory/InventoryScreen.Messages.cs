using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    // Parte "avisos" da tela de inventário. Com a janela aberta, a faixa de mensagens do HUD fica atrás dela; por isso os avisos
    // ("Não cabe.", "Organizado.", missões...) aparecem aqui, por cima da janela, logo acima das mãos.
    public partial class InventoryScreen
    {
        const float MessageSeconds = 2.6f, MessageFade = 0.4f, MessagePad = 14f;

        RectTransform messageRoot;
        CanvasGroup messageGroup;
        Text messageText;
        string messageValue = "";
        float messageUntil;

        /// <summary>Mostra um aviso por cima da janela. Sem efeito com a tela fechada.</summary>
        public void ShowMessage(string text, float seconds = MessageSeconds)
        {
            if (!open || string.IsNullOrEmpty(text)) return;
            messageValue = text;
            messageUntil = Time.unscaledTime + seconds;
            DrawMessage();
        }

        void DrawMessage()
        {
            if (layer == null || window == null) return;
            if (messageRoot == null)
            {
                messageRoot = InvUI.Rect(layer, "message");
                messageGroup = messageRoot.gameObject.AddComponent<CanvasGroup>();
                Image back = InvUI.Img(messageRoot, "back", new Color(0.02f, 0.022f, 0.025f, 0.96f));
                InvUI.Stretch(back.rectTransform);
                messageText = InvUI.Label(messageRoot, "text", "", 15, TextAnchor.MiddleCenter, InvUI.TextColor);
                messageText.verticalOverflow = VerticalWrapMode.Overflow;
                InvUI.Stretch(messageText.rectTransform, MessagePad, 4f, MessagePad, 4f);
            }

            // largura do texto (até a largura da tela do jogador); texto comprido quebra em mais linhas
            messageText.text = messageValue;
            float maxWidth = Mathf.Max(120f, overlay.LogicalSize.x - 24f);
            messageRoot.sizeDelta = new Vector2(maxWidth, 30f);
            float width = Mathf.Min(maxWidth, messageText.preferredWidth + MessagePad * 2f + 2f);
            messageRoot.sizeDelta = new Vector2(width, 30f);
            float height = Mathf.Max(30f, messageText.preferredHeight + 10f);

            // a borda de baixo fica logo acima da faixa das mãos, acompanhando a escala da janela
            float scale = window.localScale.x;
            messageRoot.anchorMin = messageRoot.anchorMax = new Vector2(0.5f, 0.5f);
            messageRoot.pivot = new Vector2(0.5f, 0f);
            messageRoot.sizeDelta = new Vector2(width, height);
            messageRoot.anchoredPosition = new Vector2(0f, -(winH * 0.5f - BarY - 4f) * scale);

            messageRoot.SetAsLastSibling();
            if (cursorRoot != null) cursorRoot.SetAsLastSibling();      // o cursor continua por cima de tudo
            messageGroup.alpha = 1f;
        }

        /// <summary>Todo quadro com a tela aberta: some devagar, e volta se a janela foi montada de novo.</summary>
        void TickMessage()
        {
            float left = messageUntil - Time.unscaledTime;
            if (left <= 0f)
            {
                DestroyMessage();
                return;
            }
            if (messageRoot == null) DrawMessage();
            if (messageGroup != null) messageGroup.alpha = Mathf.Clamp01(left / MessageFade);
        }

        void DestroyMessage()
        {
            if (messageRoot != null) Destroy(messageRoot.gameObject);
            messageRoot = null; messageGroup = null; messageText = null;
        }
    }
}
