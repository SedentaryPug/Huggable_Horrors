using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Um ponto de interesse marcado pelo jogador num mapa: posição normalizada na imagem (0..1, y para cima), anotação e cor.</summary>
    [System.Serializable]
    public class MapPin
    {
        public float x, y;
        public string text = "";
        public int color;
    }

    [System.Serializable]
    class MapPinSet
    {
        public List<MapPin> pins = new List<MapPin>();
    }

    /// <summary>
    /// Pontos de interesse dos mapas. São do GRUPO (um conjunto só por mapa, qualquer jogador vê e edita) e vão para o save sozinhos,
    /// porque ficam numa variável da <see cref="GameSession"/> ("mapa_pontos_v1:&lt;id do item&gt;", JSON). A posição é relativa à imagem
    /// do mapa, não ao mundo: não depende de World Min/Max.
    /// </summary>
    public static class MapPins
    {
        public const int MaxPerMap = 40;
        public const int MaxText = 140;
        const string Prefix = "mapa_pontos_v1:";

        public static readonly Color[] Palette =
        {
            new Color(0.86f, 0.25f, 0.22f, 1f),     // vermelho
            new Color(0.95f, 0.75f, 0.20f, 1f),     // amarelo
            new Color(0.35f, 0.75f, 0.40f, 1f),     // verde
            new Color(0.35f, 0.60f, 0.95f, 1f),     // azul
            new Color(0.70f, 0.45f, 0.90f, 1f),     // roxo
        };
        public static readonly string[] ColorNames = { "Vermelho", "Amarelo", "Verde", "Azul", "Roxo" };

        static Sprite circle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { circle = null; }

        /// <summary>Disco branco com a borda suave (pinte com Image.color).</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle == null)
                {
                    const int n = 48;
                    Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                    Color32[] px = new Color32[n * n];
                    float r = n * 0.5f - 1f;
                    for (int y = 0; y < n; y++)
                        for (int x = 0; x < n; x++)
                        {
                            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                            float a = Mathf.Clamp01(r - d + 0.5f);
                            px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                        }
                    t.SetPixels32(px);
                    t.Apply();
                    t.filterMode = FilterMode.Bilinear;
                    t.hideFlags = HideFlags.HideAndDontSave;
                    circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                    circle.hideFlags = HideFlags.HideAndDontSave;
                }
                return circle;
            }
        }

        public static string Key(string mapId) { return Prefix + mapId; }

        /// <summary>O JSON guardado (barato de comparar: serve para saber se alguém mudou os pontos).</summary>
        public static string Raw(string mapId) { return GameSession.GetString(Key(mapId), ""); }

        public static List<MapPin> Parse(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return new List<MapPin>();
            try
            {
                MapPinSet set = JsonUtility.FromJson<MapPinSet>(raw);
                if (set != null && set.pins != null) return set.pins;
            }
            catch (System.Exception) { }
            return new List<MapPin>();
        }

        /// <summary>Grava a lista e devolve o JSON gravado.</summary>
        public static string Save(string mapId, List<MapPin> pins)
        {
            string raw = "";
            if (pins != null && pins.Count > 0)
            {
                MapPinSet set = new MapPinSet();
                set.pins = pins;
                raw = JsonUtility.ToJson(set);
            }
            if (raw.Length == 0) GameSession.Remove(Key(mapId));
            else GameSession.SetString(Key(mapId), raw);
            return raw;
        }

        public static int Count(string mapId) { return Parse(Raw(mapId)).Count; }
    }
}
