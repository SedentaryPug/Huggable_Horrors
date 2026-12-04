using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Entrega recompensas (e punições) a um jogador. As missões usam isto, mas serve para qualquer script:
    ///   string resumo = Rewards.Grant(pacote, jogador, "enfermeira");
    ///   Rewards.Announce(jogador, resumo);
    /// </summary>
    public static class Rewards
    {
        const string Reason = "reward";

        /// <summary>
        /// Aplica o pacote e devolve o resumo para mostrar na tela ("+15 moedas, Chave de ferro"); vazio se não há o que mostrar.
        /// 'npcId' é quem lembra das recompensas do tipo Memory sem NPC escrito.
        /// </summary>
        public static string Grant(RewardBundle bundle, PlayerContext receiver, string npcId = null)
        {
            if (bundle == null || bundle.IsEmpty) return string.Empty;
            List<string> parts = new List<string>();
            for (int i = 0; i < bundle.rewards.Count; i++)
            {
                if (bundle.rewards[i] == null) continue;
                try { Apply(bundle.rewards[i], receiver, npcId, parts); }
                catch (Exception e) { Debug.LogException(e); }
            }
            return string.Join(", ", parts.ToArray());
        }

        public static string Join(string first, string second)
        {
            if (string.IsNullOrEmpty(first)) return second;
            if (string.IsNullOrEmpty(second)) return first;
            return first + ", " + second;
        }

        public static void Announce(PlayerContext receiver, string summary)
        {
            if (!string.IsNullOrEmpty(summary)) PlayerMessages.Show(receiver, string.Format(UIText.RewardReceived, summary));
        }

        static void Apply(Reward r, PlayerContext receiver, string npcId, List<string> parts)
        {
            switch (r.kind)
            {
                case RewardKind.Item:
                    GiveItem(r, receiver, parts);
                    break;
                case RewardKind.Coins:
                    {
                        string currency = Wallet.Normalize(r.key);
                        int before = Wallet.Get(receiver, currency);
                        int delta = Wallet.Add(receiver, r.amount, currency) - before;
                        if (delta != 0) parts.Add(Signed(delta) + " " + currency);
                        break;
                    }
                case RewardKind.Sanity:
                    if (r.amount == 0) break;
                    DialogueBridge.AddSanity(receiver, r.amount, Reason);
                    parts.Add(string.Format(UIText.RewardSanity, Signed(r.amount)));
                    break;
                case RewardKind.SanityAll:
                    if (r.amount == 0) break;
                    DialogueBridge.AddSanityAll(r.amount, Reason);
                    parts.Add(string.Format(UIText.RewardSanityAll, Signed(r.amount)));
                    break;
                case RewardKind.Heal:
                    {
                        if (r.amount <= 0 || receiver == null) break;
                        IDamageable body = receiver.GetComponentInChildren<IDamageable>(true);
                        if (body == null) break;
                        int healed = Mathf.RoundToInt(body.Heal(r.amount));
                        if (healed > 0) parts.Add(string.Format(UIText.RewardHeal, healed));
                        break;
                    }
                case RewardKind.JournalEntry:
                    if (!string.IsNullOrEmpty(r.key)) Journal.Unlock(r.key);    // o diário avisa sozinho
                    break;
                case RewardKind.SetVariable:
                    if (!string.IsNullOrEmpty(r.key)) GameSession.SetBool(r.key, r.amount >= 0);
                    break;
                case RewardKind.AddCounter:
                    if (!string.IsNullOrEmpty(r.key) && r.amount != 0) GameSession.AddInt(r.key, r.amount);
                    break;
                case RewardKind.Memory:
                    NpcMemory.Remember(string.IsNullOrEmpty(r.npc) ? npcId : r.npc, r.key, receiver, Mathf.Max(1, r.amount));
                    break;
                case RewardKind.StartQuest:
                    if (!Quests.Start(r.key, receiver))
                        Debug.LogWarning("[Rewards] A missão '" + r.key + "' não pôde começar (já começada ou requisitos não cumpridos).");
                    break;
            }
        }

        static void GiveItem(Reward r, PlayerContext receiver, List<string> parts)
        {
            ItemData data = r.item != null ? r.item : ItemDatabase.Find(r.key);
            if (data == null) { Debug.LogWarning("[Rewards] Recompensa do tipo Item sem item."); return; }
            if (receiver == null) { Debug.LogWarning("[Rewards] Não há jogador para receber '" + data.Id + "'."); return; }

            InventoryOwner inv = DialogueBridge.InventoryOf(receiver);
            if (inv != null && inv.BlocksDuplicate(data))
            {
                parts.Add(string.Format(UIText.RewardAlreadyOwned, data.DisplayNameBase));
                return;
            }
            int count = data.AllowsDuplicates ? Mathf.Max(1, r.amount) : 1;
            int given = inv != null && !data.IsCarryOnly ? inv.AddItem(data, count) : 0;

            // o que não coube (ou é item de carregar na mão) cai aos pés do jogador: nada se perde
            int dropped = 0;
            while (given + dropped < count)
            {
                int stack = data.stackable ? Mathf.Min(count - given - dropped, Mathf.Max(1, data.maxStack)) : 1;
                if (!DropAtFeet(new ItemInstance(data, stack), receiver)) break;
                dropped += stack;
            }
            int total = given + dropped;
            if (total <= 0) return;
            string text = total > 1 ? total + "x " + data.DisplayNameBase : data.DisplayNameBase;
            if (dropped > 0) text = string.Format(UIText.RewardOnFloor, text);
            parts.Add(text);
        }

        /// <summary>Joga o item aos pés do jogador (usado quando não há lugar para ele). Falso se não deu.</summary>
        public static bool DropAtFeet(ItemInstance item, PlayerContext receiver)
        {
            if (item == null || receiver == null) return false;
            Transform eyes = receiver.Camera != null ? receiver.Camera.transform : null;
            Vector3 origin = eyes != null ? eyes.position : receiver.transform.position + Vector3.up * 1.4f;
            Vector3 look = eyes != null ? eyes.forward : receiver.transform.forward;
            Vector3 direction = new Vector3(look.x, -0.35f, look.z);
            if (WorldItem.SpawnDropped(item, origin, direction, 0.9f, receiver.transform) != null) return true;
            return WorldItem.Spawn(item, receiver.transform.position + Vector3.up * 0.5f, Quaternion.identity, Vector3.zero) != null;
        }

        static string Signed(int value) { return value > 0 ? "+" + value : value.ToString(); }
    }
}
