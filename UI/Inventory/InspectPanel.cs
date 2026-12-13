using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Janela de inspeção: mostra o modelo 3D do item (girar, aproximar) e deixa interagir com os InspectHotspot dele.
    /// A descrição é a do jogador que inspeciona e se atualiza quando o item muda (flags ligadas pelos hotspots).
    /// </summary>
    public class InspectPanel
    {
        readonly InventoryScreen screen;
        readonly InspectStudio studio;

        RectTransform root, imageRect, panelRt;
        RawImage raw;
        Text nameText, descText, hoverText, messageText;
        ItemInstance item;
        bool pressing;
        bool projected;                 // true: o painel está na folha 3D do projetor (screen.InspectSurface), não na tela
        float dragDistance;
        string message = "";

        public bool IsOpen { get { return root != null; } }

        public InspectPanel(InventoryScreen screen, int playerIndex)
        {
            this.screen = screen;
            studio = new InspectStudio(playerIndex);
        }

        public void Open(RectTransform layer, ItemInstance target)
        {
            Close();
            item = target;
            message = "";
            projected = screen.InspectOnProjector && screen.InspectSurface != null && screen.InspectSurfaceHit != null;
            studio.Transparent = projected;
            if (!studio.Show(item)) { projected = false; return; }

            if (projected) BuildProjected(screen.InspectSurface);
            else BuildOverlay(layer);
            Refresh();
        }

        void BuildOverlay(RectTransform layer)
        {
            root = InvUI.Rect(layer, "InspectPanel");
            InvUI.Stretch(root);
            Image dim = InvUI.Img(root, "dim", new Color(0f, 0f, 0f, 0.6f));
            InvUI.Stretch(dim.rectTransform);

            RectTransform panel = InvUI.Rect(root, "panel");
            panelRt = panel;
            float scale = Mathf.Min(1f, (layer.rect.width - 16f) / 920f, (layer.rect.height - 16f) / 560f);
            InvUI.Center(panel, 920f, 560f);
            panel.localScale = new Vector3(scale, scale, 1f);
            Image bg = InvUI.Img(panel, "bg", InvUI.Panel);
            InvUI.Stretch(bg.rectTransform);

            imageRect = InvUI.Rect(panel, "view");
            InvUI.TopLeft(imageRect, 20f, 20f, 520f, 520f);
            GameObject rg = new GameObject("raw", typeof(RectTransform));
            rg.transform.SetParent(imageRect, false);
            raw = rg.AddComponent<RawImage>();
            raw.texture = studio.Texture;
            raw.raycastTarget = false;
            InvUI.Stretch(raw.rectTransform);

            nameText = InvUI.Label(panel, "name", "", 18, TextAnchor.UpperLeft, InvUI.Accent);
            InvUI.TopLeft(nameText.rectTransform, 560f, 20f, 340f, 56f);
            descText = InvUI.Label(panel, "desc", "", 14, TextAnchor.UpperLeft, InvUI.TextColor);
            InvUI.TopLeft(descText.rectTransform, 560f, 84f, 340f, 280f);
            messageText = InvUI.Label(panel, "msg", "", 13, TextAnchor.UpperLeft, new Color(0.85f, 0.8f, 0.6f, 1f));
            InvUI.TopLeft(messageText.rectTransform, 560f, 372f, 340f, 90f);
            Text hint = InvUI.Label(panel, "hint", screen.InspectHint, 11, TextAnchor.LowerLeft, InvUI.TextDim);
            InvUI.TopLeft(hint.rectTransform, 560f, 470f, 340f, 70f);

            hoverText = InvUI.Label(panel, "hover", "", 13, TextAnchor.MiddleCenter, Color.white);
            hoverText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.95f);
            InvUI.Center(hoverText.rectTransform, 260f, 24f);
            hoverText.gameObject.SetActive(false);
        }

        /// <summary>
        /// Versão "projetada": vive no Canvas World Space da folha do projetor. Sem fundo escuro (é a folha de papel), o objeto à esquerda
        /// com uma sombra dele ao fundo, e a descrição ao lado em tinta escura. Textos maiores porque a folha aparece pequena na tela.
        /// </summary>
        void BuildProjected(RectTransform surface)
        {
            Color tinta = new Color(0.12f, 0.08f, 0.05f, 1f);
            Color tintaForte = new Color(0.42f, 0.10f, 0.06f, 1f);
            Color tintaFraca = new Color(0.26f, 0.19f, 0.13f, 0.9f);

            root = InvUI.Rect(surface, "InspectPanel");
            InvUI.Stretch(root);
            RectTransform panel = InvUI.Rect(root, "panel");
            panelRt = panel;
            InvUI.Center(panel, 920f, 560f);

            // a sombra: a mesma imagem do objeto, em preto e translúcida, maior e deslocada, atrás dele
            RectTransform sh = InvUI.Rect(panel, "shadow");
            InvUI.TopLeft(sh, 34f, 52f, 504f, 504f);
            RawImage rs = sh.gameObject.AddComponent<RawImage>();
            rs.texture = studio.Texture;
            rs.color = new Color(0f, 0f, 0f, 0.34f);
            rs.raycastTarget = false;

            imageRect = InvUI.Rect(panel, "view");
            InvUI.TopLeft(imageRect, 20f, 40f, 480f, 480f);
            GameObject rg = new GameObject("raw", typeof(RectTransform));
            rg.transform.SetParent(imageRect, false);
            raw = rg.AddComponent<RawImage>();
            raw.texture = studio.Texture;
            raw.raycastTarget = false;
            InvUI.Stretch(raw.rectTransform);

            Image linha = InvUI.Img(panel, "linha", new Color(tinta.r, tinta.g, tinta.b, 0.3f));
            InvUI.TopLeft(linha.rectTransform, 536f, 44f, 2f, 472f);

            nameText = InvUI.Label(panel, "name", "", 30, TextAnchor.UpperLeft, tintaForte);
            InvUI.TopLeft(nameText.rectTransform, 560f, 40f, 340f, 84f);
            descText = InvUI.Label(panel, "desc", "", 20, TextAnchor.UpperLeft, tinta);
            InvUI.TopLeft(descText.rectTransform, 560f, 130f, 340f, 250f);
            messageText = InvUI.Label(panel, "msg", "", 18, TextAnchor.UpperLeft, new Color(0.35f, 0.2f, 0.05f, 1f));
            InvUI.TopLeft(messageText.rectTransform, 560f, 386f, 340f, 86f);
            Text hint = InvUI.Label(panel, "hint", screen.InspectHint, 14, TextAnchor.LowerLeft, tintaFraca);
            InvUI.TopLeft(hint.rectTransform, 560f, 474f, 340f, 56f);

            hoverText = InvUI.Label(panel, "hover", "", 20, TextAnchor.MiddleCenter, tintaForte);
            InvUI.Center(hoverText.rectTransform, 320f, 30f);
            hoverText.gameObject.SetActive(false);
        }

        void Refresh()
        {
            if (item == null) return;
            nameText.text = item.GetName(screen);
            descText.text = item.GetDescription(screen);
            messageText.text = message;
        }

        public void Close()
        {
            studio.Hide();
            if (root != null) Object.Destroy(root.gameObject);
            root = null; item = null; pressing = false; projected = false;
            panelRt = null;
        }

        /// <summary>Devolve false quando a janela deve fechar.</summary>
        public bool Tick(ItemInput input, Vector2 cursor, float dt)
        {
            if (!IsOpen) return false;
            if (ItemInput.Pressed(input.Cancel) || ItemInput.Pressed(input.Toggle) || ItemInput.Pressed(input.ToggleBag) || ItemInput.Pressed(input.Secondary)) { Close(); return false; }

            // o item pode ter sumido do inventário (usado, jogado fora por outro sistema)
            if (item.container == null) { Close(); return false; }

            bool over = false;
            Vector2 nrm = Vector2.zero;
            Vector3 wp = Vector3.zero;          // (projetada) onde o cursor cai na folha, no mundo
            if (projected)
            {
                if (screen.InspectSurfaceHit != null && screen.InspectSurfaceHit(cursor, out wp))
                {
                    Vector2 p = imageRect.InverseTransformPoint(wp);
                    Rect r = imageRect.rect;
                    if (r.Contains(p))
                    {
                        over = true;
                        nrm = new Vector2((p.x - r.xMin) / r.width, (p.y - r.yMin) / r.height);
                    }
                }
            }
            else
            {
                over = InvUI.Hit(imageRect, cursor);
                if (over)
                {
                    Vector2 p;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(imageRect, cursor, null, out p);
                    Rect r = imageRect.rect;
                    nrm = new Vector2((p.x - r.xMin) / r.width, (p.y - r.yMin) / r.height);
                }
            }

            // girar: arrastar com o mouse ou analógico direito
            Vector2 delta = input.UsesMouse ? ItemInput.Vec(input.CursorDelta) : Vector2.zero;
            if (ItemInput.Pressed(input.Select) && over) { pressing = true; dragDistance = 0f; }
            if (pressing && ItemInput.Held(input.Select))
            {
                dragDistance += delta.magnitude;
                if (dragDistance > 3f) studio.Rotate(-delta.x * 0.4f, delta.y * 0.4f);
            }
            Vector2 rs = ItemInput.Vec(input.RightStick);
            if (rs.sqrMagnitude > 0.04f) studio.Rotate(-rs.x * 170f * dt, rs.y * 170f * dt);
            // teclado / D-pad: setas giram o modelo
            Vector2 navRot = new Vector2((ItemInput.Held(input.NavRight) ? 1f : 0f) - (ItemInput.Held(input.NavLeft) ? 1f : 0f),
                                         (ItemInput.Held(input.NavUp) ? 1f : 0f) - (ItemInput.Held(input.NavDown) ? 1f : 0f));
            if (navRot.sqrMagnitude > 0f) studio.Rotate(-navRot.x * 170f * dt, navRot.y * 170f * dt);

            // aproximar / afastar
            float scroll = ItemInput.Vec(input.Scroll).y;
            if (Mathf.Abs(scroll) > 0.01f) studio.Zoom(Mathf.Sign(scroll) * 0.08f);
            if (ItemInput.Held(input.Rotate)) studio.Zoom(0.9f * dt);
            if (ItemInput.Held(input.Inspect)) studio.Zoom(-0.9f * dt);

            // hotspots
            InspectHotspot hs = (over && !(pressing && dragDistance > 6f)) ? studio.Raycast(nrm, item) : null;
            if (hs != null)
            {
                hoverText.gameObject.SetActive(true);
                hoverText.text = hs.label;
                Vector2 lp;
                if (projected) lp = ((RectTransform)hoverText.rectTransform.parent).InverseTransformPoint(wp);
                else RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hoverText.rectTransform.parent, cursor, null, out lp);
                hoverText.rectTransform.anchoredPosition = lp + new Vector2(0f, projected ? 34f : 26f);
            }
            else hoverText.gameObject.SetActive(false);

            if (ItemInput.Released(input.Select))
            {
                if (pressing && dragDistance <= 6f && hs != null)
                {
                    string msg = hs.Activate(item, screen.Owner);
                    if (!string.IsNullOrEmpty(msg)) message = msg;
                    Refresh();
                }
                pressing = false;
            }

            // a descrição pode mudar sozinha (sanidade, variáveis): atualiza com calma
            if (Time.frameCount % 15 == 0) Refresh();
            return true;
        }
    }
}
