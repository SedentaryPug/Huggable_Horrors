using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Esconderijo: armário, guarda-roupa, locker, barril, caixote. O jogador entra (vai para um ponto dentro),
    /// fica com os controles travados, segura a respiração e pode olhar um pouco ao redor; sai com Interagir (E / X) ou Voltar (Backspace / B).
    /// A IA consulta com HidingSpot.IsHidden(jogador) e procura com spot.Inspect(monstro).
    /// Cada ponto em "Hide Points" é uma vaga (2 pontos = 2 jogadores cabem).
    ///
    /// Propriedades de cada esconderijo (todas opcionais, o padrão é um esconderijo comum):
    /// • Inutilizável: não dá para entrar (bloqueado, entulho), por padrão ou até uma variável da partida ser ligada.
    /// • Quebrável: tem vida (golpes, tiros), pode quebrar ao ser descoberto por um monstro, depois de N usos ou de ficar ocupado por
    ///   muito tempo. Quebrado, joga quem está dentro para fora, faz barulho e fica inutilizável (Repair() conserta).
    /// • Perigoso: machuca quem entra (dano ao entrar e/ou por segundo lá dentro).
    /// • Lento: leva segundos a mais para entrar (porta emperrada), e pode fazer barulho enquanto isso.
    /// Ponha SaveableEntity no mesmo objeto para salvar se está quebrado/inutilizável.
    /// </summary>
    [AddComponentMenu("HorrorFPS/Props/Hiding Spot")]
    public class HidingSpot : Interactable, ISaveable, IItemHittable
    {
        [Header("Vagas (um ponto por jogador que cabe; vazio = o próprio objeto)")]
        [SerializeField] Transform[] hidePoints;
        [SerializeField] float heightOffset;

        [Header("Saída")]
        [SerializeField] Transform exitPoint;
        [SerializeField] float exitDistance = 1.1f;

        [Header("Portas (opcional)")]
        [SerializeField] OpenablePart[] doors;
        [SerializeField] bool keepDoorsOpen;
        [SerializeField] float doorDelay = 0.35f;

        [Header("Dentro do esconderijo")]
        [SerializeField] float lookYawLimit = 38f;
        [SerializeField] float lookPitchLimit = 22f;
        [SerializeField] bool holdBreath = true;
        [SerializeField] float calmBpm = 10f;
        [SerializeField] bool ignoreCollisionsWhileInside = true;

        [Header("Ser descoberto")]
        [Range(0f, 1f)] [SerializeField] float findChance = 0.3f;
        [SerializeField] float scareOnFound = 0.7f;
        [SerializeField] float sanityLossOnFound = 6f;

        [Header("Barulho de quem entra/sai (m)")]
        [SerializeField] float noiseRadius = 2.5f;

        [Header("Propriedade: inutilizável")]
        [Tooltip("Desligado: ninguém consegue entrar (entulhado, trancado por fora). Dá para ligar por script com SetUsable(true).")]
        [SerializeField] bool usable = true;
        [Tooltip("Se preenchida, o esconderijo só pode ser usado depois que esta variável da partida (GameSession) estiver ligada (ex.: tirar o entulho, achar a chave).")]
        [SerializeField] string usableWhenVariable = "";

        [Header("Propriedade: lento para entrar")]
        [Tooltip("Segundos a MAIS para entrar (porta emperrada, vão apertado). O jogador fica travado e exposto durante esse tempo. 0 = normal.")]
        [SerializeField, Min(0f)] float extraHideTime;
        [Tooltip("Barulho (m) repetido a cada ~0,8 s enquanto se espreme para dentro. 0 = silencioso.")]
        [SerializeField, Min(0f)] float extraHideNoiseRadius;

        [Header("Propriedade: perigoso")]
        [Tooltip("Dano de uma vez ao entrar (espinhos, vidro, prego). 0 = nenhum.")]
        [SerializeField, Min(0f)] float damageOnEnter;
        [Tooltip("Dano por segundo enquanto estiver dentro (gás, ácido, calor). 0 = nenhum.")]
        [SerializeField, Min(0f)] float damagePerSecond;
        [SerializeField] DamageType damageKind = DamageType.Physical;
        [Tooltip("Aviso mostrado ao entrar num esconderijo perigoso (vazio = nenhum).")]
        [SerializeField] string hazardHint = "Dói ficar aqui dentro...";

        [Header("Propriedade: quebrável")]
        [Tooltip("Pode quebrar. Quebrado, vira inutilizável, joga os ocupantes para fora e faz barulho.")]
        [SerializeField] bool breakable;
        [Tooltip("Vida do esconderijo: golpes e tiros do jogador e dos monstros tiram daqui. 0 ou menos = não leva dano de arma.")]
        [SerializeField, Min(0f)] float breakHealth = 40f;
        [Tooltip("Chance de quebrar quando um monstro acha quem está dentro (ele arromba). 0 = nunca.")]
        [SerializeField, Range(0f, 1f)] float breakWhenFoundChance;
        [Tooltip("Quebra depois de tantos usos (ao sair do esconderijo). 0 = não gasta.")]
        [SerializeField, Min(0)] int breakAfterUses;
        [Tooltip("Quebra depois de tantos segundos de uso somados (com alguém dentro). 0 = não gasta.")]
        [SerializeField, Min(0f)] float breakAfterSecondsInside;
        [Tooltip("Dano em quem estava dentro quando quebra. 0 = nenhum.")]
        [SerializeField, Min(0f)] float damageOnBreak;
        [Tooltip("Barulho (m) ao quebrar. A IA escuta.")]
        [SerializeField, Min(0f)] float breakNoiseRadius = 14f;
        [SerializeField] AudioClip breakSound;
        [Tooltip("Aparecem quando quebra (peças caídas, lascas).")]
        [SerializeField] GameObject[] showWhenBroken;
        [Tooltip("Somem quando quebra (a porta inteira, o modelo inteiro).")]
        [SerializeField] GameObject[] hideWhenBroken;

        [Header("Textos")]
        [SerializeField] string enterVerb = "Esconder-se";
        [SerializeField] string fullText = "Ocupado";
        [SerializeField] string unusableText = "Bloqueado";
        [SerializeField] string brokenText = "Quebrado";
        [SerializeField] string exitHint = "Sair: E / X   •   Olhar: mouse / analógico direito";

        [Header("Eventos")]
        [SerializeField] UnityEvent onEntered;
        [SerializeField] UnityEvent onExited;
        [SerializeField] UnityEvent onDiscovered;
        [SerializeField] UnityEvent onBroken;

        public static event Action<HidingSpot, PlayerContext> Entered;
        public static event Action<HidingSpot, PlayerContext> Exited;
        public static event Action<HidingSpot, PlayerContext> Discovered;
        /// <summary>Um esconderijo quebrou (para a IA, o Diretor e outros scripts).</summary>
        public static event Action<HidingSpot> BrokenEvent;

        bool broken;
        float health;
        bool healthInit;
        int uses;
        float usedSeconds;

        static readonly Dictionary<PlayerContext, HidingSpot> byPlayer = new Dictionary<PlayerContext, HidingSpot>();
        readonly List<HidingOccupant> occupants = new List<HidingOccupant>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { byPlayer.Clear(); Entered = null; Exited = null; Discovered = null; BrokenEvent = null; }

        // ------------------------------------------------------------ consultas (para a IA e outros scripts)

        public static bool IsHidden(PlayerContext p) { return p != null && byPlayer.ContainsKey(p); }

        /// <summary>Esquece o jogador (usado quando o esconderijo some com alguém dentro).</summary>
        public static void ForgetPlayer(PlayerContext p) { if (p != null) byPlayer.Remove(p); }

        public static HidingSpot SpotOf(PlayerContext p)
        {
            HidingSpot s;
            return p != null && byPlayer.TryGetValue(p, out s) ? s : null;
        }

        public int Capacity { get { return hidePoints != null && hidePoints.Length > 0 ? hidePoints.Length : 1; } }
        public int OccupantCount { get { return occupants.Count; } }
        public bool HasOccupant { get { return occupants.Count > 0; } }
        public bool IsFull { get { return occupants.Count >= Capacity; } }
        public bool IsBroken { get { return broken; } }

        /// <summary>Pode ser usado agora: não quebrado, não marcado como inutilizável e com a variável exigida ligada.</summary>
        public bool Usable
        {
            get
            {
                if (broken || !usable) return false;
                return string.IsNullOrEmpty(usableWhenVariable) || PropsBridge.GetBool(usableWhenVariable);
            }
        }

        /// <summary>Liga ou desliga o uso do esconderijo (roteiro: entulho removido, porta emperrada).</summary>
        public void SetUsable(bool value) { usable = value; }

        // ------------------------------------------------------------ Interactable

        protected override string DefaultVerb { get { return enterVerb; } }

        public override bool CanInteract(PlayerContext p) { return p != null && Usable && !IsFull && !IsHidden(p); }

        public override string GetBlockedReason(PlayerContext p)
        {
            if (broken) return brokenText;
            if (!Usable) return unusableText;
            return IsFull ? fullText : string.Empty;
        }

        public override void Interact(PlayerContext p)
        {
            if (!CanInteract(p)) return;
            StartCoroutine(EnterRoutine(p));
        }

        // ------------------------------------------------------------ entrar

        int FreeSlot()
        {
            for (int s = 0; s < Capacity; s++)
            {
                bool used = false;
                for (int i = 0; i < occupants.Count; i++) if (occupants[i].Slot == s) used = true;
                if (!used) return s;
            }
            return -1;
        }

        Transform PointOf(int slot)
        {
            if (hidePoints != null && slot >= 0 && slot < hidePoints.Length && hidePoints[slot] != null) return hidePoints[slot];
            return transform;
        }

        void SetDoors(bool open)
        {
            if (doors == null) return;
            for (int i = 0; i < doors.Length; i++) if (doors[i] != null) doors[i].SetOpen(open, false);
        }

        void IgnoreCollisions(PlayerContext p, bool ignore)
        {
            if (!ignoreCollisionsWhileInside || p == null) return;
            CharacterController cc = p.GetComponent<CharacterController>();
            if (cc == null) return;
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                if (cols[i] != null && cols[i] != cc) Physics.IgnoreCollision(cc, cols[i], ignore);
        }

        IEnumerator EnterRoutine(PlayerContext p)
        {
            int slot = FreeSlot();
            if (slot < 0) yield break;
            HidingOccupant occ = HidingOccupant.Get(p);
            occ.Claim(this, slot);
            occupants.Add(occ);
            byPlayer[p] = this;

            PropsBridge.SetLock(p, PropsBridge.HideLockKey, true);
            IgnoreCollisions(p, true);
            SetDoors(true);
            PropsBridge.Noise(transform.position, noiseRadius, NoiseKind.Impact, p.transform);
            yield return new WaitForSeconds(doorDelay);

            // esconderijo lento: segundos a mais travado, exposto (e, se for o caso, fazendo barulho)
            float extra = extraHideTime;
            float pulse = 0f;
            while (extra > 0f)
            {
                float step = Mathf.Min(0.2f, extra);
                yield return new WaitForSeconds(step);
                extra -= step;
                if (occ == null || occ.Spot != this || occ.Leaving) yield break;
                pulse += step;
                if (extraHideNoiseRadius > 0f && pulse >= 0.8f)
                {
                    pulse = 0f;
                    PropsBridge.Noise(transform.position, extraHideNoiseRadius, NoiseKind.Impact, p.transform);
                }
            }

            if (occ == null || occ.Spot != this || occ.Leaving) yield break;
            Transform point = PointOf(slot);
            PropsBridge.Teleport(p, point.position + Vector3.up * heightOffset, point.eulerAngles.y);
            if (holdBreath) PropsBridge.SetHiding(p, true, calmBpm);
            occ.Begin(lookYawLimit, lookPitchLimit);
            yield return new WaitForSeconds(0.15f);

            if (!keepDoorsOpen) SetDoors(false);
            PropsBridge.Hint(p, exitHint, 4f);
            uses++;
            if (damageOnEnter > 0f)
            {
                PropsBridge.HurtPlayer(p, damageOnEnter, damageKind, gameObject);
                PropsBridge.Scare(p, 0.3f);
            }
            if ((damageOnEnter > 0f || damagePerSecond > 0f) && !string.IsNullOrEmpty(hazardHint)) PropsBridge.Hint(p, hazardHint, 3f);
            onEntered.Invoke();
            if (Entered != null) Entered(this, p);
        }

        // ------------------------------------------------------------ desgaste e perigo (por quadro)

        void Update()
        {
            if (occupants.Count == 0 || Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            bool anyReady = false;
            for (int i = occupants.Count - 1; i >= 0; i--)
            {
                HidingOccupant occ = occupants[i];
                if (occ == null || !occ.Ready || occ.Leaving) continue;
                anyReady = true;
                if (damagePerSecond > 0f) PropsBridge.HurtPlayer(occ.Player, damagePerSecond * dt, damageKind, gameObject);
            }
            if (!anyReady || !breakable || broken || breakAfterSecondsInside <= 0f) return;
            usedSeconds += dt;
            if (usedSeconds >= breakAfterSecondsInside) Break();
        }

        // ------------------------------------------------------------ quebrar

        /// <summary>Golpe, tiro ou explosão no esconderijo (usado por armas e por scripts). Só conta se for quebrável e tiver vida.</summary>
        public void TakeDamage(float amount)
        {
            if (!breakable || broken || breakHealth <= 0f || amount <= 0f) return;
            if (!healthInit) { healthInit = true; health = breakHealth; }
            health = Mathf.Max(0f, health - amount);
            if (health <= 0f) Break();
        }

        /// <summary>Implementa as armas do módulo de itens (golpes e tiros do jogador e de monstros).</summary>
        public void OnItemHit(ItemHit hit)
        {
            float damage; Vector3 point; Vector3 direction; GameObject attacker;
            PropsBridge.ReadHit(hit, out damage, out point, out direction, out attacker);
            TakeDamage(damage);
        }

        /// <summary>Quebra agora: joga os ocupantes para fora, faz barulho e deixa de ser utilizável. Só vale se for quebrável.</summary>
        public void Break()
        {
            if (broken || !breakable) return;
            broken = true;

            for (int i = occupants.Count - 1; i >= 0; i--) ThrowOut(occupants[i], damageOnBreak);

            PropsBridge.Sfx(breakSound, PropSfx.Kind.Thump, transform.position, 1f);
            PropsBridge.Noise(transform.position, breakNoiseRadius, NoiseKind.Impact, transform);
            ApplyBrokenVisuals();
            onBroken.Invoke();
            if (BrokenEvent != null) BrokenEvent(this);
        }

        /// <summary>Conserta (ou reinicia) o esconderijo: volta a ser utilizável com vida cheia.</summary>
        public void Repair()
        {
            broken = false; healthInit = false; uses = 0; usedSeconds = 0f;
            ApplyBrokenVisuals();
        }

        void ApplyBrokenVisuals()
        {
            if (showWhenBroken != null)
                for (int i = 0; i < showWhenBroken.Length; i++) if (showWhenBroken[i] != null) showWhenBroken[i].SetActive(broken);
            if (hideWhenBroken != null)
                for (int i = 0; i < hideWhenBroken.Length; i++) if (hideWhenBroken[i] != null) hideWhenBroken[i].SetActive(!broken);
        }

        /// <summary>Expulsa um ocupante porque o esconderijo cedeu: susto e dano, sem a perda de sanidade de ser achado por um monstro.</summary>
        void ThrowOut(HidingOccupant occ, float damage)
        {
            if (occ == null || occ.Leaving || occ.Spot != this) return;
            PlayerContext p = occ.Player;
            PropsBridge.Scare(p, scareOnFound);
            if (damage > 0f) PropsBridge.HurtPlayer(p, damage, damageKind, gameObject);
            RequestExit(occ);
        }

        void Awake() { ApplyBrokenVisuals(); }

        // ------------------------------------------------------------ sair

        void ExitPose(out Vector3 position, out float yaw)
        {
            if (exitPoint != null)
            {
                position = exitPoint.position;
                yaw = exitPoint.eulerAngles.y;
            }
            else
            {
                position = transform.position + transform.forward * exitDistance;
                yaw = transform.eulerAngles.y;
            }
        }

        public void RequestExit(HidingOccupant occ)
        {
            if (occ == null || occ.Leaving || occ.Spot != this) return;
            StartCoroutine(ExitRoutine(occ));
        }

        IEnumerator ExitRoutine(HidingOccupant occ)
        {
            occ.Leaving = true;
            PlayerContext p = occ.Player;
            occ.EndLook();
            SetDoors(true);
            yield return new WaitForSeconds(doorDelay);

            Vector3 pos; float yaw;
            ExitPose(out pos, out yaw);
            PropsBridge.Teleport(p, pos, yaw);
            PropsBridge.SetHiding(p, false, 0f);
            Release(occ);
            onExited.Invoke();
            if (Exited != null) Exited(this, p);
            if (breakable && !broken && breakAfterUses > 0 && uses >= breakAfterUses) Break();   // cedeu de tanto uso

            yield return new WaitForSeconds(0.4f);
            if (!keepDoorsOpen && !broken) SetDoors(false);
        }

        void Release(HidingOccupant occ)
        {
            PlayerContext p = occ.Player;
            occupants.Remove(occ);
            if (p != null)
            {
                byPlayer.Remove(p);
                IgnoreCollisions(p, false);
                PropsBridge.SetLock(p, PropsBridge.HideLockKey, false);
            }
            occ.Clear();
        }

        /// <summary>Usado quando o esconderijo é desativado/destruído com alguém dentro: destrava sem animação.</summary>
        public void ReleaseImmediately(HidingOccupant occ)
        {
            if (occ == null || !occupants.Contains(occ)) { if (occ != null) occ.Clear(); return; }
            PropsBridge.SetHiding(occ.Player, false, 0f);
            Release(occ);
        }

        // ------------------------------------------------------------ IA: procurar e descobrir

        /// <summary>
        /// A IA olha dentro do esconderijo. Devolve true se achou alguém (e o joga para fora com um susto).
        /// bonusChance soma à chance base; o coração acelerado do jogador também aumenta a chance.
        /// </summary>
        public bool Inspect(Transform searcher, float bonusChance)
        {
            for (int i = occupants.Count - 1; i >= 0; i--)
            {
                HidingOccupant occ = occupants[i];
                if (occ == null || !occ.Ready || occ.Leaving) continue;
                float chance = findChance + bonusChance + PropsBridge.HeartIntensity(occ.Player) * 0.25f;
                if (UnityEngine.Random.value < chance)
                {
                    Discover(occ);
                    return true;
                }
            }
            return false;
        }

        public bool Inspect(Transform searcher) { return Inspect(searcher, 0f); }

        /// <summary>Joga um ocupante para fora, assustado (monstro abriu a porta).</summary>
        public void Discover(HidingOccupant occ)
        {
            if (occ == null || occ.Leaving || occ.Spot != this) return;
            PlayerContext p = occ.Player;
            PropsBridge.Scare(p, scareOnFound);
            PropsBridge.SanityHit(p, -sanityLossOnFound, "hiding:found");
            onDiscovered.Invoke();
            if (Discovered != null) Discovered(this, p);
            RequestExit(occ);
            if (breakable && !broken && breakWhenFoundChance > 0f && UnityEngine.Random.value < breakWhenFoundChance) Break();
        }

        /// <summary>Tira todos de dentro (ex.: o monstro arrombou o armário).</summary>
        public void EjectAll()
        {
            for (int i = occupants.Count - 1; i >= 0; i--) Discover(occupants[i]);
        }

        // ------------------------------------------------------------ ISaveable

        [Serializable]
        class State { public bool broken; public bool usable; public float health; public bool healthInit; public int uses; public float usedSeconds; }

        public string SaveKey { get { return "hidingspot"; } }

        public string CaptureState()
        {
            State s = new State { broken = broken, usable = usable, health = health, healthInit = healthInit, uses = uses, usedSeconds = usedSeconds };
            return JsonUtility.ToJson(s);
        }

        public void RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            State s = JsonUtility.FromJson<State>(json);
            if (s == null) return;
            broken = s.broken; usable = s.usable; health = s.health; healthInit = s.healthInit; uses = s.uses; usedSeconds = s.usedSeconds;
            ApplyBrokenVisuals();
        }
    }
}
