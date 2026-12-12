using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Windows build of the whole game: menu first, then the race scene. Output: Builds/CartGame/CartGame.exe.
public static class GameBuild
{
    public const string PlayerPath = "Builds/CartGame/CartGame.exe";

    [MenuItem("Kart/Build game (Windows)")]
    public static void Build()
    {
        var scenes = new[] { MenuAuthor.ScenePath, KartOnlineAuthor.ScenePath };
        string previousName = PlayerSettings.productName; bool previousBackground = PlayerSettings.runInBackground;
        PlayerSettings.productName = "Cart Game"; PlayerSettings.runInBackground = true;   // online peers keep running when the window loses focus
        try
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = PlayerPath, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed: " + report.summary.result);
            Debug.Log($"GAME_BUILD_OK {PlayerPath} {report.summary.totalSize / (1024f * 1024f):0.0} MB");
        }
        finally { PlayerSettings.productName = previousName; PlayerSettings.runInBackground = previousBackground; AssetDatabase.SaveAssets(); }
    }

    // Batch entry: rebuild every scene, then build the player.
    public static void RebuildAndBuild()
    {
        KartCoreSetup.BuildAll();
        Build();
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
