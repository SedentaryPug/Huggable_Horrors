using System.Collections.Generic;

namespace HorrorFPS
{
    /// <summary>
    /// Qual mapa está grampeado na parede da sala de registros da mochila de cada jogador. Guarda só o Id do item numa variável da
    /// <see cref="GameSession"/> ("mapa_grampeado_v1:&lt;jogador&gt;"), então entra no save sozinho. Sem nada guardado (nunca se grampeou
    /// um mapa) ou com um mapa que o jogador não tem mais, a parede fica vazia.
    /// </summary>
    public static class MapaGrampeado
    {
        const string Prefixo = "mapa_grampeado_v1:";

        public static string Id(int jogador) { return GameSession.GetString(Prefixo + jogador, ""); }

        public static void Definir(int jogador, ItemInstance mapa)
        {
            string id = mapa != null && mapa.data != null ? mapa.data.Id : "";
            if (string.IsNullOrEmpty(id)) GameSession.Remove(Prefixo + jogador);
            else GameSession.SetString(Prefixo + jogador, id);
        }

        /// <summary>O item do mapa grampeado dentre os mapas que o jogador tem (null = parede vazia).</summary>
        public static ItemInstance Achar(int jogador, List<ItemInstance> mapas)
        {
            string id = Id(jogador);
            if (string.IsNullOrEmpty(id) || mapas == null) return null;
            for (int i = 0; i < mapas.Count; i++)
                if (mapas[i] != null && mapas[i].data != null && mapas[i].data.Id == id) return mapas[i];
            return null;
        }
    }
}
