using UnityEngine;

namespace HorrorFPS
{
    /// <summary>Medidor de desempenho no canto da tela. O PerfDirector cria e remove este componente.</summary>
    [AddComponentMenu("")]
    public class PerfOverlay : MonoBehaviour
    {
        const float Window = 0.5f;

        float elapsed, worst;
        int frames;
        string text = "";

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            frames++;
            if (dt > worst) worst = dt;
            if (elapsed < Window) return;

            PerfDirector d = PerfDirector.Instance;
            text = string.Format("{0:0} FPS  |  média {1:0.0} ms  |  pior {2:0.0} ms\njogadores {3}  |  luzes com sombra {4} (controladas: {5})",
                frames / elapsed, elapsed * 1000f / frames, worst * 1000f,
                PlayerContext.All.Count, d != null ? d.ShadowedLights : 0, d != null ? d.ManagedLights : 0);
            elapsed = 0f;
            worst = 0f;
            frames = 0;
        }

        void OnGUI()
        {
            GUI.Box(new Rect(8f, 8f, 380f, 42f), GUIContent.none);
            GUI.Label(new Rect(14f, 10f, 370f, 40f), text);
        }
    }
}
