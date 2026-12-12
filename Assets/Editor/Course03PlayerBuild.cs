using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System;

public static class Course03PlayerBuild
{
    public static void Run()
    {
        string previousName = PlayerSettings.productName;
        PlayerSettings.productName = "course03";
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        bool previousBackground = PlayerSettings.runInBackground;
        PlayerSettings.runInBackground = true;   // keep racing (and serving phones) when the window loses focus
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Course03/Scenes/course03.unity" },
            locationPathName = "Builds/course03/course03.exe",
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
        });
        PlayerSettings.productName = previousName; PlayerSettings.runInBackground = previousBackground; AssetDatabase.SaveAssets();
        Debug.Log($"COURSE03_WINDOWS {report.summary.result} {report.summary.totalSize} bytes / {report.summary.totalErrors} errors");
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windows player build failed");
    }
}
