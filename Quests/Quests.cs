using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Sistema de missões. API estática: de qualquer script, evento ou diálogo.
    ///
    ///   Quests.Start("remedios", jogador);       // aceita (se os requisitos permitirem)
    ///   Quests.Signal("rato_morto");              // conta em objetivos do tipo Signal
    ///   Quests.Deliver("remedios", jogador);      // entrega itens do inventário dele
    ///   Quests.Claim("remedios", jogador, 2);     // recebe a recompensa (2 = segunda escolha)
    ///
    /// Cada objetivo de cada etapa aparece na lista de Objetivos (com contador quando for o caso). O andamento fica nas
    /// variáveis do save ("quest.&lt;id&gt;..."), então salvar, carregar e Novo Jogo funcionam sozinhos. A missão é do grupo
    /// todo; quem aceitou é o "dono" e recebe a recompensa quando ela é paga automaticamente.
    /// </summary>
    public static class Quests
    {
        public const string KeyPrefix = "quest.";

        static readonly Dictionary<string, QuestData> byId = new Dictionary<string, QuestData>();
        static readonly List<QuestData> ordered = new List<QuestData>();
        static readonly List<ItemInstance> carriedBuffer = new List<ItemInstance>();
        static bool loaded;
        static bool evaluating;
        static bool dirty;

        /// <summary>Eventos: só quando algo muda de verdade (carregar um save não dispara).</summary>
        public static event Action<QuestData> Started;
        public static event Action<QuestData> StageChanged;
        public static event Action<QuestData> ReadyToTurnIn;
        public static event Action<QuestData> Completed;
        public static event Action<QuestData> Failed;
        public static event Action<QuestData> Abandoned;
        /// <summary>Qualquer mudança de estado ou de progresso.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            byId.Clear();
            ordered.Clear();
            carriedBuffer.Clear();
            loaded = false;
            evaluating = false;
            dirty = false;
            Started = null; StageChanged = null; ReadyToTurnIn = null; Completed = null; Failed = null; Abandoned = null; Changed = null;
        }

        // ------------------------------------------------------------------ definição

        /// <summary>Todas as missões conhecidas. Não modifique a lista.</summary>
        public static IList<QuestData> All
        {
            get { EnsureLoaded(); return ordered; }
        }

        public static QuestData Get(string id)
        {
            EnsureLoaded();
            QuestData q;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out q) ? q : null;
        }

        /// <summary>Cadastra uma missão criada por código (as dos Resources entram sozinhas).</summary>
        public static void Register(QuestData quest)
        {
            EnsureLoaded();
            Add(quest);
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            QuestData[] found = Resources.LoadAll<QuestData>(QuestData.ResourceFolder);
            for (int i = 0; i < found.Length; i++) Add(found[i]);
        }

        static void Add(QuestData q)
        {
            if (q == null || string.IsNullOrEmpty(q.Id)) return;
            QuestData old;
            if (byId.TryGetValue(q.Id, out old))
            {
                if (old != q) Debug.LogWarning("[Quests] Duas missões com o id '" + q.Id + "' (" + old.name + " e " + q.name + "). Vale a última.", q);
                int index = ordered.IndexOf(old);
                if (index >= 0) ordered[index] = q; else ordered.Add(q);
            }
            else ordered.Add(q);
            byId[q.Id] = q;
            RegisterObjectives(q);
        }

        /// <summary>Cada objetivo da missão vira um objetivo normal do jogo (aparece no HUD e no menu de pausa).</summary>
        static void RegisterObjectives(QuestData q)
        {
            for (int s = 0; s < q.StageCount; s++)
            {
                QuestStage stage = q.stages[s];
                if (stage == null || stage.goals == null) continue;
                for (int g = 0; g < stage.goals.Count; g++)
                {
                    QuestGoal goal = stage.goals[g];
                    if (goal == null) continue;
                    ObjectiveEntry e = new ObjectiveEntry();
                    e.id = GoalKey(q.Id, s, g);
                    e.title = q.Title + ": " + goal.text;
                    e.description = !string.IsNullOrEmpty(stage.description) ? stage.description : q.description;
                    e.optional = goal.optional;
                    e.notify = q.notify;
                    if (goal.TargetCount > 1)
                    {
                        e.counterVariable = GoalCountKey(q.Id, s, g);
                        e.target = goal.TargetCount;
                    }
                    else e.completeVariable = GoalDoneKey(q.Id, s, g);
                    Objectives.Register(e);
                }
            }
            if (!q.NeedsTurnIn) return;
            ObjectiveEntry t = new ObjectiveEntry();
            t.id = TurnInObjectiveId(q.Id);
            t.title = q.Title + ": " + (string.IsNullOrEmpty(q.turnInText) ? UIText.QuestTurnInGoal : q.turnInText);
            t.description = q.description;
            t.completeVariable = ClaimedKey(q.Id);
            t.notify = q.notify;
            Objectives.Register(t);
        }

        // ------------------------------------------------------------------ chaves do save

        static string StateKey(string id) { return KeyPrefix + id; }
        static string StageKey(string id) { return KeyPrefix + id + ".stage"; }
        static string TimesKey(string id) { return KeyPrefix + id + ".times"; }
        static string DroppedKey(string id) { return KeyPrefix + id + ".dropped"; }
        static string OwnerKey(string id) { return KeyPrefix + id + ".owner"; }
        static string TimeKey(string id) { return KeyPrefix + id + ".time"; }
        static string AutoKey(string id) { return KeyPrefix + id + ".auto"; }
        static string ClaimedKey(string id) { return KeyPrefix + id + ".claimed"; }
        static string GoalKey(string id, int stage, int goal) { return KeyPrefix + id + ".s" + stage + ".g" + goal; }
        static string GoalCountKey(string id, int stage, int goal) { return GoalKey(id, stage, goal) + ".n"; }
        static string GoalDoneKey(string id, int stage, int goal) { return GoalKey(id, stage, goal) + ".done"; }
        static string GoalPaidKey(string id, int stage, int goal) { return GoalKey(id, stage, goal) + ".paid"; }
        static string GoalTimeKey(string id, int stage, int goal) { return GoalKey(id, stage, goal) + ".t"; }

        /// <summary>Id do objetivo "voltar para receber" de uma missão.</summary>
        public static string TurnInObjectiveId(string questId) { return KeyPrefix + questId + ".turnin"; }

        /// <summary>Id do objetivo (lista de Objetivos) que representa um objetivo de uma etapa.</summary>
        public static string GoalObjectiveId(string questId, int stage, int goal) { return GoalKey(questId, stage, goal); }

        // ------------------------------------------------------------------ consulta

        public static QuestState StateOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return QuestState.NotStarted;
            return (QuestState)Mathf.Clamp(GameSession.GetInt(StateKey(id), 0), 0, 4);
        }

        public static bool IsActive(string id) { return StateOf(id) == QuestState.Active; }

        /// <summary>Quantas vezes a missão já foi concluída (continua valendo depois de repetir).</summary>
        public static int TimesCompleted(string id) { return GameSession.GetInt(TimesKey(id)); }
        public static int TimesAbandoned(string id) { return GameSession.GetInt(DroppedKey(id)); }
        public static int StageIndex(string id) { return Mathf.Max(0, GameSession.GetInt(StageKey(id))); }
        public static float Elapsed(string id) { return GameSession.GetFloat(TimeKey(id)); }

        /// <summary>Segundos que faltam; -1 se a missão não tem limite de tempo.</summary>
        public static float TimeLeft(string id)
        {
            QuestData q = Get(id);
            if (q == null || q.timeLimit <= 0f) return -1f;
            return Mathf.Max(0f, q.timeLimit - Elapsed(id));
        }

        public static int GoalProgress(string id, int stage, int goal) { return GameSession.GetInt(GoalCountKey(id, stage, goal)); }
        public static bool GoalDone(string id, int stage, int goal) { return GameSession.GetBool(GoalDoneKey(id, stage, goal)); }

        /// <summary>O jogador que aceitou a missão (ou o primeiro jogador, se ele não está mais em cena).</summary>
        public static PlayerContext OwnerOf(string id)
        {
            PlayerContext p = null;
            if (GameSession.Has(OwnerKey(id))) p = PlayerPick.ByIndex(GameSession.GetInt(OwnerKey(id)));
            return p != null ? p : PlayerPick.First();
        }

        /// <summary>A missão pode ser aceita agora? (estado, missões exigidas e condições)</summary>
        public static bool CanStart(string id, PlayerContext player = null)
        {
            QuestData q = Get(id);
            return q != null && CanStart(q, player);
        }

        static bool CanStart(QuestData q, PlayerContext player)
        {
            QuestState s = StateOf(q.Id);
            bool free = s == QuestState.NotStarted || (q.repeatable && (s == QuestState.Completed || s == QuestState.Failed));
            if (!free) return false;
            if (q.requiresQuests != null)
                for (int i = 0; i < q.requiresQuests.Length; i++)
                    if (!string.IsNullOrEmpty(q.requiresQuests[i]) && TimesCompleted(q.requiresQuests[i]) <= 0) return false;
            if (q.availableWhen == null || q.availableWhen.Count == 0) return true;
            DialogueContext ctx = new DialogueContext();
            ctx.Player = player != null ? player : PlayerPick.First();
            ctx.NpcId = q.npcId;
            return DialogueConditions.All(q.availableWhen, ctx);
        }

        /// <summary>O jogador tem algo para entregar nesta etapa?</summary>
        public static bool CanDeliver(string id, PlayerContext player)
        {
            QuestData q = Get(id);
            if (q == null || player == null || StateOf(q.Id) != QuestState.Active) return false;
            InventoryOwner inv = DialogueBridge.InventoryOf(player);
            int s = StageIndex(q.Id);
            if (inv == null || s >= q.StageCount || q.stages[s] == null || q.stages[s].goals == null) return false;
            for (int g = 0; g < q.stages[s].goals.Count; g++)
            {
                QuestGoal goal = q.stages[s].goals[g];
                if (goal == null || goal.kind != QuestGoalKind.DeliverItem || goal.item == null) continue;
                if (!GoalDone(q.Id, s, g) && GoalProgress(q.Id, s, g) < goal.TargetCount && CountHeld(inv, goal.item.Id) > 0) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ ações

        /// <summary>Aceita a missão. 'player' é quem aceitou (vazio = o primeiro jogador).</summary>
        public static bool Start(string id, PlayerContext player = null)
        {
            QuestData q = Find(id);
            if (q == null || !CanStart(q, player)) return false;
            if (player == null) player = PlayerPick.First();
            bool newCycle = StateOf(q.Id) == QuestState.Completed;
            bool was = evaluating;
            evaluating = true;
            try
            {
                ClearProgress(q, newCycle);
                GameSession.SetInt(StageKey(q.Id), 0);
                if (player != null) GameSession.SetInt(OwnerKey(q.Id), player.PlayerIndex);
                else GameSession.Remove(OwnerKey(q.Id));
                SetState(q, QuestState.Active);
                if (q.notify) PlayerMessages.ShowAll(string.Format(UIText.QuestAccepted, q.Title));
                RememberDeed(q, q.deedOnAccept, player);
                StartStage(q, 0);
                Raise(Started, q);
            }
            finally { evaluating = was; }
            RaiseChanged();
            Evaluate();
            return true;
        }

        /// <summary>Soma em todos os objetivos do tipo Signal que esperam este sinal, nas etapas ativas. False se ninguém esperava.</summary>
        public static bool Signal(string signal, int amount = 1)
        {
            if (string.IsNullOrEmpty(signal) || amount <= 0) return false;
            EnsureLoaded();
            bool counted = false;
            bool was = evaluating;
            evaluating = true;
            try
            {
                for (int i = 0; i < ordered.Count; i++)
                {
                    QuestData q = ordered[i];
                    if (StateOf(q.Id) != QuestState.Active) continue;
                    int s = StageIndex(q.Id);
                    if (s >= q.StageCount || q.stages[s] == null || q.stages[s].goals == null) continue;
                    for (int g = 0; g < q.stages[s].goals.Count; g++)
                    {
                        QuestGoal goal = q.stages[s].goals[g];
                        if (goal == null || goal.kind != QuestGoalKind.Signal || goal.key != signal || GoalDone(q.Id, s, g)) continue;
                        GameSession.SetInt(GoalCountKey(q.Id, s, g), Mathf.Min(goal.TargetCount, GoalProgress(q.Id, s, g) + amount));
                        counted = true;
                    }
                }
            }
            finally { evaluating = was; }
            if (counted)
            {
                RaiseChanged();
                Evaluate();
            }
            return counted;
        }

        /// <summary>Entrega o que o jogador tiver para os objetivos DeliverItem da etapa (pode ser aos poucos).</summary>
        public static bool Deliver(string id, PlayerContext player)
        {
            QuestData q = Find(id);
            if (q == null || player == null || StateOf(q.Id) != QuestState.Active) return false;
            InventoryOwner inv = DialogueBridge.InventoryOf(player);
            int s = StageIndex(q.Id);
            if (inv == null || s >= q.StageCount || q.stages[s] == null || q.stages[s].goals == null) return false;
            bool delivered = false;
            bool was = evaluating;
            evaluating = true;
            try
            {
                for (int g = 0; g < q.stages[s].goals.Count; g++)
                {
                    QuestGoal goal = q.stages[s].goals[g];
                    if (goal == null || goal.kind != QuestGoalKind.DeliverItem || goal.item == null || GoalDone(q.Id, s, g)) continue;
                    int progress = GoalProgress(q.Id, s, g);
                    int removed = Take(inv, goal.item.Id, goal.TargetCount - progress);
                    if (removed <= 0) continue;
                    progress += removed;
                    GameSession.SetInt(GoalCountKey(q.Id, s, g), progress);
                    PlayerMessages.Show(player, string.Format(UIText.QuestDelivered, removed, goal.item.DisplayNameBase, progress, goal.TargetCount));
                    delivered = true;
                }
            }
            finally { evaluating = was; }
            if (delivered)
            {
                RaiseChanged();
                Evaluate();
            }
            return delivered;
        }

        public static bool CanClaim(string id) { return StateOf(id) == QuestState.ReadyToTurnIn; }

        /// <summary>
        /// Recebe a recompensa de uma missão pronta. Se a missão tem escolhas, 'choice' vai de 1 até o número delas.
        /// 'player' recebe (vazio = quem aceitou).
        /// </summary>
        public static bool Claim(string id, PlayerContext player = null, int choice = 0)
        {
            QuestData q = Find(id);
            if (q == null || StateOf(q.Id) != QuestState.ReadyToTurnIn) return false;
            RewardBundle chosen = null;
            if (q.HasChoices)
            {
                if (choice <= 0 && q.choices.Count == 1) choice = 1;
                if (choice < 1 || choice > q.choices.Count)
                {
                    Debug.LogWarning("[Quests] '" + q.Id + "' pede uma escolha de recompensa de 1 a " + q.choices.Count + " (veio " + choice + ").", q);
                    return false;
                }
                chosen = q.choices[choice - 1];
            }
            if (player == null) player = OwnerOf(q.Id);
            Complete(q, player, chosen);
            Evaluate();
            return true;
        }

        /// <summary>A missão falhou (ativa ou esperando entrega).</summary>
        public static bool Fail(string id)
        {
            QuestData q = Find(id);
            if (q == null) return false;
            QuestState s = StateOf(q.Id);
            if (s != QuestState.Active && s != QuestState.ReadyToTurnIn) return false;
            FailInternal(q);
            Evaluate();
            return true;
        }

        /// <summary>
        /// O jogador desiste: a missão volta a "não começou" e pode ser aceita de novo. O NPC pode lembrar disso (Deed On
        /// Abandon). Itens já entregues continuam contando.
        /// </summary>
        public static bool Abandon(string id, PlayerContext player = null)
        {
            QuestData q = Find(id);
            if (q == null) return false;
            QuestState s = StateOf(q.Id);
            if (s != QuestState.Active && s != QuestState.ReadyToTurnIn) return false;
            if (player == null) player = OwnerOf(q.Id);
            bool was = evaluating;
            evaluating = true;
            try
            {
                CloseObjectives(q, false);
                SetState(q, QuestState.NotStarted);
                GameSession.AddInt(DroppedKey(q.Id), 1);
                GameSession.SetBool(AutoKey(q.Id), true);       // não volta sozinha depois de abandonada
                if (q.notify) PlayerMessages.ShowAll(string.Format(UIText.QuestAbandoned, q.Title));
                RememberDeed(q, q.deedOnAbandon, player);
                Raise(Abandoned, q);
            }
            finally { evaluating = was; }
            RaiseChanged();
            Evaluate();
            return true;
        }

        /// <summary>Apaga todo o andamento da missão, inclusive quantas vezes foi concluída (para testes).</summary>
        public static void Reset(string id)
        {
            QuestData q = Find(id);
            if (q == null) return;
            bool was = evaluating;
            evaluating = true;
            try
            {
                ClearProgress(q, true);
                SetState(q, QuestState.NotStarted);
                GameSession.Remove(StageKey(q.Id));
                GameSession.Remove(TimesKey(q.Id));
                GameSession.Remove(DroppedKey(q.Id));
                GameSession.Remove(OwnerKey(q.Id));
                GameSession.Remove(AutoKey(q.Id));
            }
            finally { evaluating = was; }
            RaiseChanged();
        }

        // ------------------------------------------------------------------ andamento (QuestRunner e mudanças de variável)

        internal static void OnVariableChanged(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (key.StartsWith(KeyPrefix, StringComparison.Ordinal) || key.StartsWith(Objectives.KeyPrefix, StringComparison.Ordinal)) return;
            Evaluate();
        }

        /// <summary>Conta o tempo (limite e sobrevivência) e reconfere tudo.</summary>
        internal static void Tick(float deltaTime)
        {
            EnsureLoaded();
            if (ordered.Count == 0) return;
            if (deltaTime > 0f && !evaluating)
            {
                evaluating = true;
                try
                {
                    for (int i = 0; i < ordered.Count; i++) CountTime(ordered[i], deltaTime);
                }
                finally { evaluating = false; }
            }
            Evaluate();
        }

        static void CountTime(QuestData q, float deltaTime)
        {
            if (StateOf(q.Id) != QuestState.Active) return;
            if (q.timeLimit > 0f) GameSession.SetFloat(TimeKey(q.Id), Elapsed(q.Id) + deltaTime);

            int s = StageIndex(q.Id);
            if (s >= q.StageCount || q.stages[s] == null || q.stages[s].goals == null) return;
            if (!AnyoneAlive()) return;
            for (int g = 0; g < q.stages[s].goals.Count; g++)
            {
                QuestGoal goal = q.stages[s].goals[g];
                if (goal == null || goal.kind != QuestGoalKind.Survive || GoalDone(q.Id, s, g)) continue;
                float t = GameSession.GetFloat(GoalTimeKey(q.Id, s, g)) + deltaTime;
                GameSession.SetFloat(GoalTimeKey(q.Id, s, g), t);
                GameSession.SetInt(GoalCountKey(q.Id, s, g), Mathf.Min(goal.TargetCount, Mathf.FloorToInt(t + 0.001f)));
            }
        }

        internal static void Evaluate()
        {
            EnsureLoaded();
            if (ordered.Count == 0) return;
            if (evaluating) { dirty = true; return; }
            evaluating = true;
            try
            {
                int guard = 0;
                do
                {
                    dirty = false;
                    for (int i = 0; i < ordered.Count; i++) Step(ordered[i]);
                    guard++;
                } while (dirty && guard < 16);
            }
            finally { evaluating = false; }
        }

        static void Step(QuestData q)
        {
            QuestState state = StateOf(q.Id);
            if (state == QuestState.NotStarted)
            {
                if (q.autoStart && PlayerContext.All.Count > 0 && !GameSession.GetBool(AutoKey(q.Id)) && CanStart(q, null))
                {
                    GameSession.SetBool(AutoKey(q.Id), true);
                    Start(q.Id);
                }
                return;
            }
            if (state != QuestState.Active) return;

            if (!string.IsNullOrEmpty(q.failWhenVariable) && GameSession.GetBool(q.failWhenVariable)) { FailInternal(q); return; }
            if (q.timeLimit > 0f && Elapsed(q.Id) >= q.timeLimit) { FailInternal(q); return; }

            int s = StageIndex(q.Id);
            if (s >= q.StageCount) { FinishStages(q); return; }

            bool ready = true;
            QuestStage stage = q.stages[s];
            if (stage != null && stage.goals != null)
            {
                for (int g = 0; g < stage.goals.Count; g++)
                {
                    QuestGoal goal = stage.goals[g];
                    if (goal == null) continue;
                    if (!GoalDone(q.Id, s, g))
                    {
                        ReadWorld(q, s, g, goal);
                        if (GoalProgress(q.Id, s, g) >= goal.TargetCount) CompleteGoal(q, s, g, goal);
                    }
                    if (!goal.optional && !GoalDone(q.Id, s, g)) ready = false;
                }
            }
            if (ready) Advance(q, s);
        }

        /// <summary>Objetivos que olham o mundo: variável e itens no inventário do grupo.</summary>
        static void ReadWorld(QuestData q, int s, int g, QuestGoal goal)
        {
            if (goal.kind == QuestGoalKind.Variable)
            {
                if (string.IsNullOrEmpty(goal.key)) return;
                GameSession.SetInt(GoalCountKey(q.Id, s, g), Mathf.Clamp(GameSession.GetInt(goal.key), 0, goal.TargetCount));
            }
            else if (goal.kind == QuestGoalKind.HaveItem)
            {
                if (goal.item == null || PlayerContext.All.Count == 0) return;
                int total = 0;
                for (int i = 0; i < PlayerContext.All.Count; i++)
                {
                    InventoryOwner inv = DialogueBridge.InventoryOf(PlayerContext.All[i]);
                    if (inv != null) total += CountHeld(inv, goal.item.Id);
                }
                GameSession.SetInt(GoalCountKey(q.Id, s, g), Mathf.Min(total, goal.TargetCount));
            }
        }

        static void CompleteGoal(QuestData q, int s, int g, QuestGoal goal)
        {
            GameSession.SetInt(GoalCountKey(q.Id, s, g), goal.TargetCount);
            GameSession.SetBool(GoalDoneKey(q.Id, s, g), true);
            Objectives.Complete(GoalKey(q.Id, s, g));
            if (goal.bonus != null && !goal.bonus.IsEmpty && !GameSession.GetBool(GoalPaidKey(q.Id, s, g)))
            {
                GameSession.SetBool(GoalPaidKey(q.Id, s, g), true);
                PlayerContext owner = OwnerOf(q.Id);
                Rewards.Announce(owner, Rewards.Grant(goal.bonus, owner, q.npcId));
            }
            dirty = true;
            RaiseChanged();
        }

        static void StartStage(QuestData q, int s)
        {
            if (s >= q.StageCount || q.stages[s] == null || q.stages[s].goals == null) return;
            for (int g = 0; g < q.stages[s].goals.Count; g++)
                if (q.stages[s].goals[g] != null && !GoalDone(q.Id, s, g)) Objectives.Start(GoalKey(q.Id, s, g));
        }

        static void Advance(QuestData q, int s)
        {
            if (s < q.StageCount && q.stages[s] != null && q.stages[s].goals != null)
                for (int g = 0; g < q.stages[s].goals.Count; g++)
                    if (!GoalDone(q.Id, s, g)) Objectives.Reset(GoalKey(q.Id, s, g));     // extras que ficaram para trás saem da lista

            int next = s + 1;
            GameSession.SetInt(StageKey(q.Id), next);
            dirty = true;
            if (next >= q.StageCount) { FinishStages(q); return; }
            StartStage(q, next);
            Raise(StageChanged, q);
            RaiseChanged();
        }

        static void FinishStages(QuestData q)
        {
            if (!q.NeedsTurnIn) { Complete(q, OwnerOf(q.Id), null); return; }
            SetState(q, QuestState.ReadyToTurnIn);
            Objectives.Start(TurnInObjectiveId(q.Id));
            if (q.notify) PlayerMessages.ShowAll(string.Format(UIText.QuestReady, q.Title));
            Raise(ReadyToTurnIn, q);
            RaiseChanged();
        }

        static void Complete(QuestData q, PlayerContext receiver, RewardBundle chosen)
        {
            bool was = evaluating;
            evaluating = true;
            try
            {
                SetState(q, QuestState.Completed);
                GameSession.AddInt(TimesKey(q.Id), 1);
                if (q.NeedsTurnIn)
                {
                    GameSession.SetBool(ClaimedKey(q.Id), true);
                    Objectives.Complete(TurnInObjectiveId(q.Id));
                }
                if (q.notify) PlayerMessages.ShowAll(string.Format(UIText.QuestCompleted, q.Title));
                string summary = Rewards.Join(Rewards.Grant(q.reward, receiver, q.npcId), Rewards.Grant(chosen, receiver, q.npcId));
                Rewards.Announce(receiver, summary);
                RememberDeed(q, q.deedOnComplete, receiver);
                Raise(Completed, q);
            }
            finally { evaluating = was; }
            RaiseChanged();
        }

        static void FailInternal(QuestData q)
        {
            PlayerContext owner = OwnerOf(q.Id);
            bool was = evaluating;
            evaluating = true;
            try
            {
                SetState(q, QuestState.Failed);
                CloseObjectives(q, true);
                if (q.notify) PlayerMessages.ShowAll(string.Format(UIText.QuestFailed, q.Title));
                Rewards.Announce(owner, Rewards.Grant(q.failure, owner, q.npcId));
                RememberDeed(q, q.deedOnFail, owner);
                Raise(Failed, q);
            }
            finally { evaluating = was; }
            RaiseChanged();
        }

        /// <summary>Tira da lista (ou marca como falhos) os objetivos ainda abertos da missão.</summary>
        static void CloseObjectives(QuestData q, bool failed)
        {
            for (int s = 0; s < q.StageCount; s++)
            {
                if (q.stages[s] == null || q.stages[s].goals == null) continue;
                for (int g = 0; g < q.stages[s].goals.Count; g++) Close(GoalKey(q.Id, s, g), failed);
            }
            if (q.NeedsTurnIn) Close(TurnInObjectiveId(q.Id), failed);
        }

        static void Close(string objectiveId, bool failed)
        {
            if (!Objectives.IsActive(objectiveId)) return;
            if (failed) Objectives.Fail(objectiveId);
            else Objectives.Reset(objectiveId);
        }

        /// <summary>
        /// Zera os objetivos antes de (re)começar. Numa nova rodada de uma missão repetível tudo zera; depois de falhar ou
        /// abandonar, os itens já entregues continuam contando e os bônus já pagos não são pagos de novo.
        /// </summary>
        static void ClearProgress(QuestData q, bool everything)
        {
            if (q.NeedsTurnIn) Objectives.Reset(TurnInObjectiveId(q.Id));
            GameSession.Remove(ClaimedKey(q.Id));
            GameSession.Remove(TimeKey(q.Id));
            for (int s = 0; s < q.StageCount; s++)
            {
                if (q.stages[s] == null || q.stages[s].goals == null) continue;
                for (int g = 0; g < q.stages[s].goals.Count; g++)
                {
                    QuestGoal goal = q.stages[s].goals[g];
                    Objectives.Reset(GoalKey(q.Id, s, g));
                    GameSession.Remove(GoalDoneKey(q.Id, s, g));
                    GameSession.Remove(GoalTimeKey(q.Id, s, g));
                    if (everything || goal == null || goal.kind != QuestGoalKind.DeliverItem) GameSession.Remove(GoalCountKey(q.Id, s, g));
                    if (everything) GameSession.Remove(GoalPaidKey(q.Id, s, g));
                }
            }
        }

        // ------------------------------------------------------------------ ajudas

        static void SetState(QuestData q, QuestState state)
        {
            if (state == QuestState.NotStarted) GameSession.Remove(StateKey(q.Id));
            else GameSession.SetInt(StateKey(q.Id), (int)state);
        }

        static void RememberDeed(QuestData q, string deed, PlayerContext by)
        {
            if (string.IsNullOrEmpty(deed)) return;
            if (string.IsNullOrEmpty(q.npcId))
            {
                Debug.LogWarning("[Quests] '" + q.Id + "' tem a ação de memória '" + deed + "' mas não tem 'Npc Id': ninguém vai lembrar.", q);
                return;
            }
            NpcMemory.Remember(q.npcId, deed, by);
        }

        static bool AnyoneAlive()
        {
            for (int i = 0; i < PlayerContext.All.Count; i++)
                if (PlayerContext.All[i] != null && !PlayerContext.All[i].IsDead) return true;
            return false;
        }

        /// <summary>Unidades do item na mochila e nas mãos (itens carregados não ficam na mochila).</summary>
        static int CountHeld(InventoryOwner inv, string itemId)
        {
            int n = inv.CountOf(itemId);
            inv.GetCarried(carriedBuffer);
            for (int i = 0; i < carriedBuffer.Count; i++)
                if (carriedBuffer[i] != null && carriedBuffer[i].data != null && carriedBuffer[i].data.Id == itemId) n += carriedBuffer[i].stack;
            return n;
        }

        static int Take(InventoryOwner inv, string itemId, int count)
        {
            if (count <= 0) return 0;
            int removed = inv.RemoveItem(itemId, count);
            if (removed >= count) return removed;
            inv.GetCarried(carriedBuffer);
            for (int i = 0; i < carriedBuffer.Count && removed < count; i++)
            {
                ItemInstance it = carriedBuffer[i];
                if (it == null || it.data == null || it.data.Id != itemId) continue;
                removed += it.stack;
                inv.ConsumeHeld(it);
            }
            return removed;
        }

        static QuestData Find(string id)
        {
            QuestData q = Get(id);
            if (q == null && !string.IsNullOrEmpty(id))
                Debug.LogWarning("[Quests] Missão desconhecida: '" + id + "'. O asset precisa estar em uma pasta Resources/" + QuestData.ResourceFolder + ".");
            return q;
        }

        static void Raise(Action<QuestData> handler, QuestData q)
        {
            dirty = true;
            if (handler != null) handler(q);
        }

        static void RaiseChanged()
        {
            Action a = Changed;
            if (a != null) a();
        }
    }
}
