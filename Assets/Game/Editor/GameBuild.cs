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
        if (string.IsNullOrWhiteSpace(Application.cloudProjectId))
            throw new InvalidOperationException("Unity Cloud project missing. Link the project before building for Relay.");
        var scenes = KartCoreSetup.ScenePaths;
        string previousName = PlayerSettings.productName; bool previousBackground = PlayerSettings.runInBackground;
        PlayerSettings.productName = "ちいカート"; PlayerSettings.runInBackground = true;   // online peers keep running when the window loses focus
        var previousMode = PlayerSettings.fullScreenMode;
        bool previousNative = PlayerSettings.defaultIsNativeResolution;
        try
        {
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            // -kart-build-out <path.exe>: a test build somewhere else, leaving Builds/CartGame (the release source) alone.
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-kart-build-out");
            string path = at >= 0 && at + 1 < args.Length ? args[at + 1] : PlayerPath;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = path, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Build failed: " + report.summary.result);
            Debug.Log($"GAME_BUILD_OK {path} {report.summary.totalSize / (1024f * 1024f):0.0} MB");
        }
        finally
        {
            PlayerSettings.fullScreenMode = previousMode;
            PlayerSettings.defaultIsNativeResolution = previousNative;
            PlayerSettings.productName = previousName;
            PlayerSettings.runInBackground = previousBackground;
            AssetDatabase.SaveAssets();
        }
    }

    // Batch entry: rebuild every scene, then build the player.
    public static void RebuildAndBuild()
    {
        KartCoreSetup.BuildAll();
        Build();
        if (Application.isBatchMode) EditorApplication.Exit(0);
    }
}
