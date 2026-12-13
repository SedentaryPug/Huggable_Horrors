using System;
using UnityEngine;
using UnityEngine.UI;

namespace HorrorFPS
{
    /// <summary>Construtor de interface por código (sem prefabs), usado pelos módulos novos.</summary>
    public static class InvUI
    {
        static Sprite whiteSprite;
        static Font font;
        static Font paperFont;
        static Sprite keySprite;
        static Sprite arrowSprite;
        static Sprite heartSprite;

        public static readonly Color Panel = new Color(0.05f, 0.055f, 0.06f, 0.94f);
        public static readonly Color PanelLight = new Color(0.11f, 0.12f, 0.125f, 0.96f);
        public static readonly Color Cell = new Color(0.16f, 0.17f, 0.17f, 0.9f);
        public static readonly Color CellBlocked = new Color(0f, 0f, 0f, 0.35f);
        public static readonly Color Accent = new Color(0.78f, 0.62f, 0.28f, 1f);
        public static readonly Color Good = new Color(0.35f, 0.8f, 0.4f, 0.55f);
        public static readonly Color Bad = new Color(0.85f, 0.25f, 0.2f, 0.55f);
        public static readonly Color Swap = new Color(0.9f, 0.75f, 0.25f, 0.55f);
        public static readonly Color TextColor = new Color(0.9f, 0.9f, 0.86f, 1f);
        public static readonly Color TextDim = new Color(0.62f, 0.64f, 0.6f, 1f);

        /// <summary>
        /// Multiplicador do tamanho das letras de todo <see cref="Label"/> criado enquanto vale (a janela da mochila 3D liga 1,3x: ela é
        /// encolhida para caber na parede, então as letras ficam pequenas na tela). Com valor &gt; 1 o texto também não é cortado na vertical.
        /// </summary>
        public static float TextScale = 1f;

        // fontes do sistema, na ordem de preferência (a primeira instalada vale); sem nenhuma, a fonte embutida da Unity
        static readonly string[] UiFonts = { "Segoe UI", "Calibri", "Helvetica Neue", "Roboto", "Noto Sans", "DejaVu Sans", "Arial" };
        static readonly string[] PaperFonts = { "Georgia", "Cambria", "Palatino Linotype", "Book Antiqua", "Times New Roman", "Noto Serif", "DejaVu Serif" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { whiteSprite = null; font = null; paperFont = null; arrowSprite = null; heartSprite = null; keySprite = null; TextScale = 1f; }

        static Font FindOsFont(string[] preferred)
        {
            try
            {
                string[] have = Font.GetOSInstalledFontNames();
                if (have != null)
                    for (int i = 0; i < preferred.Length; i++)
                        for (int k = 0; k < have.Length; k++)
                            if (string.Equals(have[k], preferred[i], StringComparison.OrdinalIgnoreCase))
                            {
                                Font f = Font.CreateDynamicFontFromOSFont(have[k], 16);
                                if (f != null) return f;
                            }
            }
            catch (Exception) { }
            return null;
        }

        public static Sprite White
        {
            get
            {
                if (whiteSprite == null)
                {
                    Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    Color32[] px = new Color32[16];
                    for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                    t.SetPixels32(px); t.Apply();
                    t.hideFlags = HideFlags.HideAndDontSave;
                    whiteSprite = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
                    whiteSprite.hideFlags = HideFlags.HideAndDontSave;
                }
                return whiteSprite;
            }
        }

        /// <summary>Seta (triângulo apontando para cima) desenhada por código: marcador de jogador no mapa.</summary>
        public static Sprite Arrow
        {
            get
            {
                if (arrowSprite == null)
                {
                    const int n = 48;
                    Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                    Color32[] px = new Color32[n * n];
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            // ponta em cima, base embaixo, com um recorte na base (cara de "seta de navegação")
                            float fy = y / (float)(n - 1);
                            float half = (1f - fy) * 0.5f * (n - 1);
                            float dx = Mathf.Abs(x - (n - 1) * 0.5f);
                            float notch = Mathf.Max(0f, (0.28f - fy)) * 0.9f * (n - 1) * 0.5f;     // recorte triangular na base
                            float edge = Mathf.Clamp01(half - dx + 0.5f);
                            float cut = dx < notch ? 0f : 1f;
                            float a = fy < 0.04f ? 0f : edge * cut;
                            px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                        }
                    t.SetPixels32(px);
                    t.Apply();
                    t.filterMode = FilterMode.Bilinear;
                    t.hideFlags = HideFlags.HideAndDontSave;
                    arrowSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                    arrowSprite.hideFlags = HideFlags.HideAndDontSave;
                }
                return arrowSprite;
            }
        }

        /// <summary>Coração simples desenhado por código (branco: pinte com Image.color). Substituto até haver um ícone de verdade.</summary>
        public static Sprite Heart
        {
            get
            {
                if (heartSprite == null)
                {
                    const int n = 64;
                    Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                    Color32[] px = new Color32[n * n];
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            // curva clássica do coração: (x² + y² - 1)³ - x²·y³ <= 0, com bordas suavizadas por amostragem 3x3
                            float cover = 0f;
                            for (int sy = 0; sy < 3; sy++)
                                for (int sx = 0; sx < 3; sx++)
                                {
                                    float u = ((x + (sx + 0.5f) / 3f) / n * 2f - 1f) * 1.25f;
                                    float v = ((y + (sy + 0.5f) / 3f) / n * 2f - 1f) * 1.25f + 0.1f;
                                    float a = u * u + v * v - 1f;
                                    if (a * a * a - u * u * v * v * v <= 0f) cover += 1f / 9f;
                                }
                            px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover * 255f));
                        }
                    t.SetPixels32(px);
                    t.Apply();
                    t.filterMode = FilterMode.Bilinear;
                    t.hideFlags = HideFlags.HideAndDontSave;
                    heartSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                    heartSprite.hideFlags = HideFlags.HideAndDontSave;
                }
                return heartSprite;
            }
        }

        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    font = FindOsFont(UiFonts);
                    if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
                }
                return font;
            }
        }

        /// <summary>Fonte com serifa para o que está "escrito no papel" (objetivos, anotações, documentos). Sem ela, a fonte normal.</summary>
        public static Font PaperFont
        {
            get
            {
                if (paperFont == null)
                {
                    paperFont = FindOsFont(PaperFonts);
                    if (paperFont == null) paperFont = Font;
                }
                return paperFont;
            }
        }

        /// <summary>Põe a fonte de papel num texto já criado e o devolve.</summary>
        public static Text Paper(Text t)
        {
            if (t != null) t.font = PaperFont;
            return t;
        }

        /// <summary>Chave simples (argola, haste e dois dentes) desenhada por código: branca, pinte com Image.color.</summary>
        public static Sprite Key
        {
            get
            {
                if (keySprite == null)
                {
                    const int n = 64;
                    Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                    Color32[] px = new Color32[n * n];
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float cover = 0f;
                            for (int sy = 0; sy < 3; sy++)
                                for (int sx = 0; sx < 3; sx++)
                                    if (InKey(x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f)) cover += 1f / 9f;
                            px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover * 255f));
                        }
                    t.SetPixels32(px);
                    t.Apply();
                    t.filterMode = FilterMode.Bilinear;
                    t.hideFlags = HideFlags.HideAndDontSave;
                    keySprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                    keySprite.hideFlags = HideFlags.HideAndDontSave;
                }
                return keySprite;
            }
        }

        static bool InKey(float u, float v)
        {
            float dx = u - 17f, dy = v - 32f, d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d <= 14f && d >= 6.5f) return true;                                  // argola
            if (u >= 29f && u <= 60f && v >= 29f && v <= 35.5f) return true;         // haste
            if (u >= 29f && u <= 33f && v >= 25f && v <= 39f) return true;           // ombro
            if (u >= 45f && u <= 50f && v >= 21f && v <= 29f) return true;           // dente 1
            if (u >= 54f && u <= 60f && v >= 23f && v <= 29f) return true;           // dente 2
            return false;
        }

        // ------------------------------------------------------------------ layout
        public static RectTransform Rect(Transform parent, string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            return g.GetComponent<RectTransform>();
        }

        public static void Stretch(RectTransform rt, float l = 0f, float t = 0f, float r = 0f, float b = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
        }

        /// <summary>Posiciona com o canto superior esquerdo em (x, y) medido do canto superior esquerdo do pai (y para baixo).</summary>
        public static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void Center(RectTransform rt, float w, float h, float dx = 0f, float dy = 0f)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(dx, dy);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void BottomCenter(RectTransform rt, float w, float h, float dy)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, dy);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------ elementos
        public static Image Img(Transform parent, string name, Color color, Sprite sprite = null)
        {
            RectTransform rt = Rect(parent, name);
            Image im = rt.gameObject.AddComponent<Image>();
            im.sprite = sprite != null ? sprite : White;
            im.color = color;
            im.raycastTarget = false;
            return im;
        }

        public static Text Label(Transform parent, string name, string text, int size, TextAnchor anchor, Color color)
        {
            RectTransform rt = Rect(parent, name);
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            bool big = TextScale > 1.001f;
            t.fontSize = big ? Mathf.RoundToInt(size * TextScale) : size;
            t.alignment = anchor;
            t.color = color;
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = big ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        public static bool Hit(RectTransform rt, Vector2 screenPoint)
        {
            return rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPoint, null);
        }

        /// <summary>Ponto de tela -> coordenadas locais do retângulo (origem no canto superior esquerdo, y para baixo).</summary>
        public static bool ToTopLeftLocal(RectTransform rt, Vector2 screenPoint, out Vector2 local)
        {
            Vector2 p;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPoint, null, out p)) { local = Vector2.zero; return false; }
            Rect r = rt.rect;
            local = new Vector2(p.x - r.xMin, r.yMax - p.y);
            return true;
        }

        /// <summary>Inverso de ToTopLeftLocal: ponto local (origem no canto superior esquerdo, y para baixo) -> ponto de tela.</summary>
        public static Vector2 TopLeftToScreen(RectTransform rt, Vector2 local)
        {
            Rect r = rt.rect;
            Vector3 world = rt.TransformPoint(new Vector3(local.x + r.xMin, r.yMax - local.y, 0f));
            return new Vector2(world.x, world.y);
        }

        /// <summary>
        /// Retângulo de um elemento medido dentro de uma camada (origem no canto superior esquerdo da camada, y para baixo).
        /// Serve para os efeitos desenharem em cima de qualquer elemento, mesmo com a janela redimensionada.
        /// </summary>
        public static Rect RectInLayer(RectTransform layer, RectTransform rt)
        {
            if (layer == null || rt == null) return new Rect();
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);              // 0 = inferior esquerdo, 1 = superior esquerdo, 2 = superior direito, 3 = inferior direito
            Vector2 a, b;
            ToTopLeftLocal(layer, new Vector2(c[1].x, c[1].y), out a);
            ToTopLeftLocal(layer, new Vector2(c[3].x, c[3].y), out b);
            return UnityEngine.Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        public static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, Mathf.Max(0, max - 1)) + "…";
        }
    }
}
