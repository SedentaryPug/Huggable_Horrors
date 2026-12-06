using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;

namespace HorrorFPS
{
    /// <summary>
    /// Liga o símbolo HORRORFPS_CINEMACHINE sozinho quando o pacote Cinemachine 3 está no projeto (e desliga quando não está).
    /// </summary>
    [InitializeOnLoad]
    static class CinemachineDefine
    {
        const string Symbol = "HORRORFPS_CINEMACHINE";

        static CinemachineDefine() { EditorApplication.delayCall += Sync; }

        static void Sync()
        {
            bool present = Type.GetType("Unity.Cinemachine.CinemachineCamera, Unity.Cinemachine") != null;
            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
            NamedBuildTarget target = NamedBuildTarget.FromBuildTargetGroup(group);
            string[] current;
            PlayerSettings.GetScriptingDefineSymbols(target, out current);
            List<string> symbols = new List<string>(current);
            if (symbols.Contains(Symbol) == present) return;
            if (present) symbols.Add(Symbol); else symbols.Remove(Symbol);
            PlayerSettings.SetScriptingDefineSymbols(target, symbols.ToArray());
        }
    }
}
