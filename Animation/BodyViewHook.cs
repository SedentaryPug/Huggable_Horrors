using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HorrorFPS
{
    /// <summary>
    /// Gancho de renderização POR CÂMERA para os corpos dos jogadores. Antes de cada câmera desenhar, cada corpo escolhe
    /// "visão do dono" (só os braços de primeira pessoa, ou o corpo sem a cabeça) ou "visão dos outros" (o corpo inteiro, sem os braços
    /// de primeira pessoa); depois do desenho volta ao normal.
    /// Cobre pipeline Built-in (Camera.onPreCull/onPostRender) e SRP/URP/HDRP (RenderPipelineManager).
    /// Câmeras que não pertencem a nenhum jogador (cutscene, câmera de morte) veem os corpos inteiros; a Scene View vê tudo.
    /// </summary>
    public static class BodyViewHook
    {
        static readonly List<BodyVisibility> bodies = new List<BodyVisibility>();
        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Unhook();
            bodies.Clear();
        }

        public static void Register(BodyVisibility b)
        {
            if (b != null && !bodies.Contains(b)) bodies.Add(b);
            Hook();
        }

        public static void Unregister(BodyVisibility b)
        {
            bodies.Remove(b);
            if (b != null) b.ApplyView(BodyVisibility.View.Rest);
        }

        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            Camera.onPreCull += OnPreCull;
            Camera.onPostRender += OnPostRender;
            RenderPipelineManager.beginCameraRendering += OnBeginSrp;
            RenderPipelineManager.endCameraRendering += OnEndSrp;
        }

        static void Unhook()
        {
            Camera.onPreCull -= OnPreCull;
            Camera.onPostRender -= OnPostRender;
            RenderPipelineManager.beginCameraRendering -= OnBeginSrp;
            RenderPipelineManager.endCameraRendering -= OnEndSrp;
            hooked = false;
        }

        static void OnPreCull(Camera cam) { Apply(cam, true); }
        static void OnPostRender(Camera cam) { Apply(cam, false); }
        static void OnBeginSrp(ScriptableRenderContext ctx, Camera cam) { Apply(cam, true); }
        static void OnEndSrp(ScriptableRenderContext ctx, Camera cam) { Apply(cam, false); }

        static void Apply(Camera cam, bool begin)
        {
            // Scene View / preview do editor: tudo visível (dá para ajustar os braços de primeira pessoa com o jogo rodando)
            bool editorCam = cam != null && (cam.cameraType == CameraType.SceneView || cam.cameraType == CameraType.Preview);
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                BodyVisibility b = bodies[i];
                if (b == null) { bodies.RemoveAt(i); continue; }
                BodyVisibility.View v = !begin || editorCam ? BodyVisibility.View.Rest
                                      : b.IsOwnerCamera(cam) ? BodyVisibility.View.Owner : BodyVisibility.View.Others;
                b.ApplyView(v);
            }
        }
    }
}
