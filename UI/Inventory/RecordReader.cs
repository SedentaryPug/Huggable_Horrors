using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>Uma página pronta para o leitor: imagem e/ou texto.</summary>
    public struct RecordPage
    {
        public Sprite image;
        public string text;

        public RecordPage(Sprite image, string text)
        {
            this.image = image;
            this.text = text ?? string.Empty;
        }

        public bool HasImage { get { return image != null; } }
        public bool HasText { get { return !string.IsNullOrEmpty(text) && text.Trim().Length > 0; } }

        /// <summary>Divide um texto em páginas nas linhas que têm só "---". Sempre põe pelo menos uma página na lista.</summary>
        public static void Split(string text, List<RecordPage> into)
        {
            if (into == null) return;
            int before = into.Count;
            if (!string.IsNullOrEmpty(text))
            {
                string[] lines = text.Replace("\r\n", "\n").Split('\n');
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Trim() == "---")
                    {
                        AddTrimmed(sb, into);
                        sb.Length = 0;
                        continue;
                    }
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(lines[i]);
                }
                AddTrimmed(sb, into);
            }
            if (into.Count == before) into.Add(new RecordPage(null, text ?? string.Empty));
        }

        static void AddTrimmed(System.Text.StringBuilder sb, List<RecordPage> into)
        {
            string s = sb.ToString().Trim('\n', ' ', '\t');
            if (s.Length > 0) into.Add(new RecordPage(null, s));
        }
    }

    /// <summary>
    /// Leitor de registros (aba Registros do inventário e a nota aberta no mundo): título, linha de informação e as PÁGINAS do registro.
    /// Cada página tem imagem e/ou texto. Com os dois, a página abre mostrando a imagem e ToggleText() ("Ler") põe o texto por cima dela
    /// (de novo volta à imagem). Várias páginas: NextPage()/PrevPage() trocam com a transição escolhida (virar a folha, deslizar,
    /// esmaecer ou na hora). Quem usa o leitor chama Tick(dt) a cada quadro para as animações andarem.
    /// </summary>
    public class RecordReader
    {
        const float BarH = 22f;
        static readonly Color DefaultPaper = new Color(0.15f, 0.155f, 0.15f, 1f);

        // ------------------------------------------------------------------ uma página na tela

        class PageView
        {
            public RectTransform root;
            public CanvasGroup group;
            Image paper, picture, textBack, shade;
            CanvasGroup textGroup;
            RectTransform viewport, bodyRt;
            Text body;

            public RecordPage page;
            public float mode;              // 0 = imagem, 1 = texto (anima até 'target')
            public float target;
            float scrollY;

            public PageView(RectTransform sheet, string name)
            {
                root = InvUI.Rect(sheet, name);
                root.pivot = new Vector2(0f, 0.5f);            // a folha vira presa pela borda esquerda (a lombada)
                InvUI.Stretch(root);
                group = root.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;

                paper = InvUI.Img(root, "paper", DefaultPaper);
                InvUI.Stretch(paper.rectTransform);
                Image spine = InvUI.Img(root, "spine", new Color(0f, 0f, 0f, 0.35f));
                EdgeLeft(spine.rectTransform, 3f);

                picture = InvUI.Img(root, "picture", Color.white);
                picture.preserveAspect = true;
                InvUI.Stretch(picture.rectTransform, 10f, 10f, 10f, 10f);

                RectTransform textRt = InvUI.Rect(root, "text");
                InvUI.Stretch(textRt);
                textGroup = textRt.gameObject.AddComponent<CanvasGroup>();
                textGroup.blocksRaycasts = false;
                textGroup.interactable = false;
                textBack = InvUI.Img(textRt, "back", new Color(0.03f, 0.03f, 0.035f, 0.8f));
                InvUI.Stretch(textBack.rectTransform);

                viewport = InvUI.Rect(textRt, "viewport");
                InvUI.Stretch(viewport, 16f, 12f, 12f, 12f);
                viewport.gameObject.AddComponent<RectMask2D>();
                body = InvUI.Label(viewport, "body", "", 15, TextAnchor.UpperLeft, InvUI.TextColor);
                body.verticalOverflow = VerticalWrapMode.Overflow;
                body.lineSpacing = 1.12f;
                bodyRt = body.rectTransform;
                bodyRt.anchorMin = new Vector2(0f, 1f);
                bodyRt.anchorMax = new Vector2(1f, 1f);
                bodyRt.pivot = new Vector2(0f, 1f);
                bodyRt.offsetMin = new Vector2(0f, -400f);
                bodyRt.offsetMax = new Vector2(-10f, 0f);

                shade = InvUI.Img(root, "shade", new Color(0f, 0f, 0f, 0f));
                InvUI.Stretch(shade.rectTransform);
            }

            static void EdgeLeft(RectTransform rt, float width)
            {
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = new Vector2(width, 0f);
            }

            public void Set(RecordPage p, bool wantText, Sprite paperSprite, Color ink)
            {
                page = p;
                paper.sprite = paperSprite != null ? paperSprite : InvUI.White;
                paper.color = paperSprite != null ? Color.white : DefaultPaper;
                picture.sprite = p.image;
                picture.enabled = p.image != null;
                textBack.enabled = p.image != null;                 // texto sobre a imagem: fundo escuro para ler
                // sobre a imagem o texto é claro; sobre o papel, a tinta do catálogo
                body.color = (p.image == null && paperSprite != null) ? ink : InvUI.TextColor;
                if (body.text != p.text) body.text = p.text;
                target = ModeFor(wantText);
                mode = target;
                scrollY = 0f;
                ApplyMode();
                ApplyScroll();
            }

            /// <summary>Atualiza o texto sem mexer na posição (o mesmo registro redesenhado).</summary>
            public void Refresh(RecordPage p)
            {
                page.text = p.text;
                if (body.text != p.text) { body.text = p.text; ApplyScroll(); }
            }

            public float ModeFor(bool wantText)
            {
                if (!page.HasImage) return 1f;
                if (!page.HasText) return 0f;
                return wantText ? 1f : 0f;
            }

            public bool Tick(float dt)
            {
                if (Mathf.Approximately(mode, target)) return false;
                mode = Mathf.MoveTowards(mode, target, dt * 6f);
                ApplyMode();
                return true;
            }

            void ApplyMode()
            {
                textGroup.alpha = mode;
                textGroup.gameObject.SetActive(mode > 0.001f);
            }

            public bool ShowingText { get { return target > 0.5f; } }

            public void Scroll(float amount)
            {
                if (target < 0.5f || Mathf.Abs(amount) < 0.01f) return;
                scrollY += amount > 0f ? -48f : 48f;
                ApplyScroll();
            }

            void ApplyScroll()
            {
                float viewH = viewport.rect.height;
                float max = Mathf.Max(0f, body.preferredHeight - viewH + 12f);
                scrollY = Mathf.Clamp(scrollY, 0f, max);
                bodyRt.anchoredPosition = new Vector2(0f, scrollY);
            }

            public void SetShade(float alpha) { shade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha)); }

            public void ResetPose()
            {
                root.localScale = Vector3.one;
                root.anchoredPosition = Vector2.zero;
                group.alpha = 1f;
                SetShade(0f);
            }
        }

        // ------------------------------------------------------------------ campos

        readonly Text title, meta, empty, hint, pageLabel, prevLabel, nextLabel;
        readonly RectTransform sheet, bar, art;
        readonly Image turnShadow;
        readonly PageView[] views = new PageView[2];
        readonly float artSize;
        readonly List<RecordPage> pages = new List<RecordPage>();

        int cur;                            // qual das duas PageView está à mostra
        int index;                          // página atual
        bool wantText;                      // o jogador pediu o texto (vale para as próximas páginas também)
        JournalPageTurn turnStyle = JournalPageTurn.PageTurn;

        bool turning;
        int turnDir;
        float turnT;

        string readKey = string.Empty, pageKeys = string.Empty;

        public RectTransform Root { get; private set; }

        /// <summary>Página atual (0 = a primeira) e total.</summary>
        public int PageIndex { get { return index; } }
        public int PageCount { get { return pages.Count; } }
        public bool CanNext { get { return sheet.gameObject.activeSelf && index < pages.Count - 1; } }
        public bool CanPrev { get { return sheet.gameObject.activeSelf && index > 0; } }
        /// <summary>A página atual tem imagem E texto (dá para alternar entre ver a imagem e ler).</summary>
        public bool CanToggle
        {
            get { return sheet.gameObject.activeSelf && index < pages.Count && pages[index].HasImage && pages[index].HasText; }
        }
        /// <summary>Está mostrando o texto da página (e não só a imagem).</summary>
        public bool ShowingText { get { return views[cur].ShowingText; } }

        public RecordReader(RectTransform parent, float x, float y, float w, float h)
        {
            Root = InvUI.Rect(parent, "Reader");
            InvUI.TopLeft(Root, x, y, w, h);
            Image back = InvUI.Img(Root, "back", InvUI.PanelLight);
            InvUI.Stretch(back.rectTransform);

            title = InvUI.Label(Root, "title", "", 20, TextAnchor.UpperLeft, InvUI.Accent);
            InvUI.TopLeft(title.rectTransform, 18f, 12f, w - 36f, 30f);
            meta = InvUI.Label(Root, "meta", "", 11, TextAnchor.UpperLeft, InvUI.TextDim);
            InvUI.TopLeft(meta.rectTransform, 18f, 44f, w - 36f, 18f);
            Image line = InvUI.Img(Root, "line", new Color(1f, 1f, 1f, 0.12f));
            InvUI.TopLeft(line.rectTransform, 18f, 66f, w - 36f, 1f);

            // a folha: duas páginas uma sobre a outra (a que sai e a que entra) e a sombra da folha virando
            float barY = h - BarH - 6f;
            float sheetH = Mathf.Max(40f, barY - 74f - 4f);
            sheet = InvUI.Rect(Root, "sheet");
            InvUI.TopLeft(sheet, 18f, 74f, w - 36f, sheetH);
            sheet.gameObject.AddComponent<RectMask2D>();
            views[0] = new PageView(sheet, "pageA");
            views[1] = new PageView(sheet, "pageB");
            turnShadow = InvUI.Img(sheet, "turnShadow", new Color(0f, 0f, 0f, 0f), ShadowSprite);
            turnShadow.rectTransform.anchorMin = new Vector2(0f, 0f);
            turnShadow.rectTransform.anchorMax = new Vector2(0f, 1f);
            turnShadow.rectTransform.pivot = new Vector2(0f, 0.5f);
            turnShadow.gameObject.SetActive(false);
            views[1].root.gameObject.SetActive(false);

            // barra de baixo: dica de leitura à esquerda e "‹ 2 / 5 ›" à direita
            bar = InvUI.Rect(Root, "bar");
            InvUI.TopLeft(bar, 18f, barY, w - 36f, BarH);
            hint = InvUI.Label(bar, "hint", "", 12, TextAnchor.MiddleLeft, InvUI.TextDim);
            InvUI.TopLeft(hint.rectTransform, 0f, 0f, w - 36f - 130f, BarH);
            prevLabel = InvUI.Label(bar, "prev", "‹", 20, TextAnchor.MiddleCenter, InvUI.Accent);
            InvUI.TopLeft(prevLabel.rectTransform, w - 36f - 120f, -2f, 30f, BarH + 2f);
            pageLabel = InvUI.Label(bar, "page", "", 12, TextAnchor.MiddleCenter, InvUI.TextColor);
            InvUI.TopLeft(pageLabel.rectTransform, w - 36f - 90f, 0f, 60f, BarH);
            nextLabel = InvUI.Label(bar, "next", "›", 20, TextAnchor.MiddleCenter, InvUI.Accent);
            InvUI.TopLeft(nextLabel.rectTransform, w - 36f - 30f, -2f, 30f, BarH + 2f);

            empty = InvUI.Label(Root, "empty", "", 13, TextAnchor.MiddleCenter, InvUI.TextDim);
            InvUI.Stretch(empty.rectTransform, 30f, 30f, 30f, 30f);

            // imagem da categoria (aparece ao passar o cursor numa categoria)
            artSize = Mathf.Clamp(Mathf.Min(w - 80f, h - 150f), 80f, 260f);
            art = InvUI.Rect(Root, "art");
            InvUI.TopLeft(art, (w - artSize) * 0.5f, 86f + Mathf.Max(0f, (h - 86f - artSize - 40f) * 0.35f), artSize, artSize);
            art.gameObject.SetActive(false);

            SetSheetVisible(false);
        }

        // ------------------------------------------------------------------ sprite da sombra (degradê feito por código)

        static Sprite shadowSprite;

        static Sprite ShadowSprite
        {
            get
            {
                if (shadowSprite != null) return shadowSprite;
                const int W = 64;
                Texture2D tex = new Texture2D(W, 1, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.hideFlags = HideFlags.DontSave;
                for (int i = 0; i < W; i++)
                {
                    float a = 1f - i / (float)(W - 1);
                    tex.SetPixel(i, 0, new Color(1f, 1f, 1f, a * a));
                }
                tex.Apply();
                shadowSprite = Sprite.Create(tex, new Rect(0, 0, W, 1), new Vector2(0.5f, 0.5f), 100f);
                shadowSprite.hideFlags = HideFlags.DontSave;
                return shadowSprite;
            }
        }

        // ------------------------------------------------------------------ o que mostrar

        public bool Contains(Vector2 screenPoint) { return InvUI.Hit(Root, screenPoint); }

        /// <summary>
        /// Nomes dos botões para a dica da barra: 'read' alterna imagem/texto (ex.: "Espaço"), 'pages' troca de página (ex.: "A / D").
        /// Vazio = não mostra aquela parte da dica.
        /// </summary>
        public void SetKeys(string read, string pagesKeys)
        {
            readKey = read ?? string.Empty;
            pageKeys = pagesKeys ?? string.Empty;
            UpdateBar();
        }

        void SetSheetVisible(bool on)
        {
            sheet.gameObject.SetActive(on);
            bar.gameObject.SetActive(on);
            if (!on) FinishTurn();
        }

        void HideArt()
        {
            if (!art.gameObject.activeSelf) return;
            art.gameObject.SetActive(false);
            for (int i = art.childCount - 1; i >= 0; i--) Object.Destroy(art.GetChild(i).gameObject);
        }

        /// <summary>
        /// Mostra a imagem de uma categoria (título, legenda e a figura). 'sprite' null = desenha o ícone simples do tipo:
        /// 0 diário, 1 nota, 2 gravação, 3 documento, 4 como jogar.
        /// </summary>
        public void ShowArt(int kind, Sprite sprite, string titleText, string caption)
        {
            HideArt();
            SetSheetVisible(false);
            empty.gameObject.SetActive(false);
            title.text = titleText;
            meta.text = caption;
            art.gameObject.SetActive(true);
            if (sprite != null)
            {
                Image im = InvUI.Img(art, "img", Color.white, sprite);
                im.preserveAspect = true;
                InvUI.Stretch(im.rectTransform);
            }
            else RecordArt.Draw(art, artSize, kind);
        }

        public void ShowEmpty(string message)
        {
            HideArt();
            SetSheetVisible(false);
            title.text = ""; meta.text = "";
            empty.text = message;
            empty.gameObject.SetActive(true);
        }

        /// <summary>Mostra um texto (dividido em páginas nas linhas "---"). 'resetScroll' volta à primeira página e ao topo.</summary>
        public void Show(string titleText, string metaText, string text, bool resetScroll)
        {
            List<RecordPage> list = new List<RecordPage>();
            RecordPage.Split(text, list);
            Show(titleText, metaText, list, resetScroll, JournalPageTurn.PageTurn, false);
        }

        /// <summary>
        /// Mostra um registro com páginas. 'reset' (ao trocar de registro) volta à primeira página; falso só atualiza o que mudou e
        /// mantém a página, o modo (imagem/texto) e a rolagem. 'openOnText': páginas com imagem e texto abrem já no texto.
        /// </summary>
        public void Show(string titleText, string metaText, IList<RecordPage> newPages, bool reset, JournalPageTurn turn, bool openOnText)
        {
            HideArt();
            empty.gameObject.SetActive(false);
            title.text = titleText;
            meta.text = metaText;
            turnStyle = turn == JournalPageTurn.Auto ? JournalPageTurn.PageTurn : turn;

            bool wasVisible = sheet.gameObject.activeSelf;
            bool same = !reset && wasVisible && SamePages(newPages);
            pages.Clear();
            if (newPages != null) for (int i = 0; i < newPages.Count; i++) pages.Add(newPages[i]);
            if (pages.Count == 0) pages.Add(new RecordPage(null, string.Empty));

            if (!wasVisible) SetSheetVisible(true);

            if (same)
            {
                if (!turning) views[cur].Refresh(pages[index]);
            }
            else
            {
                FinishTurn();
                index = reset ? 0 : Mathf.Clamp(index, 0, pages.Count - 1);
                if (reset) wantText = openOnText;
                PlaceCurrent();
            }
            UpdateBar();
        }

        bool SamePages(IList<RecordPage> other)
        {
            if (other == null || other.Count != pages.Count) return false;
            for (int i = 0; i < other.Count; i++) if (other[i].image != pages[i].image) return false;
            return true;
        }

        void PlaceCurrent()
        {
            Sprite paperSprite; Color ink;
            Paper(out paperSprite, out ink);
            PageView v = views[cur];
            v.ResetPose();
            v.root.gameObject.SetActive(true);
            v.Set(pages[index], wantText, paperSprite, ink);
            views[1 - cur].root.gameObject.SetActive(false);
            turnShadow.gameObject.SetActive(false);
        }

        static void Paper(out Sprite sprite, out Color ink)
        {
            JournalCatalog c = Journal.Catalog;
            sprite = c != null ? c.PaperSprite : null;
            ink = c != null ? c.InkColor : InvUI.TextColor;
        }

        void UpdateBar()
        {
            bool many = pages.Count > 1;
            pageLabel.text = many ? (index + 1) + " / " + pages.Count : string.Empty;
            prevLabel.gameObject.SetActive(many);
            nextLabel.gameObject.SetActive(many);
            if (many)
            {
                prevLabel.color = index > 0 ? InvUI.Accent : new Color(1f, 1f, 1f, 0.15f);
                nextLabel.color = index < pages.Count - 1 ? InvUI.Accent : new Color(1f, 1f, 1f, 0.15f);
            }

            string h = string.Empty;
            if (CanToggle && readKey.Length > 0)
                h = string.Format(ShowingText ? UIText.ReaderShowImage : UIText.ReaderRead, readKey);
            if (many && pageKeys.Length > 0)
                h += (h.Length > 0 ? "   •   " : "") + string.Format(UIText.ReaderPages, pageKeys);
            hint.text = h;
        }

        // ------------------------------------------------------------------ ações

        /// <summary>"Ler": alterna entre ver a imagem e ler o texto da página. Falso se a página não tem os dois.</summary>
        public bool ToggleText()
        {
            if (!CanToggle) return false;
            if (turning) FinishTurn();
            wantText = !views[cur].ShowingText;
            views[cur].target = views[cur].ModeFor(wantText);
            UpdateBar();
            return true;
        }

        public bool NextPage() { return Turn(1); }
        public bool PrevPage() { return Turn(-1); }

        bool Turn(int dir)
        {
            int to = index + dir;
            if (!sheet.gameObject.activeSelf || to < 0 || to >= pages.Count) return false;
            if (turning) FinishTurn();          // apertou de novo no meio: termina a anterior na hora e começa a próxima

            Sprite paperSprite; Color ink;
            Paper(out paperSprite, out ink);
            PageView from = views[cur];
            PageView next = views[1 - cur];
            next.ResetPose();
            next.root.gameObject.SetActive(true);
            next.Set(pages[to], wantText, paperSprite, ink);
            index = to;

            PlayTurnSound();
            if (turnStyle == JournalPageTurn.None)
            {
                cur = 1 - cur;
                from.root.gameObject.SetActive(false);
                UpdateBar();
                return true;
            }

            turning = true;
            turnDir = dir;
            turnT = 0f;
            // quem fica por cima: virando para frente, a folha que SAI (ela se levanta e revela a próxima);
            // para trás e nos outros efeitos, a que ENTRA
            bool fromOnTop = turnStyle == JournalPageTurn.PageTurn && dir > 0;
            PageView top = fromOnTop ? from : next;
            PageView under = fromOnTop ? next : from;
            under.root.SetSiblingIndex(0);
            turnShadow.transform.SetSiblingIndex(1);
            top.root.SetSiblingIndex(2);
            turnShadow.gameObject.SetActive(turnStyle == JournalPageTurn.PageTurn);
            ApplyTurn(0f);
            UpdateBar();
            return true;
        }

        void PlayTurnSound()
        {
            JournalCatalog c = Journal.Catalog;
            if (c == null || c.PageTurnSound == null) return;
            AudioCategoryFilter.PlayClipAtPoint(c.PageTurnSound, Vector3.zero, c.PageTurnVolume, AudioCategory.Interface, 0f);
        }

        void FinishTurn()
        {
            if (!turning) return;
            turning = false;
            PageView from = views[cur];
            cur = 1 - cur;
            from.ResetPose();
            from.root.gameObject.SetActive(false);
            views[cur].ResetPose();
            turnShadow.gameObject.SetActive(false);
        }

        void ApplyTurn(float t)
        {
            PageView from = views[cur];
            PageView next = views[1 - cur];
            float w = sheet.rect.width;

            switch (turnStyle)
            {
                case JournalPageTurn.PageTurn:
                {
                    float e = t * t * (3f - 2f * t);                    // suave no começo e no fim
                    float lift = Mathf.Sin(e * Mathf.PI);               // 0 deitada, 1 em pé no meio da virada
                    float scale;
                    if (turnDir > 0)
                    {
                        // a folha atual se levanta pela direita e some na lombada, revelando a próxima (que sai da sombra)
                        scale = Mathf.Cos(e * Mathf.PI * 0.5f);
                        from.root.localScale = new Vector3(scale, 1f, 1f);
                        from.SetShade(0.6f * e);
                        next.SetShade(0.45f * (1f - e));
                    }
                    else
                    {
                        // a folha anterior volta da lombada e cobre a atual (que escurece embaixo dela)
                        scale = Mathf.Sin(e * Mathf.PI * 0.5f);
                        next.root.localScale = new Vector3(scale, 1f, 1f);
                        next.SetShade(0.6f * (1f - e));
                        from.SetShade(0.45f * e);
                    }
                    // sombra da folha virando, caída sobre a página de baixo, logo à direita da borda da folha
                    RectTransform s = turnShadow.rectTransform;
                    float sw = 8f + w * 0.2f * lift;
                    s.offsetMin = new Vector2(w * scale, 0f);
                    s.offsetMax = new Vector2(w * scale + sw, 0f);
                    turnShadow.color = new Color(0f, 0f, 0f, 0.6f * lift);
                    break;
                }

                case JournalPageTurn.Slide:
                {
                    float e = 1f - Mathf.Pow(1f - t, 3f);
                    float d = w * 0.35f * turnDir;
                    from.root.anchoredPosition = new Vector2(-d * e, 0f);
                    from.group.alpha = 1f - e;
                    next.root.anchoredPosition = new Vector2(d * (1f - e), 0f);
                    next.group.alpha = e;
                    break;
                }

                default:        // Fade
                    from.group.alpha = 1f;
                    next.group.alpha = t;
                    break;
            }
        }

        /// <summary>Rola o texto da página (positivo = para cima, como a roda do mouse). Só quando o texto está à mostra.</summary>
        public void Scroll(float amount)
        {
            if (!sheet.gameObject.activeSelf || turning) return;
            views[cur].Scroll(amount);
        }

        /// <summary>
        /// Clique (mouse) no leitor: nas setas da barra troca de página; em cima da página alterna imagem/texto.
        /// Devolve verdadeiro se fez alguma coisa.
        /// </summary>
        public bool Click(Vector2 screenPoint)
        {
            if (!sheet.gameObject.activeSelf) return false;
            if (prevLabel.gameObject.activeSelf && Near(prevLabel.rectTransform, screenPoint)) return PrevPage();
            if (nextLabel.gameObject.activeSelf && Near(nextLabel.rectTransform, screenPoint)) return NextPage();
            if (InvUI.Hit(sheet, screenPoint)) return ToggleText();
            return false;
        }

        static bool Near(RectTransform rt, Vector2 p)
        {
            Vector2 local;
            if (!InvUI.ToTopLeftLocal(rt, p, out local)) return false;
            Rect r = rt.rect;
            return local.x >= -8f && local.x <= r.width + 8f && local.y >= -6f && local.y <= r.height + 6f;
        }

        /// <summary>A cada quadro: anima a troca de página e o texto aparecendo/sumindo. Use tempo sem escala (Time.unscaledDeltaTime).</summary>
        public void Tick(float dt)
        {
            if (!sheet.gameObject.activeSelf) return;
            if (turning)
            {
                JournalCatalog c = Journal.Catalog;
                float dur = c != null ? c.TurnDuration : 0.45f;
                if (turnStyle == JournalPageTurn.Fade || turnStyle == JournalPageTurn.Slide) dur *= 0.7f;
                turnT += dt / Mathf.Max(0.05f, dur);
                if (turnT >= 1f) FinishTurn();
                else ApplyTurn(turnT);
            }
            bool changed = views[cur].Tick(dt);
            if (changed && Mathf.Approximately(views[cur].mode, views[cur].target)) UpdateBar();
        }

        public void Destroy()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
        }
    }
}
