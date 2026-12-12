#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildExoWorld
{
    [MenuItem("Tools/Build/ExoWorld macOS")]
    public static void BuildMacOS()
    {
        string[] scenes = new string[]
        {
            "Assets/Scenes/SampleScene.unity"
        };

        string output = "/Users/christianlang/Desktop/ExoWorld_Build/ExoWorld.app";
        Directory.CreateDirectory("/Users/christianlang/Desktop/ExoWorld_Build");

        // Usa Mono, pois o backend IL2CPP nao esta instalado neste ambiente.
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);

        var report = BuildPipeline.BuildPlayer(scenes, output, BuildTarget.StandaloneOSX, BuildOptions.None);
        if (report.summary.result == BuildResult.Succeeded)
            Debug.Log("[BUILD] Sucesso: " + output);
        else
            Debug.LogError("[BUILD] Falhou: " + report.summary.result);
    }
}
#endif
