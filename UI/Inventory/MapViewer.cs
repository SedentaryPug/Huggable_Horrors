using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Visualizador da aba Mapa: a imagem do mapa com zoom (roda do mouse / analógico direito) e arrastar para mover
    /// (segurar o botão de pegar e andar com o cursor), e uma seta por jogador na posição e direção dele.
    /// Também guarda os PONTOS DE INTERESSE do jogador (<see cref="MapPins"/>, do grupo): "+ Novo ponto" e toque no mapa para marcar,
    /// escrever a anotação (<see cref="TextEntryPanel"/>), tocar num ponto para ler, Editar e Apagar.
    /// </summary>
    public class MapViewer
    {
        class PinView { public RectTransform rt; public Image ring, dot; public Text num; }
        class Btn { public RectTransform rt; public Image bg; public Text label; public int id; }

        const int BtnNew = 0, BtnEdit = 1, BtnDelete = 2;

        readonly InventoryScreen screen;
        readonly RectTransform view;
        readonly RectTransform content;
        readonly Image mapImage;
        readonly Text message, hint, status;
        readonly List<Image> arrows = new List<Image>();
        float viewW, viewH;
        readonly bool wall;                 // parede da mochila 3D: sem fundo preto, o mapa vira uma folha grampeada no quadro
        float rootW, rootH;
        RectTransform paper;
        Image msgPlate, hintPlate;
        string emptyText;

        // pontos de interesse
        readonly List<PinView> pinViews = new List<PinView>();
        readonly List<Btn> buttons = new List<Btn>();
        readonly Image noteBack, noteDot;
        readonly Text noteText;
        TextEntryPanel editor;
        List<MapPin> pins = new List<MapPin>();
        string mapId = "";
        string pinsRaw = "";
        bool placing;
        int selected = -1, hoverPin = -1;
        float deleteArmedUntil;
        bool dragged;
        Vector2 pressStart;

        ItemInstance current;
        float zoom = 1f;
        Vector2 pan;
        bool panning;
        Vector2 lastCursor;

        public RectTransform Root { get; private set; }

        /// <summary>false: só mostra o mapa (a prévia na mapoteca): sem zoom, arrastar, pontos novos nem botões.</summary>
        public bool Interactive { get; private set; } = true;

        /// <summary>true: o painel de digitação está aberto; o inventário não deve tratar atalhos (veja <see cref="InventoryScreen.CapturingText"/>).</summary>
        public bool Editing { get { return editor != null && editor.IsOpen; } }

        public MapViewer(InventoryScreen screen, RectTransform parent, float x, float y, float w, float h, bool wall = false)
        {
            this.screen = screen;
            this.wall = wall;
            rootW = w; rootH = h;
            Root = InvUI.Rect(parent, "MapViewer");
            InvUI.TopLeft(Root, x, y, w, h);
            if (!wall)
            {
                Image back = InvUI.Img(Root, "back", new Color(0.03f, 0.035f, 0.04f, 0.97f));
                InvUI.Stretch(back.rectTransform);
            }

            viewW = w - 8f; viewH = h - 8f;
            view = InvUI.Rect(Root, "view");
            InvUI.TopLeft(view, 4f, 4f, viewW, viewH);
            view.gameObject.AddComponent<RectMask2D>();

            content = InvUI.Rect(view, "content");
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
            content.pivot = new Vector2(0.5f, 0.5f);
            if (wall) BuildPaper();
            RectTransform img = InvUI.Rect(content, "img");
            InvUI.Stretch(img);
            mapImage = img.gameObject.AddComponent<Image>();
            mapImage.raycastTarget = false;
            mapImage.preserveAspect = false;

            if (wall) msgPlate = InvUI.Img(Root, "msgPlate", new Color(0f, 0f, 0f, 0.6f));
            message = InvUI.Label(Root, "msg", "", wall ? 16 : 13, TextAnchor.MiddleCenter, wall ? new Color(0.96f, 0.92f, 0.82f, 1f) : InvUI.TextDim);
            InvUI.Stretch(message.rectTransform, 30f, 30f, 30f, 30f);
            message.supportRichText = false;
            if (wall) hintPlate = InvUI.Img(Root, "hintPlate", new Color(0f, 0f, 0f, 0.5f));
            hint = InvUI.Label(Root, "hint", "", 11, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, wall ? 0.8f : 0.45f));
            status = InvUI.Label(Root, "status", "", 11, TextAnchor.UpperRight, new Color(1f, 0.85f, 0.4f, 0.85f));

            // faixa com a anotação do ponto selecionado (ou sob o cursor)
            noteBack = InvUI.Img(Root, "noteBack", new Color(0.04f, 0.045f, 0.05f, 0.92f));
            noteDot = InvUI.Img(noteBack.transform, "dot", Color.white, MapPins.Circle);
            InvUI.TopLeft(noteDot.rectTransform, 10f, 15f, 18f, 18f);
            noteText = InvUI.Label(noteBack.transform, "text", "", 14, TextAnchor.MiddleLeft, InvUI.TextColor);
            noteText.supportRichText = false;
            noteBack.gameObject.SetActive(false);

            // botões
            MakeButton(BtnNew, 8f, 6f, 132f);
            MakeButton(BtnEdit, 146f, 6f, 70f);
            MakeButton(BtnDelete, 222f, 6f, 96f);

            ApplySize(w, h);
            editor = new TextEntryPanel(Root, w, h);
            UpdateHint();
        }

        /// <summary>Posiciona o que depende do tamanho da área (a área muda de tamanho quando a mochila 3D a encaixa na parede).</summary>
        void ApplySize(float w, float h)
        {
            rootW = w; rootH = h;
            viewW = w - 8f; viewH = h - 8f;
            InvUI.TopLeft(view, 4f, 4f, viewW, viewH);
            InvUI.TopLeft(hint.rectTransform, 12f, h - 24f, w - 24f, 18f);
            InvUI.TopLeft(status.rectTransform, 12f, 8f, w - 24f, 18f);
            InvUI.TopLeft(noteBack.rectTransform, 8f, h - 76f, w - 16f, 48f);
            InvUI.TopLeft(noteText.rectTransform, 38f, 2f, w - 16f - 48f, 44f);
            if (hintPlate != null) InvUI.TopLeft(hintPlate.rectTransform, 8f, h - 28f, w - 16f, 24f);
            if (msgPlate != null) InvUI.Stretch(msgPlate.rectTransform, w * 0.12f, h * 0.34f, w * 0.12f, h * 0.34f);
        }

        /// <summary>
        /// Mochila 3D: encaixa a área do mapa num retângulo da tela (pixels), o do quadro de cortiça na parede. Só vale com o mapa
        /// criado como <c>wall</c>. O painel de digitação é refeito se o tamanho mudou (e não está aberto).
        /// </summary>
        public void PlaceOnScreen(Rect r)
        {
            if (Root == null || r.width < 40f || r.height < 40f) return;
            float s = Mathf.Max(0.0001f, Root.lossyScale.x);
            float w = r.width / s, h = r.height / s;
            if ((Mathf.Abs(w - rootW) > 1f || Mathf.Abs(h - rootH) > 1f) && !Editing)
            {
                ApplySize(w, h);
                if (editor != null) editor.Destroy();
                editor = new TextEntryPanel(Root, w, h);
            }
            Root.pivot = new Vector2(0.5f, 0.5f);
            Root.sizeDelta = new Vector2(rootW, rootH);
            Root.position = new Vector3(r.center.x, r.center.y, Root.position.z);
        }

        // ------------------------------------------------------------------ a folha grampeada (parede da mochila 3D)
        void BuildPaper()
        {
            paper = InvUI.Rect(content, "folha");
            InvUI.Stretch(paper, -10f, -10f, -10f, -10f);
            Image sombra = InvUI.Img(paper, "sombra", new Color(0f, 0f, 0f, 0.38f));
            InvUI.Stretch(sombra.rectTransform, 6f, 6f, -6f, -6f);
            Image folha = InvUI.Img(paper, "papel", new Color(0.93f, 0.89f, 0.78f, 1f));
            InvUI.Stretch(folha.rectTransform);
            Staple(0f, 1f, -32f);
            Staple(1f, 1f, 32f);
            Staple(0f, 0f, 32f);
            Staple(1f, 0f, -32f);
        }

        void Staple(float ax, float ay, float rot)
        {
            float ox = ax < 0.5f ? 14f : -14f, oy = ay < 0.5f ? 14f : -14f;
            for (int k = 0; k < 2; k++)
            {
                Image g = InvUI.Img(paper, k == 0 ? "grampoSombra" : "grampo", k == 0 ? new Color(0f, 0f, 0f, 0.5f) : new Color(0.74f, 0.75f, 0.79f, 1f));
                RectTransform rt = g.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(24f, 7f);
                rt.anchoredPosition = new Vector2(ox, oy) + (k == 0 ? new Vector2(2f, -2f) : Vector2.zero);
                rt.localEulerAngles = new Vector3(0f, 0f, rot);
            }
        }

        void MakeButton(int id, float x, float y, float w)
        {
            Btn b = new Btn();
            b.id = id;
            b.bg = InvUI.Img(Root, "btn" + id, new Color(0.16f, 0.17f, 0.18f, 0.95f));
            b.rt = b.bg.rectTransform;
            InvUI.TopLeft(b.rt, x, y, w, 24f);
            b.label = InvUI.Label(b.rt, "t", "", 12, TextAnchor.MiddleCenter, InvUI.TextColor);
            b.label.supportRichText = false;
            InvUI.Stretch(b.label.rectTransform);
            buttons.Add(b);
        }

        public bool Contains(Vector2 screenPoint) { return InvUI.Hit(view, screenPoint); }

        /// <summary>Mostra o mapa de um item (nulo = nenhum). Trocar de mapa volta o zoom e a posição.</summary>
        public void Show(ItemInstance item, string emptyMessage = null)
        {
            emptyText = emptyMessage;
            if (item != current)
            {
                current = item; zoom = 1f; pan = Vector2.zero; panning = false;
                placing = false; selected = -1; hoverPin = -1; pinsRaw = null;
                mapId = current != null && current.data != null ? current.data.Id : "";
            }
            ItemMapInfo info = current != null && current.data != null ? current.data.map : null;
            bool has = info != null && info.HasImage;
            mapImage.gameObject.SetActive(has);
            if (paper != null) paper.gameObject.SetActive(has);
            if (msgPlate != null) msgPlate.gameObject.SetActive(!has);
            if (hintPlate != null) hintPlate.gameObject.SetActive(has && Interactive);
            if (has)
            {
                mapImage.sprite = info.image;
                mapImage.color = Color.white;
            }
            message.gameObject.SetActive(!has);
            message.text = current == null
                ? (emptyText ?? "Nenhum mapa ainda.\nOs mapas que você encontrar ficam guardados aqui.")
                : "Este mapa não tem imagem.\n(Item > Mapa > Image)";
            hint.gameObject.SetActive(has && Interactive);
            Layout();
        }

        /// <summary>Liga/desliga a interação (desligada = prévia: só mostra o mapa).</summary>
        public void SetInteractive(bool value)
        {
            if (Interactive == value) return;
            Interactive = value;
            if (!value) { placing = false; panning = false; selected = -1; hoverPin = -1; }
            ItemMapInfo info = current != null && current.data != null ? current.data.map : null;
            bool has = info != null && info.HasImage;
            hint.gameObject.SetActive(has && value);
            if (hintPlate != null) hintPlate.gameObject.SetActive(has && value);
            Layout();
        }

        Vector2 FitSize()
        {
            ItemMapInfo info = current != null && current.data != null ? current.data.map : null;
            if (info == null || !info.HasImage) return Vector2.zero;
            Rect r = info.image.rect;
            float m = wall ? 40f : 0f;         // a folha grampeada e os grampos ficam dentro da área
            float s = Mathf.Min(Mathf.Max(1f, viewW - m) / Mathf.Max(1f, r.width), Mathf.Max(1f, viewH - m) / Mathf.Max(1f, r.height));
            return new Vector2(r.width * s, r.height * s);
        }

        void Layout()
        {
            Vector2 fit = FitSize();
            SyncPins();
            if (fit == Vector2.zero) { UpdateArrows(Vector2.zero); UpdatePins(Vector2.zero); UpdateToolbar(false); return; }
            Vector2 size = fit * zoom;
            // limita o arrasto: a imagem não foge da janela (se ela é menor que a janela num eixo, fica centralizada nele)
            float mx = Mathf.Max(0f, (size.x - viewW) * 0.5f), my = Mathf.Max(0f, (size.y - viewH) * 0.5f);
            pan.x = Mathf.Clamp(pan.x, -mx, mx);
            pan.y = Mathf.Clamp(pan.y, -my, my);
            content.sizeDelta = size;
            content.anchoredPosition = pan;
            UpdateArrows(size);
            UpdatePins(size);
            UpdateToolbar(Interactive);
        }

        void UpdateArrows(Vector2 size)
        {
            ItemMapInfo info = current != null && current.data != null ? current.data.map : null;
            bool show = info != null && info.HasImage && info.showPlayers;
            PlayerContext self = screen.Player;
            int used = 0;
            bool selfInside = false;
            string statusText = "";

            if (show)
            {
                for (int i = 0; i < PlayerContext.All.Count; i++)
                {
                    PlayerContext p = PlayerContext.All[i];
                    if (p == null || !p.gameObject.activeInHierarchy) continue;
                    Vector2 uv = info.Normalize(p.transform.position);
                    bool inside = uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
                    if (p == self) selfInside = inside;
                    if (!inside) continue;

                    Image arrow = ArrowAt(used++);
                    bool mine = p == self;
                    arrow.color = mine ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(0.5f, 0.8f, 1f, 0.9f);
                    RectTransform rt = arrow.rectTransform;
                    float sz = mine ? 26f : 20f;
                    rt.sizeDelta = new Vector2(sz, sz);
                    rt.anchoredPosition = new Vector2((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y);
                    rt.localRotation = Quaternion.Euler(0f, 0f, -p.transform.eulerAngles.y);
                    if (mine) rt.SetAsLastSibling();
                }
                if (!selfInside && self != null) statusText = "Você está fora da área deste mapa";
            }
            for (int i = used; i < arrows.Count; i++) arrows[i].gameObject.SetActive(false);
            status.text = statusText;
        }

        Image ArrowAt(int i)
        {
            while (arrows.Count <= i)
            {
                Image a = InvUI.Img(content, "arrow" + arrows.Count, Color.white, InvUI.Arrow);
                a.rectTransform.anchorMin = a.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                a.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                arrows.Add(a);
            }
            arrows[i].gameObject.SetActive(true);
            return arrows[i];
        }

        // ------------------------------------------------------------------ pontos de interesse
        /// <summary>Relê os pontos se mudaram (outro jogador editou, carregou um save...).</summary>
        void SyncPins()
        {
            string raw = string.IsNullOrEmpty(mapId) ? "" : MapPins.Raw(mapId);
            if (pinsRaw != null && string.Equals(raw, pinsRaw)) return;
            pinsRaw = raw;
            pins = MapPins.Parse(raw);
            if (selected >= pins.Count) selected = -1;
        }

        void SavePins()
        {
            if (string.IsNullOrEmpty(mapId)) return;
            pinsRaw = MapPins.Save(mapId, pins);
        }

        PinView PinViewAt(int i)
        {
            while (pinViews.Count <= i)
            {
                PinView v = new PinView();
                v.ring = InvUI.Img(content, "pin" + pinViews.Count, Color.white, MapPins.Circle);
                v.rt = v.ring.rectTransform;
                v.rt.anchorMin = v.rt.anchorMax = new Vector2(0.5f, 0.5f);
                v.rt.pivot = new Vector2(0.5f, 0.5f);
                v.dot = InvUI.Img(v.rt, "dot", Color.red, MapPins.Circle);
                InvUI.Stretch(v.dot.rectTransform, 3f, 3f, 3f, 3f);
                v.num = InvUI.Label(v.rt, "n", "", 12, TextAnchor.MiddleCenter, Color.black);
                v.num.supportRichText = false;
                v.num.horizontalOverflow = HorizontalWrapMode.Overflow;
                InvUI.Stretch(v.num.rectTransform);
                pinViews.Add(v);
            }
            pinViews[i].rt.gameObject.SetActive(true);
            return pinViews[i];
        }

        void UpdatePins(Vector2 size)
        {
            bool show = size != Vector2.zero;
            int n = show ? pins.Count : 0;
            for (int i = 0; i < n; i++)
            {
                MapPin p = pins[i];
                PinView v = PinViewAt(i);
                bool sel = i == selected, hov = i == hoverPin;
                float sz = sel ? 32f : (hov ? 30f : 26f);
                v.rt.sizeDelta = new Vector2(sz, sz);
                v.rt.anchoredPosition = new Vector2((p.x - 0.5f) * size.x, (p.y - 0.5f) * size.y);
                v.ring.color = sel ? InvUI.Accent : new Color(1f, 1f, 1f, hov ? 1f : 0.9f);
                v.dot.color = MapPins.Palette[Mathf.Clamp(p.color, 0, MapPins.Palette.Length - 1)];
                v.num.text = (i + 1).ToString();
                v.num.color = Color.black;
                if (sel) v.rt.SetAsLastSibling();
            }
            for (int i = n; i < pinViews.Count; i++) pinViews[i].rt.gameObject.SetActive(false);
            UpdateNote();
        }

        void UpdateNote()
        {
            int i = selected >= 0 ? selected : hoverPin;
            if (i < 0 || i >= pins.Count) { noteBack.gameObject.SetActive(false); return; }
            MapPin p = pins[i];
            noteBack.gameObject.SetActive(true);
            noteDot.color = MapPins.Palette[Mathf.Clamp(p.color, 0, MapPins.Palette.Length - 1)];
            noteText.text = (i + 1) + "  —  " + (string.IsNullOrEmpty(p.text) ? "(sem anotação)" : p.text);
        }

        void UpdateToolbar(bool hasMap)
        {
            Btn bn = buttons[BtnNew], be = buttons[BtnEdit], bd = buttons[BtnDelete];
            bn.rt.gameObject.SetActive(hasMap);
            bool sel = hasMap && selected >= 0 && selected < pins.Count;
            be.rt.gameObject.SetActive(sel);
            bd.rt.gameObject.SetActive(sel);
            bn.label.text = placing ? "Marcando… (cancelar)" : (pins.Count >= MapPins.MaxPerMap ? "Limite de pontos" : "+ Novo ponto");
            be.label.text = "Editar";
            bd.label.text = Time.unscaledTime < deleteArmedUntil ? "Apagar mesmo?" : "Apagar";
            UpdateHint();
        }

        void UpdateHint()
        {
            hint.text = placing
                ? "Toque no mapa para marcar o ponto  •  Roda: zoom"
                : "Roda: zoom  •  Segure e arraste: mover  •  Toque num ponto: ler a anotação" + (wall ? "  •  Mapoteca (à esquerda): trocar o mapa" : "");
        }

        Btn ButtonAt(Vector2 cursor)
        {
            for (int i = 0; i < buttons.Count; i++)
                if (buttons[i].rt.gameObject.activeSelf && InvUI.Hit(buttons[i].rt, cursor)) return buttons[i];
            return null;
        }

        int PinAt(Vector2 cursor)
        {
            for (int i = Mathf.Min(pins.Count, pinViews.Count) - 1; i >= 0; i--)
                if (pinViews[i].rt.gameObject.activeSelf && InvUI.Hit(pinViews[i].rt, cursor)) return i;
            return -1;
        }

        void ClickButton(Btn b)
        {
            switch (b.id)
            {
                case BtnNew:
                    if (placing) placing = false;
                    else if (pins.Count < MapPins.MaxPerMap) { placing = true; selected = -1; }
                    break;
                case BtnEdit:
                    if (selected >= 0 && selected < pins.Count) BeginEdit(selected, 0f, 0f);
                    break;
                case BtnDelete:
                    if (selected < 0 || selected >= pins.Count) break;
                    if (Time.unscaledTime < deleteArmedUntil)
                    {
                        pins.RemoveAt(selected);
                        selected = -1;
                        deleteArmedUntil = 0f;
                        SavePins();
                    }
                    else deleteArmedUntil = Time.unscaledTime + 2.5f;
                    break;
            }
            Layout();
        }

        /// <summary>Abre o painel de digitação: índice >= 0 edita aquele ponto; -1 cria um ponto novo em (nx, ny).</summary>
        void BeginEdit(int index, float nx, float ny)
        {
            bool pad = screen.Player != null && screen.Player.Input != null && screen.Player.Input.IsGamepad;
            MapPin existing = index >= 0 && index < pins.Count ? pins[index] : null;
            string title = existing != null ? "Anotação do ponto " + (index + 1) : "Novo ponto " + (pins.Count + 1) + " — escreva a anotação";
            editor.Begin(title, existing != null ? existing.text : "", MapPins.MaxText, existing != null ? existing.color : 0, pad,
                delegate (string t, int c)
                {
                    if (existing != null) { existing.text = t; existing.color = c; selected = index; }
                    else if (pins.Count < MapPins.MaxPerMap)
                    {
                        MapPin p = new MapPin();
                        p.x = nx; p.y = ny; p.text = t; p.color = c;
                        pins.Add(p);
                        selected = pins.Count - 1;
                    }
                    SavePins();
                    Layout();
                },
                delegate { Layout(); });
        }

        /// <summary>Ponto de tela -> posição normalizada na imagem do mapa (0..1, y para cima). false se fora da imagem.</summary>
        bool ToUV(Vector2 cursor, out float u, out float v)
        {
            u = v = 0f;
            Vector2 local;
            Vector2 size = content.rect.size;
            if (size.x < 1f || size.y < 1f || !InvUI.ToTopLeftLocal(content, cursor, out local)) return false;
            u = local.x / size.x;
            v = 1f - local.y / size.y;
            return u >= 0f && u <= 1f && v >= 0f && v <= 1f;
        }

        void Tap(Vector2 cursor)
        {
            if (placing)
            {
                float u, v;
                if (ToUV(cursor, out u, out v)) { placing = false; BeginEdit(-1, u, v); }
                return;
            }
            int i = PinAt(cursor);
            selected = i;
            deleteArmedUntil = 0f;
        }

        /// <summary>
        /// Chamado a cada quadro com a tela aberta. 'pressed'/'held' = botão de pegar; 'zoomStep' = roda do mouse ou analógico direito
        /// (só o sinal importa).
        /// </summary>
        public void Tick(Vector2 cursor, bool pressed, bool held, float zoomStep)
        {
            if (current == null || FitSize() == Vector2.zero) { lastCursor = cursor; return; }
            if (!Interactive) { hoverPin = -1; panning = false; lastCursor = cursor; Layout(); return; }
            bool inside = Contains(cursor);
            Btn btn = ButtonAt(cursor);

            hoverPin = (btn == null && inside && !panning) ? PinAt(cursor) : -1;
            for (int i = 0; i < buttons.Count; i++)
            {
                Btn b = buttons[i];
                bool on = b == btn;
                bool armed = b.id == BtnDelete && Time.unscaledTime < deleteArmedUntil;
                Color c = armed ? new Color(0.5f, 0.2f, 0.2f, 1f) : new Color(0.16f, 0.17f, 0.18f, 0.95f);
                if (b.id == BtnNew && placing) c = InvUI.Accent * 0.7f;
                if (on) c = Color.Lerp(c, InvUI.Accent, 0.5f);
                c.a = 0.97f;
                b.bg.color = c;
            }

            if (pressed && btn != null) ClickButton(btn);
            else if (pressed && inside) { panning = true; dragged = false; pressStart = cursor; lastCursor = cursor; }

            if (!held)
            {
                // soltou sem ter arrastado: foi um toque (marcar ponto / escolher ponto)
                if (panning && !dragged && inside) Tap(cursor);
                panning = false;
            }

            if (panning)
            {
                if (!dragged && (cursor - pressStart).magnitude > 8f * Mathf.Max(1f, Screen.height / 1080f))
                {
                    dragged = true;
                    lastCursor = cursor;
                }
                if (dragged)
                {
                    float k = Mathf.Max(0.0001f, view.lossyScale.x);
                    pan += (cursor - lastCursor) / k;
                }
            }
            lastCursor = cursor;

            if (inside && Mathf.Abs(zoomStep) > 0.01f)
            {
                float old = zoom;
                zoom = Mathf.Clamp(zoom * (zoomStep > 0f ? 1.18f : 1f / 1.18f), 1f, 6f);
                if (!Mathf.Approximately(old, zoom))
                {
                    // o ponto sob o cursor continua sob o cursor
                    Vector2 local;
                    if (InvUI.ToTopLeftLocal(view, cursor, out local))
                    {
                        Vector2 p = new Vector2(local.x - viewW * 0.5f, -(local.y - viewH * 0.5f));
                        pan = p - (p - pan) * (zoom / old);
                    }
                }
            }
            Layout();
        }

        /// <summary>Com o painel de digitação aberto: o inventário chama isto no lugar de <see cref="Tick"/>. Devolve true se o cursor deve ir para 'moveTo'.</summary>
        public bool TickEditor(Vector2 cursor, bool click, bool pad, Vector2Int nav, bool padCancel, int colorStep, out Vector2 moveTo)
        {
            moveTo = cursor;
            if (editor == null) return false;
            return editor.Tick(cursor, click, pad, nav, padCancel, colorStep, out moveTo);
        }

        /// <summary>Atualiza só as setas (os jogadores andam enquanto o inventário está aberto).</summary>
        public void Refresh() { Layout(); }

        public void Destroy()
        {
            if (editor != null) editor.Destroy();
            if (Root != null) Object.Destroy(Root.gameObject);
        }
    }
}
