using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Uma anotação do jogador na escrivaninha: o texto e a cor do papelzinho (índice em <see cref="MapPins.Palette"/>).</summary>
    [System.Serializable]
    public class PlayerNote
    {
        public string text = "";
        public int color;
    }

    [System.Serializable]
    class PlayerNoteSet
    {
        public List<PlayerNote> notes = new List<PlayerNote>();
    }

    /// <summary>
    /// Anotações do jogador (escrivaninha da mochila). São do GRUPO (todos veem e editam as mesmas) e vão para o save sozinhas,
    /// porque ficam numa variável da <see cref="GameSession"/> ("notas_jogador_v1", JSON). A primeira da lista é a mais nova.
    /// </summary>
    public static class PlayerNotes
    {
        public const int MaxNotes = 30;
        public const int MaxText = 200;
        const string Key = "notas_jogador_v1";

        /// <summary>O JSON guardado (barato de comparar: serve para saber se alguém mudou as anotações).</summary>
        public static string Raw() { return GameSession.GetString(Key, ""); }

        public static List<PlayerNote> Parse(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return new List<PlayerNote>();
            try
            {
                PlayerNoteSet set = JsonUtility.FromJson<PlayerNoteSet>(raw);
                if (set != null && set.notes != null) return set.notes;
            }
            catch (System.Exception) { }
            return new List<PlayerNote>();
        }

        /// <summary>Grava a lista e devolve o JSON gravado ("" se ficou vazia).</summary>
        public static string Save(List<PlayerNote> notes)
        {
            string raw = "";
            if (notes != null && notes.Count > 0)
            {
                PlayerNoteSet set = new PlayerNoteSet();
                set.notes = notes;
                raw = JsonUtility.ToJson(set);
            }
            if (raw.Length == 0) GameSession.Remove(Key);
            else GameSession.SetString(Key, raw);
            return raw;
        }

        public static int Count() { return Parse(Raw()).Count; }
    }
}
