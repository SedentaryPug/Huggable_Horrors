using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Uma receita de combinar dois itens do inventário num terceiro (ex.: Pano + Álcool = Pano com álcool).</summary>
    [Serializable]
    public class ReceitaDeItens
    {
        [Tooltip("Id do primeiro ingrediente (ItemData.Id).")]
        public string itemA;
        [Tooltip("Id do segundo ingrediente. Pode ser igual ao primeiro (precisa de 2 unidades).")]
        public string itemB;
        [Tooltip("Id do item que sai.")]
        public string resultado;
        [Min(1)] public int quantidade = 1;
        [Tooltip("O primeiro ingrediente some ao combinar.")]
        public bool consumirA = true;
        [Tooltip("O segundo ingrediente some ao combinar.")]
        public bool consumirB = true;
        [Tooltip("Texto mostrado ao combinar. Vazio = 'Você fez: <nome do resultado>'.")]
        public string mensagem;

        public bool Usa(string a, string b)
        {
            return (itemA == a && itemB == b) || (itemA == b && itemB == a);
        }
    }

    /// <summary>
    /// Tabela de receitas de combinar itens. Crie com Create > Huggable Horrors > Receitas de itens e salve em
    /// Assets/Resources/HorrorFPS/Receitas (só uma). No inventário, o menu de um item ganha "Combinar com X" para cada item da mochila
    /// que forme uma receita com ele. Sem o asset, não existe nenhuma receita.
    /// </summary>
    [CreateAssetMenu(menuName = "Huggable Horrors/Receitas de itens", fileName = "Receitas")]
    public class ReceitasDeItens : ScriptableObject
    {
        public const string ResourcePath = "HorrorFPS/Receitas";

        public List<ReceitaDeItens> receitas = new List<ReceitaDeItens>();
    }
}
