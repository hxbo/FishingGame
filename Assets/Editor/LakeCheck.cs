using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class LakeCheck
{
    public static void Build()
    {
        var result = BuildPipeline.BuildPlayer(new[] {"Assets/Scenes/Lake.unity"}, "Builds/Lake/FishingGame.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log("Lake build result: " + result.summary.result);
        EditorApplication.Exit(result.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
