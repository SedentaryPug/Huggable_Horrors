using System;
using UnityEngine;

namespace HorrorFPS
{
    // Ganchos para uma "central" que substitui a barra de abas: a mochila 3D (HuggableHorrors.MergulhoNaMochila) mostra um objeto
    // por aba, escolher um deles abre a aba (OpenTab) e a janela fica colada numa parede do cenário. Sem quem os use, tudo abaixo
    // fica nos valores de sempre e o inventário se comporta como antes.
    public partial class InventoryScreen
    {
        /// <summary>false: sem barra de abas e sem Z/X/LT/RT nem clique para trocar de aba (as abas abrem por <see cref="OpenTab"/>).</summary>
        public bool TabNavigation { get; set; } = true;

        /// <summary>Multiplicador das letras da janela (a mochila 3D encolhe a janela para caber na parede e liga um valor maior). 1 = normal.</summary>
        public float TextScale { get; set; } = 1f;

        /// <summary>O navegador de registros da aba Registros (null fora dela). A mochila 3D o põe em modo gaveteiro (<see cref="RecordBrowser.SetExternal"/>).</summary>
        public RecordBrowser RecordsView { get { return records; } }

        /// <summary>true: a janela está fora de vista; o inventário só move o cursor e fecha com Tab / I / Voltar. Cliques e itens ficam parados.</summary>
        public bool HubMode { get; set; }

        /// <summary>
        /// Chamado quando Tab / I / Voltar são apertados (sem item na mão). Devolver true significa "eu cuido": o inventário não fecha.
        /// </summary>
        public Func<bool> BackIntercept { get; set; }

        /// <summary>Move o cursor para um ponto da tela (pixels); passa a valer o cursor virtual.</summary>
        public void SetCursor(Vector2 screenPoint)
        {
            if (overlay != null) screenPoint = overlay.ClampToViewport(screenPoint);
            cursor = screenPoint;
            keyCursor = true;
            UpdateCursorVisual();
        }

        // ------------------------------------------------------------------ zonas de soltar desenhadas em 3D
        /// <summary>
        /// true: a faixa 2D da lixeira e das mãos fica invisível, mas as áreas de acerto continuam valendo e quem as posiciona
        /// (a mochila 3D, via <see cref="PlaceZones"/>) as coloca em cima de objetos 3D. Soltar um item ali usa a mesma lógica de sempre.
        /// </summary>
        public bool Zones3D
        {
            get { return zones3D; }
            set
            {
                if (zones3D == value) return;
                zones3D = value;
                if (!value) RestoreZones();         // de volta à faixa 2D de sempre
            }
        }
        bool zones3D;

        struct ZoneLayout { public RectTransform rt; public Vector2 pivot, anchoredPosition, sizeDelta; }
        ZoneLayout[] zoneSaved;

        RectTransform[] ZoneRects()
        {
            return new[] { dropZone, handRects[ZoneLeftHand], handRects[ZoneBothHands], handRects[ZoneRightHand] };
        }

        void SaveZones()
        {
            if (zoneSaved != null) return;
            RectTransform[] rts = ZoneRects();
            zoneSaved = new ZoneLayout[rts.Length];
            for (int i = 0; i < rts.Length; i++)
            {
                if (rts[i] == null) continue;
                zoneSaved[i] = new ZoneLayout { rt = rts[i], pivot = rts[i].pivot, anchoredPosition = rts[i].anchoredPosition, sizeDelta = rts[i].sizeDelta };
            }
        }

        void RestoreZones()
        {
            if (zoneSaved == null) return;
            for (int i = 0; i < zoneSaved.Length; i++)
            {
                RectTransform rt = zoneSaved[i].rt;
                if (rt == null) continue;
                rt.pivot = zoneSaved[i].pivot;
                rt.sizeDelta = zoneSaved[i].sizeDelta;
                rt.anchoredPosition = zoneSaved[i].anchoredPosition;
            }
            zoneSaved = null;
            if (projectorZone != null) projectorZone.gameObject.SetActive(false);
        }

        /// <summary>Coloca as áreas de soltar (em pixels de tela): lixeira, mão esquerda, as duas mãos, mão direita.</summary>
        public void PlaceZones(Rect trash, Rect left, Rect both, Rect right)
        {
            if (dropZone == null) return;
            SaveZones();
            PlaceZone(dropZone, trash);
            PlaceZone(handRects[ZoneLeftHand], left);
            PlaceZone(handRects[ZoneBothHands], both);
            PlaceZone(handRects[ZoneRightHand], right);
        }

        static void PlaceZone(RectTransform rt, Rect r)
        {
            if (rt == null) return;
            rt.pivot = new Vector2(0.5f, 0.5f);
            float s = Mathf.Max(0.0001f, rt.lossyScale.x);
            rt.sizeDelta = new Vector2(Mathf.Max(1f, r.width), Mathf.Max(1f, r.height)) / s;
            rt.position = new Vector3(r.center.x, r.center.y, rt.position.z);
        }

        /// <summary>Zona sob o cursor enquanto um item é arrastado: 0 = mão esquerda, 1 = as duas, 2 = mão direita, 3 = lixeira, 4 = projetor, -1 = nenhuma.</summary>
        public int HoverZone
        {
            get
            {
                if (held == null || !ZonesActive) return -1;
                if (OverTrash(cursor)) return 3;
                if (OverProjector(cursor)) return 4;
                return HandZoneAt(cursor);
            }
        }

        /// <summary>O item arrastado cabe nas mãos (equipável e do dono).</summary>
        public bool HeldFitsHands { get { return held != null && owner != null && CanUseInHands(held); } }

        /// <summary>O item arrastado pode ser jogado fora.</summary>
        public bool HeldCanDrop { get { return held != null && held.data != null && held.data.canDrop; } }

        // ------------------------------------------------------------------ atalhos (hotbar) desenhados em 3D
        /// <summary>
        /// true: a coluna 2D de atalhos fica invisível, mas as áreas de acerto dos slots continuam valendo e quem as posiciona
        /// (a mochila 3D, via <see cref="PlaceSlots"/>) as coloca em cima de chaveiros 3D. Soltar um item ali define o atalho e
        /// clicar num slot ocupado tira o atalho, como sempre. Voltar a false restaura o layout original.
        /// </summary>
        public bool Slots3D
        {
            get { return slots3D; }
            set
            {
                if (slots3D == value) return;
                slots3D = value;
                if (!value) RestoreSlots();
            }
        }
        bool slots3D;

        /// <summary>true: as grades e listas da janela não recebem o cursor (a janela está fora de vista, mas os atalhos 3D valem).</summary>
        public bool ViewsBlocked { get; set; }

        /// <summary>true: quem desenha o item na mão em 3D (a mochila 3D) assume; o ícone 2D some, menos sobre as grades da janela.</summary>
        public bool HeldModel3D { get; set; }

        /// <summary>O cursor está sobre uma grade da janela (e as grades recebem o cursor).</summary>
        public bool CursorOverGrid
        {
            get
            {
                if (ViewsBlocked) return false;
                for (int i = 0; i < views.Count; i++)
                {
                    GridView gv = views[i] as GridView;
                    if (gv != null && gv.Contains(cursor)) return true;
                }
                return false;
            }
        }

        ZoneLayout[] slotSaved;

        void RestoreSlots()
        {
            if (slotSaved == null) return;
            for (int i = 0; i < slotSaved.Length; i++)
            {
                RectTransform rt = slotSaved[i].rt;
                if (rt == null) continue;
                rt.pivot = slotSaved[i].pivot;
                rt.sizeDelta = slotSaved[i].sizeDelta;
                rt.anchoredPosition = slotSaved[i].anchoredPosition;
            }
            slotSaved = null;
        }

        /// <summary>Coloca a área de cada slot de atalho (em pixels de tela). Slots além do vetor ficam como estão.</summary>
        public void PlaceSlots(Rect[] rects)
        {
            if (rects == null) return;
            if (slotSaved == null)
            {
                slotSaved = new ZoneLayout[slotRects.Length];
                for (int i = 0; i < slotRects.Length; i++)
                {
                    RectTransform rt = slotRects[i];
                    if (rt == null) continue;
                    slotSaved[i] = new ZoneLayout { rt = rt, pivot = rt.pivot, anchoredPosition = rt.anchoredPosition, sizeDelta = rt.sizeDelta };
                }
            }
            for (int i = 0; i < slotRects.Length && i < rects.Length; i++) PlaceZone(slotRects[i], rects[i]);
        }

        /// <summary>Quantos atalhos o jogador tem.</summary>
        public int HotbarSlotCount { get { return hotbar != null ? hotbar.Slots : 0; } }

        /// <summary>O item que está no atalho (null = vazio).</summary>
        public ItemInstance HotbarItem(int slot) { return hotbar != null ? hotbar.GetItem(slot) : null; }

        /// <summary>Atalho sob o cursor (-1 = nenhum).</summary>
        public int HoverSlot { get { return SlotIndexAt(cursor); } }

        /// <summary>O item arrastado pode virar atalho (é do dono).</summary>
        public bool HeldCanAssign
        {
            get { return held != null && hotbar != null && owner != null && held.container != null && held.container.Owner == owner; }
        }

        // ------------------------------------------------------------------ projetor (inspeção) da mochila 3D
        RectTransform projectorZone;

        /// <summary>true: a inspeção que abrir é "projetada" na parede da mochila 3D (em <see cref="InspectSurface"/>, sem fundo escuro).</summary>
        public bool InspectOnProjector { get; set; }

        /// <summary>A janela de inspeção do item está aberta.</summary>
        public bool InspectOpen { get { return inspect != null && inspect.IsOpen; } }

        /// <summary>Ponto de tela (pixels) -> ponto no mundo sobre a superfície 3D da inspeção. False = o ponteiro não cai nela.</summary>
        public delegate bool SurfaceHitFunc(Vector2 screenPoint, out Vector3 world);

        /// <summary>
        /// Superfície 3D (RectTransform de um Canvas World Space, 920 x 560, pivô no centro) onde a inspeção é "projetada" (a folha do projetor
        /// da mochila 3D). Usada quando <see cref="InspectOnProjector"/> e <see cref="InspectSurfaceHit"/> estão definidos; senão a inspeção abre como sempre.
        /// </summary>
        public RectTransform InspectSurface { get; set; }

        /// <summary>Quem sabe onde o cursor cai na <see cref="InspectSurface"/> (a câmera do interior).</summary>
        public SurfaceHitFunc InspectSurfaceHit { get; set; }

        /// <summary>O item arrastado pode ser inspecionado.</summary>
        public bool HeldCanInspect { get { return held != null && held.data != null && held.data.canInspect; } }

        /// <summary>Liga (ativa) e posiciona a área de soltar do projetor, em pixels de tela. Desligada some sozinha ao desligar Zones3D.</summary>
        public void PlaceProjector(Rect r, bool active)
        {
            if (projectorZone == null) return;
            if (projectorZone.gameObject.activeSelf != active) projectorZone.gameObject.SetActive(active);
            if (active) PlaceZone(projectorZone, r);
        }

        bool OverProjector(Vector2 screenPoint)
        {
            return ZonesActive && projectorZone != null && projectorZone.gameObject.activeInHierarchy && InvUI.Hit(projectorZone, screenPoint);
        }

        void DropOnProjector(ItemInstance it)
        {
            if (it.data == null || !it.data.canInspect)
            {
                Notify("Não dá para inspecionar isto.");
                FxShakeHeld();
                lastDropRejected = true;            // o item volta ao lugar de onde saiu
                return;
            }
            ReturnHeld();                           // o item volta para onde estava e a inspeção abre sobre ele
            OpenInspect(it);
        }

        // ------------------------------------------------------------------ mapa na parede da mochila 3D
        /// <summary>
        /// O visualizador da aba Mapas (null fora dela). Na mochila 3D (sem <see cref="TabNavigation"/>) ele é a folha grampeada no quadro da parede
        /// e quem decide qual mapa mostrar e se pode interagir é a sala de registros (<see cref="MapViewer.Show"/>, <see cref="MapViewer.SetInteractive"/>,
        /// <see cref="MapViewer.PlaceOnScreen"/>).
        /// </summary>
        public MapViewer MapView { get { return mapViewer; } }

        /// <summary>Todos os mapas que o dono tem (na ordem das listas da aba Mapas).</summary>
        public void CollectMaps(System.Collections.Generic.List<ItemInstance> into)
        {
            into.Clear();
            if (owner == null) return;
            for (int i = 0; i < owner.Containers.Count; i++)
            {
                ItemContainer c = owner.Containers[i];
                if (c.Tab != InventoryTab.Maps) continue;
                for (int k = 0; k < c.Items.Count; k++) into.Add(c.Items[k]);
            }
        }

        void HandleHubInput()
        {
            if (ItemInput.Pressed(input.Toggle) || ItemInput.Pressed(input.ToggleBag) || ItemInput.Pressed(input.Cancel))
            {
                if (held != null) ReturnHeld();
                else if (BackIntercept != null && BackIntercept()) return;      // sala de registros: toque volta um nível, segurar guarda a mochila
                else Close();
            }
        }
    }
}
