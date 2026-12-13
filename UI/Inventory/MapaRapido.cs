using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// MAPA RÁPIDO: abre o mapa FORA da mochila, com uma tecla (M / botão View do controle), e mostra SEMPRE o mapa do cenário
    /// atual (MapaDoCenario da cena; sem ele, o mapa do jogador que cobre a posição dele). O mapa da mochila (mapoteca, mapa
    /// grampeado) continua como está: é lá que se escolhe qualquer mapa e se marcam pontos.
    /// Mostra a sua seta (amarela), a dos outros jogadores (azul) e os pontos marcados no mapa.
    /// PONTO COMPARTILHADO: a mira (+) no centro da janela marca onde pôr o ponto. Enter / Espaço / A marcam; Delete / X apagam o ponto
    /// mais perto da mira. Os pontos são do grupo (os mesmos do mapa da mochila): os colegas veem na hora e recebem um aviso.
    ///   Mouse: arrastar = mover, roda = zoom, F = centralizar em você, M / botão direito / Backspace = fechar.
    ///   Controle: analógico esquerdo = mover, analógico direito ou LT/RT = zoom, LB = centralizar, View / B = fechar.
    /// Um por jogador, criado sozinho no jogador. Trava movimento/olhar enquanto aberto.
    /// </summary>
    [AddComponentMenu("HorrorFPS/UI/Mapa Rápido")]
    [PlayerModule("Interface", 7)]
    public class MapaRapido : MonoBehaviour
    {
        public const string LockKey = "mapa_rapido";
        const string PinsPrefix = "mapa_pontos_v1:";

        [Header("Teclas (caminhos do Input System)")]
        [Tooltip("Tecla no teclado. Se a mochila também usa M para abrir a seção de Mapa, troque a 'Tecla do Mapa' dela (MochilaCadernoConfig).")]
        [SerializeField] string teclaDoTeclado = "<Keyboard>/m";
        [Tooltip("Botão no controle (SEGURAR). Vazio = sem botão.")]
        [SerializeField] string botaoDoControle = "<Gamepad>/select";
        [Tooltip("Quanto tempo segurar o botão do controle para abrir (s).")]
        [SerializeField] float segurarParaAbrir = 0.45f;

        [Header("Visual")]
        [Tooltip("Zoom ao abrir (1 = mapa inteiro na tela), já centralizado em você.")]
        [SerializeField] float zoomInicial = 1.6f;
        [SerializeField] float zoomMaximo = 6f;
        [Tooltip("Velocidade de mover o mapa com analógico/setas (pixels lógicos por segundo).")]
        [SerializeField] float velocidadeDeMover = 650f;

        [Header("Textos")]
        [SerializeField] string textoSemMapa = "Não há mapa deste lugar.";
        [SerializeField] string textoSemImagem = "Este mapa não tem imagem.";

        PlayerContext player;
        PlayerOverlay overlay;
        ItemInput input;
        InventoryOwner owner;
        PlayerInput playerInput;

        InputActionAsset asset;
        InputAction abrir;
        InputAction abrirControle;
        InputAction marcar;
        InputAction apagar;
        float nextSync;

        // tela
        RectTransform layer, view, content, mira;
        Image mapImage;
        Text titulo, rodape, aviso;
        readonly List<Image> setas = new List<Image>();
        readonly List<RectTransform> pinos = new List<RectTransform>();
        readonly List<string> textosDosPinos = new List<string>();
        float viewW, viewH;

        ItemData mapa;
        string pinsJson;
        float zoom = 1f;
        Vector2 pan;
        bool arrastando;
        Vector2 ultimoMouse;
        int abertoNoQuadro;
        bool pointerOwned;
        CursorLockMode prevLock;
        bool prevVisible;

        public bool IsOpen { get { return layer != null; } }
        public ItemData MapaAberto { get { return IsOpen ? mapa : null; } }

        // ------------------------------------------------------------------ instalação automática
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            PlayerContext.PlayerSpawned -= Instalar;
            PlayerContext.PlayerSpawned += Instalar;
        }

        static void Instalar(PlayerContext p)
        {
            if (p != null && p.GetComponentInChildren<MapaRapido>(true) == null) p.gameObject.AddComponent<MapaRapido>();
        }

        bool Init()
        {
            if (overlay != null && input != null && owner != null && player != null) return true;
            player = PlayerRef.ContextOf(this);
            overlay = PlayerRef.Find<PlayerOverlay>(this);
            input = PlayerRef.Find<ItemInput>(this);
            owner = PlayerRef.Find<InventoryOwner>(this);
            return player != null && overlay != null && input != null && owner != null;
        }

        void Awake()
        {
            playerInput = PlayerRef.InputOf(this);
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "HorrorFPS.MapaRapido";
            InputActionMap map = asset.AddActionMap("MapaRapido");
            abrir = map.AddAction("Abrir", InputActionType.Button);
            if (!string.IsNullOrEmpty(teclaDoTeclado)) abrir.AddBinding(teclaDoTeclado);
            abrirControle = map.AddAction("AbrirControle", InputActionType.Button, null, "hold(duration=" + segurarParaAbrir.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
            if (!string.IsNullOrEmpty(botaoDoControle)) abrirControle.AddBinding(botaoDoControle);
            marcar = map.AddAction("Marcar", InputActionType.Button);
            marcar.AddBinding("<Keyboard>/enter");
            marcar.AddBinding("<Keyboard>/space");
            marcar.AddBinding("<Gamepad>/buttonSouth");
            apagar = map.AddAction("Apagar", InputActionType.Button);
            apagar.AddBinding("<Keyboard>/delete");
            apagar.AddBinding("<Gamepad>/buttonWest");
        }

        void OnEnable()
        {
            if (asset != null) asset.Enable();
            SyncDevices();
            FrameworkBridge.LevelChanging += Fechar;
        }

        void OnDisable()
        {
            if (asset != null) asset.Disable();
            FrameworkBridge.LevelChanging -= Fechar;
            Fechar();
        }

        void OnDestroy() { if (asset != null) Destroy(asset); }

        /// <summary>Prende a tecla aos dispositivos deste jogador (como o ItemInput), para cada um abrir só o próprio mapa.</summary>
        void SyncDevices()
        {
            if (asset == null) return;
            if (playerInput == null) playerInput = PlayerRef.InputOf(this);
            if (playerInput == null) { asset.devices = null; return; }
            ReadOnlyArray<InputDevice> devices = playerInput.devices;
            asset.devices = devices;
        }

        // ------------------------------------------------------------------ quadro a quadro
        void Update()
        {
            if (Time.unscaledTime >= nextSync) { nextSync = Time.unscaledTime + 0.5f; SyncDevices(); }
            if (!Init()) return;
            if (IsOpen) { TickAberto(); return; }
            if (!(abrir.WasPressedThisFrame() || abrirControle.WasPerformedThisFrame()) || input.Paused) return;
            if (player.IsDead || FrameworkBridge.IsLockedByOthers(player, LockKey) || SeletorDeItemChave.AbertoPara(player)) return;
            InventoryScreen inv = PlayerRef.Find<InventoryScreen>(this);
            if (inv != null && inv.IsOpen) return;
            TentarAbrir();
        }

        /// <summary>Abre o mapa do cenário atual (o mesmo que apertar M). False = não há mapa (o jogador recebe um aviso).</summary>
        public bool TentarAbrir()
        {
            if (IsOpen || !Init()) return IsOpen;
            Vector3 pos = player.transform.position;
            ItemData data = null;

            MapaDoCenario fonte = MapaDoCenario.Para(pos);
            if (fonte != null)
            {
                data = fonte.Mapa;
                if (fonte.ExigirItem && owner.FindFirst(data.Id) == null)
                {
                    PropsBridge.Hint(player, fonte.TextoSemMapa, 2.5f);
                    return false;
                }
            }
            else
            {
                data = MapaDoJogadorQueCobre(pos);
            }

            if (data == null) { PropsBridge.Hint(player, textoSemMapa, 2.5f); return false; }
            if (data.map == null || !data.map.HasImage) { PropsBridge.Hint(player, textoSemImagem, 2.5f); return false; }

            mapa = data;
            abertoNoQuadro = Time.frameCount;
            prevLock = Cursor.lockState;
            prevVisible = Cursor.visible;
            ultimoMouse = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            arrastando = false;
            FrameworkBridge.LockControls(player, LockKey);
            Construir();
            pinsJson = null;
            AtualizarPinos();
            zoom = Mathf.Clamp(zoomInicial, 1f, Mathf.Max(1f, zoomMaximo));
            Centralizar();
            return true;
        }

        /// <summary>Sem MapaDoCenario: o menor mapa do jogador cuja área (World Min/Max) contém a posição.</summary>
        ItemData MapaDoJogadorQueCobre(Vector3 pos)
        {
            List<ItemInstance> todos = new List<ItemInstance>();
            owner.GetAllItems(todos);
            ItemData melhor = null;
            float menorArea = float.MaxValue;
            for (int i = 0; i < todos.Count; i++)
            {
                ItemData d = todos[i] != null ? todos[i].data : null;
                if (d == null || d.map == null || !d.map.HasImage || d.ResolvedTab != InventoryTab.Maps) continue;
                Vector2 uv = d.map.Normalize(pos);
                if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) continue;
                float area = Mathf.Abs((d.map.worldMax.x - d.map.worldMin.x) * (d.map.worldMax.y - d.map.worldMin.y));
                if (area < menorArea) { menorArea = area; melhor = d; }
            }
            return melhor;
        }

        public void Fechar()
        {
            if (!IsOpen) return;
            Destroy(layer.gameObject);
            layer = view = content = mira = null;
            mapImage = null;
            setas.Clear();
            pinos.Clear();
            textosDosPinos.Clear();
            mapa = null;
            if (pointerOwned)
            {
                pointerOwned = false;
                Cursor.lockState = prevLock;
                Cursor.visible = prevVisible;
            }
            if (player != null) FrameworkBridge.UnlockControls(player, LockKey);
        }

        void TickAberto()
        {
            InventoryScreen inv = PlayerRef.Find<InventoryScreen>(this);
            bool outraTela = (inv != null && inv.IsOpen) || FrameworkBridge.IsLockedByOthers(player, LockKey);
            if (player.IsDead || outraTela) { Fechar(); return; }
            if (input.Paused) return;

            float dt = Time.unscaledDeltaTime;
            bool primeiroQuadro = Time.frameCount == abertoNoQuadro;
            bool mouse = input.UsesMouse && Mouse.current != null;

            if (!primeiroQuadro)
            {
                bool fechar = abrir.WasPressedThisFrame() || ItemInput.Pressed(input.Cancel)
                              || ItemInput.Pressed(input.Toggle) || ItemInput.Pressed(input.ToggleBag)
                              || (mouse && Mouse.current.rightButton.wasPressedThisFrame);
                if (fechar) { Fechar(); return; }
            }

            // ---- mover
            Vector2 mover = ItemInput.Vec(input.Stick);
            if (ItemInput.Held(input.NavLeft)) mover.x -= 1f;
            if (ItemInput.Held(input.NavRight)) mover.x += 1f;
            if (ItemInput.Held(input.NavUp)) mover.y += 1f;
            if (ItemInput.Held(input.NavDown)) mover.y -= 1f;
            if (mover.sqrMagnitude > 1f) mover.Normalize();
            if (mover.sqrMagnitude > 0.02f) pan -= mover * velocidadeDeMover * dt;     // o analógico "anda" pelo mapa

            if (mouse)
            {
                Vector2 m = Mouse.current.position.ReadValue();
                if (Mouse.current.leftButton.wasPressedThisFrame && InvUI.Hit(view, m)) arrastando = true;
                if (!Mouse.current.leftButton.isPressed) arrastando = false;
                if (arrastando)
                {
                    float k = Mathf.Max(0.0001f, view.lossyScale.x);
                    pan += (m - ultimoMouse) / k;
                }
                ultimoMouse = m;
            }

            // ---- zoom
            float sy = ItemInput.Vec(input.Scroll).y;
            if (Mathf.Abs(sy) > 0.01f)
            {
                Vector2 m = mouse ? Mouse.current.position.ReadValue() : Vector2.zero;
                Zoom(sy > 0f ? 1.18f : 1f / 1.18f, mouse ? (Vector2?)m : null);
            }
            float zEixo = ItemInput.Vec(input.RightStick).y;
            if (ItemInput.Held(input.TabNext)) zEixo += 1f;
            if (ItemInput.Held(input.TabPrev)) zEixo -= 1f;
            if (Mathf.Abs(zEixo) > 0.15f) Zoom(Mathf.Pow(2.2f, Mathf.Clamp(zEixo, -1f, 1f) * dt), null);

            if (ItemInput.Pressed(input.Inspect)) Centralizar();
            if (!primeiroQuadro && marcar.WasPressedThisFrame()) MarcarPonto();
            if (!primeiroQuadro && apagar.WasPressedThisFrame()) ApagarPonto();

            AtualizarPinos();
            Layout();
            AtualizarRodape(mouse);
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

        // ------------------------------------------------------------------ montagem
        void Construir()
        {
            Vector2 L = overlay.LogicalSize;
            if (L.x < 10f) L = new Vector2(PlayerOverlay.LogicalHeight * 16f / 9f, PlayerOverlay.LogicalHeight);
            float w = Mathf.Min(L.x * 0.92f, L.y * 1.9f), h = L.y * 0.9f;

            layer = overlay.NewLayer("MapaRapido");
            Image fundo = InvUI.Img(layer, "escurecer", new Color(0f, 0f, 0f, 0.72f));
            InvUI.Stretch(fundo.rectTransform);

            RectTransform frame = InvUI.Rect(layer, "moldura");
            InvUI.Center(frame, w, h);
            Image papel = InvUI.Img(frame, "papel", new Color(0.86f, 0.82f, 0.71f, 1f));       // folha creme, como o mapa da parede
            InvUI.Stretch(papel.rectTransform);
            Image sombra = InvUI.Img(frame, "sombra", new Color(0f, 0f, 0f, 0.35f));
            InvUI.Stretch(sombra.rectTransform, -6f, -6f, -6f, -6f);
            sombra.transform.SetAsFirstSibling();

            ItemInstance inst = owner.FindFirst(mapa.Id);
            string nome = inst != null ? inst.GetName(player) : mapa.DisplayNameBase;
            titulo = InvUI.Label(frame, "titulo", nome, 20, TextAnchor.MiddleLeft, new Color(0.2f, 0.16f, 0.1f, 1f));
            InvUI.TopLeft(titulo.rectTransform, 18f, 8f, w - 36f, 30f);
            aviso = InvUI.Label(frame, "aviso", "", 13, TextAnchor.MiddleRight, new Color(0.6f, 0.15f, 0.1f, 1f));
            InvUI.TopLeft(aviso.rectTransform, 18f, 8f, w - 36f, 30f);

            float top = 42f, bottom = 32f, side = 14f;
            viewW = w - side * 2f; viewH = h - top - bottom;
            view = InvUI.Rect(frame, "view");
            InvUI.TopLeft(view, side, top, viewW, viewH);
            Image fundoView = InvUI.Img(view, "fundo", new Color(0.78f, 0.74f, 0.63f, 1f));
            InvUI.Stretch(fundoView.rectTransform);
            view.gameObject.AddComponent<RectMask2D>();

            content = InvUI.Rect(view, "content");
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
            content.pivot = new Vector2(0.5f, 0.5f);
            mapImage = content.gameObject.AddComponent<Image>();
            mapImage.raycastTarget = false;
            mapImage.preserveAspect = false;
            mapImage.sprite = mapa.map.image;
            mapImage.color = Color.white;

            mira = InvUI.Rect(view, "mira");
            mira.anchorMin = mira.anchorMax = new Vector2(0.5f, 0.5f);
            mira.pivot = new Vector2(0.5f, 0.5f);
            mira.sizeDelta = new Vector2(26f, 26f);
            Color corMira = new Color(0.15f, 0.1f, 0.05f, 0.85f);
            Image traceH = InvUI.Img(mira, "h", corMira);
            traceH.raycastTarget = false;
            traceH.rectTransform.anchorMin = new Vector2(0f, 0.5f); traceH.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            traceH.rectTransform.sizeDelta = new Vector2(0f, 2f);
            Image traceV = InvUI.Img(mira, "v", corMira);
            traceV.raycastTarget = false;
            traceV.rectTransform.anchorMin = new Vector2(0.5f, 0f); traceV.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            traceV.rectTransform.sizeDelta = new Vector2(2f, 0f);

            rodape = InvUI.Label(frame, "rodape", "", 12, TextAnchor.MiddleLeft, new Color(0.25f, 0.2f, 0.14f, 0.9f));
            InvUI.TopLeft(rodape.rectTransform, 18f, h - bottom + 2f, w - 36f, bottom - 6f);
        }

        Vector2 FitSize()
        {
            if (mapa == null || mapa.map == null || !mapa.map.HasImage) return Vector2.zero;
            Rect r = mapa.map.image.rect;
            float s = Mathf.Min(viewW / Mathf.Max(1f, r.width), viewH / Mathf.Max(1f, r.height));
            return new Vector2(r.width * s, r.height * s);
        }

        void Zoom(float fator, Vector2? pontoDeTela)
        {
            float old = zoom;
            zoom = Mathf.Clamp(zoom * fator, 1f, Mathf.Max(1f, zoomMaximo));
            if (Mathf.Approximately(old, zoom)) return;
            Vector2 p = Vector2.zero;                                   // centro da janela
            Vector2 local;
            if (pontoDeTela.HasValue && InvUI.Hit(view, pontoDeTela.Value) && InvUI.ToTopLeftLocal(view, pontoDeTela.Value, out local))
                p = new Vector2(local.x - viewW * 0.5f, -(local.y - viewH * 0.5f));
            pan = p - (p - pan) * (zoom / old);                         // o ponto sob o cursor continua sob o cursor
        }

        /// <summary>Põe a sua seta no centro da janela (se você está dentro da área do mapa).</summary>
        void Centralizar()
        {
            Vector2 size = FitSize() * zoom;
            Vector2 uv = mapa.map.Normalize(player.transform.position);
            if (uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f)
                pan = -new Vector2((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y);
            else pan = Vector2.zero;
            Layout();
        }

        void Layout()
        {
            if (!IsOpen) return;
            Vector2 size = FitSize() * zoom;
            float mx = Mathf.Max(0f, (size.x - viewW) * 0.5f), my = Mathf.Max(0f, (size.y - viewH) * 0.5f);
            pan.x = Mathf.Clamp(pan.x, -mx, mx);
            pan.y = Mathf.Clamp(pan.y, -my, my);
            content.sizeDelta = size;
            content.anchoredPosition = pan;
            AtualizarSetas(size);
            for (int i = 0; i < pinos.Count; i++)
            {
                pinos[i].anchoredPosition = new Vector2((PinoUV(i).x - 0.5f) * size.x, (PinoUV(i).y - 0.5f) * size.y);
            }
        }

        // ------------------------------------------------------------------ setas dos jogadores
        void AtualizarSetas(Vector2 size)
        {
            ItemMapInfo info = mapa.map;
            int usadas = 0;
            bool dentro = false;
            if (info.showPlayers)
            {
                for (int i = 0; i < PlayerContext.All.Count; i++)
                {
                    PlayerContext p = PlayerContext.All[i];
                    if (p == null || !p.gameObject.activeInHierarchy) continue;
                    Vector2 uv = info.Normalize(p.transform.position);
                    bool inside = uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
                    bool eu = p == player;
                    if (eu) dentro = inside;
                    if (!inside) continue;
                    Image seta = Seta(usadas++);
                    seta.color = eu ? new Color(1f, 0.75f, 0.1f, 1f) : new Color(0.25f, 0.55f, 1f, 0.95f);
                    RectTransform rt = seta.rectTransform;
                    float sz = eu ? 28f : 22f;
                    rt.sizeDelta = new Vector2(sz, sz);
                    rt.anchoredPosition = new Vector2((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y);
                    rt.localRotation = Quaternion.Euler(0f, 0f, -p.transform.eulerAngles.y);
                    if (eu) rt.SetAsLastSibling();
                }
            }
            for (int i = usadas; i < setas.Count; i++) setas[i].gameObject.SetActive(false);
            aviso.text = info.showPlayers && !dentro ? "Você está fora da área deste mapa" : "";
        }

        Image Seta(int i)
        {
            while (setas.Count <= i)
            {
                Image a = InvUI.Img(content, "seta" + setas.Count, Color.white, InvUI.Arrow);
                a.rectTransform.anchorMin = a.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                a.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                setas.Add(a);
            }
            setas[i].gameObject.SetActive(true);
            return setas[i];
        }

        // ------------------------------------------------------------------ pontos marcados (os mesmos do mapa da mochila)
        static readonly Color[] CoresDosPinos =
        {
            new Color(0.85f, 0.2f, 0.18f), new Color(0.95f, 0.78f, 0.15f), new Color(0.25f, 0.7f, 0.3f),
            new Color(0.25f, 0.5f, 0.95f), new Color(0.65f, 0.35f, 0.85f)
        };
        static readonly Regex ObjetoJson = new Regex(@"\{[^{}]*\}");
        static readonly Regex CampoX = new Regex("\"x\"\\s*:\\s*(-?[0-9.eE+-]+)");
        static readonly Regex CampoY = new Regex("\"y\"\\s*:\\s*(-?[0-9.eE+-]+)");
        static readonly Regex CampoCor = new Regex("\"color\"\\s*:\\s*(-?[0-9]+)");
        static readonly Regex CampoTexto = new Regex("\"text\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
        readonly List<Vector2> uvsDosPinos = new List<Vector2>();

        Vector2 PinoUV(int i) { return i < uvsDosPinos.Count ? uvsDosPinos[i] : Vector2.zero; }

        /// <summary>Relê os pontos quando o texto da variável muda (outro jogador marcou algo na mochila).</summary>
        void AtualizarPinos()
        {
            string json = GameSession.GetString(PinsPrefix + mapa.Id, "");
            if (json == pinsJson) return;
            pinsJson = json;
            for (int i = 0; i < pinos.Count; i++) Destroy(pinos[i].gameObject);
            pinos.Clear();
            textosDosPinos.Clear();
            uvsDosPinos.Clear();
            if (string.IsNullOrEmpty(json)) return;

            MatchCollection objs = ObjetoJson.Matches(json);
            for (int i = 0; i < objs.Count; i++)
            {
                string o = objs[i].Value;
                Match mx = CampoX.Match(o), my = CampoY.Match(o);
                if (!mx.Success || !my.Success) continue;
                float x, y;
                if (!float.TryParse(mx.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                if (!float.TryParse(my.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out y)) continue;
                Match mc = CampoCor.Match(o), mt = CampoTexto.Match(o);
                int cor = 0;
                if (mc.Success) int.TryParse(mc.Groups[1].Value, out cor);
                string texto = mt.Success ? Regex.Unescape(mt.Groups[1].Value) : "";
                NovoPino(pinos.Count + 1, new Vector2(x, y), CoresDosPinos[Mathf.Clamp(cor, 0, CoresDosPinos.Length - 1)], texto);
            }
        }

        void NovoPino(int numero, Vector2 uv, Color cor, string texto)
        {
            RectTransform rt = InvUI.Rect(content, "ponto" + numero);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(22f, 22f);
            Image borda = InvUI.Img(rt, "borda", new Color(0.1f, 0.08f, 0.05f, 0.9f));
            InvUI.Stretch(borda.rectTransform, -2f, -2f, -2f, -2f);
            Image disco = InvUI.Img(rt, "disco", cor);
            InvUI.Stretch(disco.rectTransform);
            Text n = InvUI.Label(rt, "n", numero.ToString(), 12, TextAnchor.MiddleCenter, Color.white);
            InvUI.Stretch(n.rectTransform);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);           // losango: não confunde com as setas
            n.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            pinos.Add(rt);
            uvsDosPinos.Add(uv);
            textosDosPinos.Add(texto);
        }

        /// <summary>Ponto (0..1, y para cima) do mapa que está sob a mira, no centro da janela.</summary>
        Vector2 UVDaMira()
        {
            Vector2 size = FitSize() * zoom;
            if (size.x < 1f || size.y < 1f) return new Vector2(0.5f, 0.5f);
            return new Vector2(0.5f - pan.x / size.x, 0.5f - pan.y / size.y);
        }

        void MarcarPonto()
        {
            if (mapa == null) return;
            Vector2 uv = UVDaMira();
            if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) return;
            List<MapPin> lista = MapPins.Parse(MapPins.Raw(mapa.Id));
            if (lista.Count >= MapPins.MaxPerMap) { PropsBridge.Hint(player, "Este mapa já está cheio de pontos.", 2f); return; }
            int numeroDoJogador = player.PlayerIndex + 1;
            MapPin novo = new MapPin();
            novo.x = uv.x;
            novo.y = uv.y;
            novo.color = player.PlayerIndex % MapPins.Palette.Length;
            novo.text = "Marcado por J" + numeroDoJogador;
            lista.Add(novo);
            MapPins.Save(mapa.Id, lista);
            AvisarColegas("J" + numeroDoJogador + " marcou um ponto no mapa (M)");
            AtualizarPinos();
        }

        /// <summary>Apaga o ponto mais perto da mira (até uns 40 px).</summary>
        void ApagarPonto()
        {
            if (mapa == null) return;
            List<MapPin> lista = MapPins.Parse(MapPins.Raw(mapa.Id));
            if (lista.Count == 0) return;
            Vector2 size = FitSize() * zoom;
            Vector2 centro = UVDaMira();
            int melhor = -1;
            float melhorDist = 40f;
            for (int i = 0; i < lista.Count; i++)
            {
                float dx = (lista[i].x - centro.x) * size.x;
                float dy = (lista[i].y - centro.y) * size.y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < melhorDist) { melhorDist = d; melhor = i; }
            }
            if (melhor < 0) return;
            lista.RemoveAt(melhor);
            MapPins.Save(mapa.Id, lista);
            AtualizarPinos();
        }

        void AvisarColegas(string texto)
        {
            for (int i = 0; i < PlayerContext.All.Count; i++)
            {
                PlayerContext p = PlayerContext.All[i];
                if (p == null || p == player || p.IsDead) continue;
                PropsBridge.Hint(p, texto, 2.5f);
            }
        }

        void AtualizarRodape(bool mouse)
        {
            string texto = null;
            if (mouse)
            {
                Vector2 m = Mouse.current.position.ReadValue();
                for (int i = pinos.Count - 1; i >= 0; i--)
                    if (InvUI.Hit(pinos[i], m)) { texto = (i + 1) + ". " + textosDosPinos[i]; break; }
            }
            if (texto == null)
                texto = mouse
                    ? "Arraste: mover  •  Roda: zoom  •  F: você  •  Enter: marcar ponto  •  Delete: apagar  •  M: fechar"
                    : "Analógico esq.: mover  •  Analógico dir. / LT RT: zoom  •  LB: você  •  A: marcar ponto  •  X: apagar  •  B: fechar";
            rodape.text = texto;
        }
    }
}
