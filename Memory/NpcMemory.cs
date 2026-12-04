using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// O que os NPCs lembram das ações dos jogadores. Não há "barra de confiança": cada NPC guarda o que aconteceu, quantas
    /// vezes, quando e por qual jogador, e diálogos, missões e eventos perguntam por isso.
    ///
    ///   NpcMemory.Remember("enfermeira", "ajudou_enfermeira", jogador);
    ///   if (NpcMemory.Remembers("enfermeira", "me_agrediu")) { ... }
    ///   int impressao = NpcMemory.Impression("enfermeira");     // soma das ações boas menos as ruins
    ///   NpcMemory.Forget("enfermeira", "me_agrediu");           // perdoou
    ///
    /// Ações marcadas como "spreads" no Memory Catalog viram boato: depois do atraso, os outros NPCs também sabem. Tudo fica
    /// nas variáveis do save ("mem.&lt;npc&gt;.&lt;ação&gt;..."); o tempo é o tempo de jogo (parado no pause).
    /// </summary>
    public static class NpcMemory
    {
        public const string KeyPrefix = "mem.";
        /// <summary>Id especial: "todo mundo".</summary>
        public const string Everyone = "*";

        const int ImpressionCap = 3;        // repetir a mesma ação pesa no máximo 3 vezes
        const int PlayerSlots = 4;

        static readonly Dictionary<string, MemoryEntry> byId = new Dictionary<string, MemoryEntry>();
        static readonly List<MemoryEntry> ordered = new List<MemoryEntry>();
        static readonly HashSet<string> warned = new HashSet<string>();
        static bool loaded;

        /// <summary>(npc, ação, jogador) quando um NPC passa a lembrar de algo diretamente (boato que chega depois não dispara).</summary>
        public static event Action<string, string, PlayerContext> Remembered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            byId.Clear();
            ordered.Clear();
            warned.Clear();
            loaded = false;
            Remembered = null;
        }

        // ------------------------------------------------------------------ definição

        public static IList<MemoryEntry> All
        {
            get { EnsureCatalog(); return ordered; }
        }

        public static MemoryEntry Get(string deed)
        {
            EnsureCatalog();
            MemoryEntry e;
            return !string.IsNullOrEmpty(deed) && byId.TryGetValue(deed, out e) ? e : null;
        }

        /// <summary>Cadastra (ou substitui) uma ação por código.</summary>
        public static void Register(MemoryEntry entry)
        {
            EnsureCatalog();
            Add(entry);
        }

        static void EnsureCatalog()
        {
            if (loaded) return;
            loaded = true;
            MemoryCatalog catalog = MemoryCatalog.Load();
            if (catalog == null) return;
            for (int i = 0; i < catalog.Memories.Count; i++) Add(catalog.Memories[i]);
        }

        static void Add(MemoryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.id)) return;
            MemoryEntry old;
            if (byId.TryGetValue(entry.id, out old)) ordered[ordered.IndexOf(old)] = entry;
            else ordered.Add(entry);
            byId[entry.id] = entry;
        }

        // ------------------------------------------------------------------ consulta

        /// <summary>O NPC sabe da ação? Com 'by', só vale se foi aquele jogador.</summary>
        public static bool Remembers(string npcId, string deed, PlayerContext by = null)
        {
            bool byThem;
            int count = Lookup(npcId, deed, by, out byThem);
            return count > 0 && (by == null || byThem);
        }

        /// <summary>Quantas vezes o NPC sabe que a ação aconteceu.</summary>
        public static int TimesRemembered(string npcId, string deed)
        {
            bool byThem;
            return Lookup(npcId, deed, null, out byThem);
        }

        /// <summary>
        /// O que o NPC acha dos jogadores (ou de um deles): soma dos pesos das ações boas que ele lembra menos os das ruins.
        /// Cada ação repetida conta no máximo 3 vezes. 0 = sem opinião.
        /// </summary>
        public static int Impression(string npcId, PlayerContext by = null)
        {
            EnsureCatalog();
            int total = 0;
            for (int i = 0; i < ordered.Count; i++)
            {
                MemoryEntry e = ordered[i];
                if (e.tone == MemoryTone.Neutral) continue;
                bool byThem;
                int count = Lookup(npcId, e.id, by, out byThem);
                if (count <= 0 || (by != null && !byThem)) continue;
                int value = e.Weight * Mathf.Min(count, ImpressionCap);
                total += e.tone == MemoryTone.Good ? value : -value;
            }
            return total;
        }

        /// <summary>Id de memória de um ator: o escrito no NPC Witness dele, ou o actorId.</summary>
        public static string IdOf(DialogueActor actor)
        {
            if (actor == null) return string.Empty;
            NpcWitness witness = actor.GetComponent<NpcWitness>();
            return witness != null ? witness.NpcId : actor.actorId;
        }

        /// <summary>Nome do NPC para a tela (o do Dialogue Actor, se estiver em cena).</summary>
        public static string NameOf(string npcId)
        {
            DialogueActor actor = DialogueActor.Find(npcId);
            return actor != null && !string.IsNullOrEmpty(actor.displayName) ? actor.displayName : npcId;
        }

        static int Lookup(string npcId, string deed, PlayerContext by, out bool byThem)
        {
            byThem = false;
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(deed)) return 0;
            MemoryEntry entry = Get(deed);
            float now = GameSession.PlayTime;
            string own = Key(npcId, deed);
            int count = 0;

            // o que o próprio NPC presenciou
            if (npcId != Everyone)
            {
                int direct = GameSession.GetInt(own + ".n");
                if (direct > 0 && !Expired(entry, GameSession.GetFloat(own + ".t"), now))
                {
                    count = direct;
                    byThem = HasPlayer(own, by);
                }
            }

            // o boato que corre
            string rumor = Key(Everyone, deed);
            int told = GameSession.GetInt(rumor + ".n");
            if (told <= 0 || now < GameSession.GetFloat(rumor + ".at")) return count;
            float last = GameSession.GetFloat(rumor + ".t");
            if (Expired(entry, last, now)) return count;
            if (npcId != Everyone && GameSession.Has(own + ".forgot") && last <= GameSession.GetFloat(own + ".forgot")) return count;
            byThem = byThem || HasPlayer(rumor, by);
            return Mathf.Max(count, told);
        }

        // ------------------------------------------------------------------ ações

        /// <summary>O NPC passa a lembrar da ação. 'npcId' = Everyone ("*") faz todo mundo saber na hora.</summary>
        public static void Remember(string npcId, string deed, PlayerContext by = null, int times = 1)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(deed))
            {
                Debug.LogWarning("[Memory] Remember sem NPC ou sem ação (npc '" + npcId + "', ação '" + deed + "').");
                return;
            }
            MemoryEntry entry = Get(deed);
            if (entry == null && warned.Add(deed))
                Debug.LogWarning("[Memory] A ação '" + deed + "' não está no Memory Catalog: será lembrada como neutra e sem aviso.");
            float now = GameSession.PlayTime;
            times = Mathf.Max(1, times);

            if (npcId == Everyone) Spread(deed, entry, by, times, now, true);
            else
            {
                string own = Key(npcId, deed);
                int count = GameSession.GetInt(own + ".n");
                if (count <= 0 || Expired(entry, GameSession.GetFloat(own + ".t"), now))
                {
                    count = 0;
                    ClearPlayers(own);
                }
                count += times;
                GameSession.SetFloat(own + ".t", now);
                if (by != null) GameSession.SetBool(own + ".p" + by.PlayerIndex, true);
                GameSession.SetInt(own + ".n", count);      // por último: quem reage à variável já vê o resto
                if (entry != null && entry.spreads) Spread(deed, entry, by, count, now, false);
            }

            Announce(entry, npcId, by);
            Action<string, string, PlayerContext> h = Remembered;
            if (h != null) h(npcId, deed, by);
        }

        /// <summary>O NPC esquece (perdoa) a ação, inclusive o boato que já tinha corrido. Com "*", acaba o boato.</summary>
        public static void Forget(string npcId, string deed)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(deed)) return;
            string own = Key(npcId, deed);
            ClearPlayers(own);
            if (npcId == Everyone)
            {
                GameSession.Remove(own + ".n");
                GameSession.Remove(own + ".t");
                GameSession.Remove(own + ".at");
                return;
            }
            GameSession.SetFloat(own + ".forgot", GameSession.PlayTime);
            GameSession.SetInt(own + ".n", 0);
        }

        static void Spread(string deed, MemoryEntry entry, PlayerContext by, int count, float now, bool immediate)
        {
            string rumor = Key(Everyone, deed);
            int told = GameSession.GetInt(rumor + ".n");
            bool fresh = told <= 0 || Expired(entry, GameSession.GetFloat(rumor + ".t"), now);
            if (fresh)
            {
                told = 0;
                ClearPlayers(rumor);
            }
            float arrives = immediate || entry == null ? now : now + Mathf.Max(0f, entry.spreadDelaySeconds);
            if (!fresh) arrives = Mathf.Min(arrives, GameSession.GetFloat(rumor + ".at"));
            GameSession.SetFloat(rumor + ".at", arrives);
            GameSession.SetFloat(rumor + ".t", now);
            if (by != null) GameSession.SetBool(rumor + ".p" + by.PlayerIndex, true);
            // várias testemunhas do mesmo acontecimento não multiplicam o boato
            GameSession.SetInt(rumor + ".n", immediate ? told + count : Mathf.Max(told, count));
        }

        static void Announce(MemoryEntry entry, string npcId, PlayerContext by)
        {
            if (entry == null || entry.silent) return;
            string format = string.IsNullOrEmpty(entry.announceText)
                ? (npcId == Everyone ? UIText.MemoryAnnounceEveryone : UIText.MemoryAnnounce)
                : entry.announceText;
            string text = format.Replace("{0}", NameOf(npcId));
            if (by != null) PlayerMessages.Show(by, text);
            else PlayerMessages.ShowAll(text);
        }

        static string Key(string npcId, string deed) { return KeyPrefix + npcId + "." + deed; }

        static bool HasPlayer(string key, PlayerContext by) { return by != null && GameSession.GetBool(key + ".p" + by.PlayerIndex); }

        static void ClearPlayers(string key)
        {
            for (int i = 0; i < PlayerSlots; i++) GameSession.Remove(key + ".p" + i);
        }

        static bool Expired(MemoryEntry entry, float last, float now)
        {
            return entry != null && entry.forgetAfterMinutes > 0f && now - last >= entry.forgetAfterMinutes * 60f;
        }
    }
}
