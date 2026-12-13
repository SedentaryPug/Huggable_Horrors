using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// UI simples que abre quando uma interação pede um item-chave (IPedeItemChave): uma faixa de cartões com os itens-chave do
    /// jogador (os da aba Chaves). Ele escolhe um; se servir, o seletor fecha e o objeto usa o item; se não servir, aparece
    /// "Isso não serve aqui." e ele pode tentar outro.
    /// Um por jogador (split-screen), criado sozinho no jogador na primeira vez. Trava movimento/olhar enquanto aberto.
    ///   Mouse: passar o cursor escolhe, clique usa, botão direito cancela, roda troca.
    ///   Teclado: setas/A-D trocam, Enter/Espaço/E usam, Backspace/Tab cancelam.
    ///   Controle: D-pad/analógico trocam, A (ou X) usa, B (ou Y) cancela.
    /// </summary>
    [AddComponentMenu("HorrorFPS/UI/Seletor de Item-Chave")]
    [PlayerModule("Interface", 6)]
    public class SeletorDeItemChave : MonoBehaviour
    {
        public const string LockKey = "seletor_item_chave";

        const int MaxVisiveis = 5;
        const float CardW = 118f, CardH = 150f, CardGap = 14f;
        const float PanelW = 720f, PanelH = 360f;

        [Tooltip("Texto quando o item escolhido não serve.")]
        [SerializeField] string textoItemErrado = "Isso não serve aqui.";
        [Tooltip("Texto quando o jogador não tem nenhum item-chave.")]
        [SerializeField] string textoSemItens = "Você não tem nada que sirva aqui.";
        [Tooltip("Fecha sozinho se o jogador ficar mais longe que isto (m) do objeto.")]
        [SerializeField] float distanciaMaxima = 4f;

        PlayerContext player;
        PlayerOverlay overlay;
        ItemInput input;
        InventoryOwner owner;

        RectTransform layer, root, row;
        Text titulo, subtitulo, nomeSel, descSel, aviso, dica, setaEsq, setaDir;
        readonly List<Card> cards = new List<Card>();
        readonly List<ItemInstance> itens = new List<ItemInstance>();
        readonly List<ItemInstance> buffer = new List<ItemInstance>();

        IPedeItemChave pedido;
        Interactable alvo;
        int sel, inicio;
        int abertoNoQuadro;
        float avisoAte, tremor, repetirEm;
        Vector2 ultimoMouse;
        bool pointerOwned;
        CursorLockMode prevLock;
        bool prevVisible;

        class Card
        {
            public RectTransform rt;
            public Image borda, fundo, icone;
            public Text nome;
        }

        public bool IsOpen { get { return root != null; } }

        // ------------------------------------------------------------------ instalação automática
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            PlayerContext.PlayerSpawned -= Instalar;
            PlayerContext.PlayerSpawned += Instalar;
        }

        static void Instalar(PlayerContext p) { Of(p); }

        public static SeletorDeItemChave Of(PlayerContext p)
        {
            if (p == null) return null;
            SeletorDeItemChave s = p.GetComponentInChildren<SeletorDeItemChave>(true);
            if (s == null) s = p.gameObject.AddComponent<SeletorDeItemChave>();
            return s;
        }

        /// <summary>True se o seletor deste jogador está aberto (outros sistemas não devem abrir nada por cima).</summary>
        public static bool AbertoPara(PlayerContext p)
        {
            if (p == null) return false;
            SeletorDeItemChave s = p.GetComponentInChildren<SeletorDeItemChave>(true);
            return s != null && s.IsOpen;
        }

        /// <summary>Abre o seletor para um pedido. Sem nenhum item-chave, só avisa (e chacoalha a porta).</summary>
        public static void Abrir(PlayerContext p, IPedeItemChave pedido, Interactable alvo)
        {
            SeletorDeItemChave s = Of(p);
            if (s != null) s.AbrirInterno(pedido, alvo);
        }

        bool Init()
        {
            if (overlay != null && input != null && owner != null) return true;
            player = PlayerRef.ContextOf(this);
            overlay = PlayerRef.Find<PlayerOverlay>(this);
            input = PlayerRef.Find<ItemInput>(this);
            owner = PlayerRef.Find<InventoryOwner>(this);
            return player != null && overlay != null && input != null && owner != null;
        }

        void OnEnable() { FrameworkBridge.LevelChanging += Fechar; }

        void OnDisable()
        {
            FrameworkBridge.LevelChanging -= Fechar;
            Fechar();
        }

        // ------------------------------------------------------------------ abrir / fechar
        void AbrirInterno(IPedeItemChave novoPedido, Interactable novoAlvo)
        {
            if (IsOpen || novoPedido == null || !Init()) return;
            if (input.Paused || FrameworkBridge.IsLockedByOthers(player, LockKey)) return;

            ColetarItens();
            if (itens.Count == 0)
            {
                PropsBridge.Hint(player, textoSemItens, 2.5f);
                if (novoAlvo != null) novoAlvo.OnInteractBlocked(player);
                return;
            }

            pedido = novoPedido;
            alvo = novoAlvo;
            sel = 0;
            inicio = 0;
            avisoAte = 0f;
            tremor = 0f;
            abertoNoQuadro = Time.frameCount;
            prevLock = Cursor.lockState;
            prevVisible = Cursor.visible;
            ultimoMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            FrameworkBridge.LockControls(player, LockKey);
            Construir();
            Atualizar();
        }

        public void Fechar()
        {
            if (!IsOpen) return;
            Destroy(layer.gameObject);
            layer = root = row = null;
            cards.Clear();
            itens.Clear();
            pedido = null;
            alvo = null;
            if (pointerOwned)
            {
                pointerOwned = false;
                Cursor.lockState = prevLock;
                Cursor.visible = prevVisible;
            }
            FrameworkBridge.UnlockControls(player, LockKey);
        }

        void ColetarItens()
        {
            itens.Clear();
            owner.GetAllItems(buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                ItemInstance it = buffer[i];
                if (it == null || it.data == null || it.data.ResolvedTab != InventoryTab.Keys) continue;
                if (it.container != null && it.container.ManualOnly) continue;      // bandejas de loja etc.
                itens.Add(it);
            }
            buffer.Clear();
        }

        // ------------------------------------------------------------------ montagem
        void Construir()
        {
            layer = overlay.NewLayer("SeletorDeItemChave");
            Image fundo = InvUI.Img(layer, "escurecer", new Color(0f, 0f, 0f, 0.55f));
            InvUI.Stretch(fundo.rectTransform);

            root = InvUI.Rect(layer, "painel");
            InvUI.Center(root, PanelW, PanelH);
            Image borda = InvUI.Img(root, "borda", new Color(InvUI.Accent.r, InvUI.Accent.g, InvUI.Accent.b, 0.5f));
            InvUI.Stretch(borda.rectTransform, -2f, -2f, -2f, -2f);
            Image painel = InvUI.Img(root, "fundo", InvUI.Panel);
            InvUI.Stretch(painel.rectTransform);

            titulo = InvUI.Label(root, "titulo", "Usar qual item?", 22, TextAnchor.UpperCenter, InvUI.TextColor);
            InvUI.TopLeft(titulo.rectTransform, 20f, 14f, PanelW - 40f, 30f);
            string nome = pedido.NomeNoSeletor;
            subtitulo = InvUI.Label(root, "subtitulo", nome ?? "", 14, TextAnchor.UpperCenter, InvUI.TextDim);
            InvUI.TopLeft(subtitulo.rectTransform, 20f, 44f, PanelW - 40f, 20f);

            row = InvUI.Rect(root, "cartoes");
            InvUI.TopLeft(row, 0f, 74f, PanelW, CardH);

            int n = Mathf.Min(MaxVisiveis, itens.Count);
            float total = n * CardW + (n - 1) * CardGap;
            float x0 = (PanelW - total) * 0.5f;
            for (int i = 0; i < n; i++) cards.Add(NovoCard(x0 + i * (CardW + CardGap)));

            setaEsq = InvUI.Label(root, "setaEsq", "◀", 22, TextAnchor.MiddleCenter, InvUI.Accent);
            InvUI.TopLeft(setaEsq.rectTransform, 6f, 74f + CardH * 0.5f - 16f, 30f, 32f);
            setaDir = InvUI.Label(root, "setaDir", "▶", 22, TextAnchor.MiddleCenter, InvUI.Accent);
            InvUI.TopLeft(setaDir.rectTransform, PanelW - 36f, 74f + CardH * 0.5f - 16f, 30f, 32f);

            nomeSel = InvUI.Label(root, "nomeSel", "", 17, TextAnchor.UpperCenter, InvUI.TextColor);
            InvUI.TopLeft(nomeSel.rectTransform, 30f, 74f + CardH + 12f, PanelW - 60f, 24f);
            descSel = InvUI.Label(root, "descSel", "", 13, TextAnchor.UpperCenter, InvUI.TextDim);
            InvUI.TopLeft(descSel.rectTransform, 40f, 74f + CardH + 38f, PanelW - 80f, 40f);

            aviso = InvUI.Label(root, "aviso", "", 16, TextAnchor.MiddleCenter, new Color(1f, 0.42f, 0.35f, 1f));
            InvUI.TopLeft(aviso.rectTransform, 20f, PanelH - 64f, PanelW - 40f, 24f);

            dica = InvUI.Label(root, "dica", "", 12, TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.5f));
            InvUI.TopLeft(dica.rectTransform, 20f, PanelH - 30f, PanelW - 40f, 20f);
        }

        Card NovoCard(float x)
        {
            Card c = new Card();
            c.rt = InvUI.Rect(row, "cartao");
            InvUI.TopLeft(c.rt, x, 0f, CardW, CardH);
            c.borda = InvUI.Img(c.rt, "borda", InvUI.Accent);
            InvUI.Stretch(c.borda.rectTransform, -3f, -3f, -3f, -3f);
            c.fundo = InvUI.Img(c.rt, "fundo", InvUI.Cell);
            InvUI.Stretch(c.fundo.rectTransform);
            c.icone = InvUI.Img(c.rt, "icone", Color.white);
            c.icone.preserveAspect = true;
            InvUI.TopLeft(c.icone.rectTransform, 15f, 12f, CardW - 30f, CardW - 30f);
            c.nome = InvUI.Label(c.rt, "nome", "", 12, TextAnchor.MiddleCenter, InvUI.TextColor);
            InvUI.TopLeft(c.nome.rectTransform, 6f, CardH - 40f, CardW - 12f, 34f);
            return c;
        }

        // ------------------------------------------------------------------ quadro a quadro
        void Update()
        {
            if (!IsOpen) return;
            if (!DeveContinuarAberto()) { Fechar(); return; }
            if (input.Paused) return;

            float dt = Time.unscaledDeltaTime;
            if (tremor > 0f) tremor = Mathf.Max(0f, tremor - dt);
            if (Time.frameCount == abertoNoQuadro) { Atualizar(); return; }    // o mesmo aperto que abriu não vale aqui

            bool mouse = input.UsesMouse && Mouse.current != null;
            int sobCursor = -1;
            if (mouse)
            {
                Vector2 m = Mouse.current.position.ReadValue();
                sobCursor = CardSob(m);
                if ((m - ultimoMouse).sqrMagnitude > 4f && sobCursor >= 0) sel = inicio + sobCursor;
                ultimoMouse = m;
                if (Mouse.current.rightButton.wasPressedThisFrame) { Fechar(); return; }
            }

            if (ItemInput.Pressed(input.Cancel) || ItemInput.Pressed(input.Toggle) || ItemInput.Pressed(input.ToggleBag)) { Fechar(); return; }

            int passo = 0;
            if (ItemInput.Pressed(input.NavLeft) || ItemInput.Pressed(input.NavUp)) passo = -1;
            if (ItemInput.Pressed(input.NavRight) || ItemInput.Pressed(input.NavDown)) passo = 1;
            float sy = ItemInput.Vec(input.Scroll).y;
            if (sy > 0.01f) passo = -1; else if (sy < -0.01f) passo = 1;
            float sx = ItemInput.Vec(input.Stick).x;
            if (Mathf.Abs(sx) > 0.6f)
            {
                if (Time.unscaledTime >= repetirEm) { passo = sx > 0f ? 1 : -1; repetirEm = Time.unscaledTime + 0.22f; }
            }
            else repetirEm = 0f;
            if (passo != 0) sel = Mathf.Clamp(sel + passo, 0, itens.Count - 1);

            bool clique = mouse && Mouse.current.leftButton.wasPressedThisFrame;
            if (clique)
            {
                if (sobCursor >= 0) Escolher(inicio + sobCursor);
            }
            else if (ItemInput.Pressed(input.Select) || ItemInput.Pressed(input.MenuPick))
            {
                Escolher(sel);
            }
            if (IsOpen) Atualizar();
        }

        void LateUpdate()
        {
            if (!IsOpen || input == null || input.Paused) return;
            if (input.UsesMouse && Mouse.current != null)
            {
                pointerOwned = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        bool DeveContinuarAberto()
        {
            if (player == null || player.IsDead || pedido == null) return false;
            MonoBehaviour mb = pedido as MonoBehaviour;
            if (mb == null || !mb.isActiveAndEnabled) return false;
            if (!pedido.PrecisaDeItemChave(player)) return false;               // outro jogador já usou
            Camera cam = player.Camera;
            Vector3 de = cam != null ? cam.transform.position : player.transform.position;
            Vector3 ate = alvo != null ? alvo.transform.position : mb.transform.position;
            return (ate - de).sqrMagnitude <= distanciaMaxima * distanciaMaxima;
        }

        void Escolher(int i)
        {
            if (i < 0 || i >= itens.Count) return;
            ItemInstance it = itens[i];
            if (it == null || it.data == null || it.container == null) { ColetarItens(); sel = 0; return; }   // o item saiu do inventário
            sel = i;
            IPedeItemChave p = pedido;
            if (p.AceitaItemChave(it.data))
            {
                Fechar();
                p.UsarItemChave(player, it);
            }
            else
            {
                avisoAte = Time.unscaledTime + 2f;
                tremor = 0.35f;
                p.ItemChaveErrado(player, it);
            }
        }

        int CardSob(Vector2 screenPoint)
        {
            for (int i = 0; i < cards.Count; i++)
                if (cards[i].rt.gameObject.activeSelf && InvUI.Hit(cards[i].rt, screenPoint)) return i;
            return -1;
        }

        void Atualizar()
        {
            if (itens.Count == 0) { Fechar(); return; }
            sel = Mathf.Clamp(sel, 0, itens.Count - 1);
            int n = cards.Count;
            if (sel < inicio) inicio = sel;
            if (sel >= inicio + n) inicio = sel - n + 1;
            inicio = Mathf.Clamp(inicio, 0, Mathf.Max(0, itens.Count - n));

            for (int c = 0; c < n; c++)
            {
                int i = inicio + c;
                Card card = cards[c];
                bool tem = i < itens.Count;
                card.rt.gameObject.SetActive(tem);
                if (!tem) continue;
                ItemInstance it = itens[i];
                bool escolhido = i == sel;
                card.borda.enabled = escolhido;
                card.fundo.color = escolhido ? InvUI.PanelLight : InvUI.Cell;
                if (it.data.icon != null) { card.icone.sprite = it.data.icon; card.icone.color = Color.white; }
                else { card.icone.sprite = InvUI.White; card.icone.color = it.data.color; }
                card.nome.text = InvUI.Truncate(it.GetName(player), 28);
                float s = escolhido ? 1.06f : 1f;
                card.rt.localScale = new Vector3(s, s, 1f);
                float dx = escolhido && tremor > 0f ? Mathf.Sin(tremor * 70f) * 7f * (tremor / 0.35f) : 0f;
                card.rt.anchoredPosition = new Vector2(PosX(c) + dx, 0f);
            }

            setaEsq.enabled = inicio > 0;
            setaDir.enabled = inicio + n < itens.Count;

            ItemInstance atual = itens[sel];
            nomeSel.text = atual.GetName(player);
            descSel.text = InvUI.Truncate(atual.GetDescription(player), 160);
            aviso.text = Time.unscaledTime < avisoAte ? textoItemErrado : "";
            dica.text = input.UsesMouse
                ? "Clique: usar  •  Setas / roda: trocar  •  Botão direito / Backspace: cancelar"
                : "A: usar  •  D-pad: trocar  •  B: cancelar";
        }

        float PosX(int c)
        {
            int n = cards.Count;
            float total = n * CardW + (n - 1) * CardGap;
            return (PanelW - total) * 0.5f + c * (CardW + CardGap);
        }
    }
}
