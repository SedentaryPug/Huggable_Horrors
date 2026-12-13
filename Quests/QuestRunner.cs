using UnityEngine;

namespace HorrorFPS
{
    /// <summary>
    /// Mantém as missões andando (criado sozinho ao iniciar o jogo): reconfere quatro vezes por segundo e a cada variável que
    /// muda, e conta o tempo de limite e de sobrevivência (parado com o jogo pausado ou sem jogadores em cena).
    /// </summary>
    [AddComponentMenu("Huggable Horrors/Quests/Quest Runner")]
    public class QuestRunner : MonoBehaviour
    {
        const float Interval = 0.25f;

        static QuestRunner instance;
        float next;
        float accumulated;
        float playersSince = -1f;
        bool ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;
            Quests.EnsureLoaded();      // os objetivos das missões precisam existir antes de o HUD ler a lista
            GameObject go = new GameObject("[HorrorFPS] Quests");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<QuestRunner>();
        }

        void OnEnable() { GameSession.VariableChanged += OnVariableChanged; }
        void OnDisable() { GameSession.VariableChanged -= OnVariableChanged; }

        void OnVariableChanged(string key)
        {
            if (ready && !SceneDirector.IsBusy) Quests.OnVariableChanged(key);
        }

        void Update()
        {
            if (PlayerContext.All.Count == 0 || SceneDirector.IsBusy)
            {
                ready = false;
                playersSince = -1f;
                accumulated = 0f;
                return;
            }
            // um instante com jogadores em cena, para o HUD já existir quando a primeira missão começar
            if (playersSince < 0f) playersSince = Time.unscaledTime;
            if (Time.unscaledTime - playersSince < 1f) return;
            ready = true;

            accumulated += Time.deltaTime;
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Interval;
            float step = accumulated;
            accumulated = 0f;
            Quests.Tick(step);
        }
    }
}
