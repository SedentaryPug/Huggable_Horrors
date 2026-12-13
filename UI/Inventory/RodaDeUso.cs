using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>
    /// Roda de itens por mão e Switch mode (os atalhos de mão do controle). Um por jogador, criado sozinho.
    ///
    ///   D-pad ESQUERDA / DIREITA   toque  = guarda o item daquela mão; de novo = volta a equipar o que estava
    ///                              segurar = roda de itens (o hotbar) só para AQUELA mão: escolher equipa direto nela
    ///   D-pad CIMA                 Switch mode: os modos de usar dos itens equipados (uma / duas mãos, estilo, passar de mão, largar)
    ///
    /// Dentro de qualquer um dos dois: a câmera fica presa (andar, correr e pausar continuam), o analógico direito gira a seleção,
    /// A confirma (e não pula), apertar o mesmo D-pad de novo fecha. QUALQUER OUTRA AÇÃO (atacar, interagir, agachar, ação secundária...)
    /// fecha a roda e acontece normalmente. Ao abrir a roda de itens a mochila é puxada para a frente (sem mergulhar): ver MochilaCadernoJogador.
    ///
    /// Teclado (sem D-pad): Z / X seguram para a roda da mão esquerda / direita (toque = guarda / equipa de novo), C abre o Switch mode;
    /// a seleção é pela roda do mouse ou setas esquerda / direita e Enter confirma.
    /// </summary>
    [AddComponentMenu("HorrorFPS/UI/Roda de Uso (itens por mão e Switch mode)")]
    [PlayerModule("Interface", 8)]
    public class RodaDeUso : MonoBehaviour
    {
        public const string Chave = "roda_de_uso";

        public enum Tipo { Nenhuma, RodaDeItens, Switch }

        [Header("Botões (caminhos do Input System)")]
        [SerializeField] string dpadEsquerda = "<Gamepad>/dpad/left";
        [SerializeField] string dpadDireita = "<Gamepad>/dpad/right";
        [SerializeField] string dpadCima = "<Gamepad>/dpad/up";
        [SerializeField] string confirmarControle = "<Gamepad>/buttonSouth";
        [SerializeField] string tecladoMaoEsquerda = "<Keyboard>/z";
        [SerializeField] string tecladoMaoDireita = "<Keyboard>/x";
        [SerializeField] string tecladoSwitch = "<Keyboard>/c";

        [Header("Tempos")]
        [Tooltip("Quanto segurar o D-pad para abrir a roda de itens (s). Soltar antes disso é um toque.")]
        [SerializeField] float segurarParaAbrir = 0.35f;
        [Tooltip("Zona morta do analógico direito para escolher na roda.")]
        [SerializeField] float zonaMorta = 0.5f;

        [Header("Visual")]
        [SerializeField] float raio = 175f;
        [SerializeField] float tamanhoDoSlot = 84f;
        [SerializeField] int maximoNaRoda = 12;

        [Header("Textos")]
        [SerializeField] string textoMaoVazia = "Mão vazia";
        [SerializeField] string textoSemItens = "Nada para equipar nesta mão.";
        [SerializeField] string textoSemModos = "Nada equipado.";

        // entradas -----------------------------------------------------------------
        class Entrada
        {
            public string titulo, detalhe;
            public Sprite icone;
            public Color cor = Color.white;
            public bool atual;
            public Action acao;
        }

        PlayerContext player;
        PlayerOverlay overlay;
        ItemInput input;
        InventoryOwner owner;
        EquipmentController equip;
        Hotbar hotbar;
        HotbarHUD hud;
        PlayerInput playerInput;

        InputActionAsset asset;
        InputAction aEsq, aDir, aCima, aConfirmar, aStick, aKbEsq, aKbDir, aKbSwitch, aKbEsquerda, aKbDireita, aKbScroll;
        float nextSync;

        // teclas D-pad: tempo de aperto (-1 = solto) e se a roda já abriu por esse aperto
        float apertoEsq = -1f, apertoDir = -1f;
        bool abriuEsq, abriuDir;
        bool ignorarSoltarEsq, ignorarSoltarDir;
        readonly ItemInstance[] ultimo = new ItemInstance[2];       // o que estava na mão antes do toque que guardou (0 = esquerda, 1 = direita)

        // roda aberta
        Tipo tipo = Tipo.Nenhuma;
        HandSide lado = HandSide.None;
        readonly List<Entrada> entradas = new List<Entrada>();
        readonly List<ItemInstance> buffer = new List<ItemInstance>();
        int selecionada;
        int abertaNoQuadro;
        bool travado;
        RectTransform layer;
        readonly List<RectTransform> slots = new List<RectTransform>();
        readonly List<Image> bordas = new List<Image>();
        Text tituloCentro, detalheCentro, cabecalho, dicas;

        public Tipo Aberta { get { return tipo; } }
        public bool IsOpen { get { return tipo != Tipo.Nenhuma; } }

        // ------------------------------------------------------------------ instalação automática e consulta
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            PlayerContext.PlayerSpawned -= Instalar;
            PlayerContext.PlayerSpawned += Instalar;
        }

        static void Instalar(PlayerContext p)
        {
            if (p != null && p.GetComponentInChildren<RodaDeUso>(true) == null) p.gameObject.AddComponent<RodaDeUso>();
        }

        /// <summary>True se a roda de ITENS deste jogador está aberta: a mochila é puxada para a frente (MochilaCadernoJogador).</summary>
        public static bool PuxaAMochila(PlayerContext p)
        {
            if (p == null) return false;
            RodaDeUso r = p.GetComponentInChildren<RodaDeUso>(true);
            return r != null && r.tipo == Tipo.RodaDeItens;
        }

        /// <summary>True se alguma roda deste jogador está aberta (outros sistemas não abrem nada por cima).</summary>
        public static bool AbertaPara(PlayerContext p)
        {
            if (p == null) return false;
            RodaDeUso r = p.GetComponentInChildren<RodaDeUso>(true);
            return r != null && r.IsOpen;
        }

        bool Init()
        {
            if (overlay != null && input != null && owner != null && player != null && player.Input != null) return true;
            player = PlayerRef.ContextOf(this);
            overlay = PlayerRef.Find<PlayerOverlay>(this);
            input = PlayerRef.Find<ItemInput>(this);
            owner = PlayerRef.Find<InventoryOwner>(this);
            equip = PlayerRef.Find<EquipmentController>(this);
            hotbar = PlayerRef.Find<Hotbar>(this);
            hud = PlayerRef.Find<HotbarHUD>(this);
            return player != null && overlay != null && input != null && owner != null && player.Input != null;
        }

        void Awake()
        {
            playerInput = PlayerRef.InputOf(this);
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "HorrorFPS.RodaDeUso";
            InputActionMap map = asset.AddActionMap("RodaDeUso");
            aEsq = Botao(map, "DpadEsq", dpadEsquerda);
            aDir = Botao(map, "DpadDir", dpadDireita);
            aCima = Botao(map, "DpadCima", dpadCima);
            aConfirmar = Botao(map, "Confirmar", confirmarControle, "<Keyboard>/enter", "<Keyboard>/numpadEnter");
            aKbEsq = Botao(map, "KbEsq", tecladoMaoEsquerda);
            aKbDir = Botao(map, "KbDir", tecladoMaoDireita);
            aKbSwitch = Botao(map, "KbSwitch", tecladoSwitch);
            aKbEsquerda = Botao(map, "KbSetaEsq", "<Keyboard>/leftArrow");
            aKbDireita = Botao(map, "KbSetaDir", "<Keyboard>/rightArrow");
            aKbScroll = map.AddAction("KbScroll", InputActionType.Value, "<Mouse>/scroll");
            aStick = map.AddAction("Stick", InputActionType.Value, "<Gamepad>/rightStick");
        }

        static InputAction Botao(InputActionMap map, string nome, params string[] caminhos)
        {
            InputAction a = map.AddAction(nome, InputActionType.Button);
            for (int i = 0; i < caminhos.Length; i++) if (!string.IsNullOrEmpty(caminhos[i])) a.AddBinding(caminhos[i]);
            return a;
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

            bool bloqueado = input.Paused || player.IsDead || !player.Input.IsActive;
            if (bloqueado || player.IsControlLocked || FrameworkBridge.IsLockedByOthers(player, Chave) || InventoryScreenAberta())
            {
                if (IsOpen) Fechar();
                apertoEsq = apertoDir = -1f;
                return;
            }

            if (IsOpen && Time.frameCount != abertaNoQuadro && OutraAcao()) Fechar();

            TickDpad(aEsq, aKbEsq, HandSide.Left, ref apertoEsq, ref abriuEsq, ref ignorarSoltarEsq);
            TickDpad(aDir, aKbDir, HandSide.Right, ref apertoDir, ref abriuDir, ref ignorarSoltarDir);
            if (ApertouSwitch())
            {
                if (tipo == Tipo.Switch) Fechar();
                else AbrirSwitch();
            }

            if (IsOpen) TickAberta();
        }

        bool InventoryScreenAberta()
        {
            InventoryScreen inv = PlayerRef.Find<InventoryScreen>(this);
            return inv != null && inv.IsOpen;
        }

        bool ApertouSwitch() { return aCima.WasPressedThisFrame() || aKbSwitch.WasPressedThisFrame(); }

        /// <summary>Qualquer outra ação do jogador (que não é andar, olhar, correr, pausar nem os botões da própria roda).</summary>
        bool OutraAcao()
        {
            if (ItemInput.Pressed(input.UseLeft) || ItemInput.Pressed(input.UseRight)) return true;
            if (ItemInput.Pressed(input.SecLeft) || ItemInput.Pressed(input.SecRight)) return true;
            if (ItemInput.Pressed(input.Reload) || ItemInput.Pressed(input.Toggle) || ItemInput.Pressed(input.ToggleBag)) return true;
            if (ItemInput.Pressed(input.Objectives) || ItemInput.Pressed(input.OpenDiary)) return true;
            if (ItemInput.Pressed(input.DropEquipped) || ItemInput.Pressed(input.TwoHand) || ItemInput.Pressed(input.SwitchStyle)) return true;
            if (player.Input.InteractPressed || player.Input.CrouchPressed) return true;
            return false;
        }

        // ------------------------------------------------------------------ D-pad esquerda / direita: toque x segurar
        void TickDpad(InputAction pad, InputAction teclado, HandSide mao, ref float aperto, ref bool abriu, ref bool ignorarSoltar)
        {
            bool apertou = pad.WasPressedThisFrame() || teclado.WasPressedThisFrame();
            bool segurando = pad.IsPressed() || teclado.IsPressed();

            if (apertou)
            {
                // com uma roda aberta: o mesmo botão fecha; o outro fecha e começa o seu próprio aperto
                if (IsOpen)
                {
                    bool mesma = tipo == Tipo.RodaDeItens && lado == mao;
                    Fechar();
                    if (mesma) { ignorarSoltar = true; aperto = -1f; return; }
                }
                aperto = Time.unscaledTime;
                abriu = false;
                ignorarSoltar = false;
            }

            if (aperto < 0f)
            {
                if (!segurando) ignorarSoltar = false;
                return;
            }

            if (segurando)
            {
                if (!abriu && Time.unscaledTime - aperto >= Mathf.Max(0.1f, segurarParaAbrir))
                {
                    abriu = true;
                    AbrirRoda(mao);
                }
                return;
            }

            // soltou
            bool tocou = !abriu;
            aperto = -1f;
            abriu = false;
            if (tocou && !ignorarSoltar) Toque(mao);
            ignorarSoltar = false;
        }

        /// <summary>Toque: guarda o item da mão; de novo, volta a equipar o que estava.</summary>
        void Toque(HandSide mao)
        {
            int i = mao == HandSide.Left ? 0 : 1;
            ItemInstance atual = owner.GetHandItem(mao);
            if (atual != null)
            {
                if (owner.IsCarried(atual)) { Aviso("Isto é carregado: largue pelo Switch mode (D-pad cima)."); return; }
                ultimo[i] = atual;
                owner.Unequip(atual);
                Aviso("Guardou: " + atual.GetName(this));
                return;
            }
            ItemInstance volta = ultimo[i];
            if (volta == null || volta.data == null || volta.container == null || owner.IsEquipped(volta))
            {
                ultimo[i] = null;
                Aviso(textoSemItens);
                return;
            }
            if (owner.EquipToHand(volta, mao)) Aviso((mao == HandSide.Left ? "Mão esquerda: " : "Mão direita: ") + volta.GetName(this));
            else Aviso(textoSemItens);
        }

        // ------------------------------------------------------------------ montar as entradas
        void AbrirRoda(HandSide mao)
        {
            if (IsOpen) Fechar();
            entradas.Clear();

            ItemInstance naMao = owner.GetHandItem(mao);
            Entrada vazia = new Entrada();
            vazia.titulo = textoMaoVazia;
            vazia.detalhe = naMao != null ? "Guardar " + naMao.GetName(this) : "";
            vazia.cor = new Color(0.55f, 0.58f, 0.55f, 1f);
            vazia.atual = naMao == null;
            ItemInstance guardado = naMao;
            vazia.acao = delegate
            {
                if (guardado == null) return;
                if (owner.IsCarried(guardado)) { Aviso("Isto é carregado: largue pelo Switch mode (D-pad cima)."); return; }
                ultimo[mao == HandSide.Left ? 0 : 1] = guardado;
                owner.Unequip(guardado);
                Aviso("Guardou: " + guardado.GetName(this));
            };
            entradas.Add(vazia);

            // primeiro o que está no hotbar (na ordem dos slots), depois os outros itens de mão da mochila
            List<ItemInstance> lista = new List<ItemInstance>();
            if (hotbar != null)
                for (int i = 0; i < hotbar.Slots; i++)
                {
                    ItemInstance it = hotbar.GetItem(i);
                    if (it != null && it.data != null && !lista.Contains(it)) lista.Add(it);
                }
            buffer.Clear();
            owner.GetAllItems(buffer);
            for (int i = 0; i < buffer.Count; i++)
            {
                ItemInstance it = buffer[i];
                if (it == null || it.data == null || lista.Contains(it)) continue;
                if (!owner.IsHandItem(it) || it.data.IsCarryOnly) continue;
                lista.Add(it);
            }

            for (int i = 0; i < lista.Count && entradas.Count < Mathf.Max(2, maximoNaRoda); i++)
            {
                ItemInstance it = lista[i];
                if (it.data.IsCarryOnly) continue;
                Entrada e = new Entrada();
                e.titulo = it.GetName(this);
                e.icone = it.data.icon;
                e.cor = it.data.color;
                bool deMao = owner.IsHandItem(it);
                HandSide em = deMao ? owner.HandOf(it) : HandSide.None;
                e.atual = em == mao;
                if (deMao)
                {
                    e.detalhe = em == HandSide.None ? "Equipar" : (em == mao ? "Na mão" : "Passar para esta mão");
                    ItemInstance alvo = it;
                    e.acao = delegate
                    {
                        if (owner.EquipToHand(alvo, mao)) Aviso((mao == HandSide.Left ? "Mão esquerda: " : "Mão direita: ") + alvo.GetName(this));
                        else Aviso("Não dá para equipar isto agora.");
                    };
                }
                else
                {
                    e.detalhe = "Usar";
                    ItemInstance alvo = it;
                    e.acao = delegate
                    {
                        InventoryOwner.UseResult r = owner.UseItem(alvo);
                        if (!string.IsNullOrEmpty(r.message)) Aviso(r.message);
                    };
                }
                entradas.Add(e);
            }

            if (entradas.Count <= 1 && naMao == null) { Aviso(textoSemItens); return; }

            tipo = Tipo.RodaDeItens;
            lado = mao;
            selecionada = 0;
            for (int i = 0; i < entradas.Count; i++) if (entradas[i].atual) selecionada = i;
            Abrir();
        }

        void AbrirSwitch()
        {
            if (IsOpen) Fechar();
            entradas.Clear();

            for (int n = 0; n < 2; n++)
            {
                HandSide mao = n == 0 ? HandSide.Right : HandSide.Left;
                ItemInstance it = owner.GetHandItem(mao);
                if (it == null || it.data == null) continue;
                HandSide outra = mao == HandSide.Right ? HandSide.Left : HandSide.Right;
                string quem = (mao == HandSide.Right ? "Mão direita" : "Mão esquerda") + ": " + it.GetName(this);
                bool lanterna = it.data.equip != null && it.data.equip.kind == EquipKind.Flashlight;
                bool duas = owner.TwoHandSide == mao;
                ItemInstance alvo = it;
                HandSide m = mao;

                if (!lanterna && !owner.NeedsBothHands(it) && !it.data.IsCarryOnly)
                {
                    Entrada e = Novo(it, duas ? "Voltar para uma mão" : "Segurar com as duas mãos", quem);
                    e.atual = duas;
                    e.acao = delegate { Aviso(owner.ToggleTwoHanded(m)); };
                    entradas.Add(e);
                }
                if (equip != null && equip.CanSwitchStyleOf(mao))
                {
                    Entrada e = Novo(it, "Estilo: " + equip.NextStyleLabelOf(mao), quem);
                    e.acao = delegate { if (!equip.SwitchStyleOf(m)) Aviso("Essa mão está ocupada."); };
                    entradas.Add(e);
                }
                if (!duas && owner.GetHandItem(outra) == null && !owner.NeedsBothHands(it) && !it.data.IsCarryOnly)
                {
                    Entrada e = Novo(it, outra == HandSide.Left ? "Passar para a mão esquerda" : "Passar para a mão direita", quem);
                    e.acao = delegate
                    {
                        if (owner.EquipToHand(alvo, m == HandSide.Right ? HandSide.Left : HandSide.Right))
                            Aviso(alvo.GetName(this) + " na outra mão.");
                    };
                    entradas.Add(e);
                }
                if (equip != null)
                {
                    Entrada e = Novo(it, "Largar", quem);
                    e.cor = new Color(0.9f, 0.45f, 0.4f, 1f);
                    e.acao = delegate { equip.DropFromHand(m); };
                    entradas.Add(e);
                }
            }

            if (entradas.Count == 0) { Aviso(textoSemModos); return; }
            tipo = Tipo.Switch;
            lado = HandSide.None;
            selecionada = 0;
            for (int i = 0; i < entradas.Count; i++) if (entradas[i].atual) { selecionada = i; break; }
            Abrir();
        }

        Entrada Novo(ItemInstance it, string titulo, string detalhe)
        {
            Entrada e = new Entrada();
            e.titulo = titulo;
            e.detalhe = detalhe;
            e.icone = it != null && it.data != null ? it.data.icon : null;
            e.cor = it != null && it.data != null ? it.data.color : Color.white;
            return e;
        }

        // ------------------------------------------------------------------ abrir / fechar
        void Abrir()
        {
            abertaNoQuadro = Time.frameCount;
            if (!travado)
            {
                travado = true;
                player.Input.SetLookLocked(this, true);        // a câmera fica presa: o analógico direito é da roda
                player.Input.SetJumpBlocked(this, true);       // A confirma, não pula
            }
            Construir();
            Atualizar();
        }

        public void Fechar()
        {
            if (travado && player != null && player.Input != null)
            {
                player.Input.SetLookLocked(this, false);
                player.Input.SetJumpBlocked(this, false);
            }
            travado = false;
            tipo = Tipo.Nenhuma;
            lado = HandSide.None;
            if (layer != null) Destroy(layer.gameObject);
            layer = null;
            slots.Clear();
            bordas.Clear();
            entradas.Clear();
        }

        // ------------------------------------------------------------------ escolher e confirmar
        void TickAberta()
        {
            int n = entradas.Count;
            if (n == 0) { Fechar(); return; }

            Vector2 s = aStick.ReadValue<Vector2>();
            if (s.magnitude >= zonaMorta)
            {
                float ang = Mathf.Atan2(s.x, s.y) * Mathf.Rad2Deg;       // 0 = cima, sentido horário
                if (ang < 0f) ang += 360f;
                selecionada = Mathf.RoundToInt(ang / (360f / n)) % n;
            }
            int passo = 0;
            if (aKbEsquerda.WasPressedThisFrame()) passo = -1;
            if (aKbDireita.WasPressedThisFrame()) passo = 1;
            float sy = aKbScroll.ReadValue<Vector2>().y;
            if (sy > 0.01f) passo = -1; else if (sy < -0.01f) passo = 1;
            if (passo != 0) selecionada = ((selecionada + passo) % n + n) % n;

            if (Time.frameCount != abertaNoQuadro && aConfirmar.WasPressedThisFrame())
            {
                Action acao = entradas[Mathf.Clamp(selecionada, 0, n - 1)].acao;
                Fechar();
                if (acao != null) acao();
                return;
            }
            Atualizar();
        }

        void Aviso(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return;
            if (hud != null) hud.Notify(texto);
            else PropsBridge.Hint(player, texto, 2.2f);
        }

        // ------------------------------------------------------------------ visual
        void Construir()
        {
            if (layer != null) Destroy(layer.gameObject);
            slots.Clear();
            bordas.Clear();
            layer = overlay.NewLayer("roda_de_uso");

            Image fundo = InvUI.Img(layer, "escurecer", new Color(0f, 0f, 0f, 0.42f));
            InvUI.Stretch(fundo.rectTransform);
            fundo.raycastTarget = false;

            string quem = tipo == Tipo.Switch ? "Modos de usar" : (lado == HandSide.Left ? "Mão esquerda" : "Mão direita");
            cabecalho = InvUI.Label(layer, "cabecalho", quem, 24, TextAnchor.MiddleCenter, InvUI.Accent);
            InvUI.Center(cabecalho.rectTransform, 520f, 34f, 0f, raio + tamanhoDoSlot + 30f);

            tituloCentro = InvUI.Label(layer, "titulo", "", 22, TextAnchor.MiddleCenter, InvUI.TextColor);
            InvUI.Center(tituloCentro.rectTransform, 300f, 56f, 0f, 22f);
            detalheCentro = InvUI.Label(layer, "detalhe", "", 15, TextAnchor.UpperCenter, InvUI.TextDim);
            InvUI.Center(detalheCentro.rectTransform, 300f, 60f, 0f, -34f);

            bool pad = player.Input.IsGamepad;
            dicas = InvUI.Label(layer, "dicas", pad
                ? "Analógico direito: escolher  •  A: confirmar  •  D-pad: fechar"
                : "Roda do mouse ou setas: escolher  •  Enter: confirmar  •  Z / X / C: fechar",
                14, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.55f));
            InvUI.Center(dicas.rectTransform, 700f, 24f, 0f, -(raio + tamanhoDoSlot + 30f));

            int n = entradas.Count;
            float r = n <= 1 ? 0f : raio;
            for (int i = 0; i < n; i++)
            {
                float a = (360f / n) * i * Mathf.Deg2Rad;
                Vector2 p = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
                RectTransform slot = InvUI.Rect(layer, "slot" + i);
                InvUI.Center(slot, tamanhoDoSlot, tamanhoDoSlot, p.x, p.y);
                Image borda = InvUI.Img(slot, "borda", InvUI.Accent);
                InvUI.Stretch(borda.rectTransform, -4f, -4f, -4f, -4f);
                borda.raycastTarget = false;
                Image bg = InvUI.Img(slot, "fundo", entradas[i].atual ? InvUI.PanelLight : InvUI.Panel);
                InvUI.Stretch(bg.rectTransform);
                bg.raycastTarget = false;
                Image ic = InvUI.Img(slot, "icone", Color.white);
                InvUI.Stretch(ic.rectTransform, 10f, 10f, 10f, 10f);
                ic.raycastTarget = false;
                if (entradas[i].icone != null) { ic.sprite = entradas[i].icone; ic.color = Color.white; ic.preserveAspect = true; }
                else { ic.sprite = InvUI.White; ic.color = entradas[i].cor; }
                if (entradas[i].atual)
                {
                    Text marca = InvUI.Label(slot, "marca", "●", 14, TextAnchor.UpperRight, InvUI.Accent);
                    InvUI.Stretch(marca.rectTransform, 4f, 2f, 6f, 2f);
                    marca.raycastTarget = false;
                }
                slots.Add(slot);
                bordas.Add(borda);
            }
        }

        void Atualizar()
        {
            if (layer == null) return;
            int n = Mathf.Min(entradas.Count, slots.Count);
            selecionada = Mathf.Clamp(selecionada, 0, Mathf.Max(0, n - 1));
            for (int i = 0; i < n; i++)
            {
                bool sel = i == selecionada;
                slots[i].localScale = Vector3.one * (sel ? 1.18f : 1f);
                bordas[i].color = sel ? InvUI.Accent : new Color(0f, 0f, 0f, 0f);
            }
            if (n > 0)
            {
                Entrada e = entradas[selecionada];
                tituloCentro.text = e.titulo;
                detalheCentro.text = e.detalhe ?? "";
            }
        }
    }
}
