using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace HorrorFPS
{
    /// <summary>
    /// Marca um Interactable que deve ganhar a mira quando dois Interactables dividem o mesmo objeto (o PlayerInteractor escolhe o
    /// prioritário que pode ser focado agora; sem nenhum, o primeiro de sempre).
    /// </summary>
    public interface IInteragivelPrioritario { }

    /// <summary>
    /// BARRICADA: o jogador segura o botão de interagir diante de uma porta FECHADA, com o material na mão (ou na mochila), e a porta
    /// fica trancada e bloqueada para os monstros. Segurar de novo desfaz. A barricada tem vida: tudo que causa dano a um
    /// <see cref="IDamageable"/> pode quebrá-la; ao quebrar, a porta destranca. Montar e quebrar fazem BARULHO (o monstro ouve).
    ///
    /// Como usar: ponha no MESMO objeto da Door (Add Component > Huggable Horrors > World > Barricada) e preencha o Item Material
    /// (id do ItemData, ex.: "demo_tabua"; vazio = não gasta nada). Opcional: um objeto com as tábuas (aparece quando barricada) e um
    /// NavMeshObstacle (Carve ligado) no vão da porta para a navegação dos monstros. Com SaveableEntity no objeto, o estado entra no save.
    ///
    /// Gancho para os monstros: <see cref="MaisPerto"/> devolve a barricada ativa mais próxima; quem ataca chama ApplyDamage nela.
    /// </summary>
    [AddComponentMenu("Huggable Horrors/World/Barricada")]
    public class Barricada : Interactable, ISaveable, IDamageable, IInteragivelPrioritario
    {
        [Header("Barricada")]
        [Tooltip("A porta que a barricada tranca. Vazio = a Door deste objeto ou de um pai. Sem porta, vale para um vão livre (só o NavMeshObstacle bloqueia).")]
        [SerializeField] Door porta;
        [Tooltip("Id do ItemData gasto para barricar (ex.: 'demo_tabua'). Pode estar na mão ou na mochila. Vazio = não gasta nada.")]
        [SerializeField] string itemMaterial = "";
        [Min(1)] [SerializeField] int quantidade = 1;
        [SerializeField] float segundosParaMontar = 2.5f;
        [SerializeField] float segundosParaDesfazer = 1.5f;

        [Header("Resistência")]
        [Tooltip("Dano que a barricada aguenta antes de quebrar.")]
        [SerializeField] float vidaMaxima = 120f;

        [Header("Visual e navegação (opcionais)")]
        [Tooltip("Objeto com as tábuas: só aparece enquanto a barricada está de pé.")]
        [SerializeField] GameObject tabuas;
        [Tooltip("Bloqueia o caminho dos monstros. Vazio = procura um NavMeshObstacle neste objeto ou nos filhos.")]
        [SerializeField] NavMeshObstacle obstaculo;

        [Header("Ataque dos monstros")]
        [Tooltip("Monstros (StalkerBrain) que estiverem perto desta barricada, caçando ou investigando, a golpeiam sozinhos.")]
        [SerializeField] bool monstrosAtacam = true;
        [SerializeField] float alcanceDoMonstro = 2.2f;
        [Tooltip("Dano por segundo de cada monstro encostado.")]
        [SerializeField] float danoDoMonstroPorSegundo = 22f;
        [Tooltip("Intervalo entre as batidas (cada batida faz barulho).")]
        [SerializeField] float segundosEntreBatidas = 0.9f;
        [SerializeField] float ruidoDaBatida = 14f;

        [Header("Ruído (raio em metros)")]
        [SerializeField] float ruidoAoMontar = 12f;
        [SerializeField] float ruidoAoDesfazer = 7f;
        [SerializeField] float ruidoAoQuebrar = 24f;

        [Header("Textos")]
        [SerializeField] string verboMontar = "Barricar";
        [SerializeField] string verboDesfazer = "Desfazer barricada";
        [SerializeField] string textoPortaAberta = "Feche a porta primeiro";
        [SerializeField] string textoSemMaterial = "Precisa de {0}";

        [Header("Eventos")]
        public UnityEvent onBarricada = new UnityEvent();
        public UnityEvent onDesfeita = new UnityEvent();
        public UnityEvent onQuebrada = new UnityEvent();

        [Serializable]
        class Estado
        {
            public bool ativa;
            public float vida;
            public bool jaEstavaTrancada;
        }

        static readonly List<Barricada> todas = new List<Barricada>();

        static StalkerBrain[] monstrosEmCena = new StalkerBrain[0];
        static float proximaBuscaDeMonstros;

        float proximaBatida;
        bool ativa;
        float vida;
        bool jaEstavaTrancada;
        bool iniciada;

        public bool Ativa { get { return ativa; } }
        public float Vida { get { return vida; } }
        public static IReadOnlyList<Barricada> Todas { get { return todas; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { todas.Clear(); }

        /// <summary>A barricada ativa mais perto do ponto, até o raio (ou null).</summary>
        public static Barricada MaisPerto(Vector3 posicao, float raio)
        {
            Barricada melhor = null;
            float melhorDist = raio * raio;
            for (int i = 0; i < todas.Count; i++)
            {
                if (todas[i] == null || !todas[i].ativa) continue;
                float d = (todas[i].transform.position - posicao).sqrMagnitude;
                if (d <= melhorDist) { melhorDist = d; melhor = todas[i]; }
            }
            return melhor;
        }

        // ------------------------------------------------------------------ vida do componente
        void Awake()
        {
            if (porta == null) porta = GetComponent<Door>();
            if (porta == null) porta = GetComponentInParent<Door>();
            if (obstaculo == null) obstaculo = GetComponentInChildren<NavMeshObstacle>(true);
            if (vida <= 0f && ativa) vida = vidaMaxima;
            iniciada = true;
            Aplicar();
        }

        void Update()
        {
            if (!ativa || !monstrosAtacam || Time.time < proximaBatida) return;
            if (Time.time >= proximaBuscaDeMonstros)
            {
                proximaBuscaDeMonstros = Time.time + 1.5f;
                monstrosEmCena = FindObjectsByType<StalkerBrain>(FindObjectsSortMode.None);
            }
            float r2 = alcanceDoMonstro * alcanceDoMonstro;
            float dano = 0f;
            float volume = 0f;
            for (int i = 0; i < monstrosEmCena.Length; i++)
            {
                StalkerBrain m = monstrosEmCena[i];
                if (m == null || !m.isActiveAndEnabled || m.Frozen) continue;
                if (m.Mode == StalkerMode.Patrol) continue;
                if ((m.transform.position - transform.position).sqrMagnitude > r2) continue;
                // característica "Barricadas" do monstro: modo, força e barulho próprios (sem ela, o padrão daqui)
                if (m.Capabilities.GetFloat(StalkerSignalCap.BarricadeMode, 0f) >= 0.5f) continue;
                float forca = Mathf.Max(0f, m.Capabilities.GetFloat(StalkerSignalCap.BarricadePower, 1f));
                if (forca <= 0f) continue;
                dano += danoDoMonstroPorSegundo * segundosEntreBatidas * forca;
                volume = Mathf.Max(volume, m.Capabilities.GetFloat(StalkerSignalCap.BarricadeNoise, 1f));
            }
            if (dano <= 0f) return;
            proximaBatida = Time.time + segundosEntreBatidas;
            Barulho(ruidoDaBatida * volume);
            ApplyDamage(new DamageInfo(dano, DamageType.Generic, gameObject, transform.position, Vector3.zero));
        }

        void OnEnable() { if (!todas.Contains(this)) todas.Add(this); }
        void OnDisable() { todas.Remove(this); }

        void Reset() { SetIcon(null, IconKind.Door); }

        /// <summary>Põe o tempo de segurar e o alcance do Interactable (campos privados dele) de acordo com o estado.</summary>
        void AjustarInteracao()
        {
            Ajustar("holdDuration", ativa ? segundosParaDesfazer : segundosParaMontar);
            Ajustar("maxDistance", 2.6f);
        }

        void Ajustar(string campo, float valor)
        {
            FieldInfo f = typeof(Interactable).GetField(campo, BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(float)) f.SetValue(this, valor);
        }

        void Aplicar()
        {
            if (tabuas != null) tabuas.SetActive(ativa);
            if (obstaculo != null)
            {
                if (ativa) obstaculo.carving = true;
                obstaculo.enabled = ativa;
            }
            if (ativa && porta != null && !porta.IsLocked)
            {
                porta.SetOpen(false);
                porta.Lock();
            }
            AjustarInteracao();
        }

        // ------------------------------------------------------------------ material
        ItemInstance Procurar(PlayerContext quem, out InventoryOwner inv)
        {
            inv = quem != null ? PlayerRef.Find<InventoryOwner>(quem) : null;
            if (inv == null || string.IsNullOrEmpty(itemMaterial)) return null;
            ItemInstance d = inv.GetHandItem(HandSide.Right);
            if (d != null && d.data != null && d.data.Id == itemMaterial) return d;
            ItemInstance e = inv.GetHandItem(HandSide.Left);
            if (e != null && e.data != null && e.data.Id == itemMaterial) return e;
            return null;
        }

        bool TemMaterial(PlayerContext quem)
        {
            if (string.IsNullOrEmpty(itemMaterial)) return true;
            InventoryOwner inv;
            ItemInstance naMao = Procurar(quem, out inv);
            if (inv == null) return false;
            if (naMao != null && naMao.stack >= quantidade) return true;
            return inv.CountOf(itemMaterial) >= quantidade;
        }

        void GastarMaterial(PlayerContext quem)
        {
            if (string.IsNullOrEmpty(itemMaterial)) return;
            InventoryOwner inv;
            ItemInstance naMao = Procurar(quem, out inv);
            if (inv == null) return;
            if (naMao != null && naMao.stack >= quantidade)
            {
                if (naMao.stack > quantidade) { naMao.stack -= quantidade; naMao.NotifyModified(); }
                else inv.ConsumeHeld(naMao);
                return;
            }
            inv.RemoveItem(itemMaterial, quantidade);
        }

        string NomeDoMaterial()
        {
            ItemData d = string.IsNullOrEmpty(itemMaterial) ? null : ItemDatabase.Find(itemMaterial);
            return d != null ? d.DisplayNameBase : itemMaterial;
        }

        // ------------------------------------------------------------------ Interactable
        public override bool IsFocusable(PlayerContext viewer)
        {
            if (!base.IsFocusable(viewer) || viewer == null || viewer.IsDead || ReviveApi.IsDowned(viewer)) return false;
            if (ativa) return true;
            if (porta != null && porta.IsLocked) return false;            // já trancada por outra razão: não é aqui
            // fora da barricada só aparece para quem está com o material (senão a mira fica com a porta normal)
            return !string.IsNullOrEmpty(itemMaterial) ? TemMaterial(viewer) : true;
        }

        protected override string DefaultVerb { get { return ativa ? verboDesfazer : verboMontar; } }

        public override bool CanInteract(PlayerContext viewer) { return Motivo(viewer) == null; }

        public override string GetBlockedReason(PlayerContext viewer) { return Motivo(viewer); }

        string Motivo(PlayerContext viewer)
        {
            if (ativa) return null;
            if (porta != null && porta.IsOpen) return textoPortaAberta;
            if (!TemMaterial(viewer)) return string.Format(textoSemMaterial, NomeDoMaterial());
            return null;
        }

        public override void Interact(PlayerContext viewer)
        {
            if (ativa) Desfazer(); else Montar(viewer);
        }

        void Montar(PlayerContext viewer)
        {
            if (Motivo(viewer) != null) return;
            GastarMaterial(viewer);
            jaEstavaTrancada = porta != null && porta.IsLocked;
            ativa = true;
            vida = vidaMaxima;
            Aplicar();
            Barulho(ruidoAoMontar);
            onBarricada.Invoke();
        }

        void Desfazer()
        {
            if (!ativa) return;
            ativa = false;
            Soltar();
            Aplicar();
            Barulho(ruidoAoDesfazer);
            onDesfeita.Invoke();
        }

        void Quebrar()
        {
            if (!ativa) return;
            ativa = false;
            Soltar();
            Aplicar();
            Barulho(ruidoAoQuebrar);
            onQuebrada.Invoke();
        }

        void Soltar()
        {
            if (porta != null && !jaEstavaTrancada) porta.Unlock();
        }

        void Barulho(float raio)
        {
            if (raio > 0f) NoiseSystem.Emit(transform.position, raio, NoiseKind.Impact, gameObject);
        }

        // ------------------------------------------------------------------ IDamageable
        public bool IsAlive { get { return ativa; } }

        public float ApplyDamage(DamageInfo info)
        {
            if (!ativa || info.amount <= 0f) return 0f;
            float aplicado = Mathf.Min(vida, info.amount);
            vida -= aplicado;
            if (vida <= 0.001f) Quebrar();
            return aplicado;
        }

        public float Heal(float amount)
        {
            if (!ativa || amount <= 0f) return 0f;
            float antes = vida;
            vida = Mathf.Min(vidaMaxima, vida + amount);
            return vida - antes;
        }

        // ------------------------------------------------------------------ save
        public string SaveKey { get { return "barricada"; } }

        public string CaptureState()
        {
            Estado s = new Estado();
            s.ativa = ativa;
            s.vida = vida;
            s.jaEstavaTrancada = jaEstavaTrancada;
            return JsonUtility.ToJson(s);
        }

        public void RestoreState(string json)
        {
            Estado s = JsonUtility.FromJson<Estado>(json);
            if (s == null) return;
            ativa = s.ativa;
            vida = s.vida;
            jaEstavaTrancada = s.jaEstavaTrancada;
            if (iniciada) Aplicar();           // senão o Awake aplica
        }
    }
}
