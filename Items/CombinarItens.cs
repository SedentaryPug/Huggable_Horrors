using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Combinar itens do inventário por receita (<see cref="ReceitasDeItens"/>). Os menus do inventário chamam
    /// <see cref="AddEntries"/>; o resto do jogo pode chamar <see cref="Combinar"/> direto (ex.: uma bancada).
    /// Os ingredientes saem do inventário do dono e o resultado entra nele; se não couber, nada muda.
    /// </summary>
    public static class CombinarItens
    {
        static ReceitasDeItens tabela;
        static bool carregada;
        static readonly List<ItemInstance> buffer = new List<ItemInstance>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { tabela = null; carregada = false; buffer.Clear(); }

        public static IList<ReceitaDeItens> Receitas
        {
            get
            {
                if (!carregada) { carregada = true; tabela = Resources.Load<ReceitasDeItens>(ReceitasDeItens.ResourcePath); }
                return tabela != null ? (IList<ReceitaDeItens>)tabela.receitas : new List<ReceitaDeItens>();
            }
        }

        /// <summary>A receita que junta estes dois ids (ou null).</summary>
        public static ReceitaDeItens Achar(string a, string b)
        {
            IList<ReceitaDeItens> todas = Receitas;
            for (int i = 0; i < todas.Count; i++)
                if (todas[i] != null && todas[i].Usa(a, b)) return todas[i];
            return null;
        }

        /// <summary>
        /// Põe no menu do item uma linha "Combinar com X" para cada item do mesmo dono que forme receita com ele.
        /// <paramref name="aoTerminar"/> recebe (deu certo, mensagem) para o inventário mostrar o aviso e redesenhar.
        /// </summary>
        public static void AddEntries(List<ItemMenu.Entry> entries, InventoryOwner owner, ItemInstance item, Action<bool, string> aoTerminar)
        {
            if (entries == null || owner == null || item == null || item.data == null) return;
            if (Receitas.Count == 0) return;

            buffer.Clear();
            owner.GetAllItems(buffer);
            List<string> vistos = new List<string>();
            for (int i = 0; i < buffer.Count; i++)
            {
                ItemInstance outro = buffer[i];
                if (outro == null || outro == item || outro.data == null) continue;
                string id = outro.data.Id;
                if (vistos.Contains(id)) continue;
                ReceitaDeItens r = Achar(item.data.Id, id);
                if (r == null) continue;
                vistos.Add(id);
                ItemData parceiro = outro.data;
                ItemData origem = item.data;
                entries.Add(new ItemMenu.Entry("Combinar com " + parceiro.DisplayNameBase, delegate
                {
                    string msg;
                    bool ok = Combinar(owner, origem.Id, parceiro.Id, out msg);
                    if (aoTerminar != null) aoTerminar(ok, msg);
                }));
            }
            buffer.Clear();
        }

        /// <summary>Combina dois itens do dono. Falso (com o motivo em 'mensagem') se não há receita, falta ingrediente ou não cabe.</summary>
        public static bool Combinar(InventoryOwner owner, string idA, string idB, out string mensagem)
        {
            mensagem = string.Empty;
            ReceitaDeItens r = Achar(idA, idB);
            if (owner == null || r == null) { mensagem = "Isso não combina."; return false; }

            // a receita vale na ordem em que foi escrita, não na ordem em que o jogador clicou
            string a = r.itemA, b = r.itemB;
            int precisaA = a == b ? 2 : 1;
            if (owner.CountOf(a) < precisaA || (a != b && owner.CountOf(b) < 1)) { mensagem = "Falta um ingrediente."; return false; }

            ItemData resultado = ItemDatabase.Find(r.resultado);
            if (resultado == null) { mensagem = "Receita quebrada: não existe o item '" + r.resultado + "'."; return false; }

            ItemData dataA = ItemDatabase.Find(a), dataB = ItemDatabase.Find(b);
            if (dataA == null || dataB == null) { mensagem = "Receita quebrada: ingrediente não existe."; return false; }

            int tiradosA = 0, tiradosB = 0;
            if (r.consumirA) tiradosA = owner.RemoveItem(a, 1);
            if (r.consumirB) tiradosB = owner.RemoveItem(b, 1);

            int quantos = Mathf.Max(1, r.quantidade);
            int entrou = owner.AddItem(resultado, quantos);
            if (entrou < quantos)
            {
                // não coube tudo: desfaz o que entrou e devolve os ingredientes (nada acontece)
                if (entrou > 0) owner.RemoveItem(resultado.Id, entrou);
                if (tiradosA > 0) owner.AddItem(dataA, tiradosA);
                if (tiradosB > 0) owner.AddItem(dataB, tiradosB);
                mensagem = "Sem espaço na mochila.";
                return false;
            }

            mensagem = string.IsNullOrEmpty(r.mensagem) ? "Você fez: " + resultado.DisplayNameBase : r.mensagem;
            return true;
        }
    }
}
