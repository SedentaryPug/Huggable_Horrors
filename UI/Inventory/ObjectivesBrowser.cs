using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// A aba Objetivos do inventário, agora a ESCRIVANINHA: à esquerda uma folha de papel com os objetivos (em andamento, concluídos,
    /// falhos; somente leitura, igual para todos) e à direita as anotações do próprio jogador, papelzinhos coloridos que se criam,
    /// editam e apagam (digitação pelo <see cref="TextEntryPanel"/>). As anotações são do grupo e vão para o save (<see cref="PlayerNotes"/>).
    /// A lista de objetivos se atualiza sozinha quando um muda; as anotações, quando alguém as altera.
    /// </summary>
    public class ObjectivesBrowser
    {
        const string DimHex = "#6B5F4E";
        const string DoneHex = "#2F7A3C";
        const string FailHex = "#A8382B";
        const string HeadHex = "#7A4A12";

        const int BtnNew = 0, BtnEdit = 1, BtnDelete = 2;
        const float Pad = 10f, Gap = 12f, ScrollStep = 54f;

        static readonly Color DeskColor = new Color(0.07f, 0.20f, 0.22f, 0.98f);
        static readonly Color PaperColor = new Color(0.93f, 0.89f, 0.79f, 1f);
        static readonly Color InkColor = new Color(0.17f, 0.13f, 0.09f, 1f);
        static readonly Color CreamColor = new Color(0.95f, 0.91f, 0.80f, 1f);
        static readonly Color WoodColor = new Color(0.36f, 0.23f, 0.13f, 0.97f);

        class Btn { public RectTransform rt; public Image bg; public Text label; public int id; }

        class Card
        {
            public RectTransform rt;
            public Image back, border;
            public float y, h;
            public Color baseColor;
        }

        readonly InventoryScreen screen;
        readonly List<ObjectiveEntry> scratch = new List<ObjectiveEntry>();
        readonly List<Btn> buttons = new List<Btn>();
        readonly List<Card> cards = new List<Card>();
        readonly List<PlayerNote> notes = new List<PlayerNote>();
        readonly TextEntryPanel editor;

        RectTransform root, sheet, sheetView, sheetContent, notesView, notesContent;
        Text sheetTitle, sheetSummary, sheetText, notesTitle, notesCount, emptyNotes, status;
        float sheetW, noteW;
        float sheetScroll, notesScroll, sheetContentH, notesContentH;
        bool objDirty = true;
        string notesRaw = "\u0001";                 // nunca igual a um JSON de verdade: força a primeira leitura
        int selected = -1;
        float deleteArmedUntil;
        float statusUntil;

        public bool Editing { get { return editor != null && editor.IsOpen; } }

        public ObjectivesBrowser(InventoryScreen screen, RectTransform parent, float x, float y, float w, float h)
        {
            this.screen = screen;
            root = InvUI.Rect(parent, "Escrivaninha");
            InvUI.TopLeft(root, x, y, w, h);
            Image desk = InvUI.Img(root, "mesa", DeskColor);
            InvUI.Stretch(desk.rectTransform);
            Image edge = InvUI.Img(root, "borda", WoodColor);
            InvUI.TopLeft(edge.rectTransform, 0f, 0f, w, 4f);

            // ---- a folha dos objetivos (esquerda)
            sheetW = Mathf.Floor((w - 2f * Pad - Gap) * 0.46f);
            float sheetH = h - 2f * Pad;
            Image shadow = InvUI.Img(root, "sombra", new Color(0f, 0f, 0f, 0.28f));
            InvUI.TopLeft(shadow.rectTransform, Pad + 4f, Pad + 5f, sheetW, sheetH);
            sheet = InvUI.Rect(root, "folha");
            InvUI.TopLeft(sheet, Pad, Pad, sheetW, sheetH);
            Image paper = InvUI.Img(sheet, "papel", PaperColor);
            InvUI.Stretch(paper.rectTransform);
            Image margin = InvUI.Img(sheet, "margem", new Color(0.78f, 0.30f, 0.26f, 0.35f));
            InvUI.TopLeft(margin.rectTransform, 12f, 0f, 2f, sheetH);

            sheetTitle = InvUI.Paper(InvUI.Label(sheet, "titulo", "Objetivos", 22, TextAnchor.MiddleLeft, InkColor));
            InvUI.TopLeft(sheetTitle.rectTransform, 24f, 10f, sheetW - 40f, 30f);
            sheetTitle.supportRichText = false;
            sheetSummary = InvUI.Label(sheet, "resumo", "", 12, TextAnchor.MiddleLeft, new Color(0.42f, 0.37f, 0.30f, 1f));
            InvUI.TopLeft(sheetSummary.rectTransform, 24f, 40f, sheetW - 40f, 18f);
            sheetSummary.supportRichText = false;

            float viewW = sheetW - 40f, viewH = sheetH - 66f - 12f;
            sheetView = InvUI.Rect(sheet, "vista");
            InvUI.TopLeft(sheetView, 24f, 66f, viewW, viewH);
            sheetView.gameObject.AddComponent<RectMask2D>();
            sheetContent = InvUI.Rect(sheetView, "conteudo");
            InvUI.TopLeft(sheetContent, 0f, 0f, viewW, 10f);
            sheetText = InvUI.Paper(InvUI.Label(sheetContent, "texto", "", 15, TextAnchor.UpperLeft, InkColor));
            InvUI.TopLeft(sheetText.rectTransform, 0f, 0f, viewW, 10f);
            sheetText.horizontalOverflow = HorizontalWrapMode.Wrap;
            sheetText.verticalOverflow = VerticalWrapMode.Overflow;

            // ---- as anotações do jogador (direita)
            float rx = Pad + sheetW + Gap;
            noteW = w - rx - Pad;
            notesTitle = InvUI.Label(root, "notasTitulo", "Anotações", 22, TextAnchor.MiddleLeft, CreamColor);
            InvUI.TopLeft(notesTitle.rectTransform, rx, Pad, noteW - 70f, 30f);
            notesTitle.supportRichText = false;
            notesCount = InvUI.Label(root, "notasContagem", "", 12, TextAnchor.MiddleRight, new Color(CreamColor.r, CreamColor.g, CreamColor.b, 0.6f));
            InvUI.TopLeft(notesCount.rectTransform, rx + noteW - 70f, Pad, 70f, 30f);
            notesCount.supportRichText = false;

            MakeButton(BtnNew, rx, Pad + 36f, 150f);
            MakeButton(BtnEdit, rx + 156f, Pad + 36f, 78f);
            MakeButton(BtnDelete, rx + 240f, Pad + 36f, 100f);

            float nTop = Pad + 70f, nH = h - nTop - Pad;
            notesView = InvUI.Rect(root, "notas");
            InvUI.TopLeft(notesView, rx, nTop, noteW, nH);
            Image notesBack = InvUI.Img(notesView, "fundo", new Color(0f, 0f, 0f, 0.20f));
            InvUI.Stretch(notesBack.rectTransform);
            notesView.gameObject.AddComponent<RectMask2D>();
            notesContent = InvUI.Rect(notesView, "conteudo");
            InvUI.TopLeft(notesContent, 0f, 0f, noteW, 10f);
            emptyNotes = InvUI.Label(notesView, "vazio", "Nenhuma anotação ainda.\nUse \"+ Nova anotação\": o grupo todo vê e edita.", 13, TextAnchor.MiddleCenter, new Color(CreamColor.r, CreamColor.g, CreamColor.b, 0.55f));
            InvUI.Stretch(emptyNotes.rectTransform, 24f, 24f, 24f, 24f);
            emptyNotes.supportRichText = false;

            status = InvUI.Label(root, "aviso", "", 12, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.4f, 0.9f));
            InvUI.TopLeft(status.rectTransform, rx + 346f, Pad + 36f, Mathf.Max(10f, noteW - 346f), 24f);
            status.supportRichText = false;

            Objectives.Changed += OnChanged;
            editor = new TextEntryPanel(root, w, h);
            RefreshObjectives();
        }

        void OnChanged() { objDirty = true; }

        public void Destroy()
        {
            Objectives.Changed -= OnChanged;
            if (editor != null) editor.Destroy();
            if (root != null) Object.Destroy(root.gameObject);
        }

        /// <summary>A aba existe sempre: além dos objetivos do jogo, a escrivaninha guarda as anotações do jogador.</summary>
        public static bool HasAny() { return true; }

        /// <summary>Quantos objetivos estão em andamento agora (vai no rótulo da aba).</summary>
        public static int ActiveCount()
        {
            List<ObjectiveEntry> tmp = new List<ObjectiveEntry>();
            Objectives.Collect(ObjectiveState.Active, tmp);
            return tmp.Count;
        }

        void MakeButton(int id, float x, float y, float w)
        {
            Btn b = new Btn();
            b.id = id;
            b.bg = InvUI.Img(root, "btn" + id, WoodColor);
            b.rt = b.bg.rectTransform;
            InvUI.TopLeft(b.rt, x, y, w, 26f);
            b.label = InvUI.Label(b.rt, "t", id == BtnNew ? "+ Nova anotação" : id == BtnEdit ? "Editar" : "Apagar", 12, TextAnchor.MiddleCenter, CreamColor);
            b.label.supportRichText = false;
            InvUI.Stretch(b.label.rectTransform);
            buttons.Add(b);
        }

        // ------------------------------------------------------------------ a folha dos objetivos
        void RefreshObjectives()
        {
            objDirty = false;
            StringBuilder sb = new StringBuilder();

            scratch.Clear();
            Objectives.Collect(ObjectiveState.Active, scratch);
            int active = scratch.Count;
            if (active > 0)
            {
                AppendHeader(sb, UIText.ObjectivesActive);
                for (int i = 0; i < scratch.Count; i++) AppendActive(sb, scratch[i]);
            }

            scratch.Clear();
            Objectives.Collect(ObjectiveState.Done, scratch);
            int done = scratch.Count;
            if (done > 0)
            {
                AppendHeader(sb, UIText.ObjectivesDone);
                for (int i = 0; i < scratch.Count; i++)
                    sb.Append("<color=").Append(DoneHex).Append(">").Append(Title(scratch[i])).Append("</color>\n");
            }

            scratch.Clear();
            Objectives.Collect(ObjectiveState.Failed, scratch);
            int failed = scratch.Count;
            if (failed > 0)
            {
                AppendHeader(sb, UIText.ObjectivesFailedSection);
                for (int i = 0; i < scratch.Count; i++)
                    sb.Append("<color=").Append(FailHex).Append(">").Append(Title(scratch[i])).Append("</color>\n");
            }

            if (active + done + failed == 0)
            {
                sheetSummary.text = "";
                sheetText.text = "<color=" + DimHex + ">" + UIText.ObjectivesEmpty + "</color>";
            }
            else
            {
                sheetSummary.text = string.Format(UIText.ObjectivesSummary, active, done, failed);
                sheetText.text = sb.ToString().TrimEnd();
            }
            LayoutSheet();
        }

        void LayoutSheet()
        {
            float vw = sheetView.rect.width;
            sheetText.rectTransform.sizeDelta = new Vector2(vw, 10f);
            sheetContentH = Mathf.Max(10f, sheetText.preferredHeight + 6f);
            sheetText.rectTransform.sizeDelta = new Vector2(vw, sheetContentH);
            sheetContent.sizeDelta = new Vector2(vw, sheetContentH);
            ClampSheet(0f);
        }

        static void AppendHeader(StringBuilder sb, string text)
        {
            if (sb.Length > 0) sb.Append("\n");
            sb.Append("<color=").Append(HeadHex).Append("><b>").Append(text).Append("</b></color>\n\n");
        }

        static void AppendActive(StringBuilder sb, ObjectiveEntry e)
        {
            sb.Append("<b>").Append(e.optional ? UIText.ObjectiveOptionalTag : string.Empty).Append(Objectives.Label(e)).Append("</b>\n");
            if (!string.IsNullOrEmpty(e.description))
                sb.Append("<size=13><color=").Append(DimHex).Append(">").Append(e.description).Append("</color></size>\n");
            sb.Append("\n");
        }

        static string Title(ObjectiveEntry e) { return string.IsNullOrEmpty(e.title) ? e.id : e.title; }

        void ClampSheet(float delta)
        {
            float max = Mathf.Max(0f, sheetContentH - sheetView.rect.height);
            sheetScroll = Mathf.Clamp(sheetScroll + delta, 0f, max);
            sheetContent.anchoredPosition = new Vector2(0f, sheetScroll);
        }

        // ------------------------------------------------------------------ as anotações
        void LoadNotes(string raw)
        {
            notesRaw = raw;
            notes.Clear();
            notes.AddRange(PlayerNotes.Parse(raw));
            if (selected >= notes.Count) selected = notes.Count - 1;
            RebuildCards();
        }

        void SaveNotes()
        {
            notesRaw = PlayerNotes.Save(notes);
            RebuildCards();
        }

        void RebuildCards()
        {
            for (int i = notesContent.childCount - 1; i >= 0; i--) Object.Destroy(notesContent.GetChild(i).gameObject);
            cards.Clear();

            const float margin = 10f, stripe = 7f;
            float cw = noteW - 2f * margin;
            float y = margin;
            for (int i = 0; i < notes.Count; i++)
            {
                PlayerNote n = notes[i];
                Card c = new Card();
                c.rt = InvUI.Rect(notesContent, "nota" + i);
                c.border = InvUI.Img(c.rt, "borda", InvUI.Accent);
                InvUI.Stretch(c.border.rectTransform, -3f, -3f, -3f, -3f);
                Color tint = MapPins.Palette[Mathf.Clamp(n.color, 0, MapPins.Palette.Length - 1)];
                c.baseColor = Color.Lerp(tint, PaperColor, 0.78f);
                c.baseColor.a = 1f;
                c.back = InvUI.Img(c.rt, "papel", c.baseColor);
                InvUI.Stretch(c.back.rectTransform);
                Image band = InvUI.Img(c.rt, "faixa", tint);
                InvUI.TopLeft(band.rectTransform, 0f, 0f, stripe, 10f);

                Text t = InvUI.Paper(InvUI.Label(c.rt, "texto", n.text, 14, TextAnchor.UpperLeft, InkColor));
                t.supportRichText = false;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                float tw = cw - stripe - 20f;
                t.rectTransform.sizeDelta = new Vector2(tw, 10f);
                InvUI.TopLeft(t.rectTransform, stripe + 10f, 8f, tw, 10f);
                c.h = Mathf.Max(48f, t.preferredHeight + 18f);
                t.rectTransform.sizeDelta = new Vector2(tw, c.h - 12f);
                band.rectTransform.sizeDelta = new Vector2(stripe, c.h);

                c.y = y;
                InvUI.TopLeft(c.rt, margin, y, cw, c.h);
                c.rt.localRotation = Quaternion.Euler(0f, 0f, (((i * 37) % 7) - 3) * 0.2f);
                c.border.gameObject.SetActive(i == selected);
                cards.Add(c);
                y += c.h + 10f;
            }
            notesContentH = y + margin;
            notesContent.sizeDelta = new Vector2(noteW, notesContentH);
            emptyNotes.gameObject.SetActive(notes.Count == 0);
            notesCount.text = notes.Count + "/" + PlayerNotes.MaxNotes;
            ClampNotes(0f);
        }

        void ClampNotes(float delta)
        {
            float max = Mathf.Max(0f, notesContentH - notesView.rect.height);
            notesScroll = Mathf.Clamp(notesScroll + delta, 0f, max);
            notesContent.anchoredPosition = new Vector2(0f, notesScroll);
        }

        void Select(int i)
        {
            selected = i;
            deleteArmedUntil = 0f;
            for (int k = 0; k < cards.Count; k++) cards[k].border.gameObject.SetActive(k == selected);
            if (i < 0 || i >= cards.Count) return;
            // mantém o papelzinho escolhido à vista
            float top = cards[i].y, bottom = cards[i].y + cards[i].h, view = notesView.rect.height;
            if (top - 10f < notesScroll) notesScroll = Mathf.Max(0f, top - 10f);
            else if (bottom + 10f > notesScroll + view) notesScroll = bottom + 10f - view;
            ClampNotes(0f);
        }

        int CardAt(Vector2 cursor)
        {
            if (!InvUI.Hit(notesView, cursor)) return -1;
            for (int i = 0; i < cards.Count; i++) if (InvUI.Hit(cards[i].rt, cursor)) return i;
            return -1;
        }

        Btn ButtonAt(Vector2 cursor)
        {
            for (int i = 0; i < buttons.Count; i++) if (InvUI.Hit(buttons[i].rt, cursor)) return buttons[i];
            return null;
        }

        void Say(string text)
        {
            status.text = text;
            statusUntil = Time.unscaledTime + 2.5f;
        }

        void ClickButton(Btn b)
        {
            switch (b.id)
            {
                case BtnNew:
                    if (notes.Count >= PlayerNotes.MaxNotes) { Say("Limite de " + PlayerNotes.MaxNotes + " anotações: apague alguma."); return; }
                    BeginEdit(-1);
                    break;
                case BtnEdit:
                    if (selected >= 0 && selected < notes.Count) BeginEdit(selected);
                    else Say("Escolha uma anotação.");
                    break;
                case BtnDelete:
                    if (selected < 0 || selected >= notes.Count) { Say("Escolha uma anotação."); return; }
                    if (Time.unscaledTime < deleteArmedUntil)
                    {
                        notes.RemoveAt(selected);
                        if (selected >= notes.Count) selected = notes.Count - 1;
                        deleteArmedUntil = 0f;
                        SaveNotes();
                    }
                    else { deleteArmedUntil = Time.unscaledTime + 2.5f; Say("Clique de novo para apagar."); }
                    break;
            }
        }

        /// <summary>Abre o painel de digitação: índice >= 0 edita aquela anotação; -1 cria uma nova (vai para o topo).</summary>
        void BeginEdit(int index)
        {
            bool pad = screen != null && screen.Player != null && screen.Player.Input != null && screen.Player.Input.IsGamepad;
            PlayerNote existing = index >= 0 && index < notes.Count ? notes[index] : null;
            string title = existing != null ? "Editar anotação" : "Nova anotação";
            editor.Begin(title, existing != null ? existing.text : "", PlayerNotes.MaxText, existing != null ? existing.color : 1, pad,
                delegate (string t, int c)
                {
                    if (string.IsNullOrEmpty(t)) return;            // nada escrito: nada muda
                    if (existing != null) { existing.text = t; existing.color = c; }
                    else if (notes.Count < PlayerNotes.MaxNotes)
                    {
                        PlayerNote n = new PlayerNote();
                        n.text = t; n.color = c;
                        notes.Insert(0, n);
                        selected = 0;
                    }
                    SaveNotes();
                    Select(selected);
                    notesScroll = existing != null ? notesScroll : 0f;
                    ClampNotes(0f);
                },
                delegate { });
        }

        // ------------------------------------------------------------------ interação
        /// <summary>Teclado e D-pad: cima/baixo escolhem a anotação (sem anotações, rolam a folha). Não move o cursor.</summary>
        public bool Navigate(Vector2Int dir, Vector2 cursor, out Vector2 to)
        {
            to = cursor;
            if (dir.y == 0) return false;
            if (notes.Count > 0) Select(Mathf.Clamp((selected < 0 ? (dir.y > 0 ? -1 : notes.Count) : selected) + dir.y, 0, notes.Count - 1));
            else ClampSheet(dir.y * ScrollStep);
            return false;
        }

        /// <summary>A cada quadro com a aba aberta (sem o painel de digitação).</summary>
        public void Tick(Vector2 cursor, bool pressed, bool held, float scrollStep)
        {
            if (objDirty) RefreshObjectives();
            string raw = PlayerNotes.Raw();
            if (raw != notesRaw) LoadNotes(raw);
            if (statusUntil > 0f && Time.unscaledTime > statusUntil) { status.text = ""; statusUntil = 0f; }

            Btn btn = ButtonAt(cursor);
            int over = btn == null ? CardAt(cursor) : -1;
            bool has = selected >= 0 && selected < notes.Count;
            for (int i = 0; i < buttons.Count; i++)
            {
                Btn b = buttons[i];
                bool enabled = b.id == BtnNew || has;
                bool armed = b.id == BtnDelete && Time.unscaledTime < deleteArmedUntil;
                Color c = armed ? new Color(0.55f, 0.18f, 0.16f, 1f) : WoodColor;
                if (!enabled) c = Color.Lerp(c, DeskColor, 0.55f);
                if (b == btn && enabled) c = Color.Lerp(c, InvUI.Accent, 0.5f);
                c.a = 0.97f;
                b.bg.color = c;
                b.label.text = b.id == BtnDelete ? (armed ? "Apagar?" : "Apagar") : (b.id == BtnEdit ? "Editar" : "+ Nova anotação");
            }
            for (int i = 0; i < cards.Count; i++)
            {
                Color c = cards[i].baseColor;
                if (i == over && i != selected) c = Color.Lerp(c, Color.white, 0.35f);
                cards[i].back.color = c;
            }

            if (pressed)
            {
                if (btn != null) ClickButton(btn);
                else if (over >= 0) Select(over);
            }

            if (Mathf.Abs(scrollStep) > 0.01f)
            {
                float d = scrollStep > 0f ? -ScrollStep : ScrollStep;           // roda para cima = o papel sobe
                if (InvUI.Hit(sheet, cursor)) ClampSheet(d);
                else if (InvUI.Hit(notesView, cursor)) ClampNotes(d);
            }
        }

        /// <summary>Com o painel de digitação aberto: o inventário chama isto no lugar de <see cref="Tick"/>. Devolve true se o cursor deve ir para 'moveTo'.</summary>
        public bool TickEditor(Vector2 cursor, bool click, bool pad, Vector2Int nav, bool padCancel, int colorStep, out Vector2 moveTo)
        {
            moveTo = cursor;
            if (editor == null) return false;
            return editor.Tick(cursor, click, pad, nav, padCancel, colorStep, out moveTo);
        }
    }
}
