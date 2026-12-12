using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Online;

// Builds the online scene from the course03 scene (the track, lights and phone pad stay; the test kart goes)
// and the Windows player for it.
public static class KartOnlineAuthor
{
    public const string ScenePath = "Assets/KartOnline/Scenes/online-course03.unity";
    const string PlayerPath = "Builds/kart-online/kart-online.exe";

    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/KartOnline/Scenes")) AssetDatabase.CreateFolder("Assets/KartOnline", "Scenes");
        var scene = EditorSceneManager.OpenScene("Assets/Course03/Scenes/course03.unity", OpenSceneMode.Single);
        var test = UnityEngine.Object.FindFirstObjectByType<Course03Drive>();
        if (test) UnityEngine.Object.DestroyImmediate(test.gameObject);
        var track = UnityEngine.Object.FindFirstObjectByType<Course03Track>();
        var items = UnityEngine.Object.FindFirstObjectByType<Course03Items>();
        var phone = UnityEngine.Object.FindFirstObjectByType<Course03PhonePad>();
        var camera = Camera.main;
        if (!track || !items || !phone || !camera) throw new Exception("course03 scene is missing parts");
        var race = new GameObject("Online race").AddComponent<OnlineRace>();
        race.course = track; race.items = items; race.phone = phone; race.chaseCamera = camera;
        race.cameraFloor = new[] { "Ground", "Verge", "Road" }.Select(n => (Collider)track.transform.Find(n).GetComponent<MeshCollider>()).ToArray();
        race.racerPrefab = PlaceholderKart.KartPrefab();
        race.catalog = AssetDatabase.LoadAssetAtPath<KartUnity.Garage.GarageCatalog>(MenuAuthor.CatalogPath);   // character karts; the placeholder is the fallback
        race.sparkMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Course03/Art/Spark.mat");
        race.bubbleMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Course03/Art/Bubble.mat");
        race.bubbleMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Course03/Art/Prop_Bubble.asset");
        if (!race.racerPrefab || !race.sparkMaterial || !race.bubbleMaterial || !race.bubbleMesh) throw new Exception("Missing kart or effect assets");
        // A wide view of the start while players gather in the lobby.
        var grid = track.transform.Find("Grid").GetChild(0);
        camera.transform.position = grid.position - grid.forward * 9f + Vector3.up * 4.5f + grid.right * 3f;
        camera.transform.LookAt(grid.position + grid.forward * 12f);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("ONLINE_SCENE " + ScenePath);
    }

    public static void Player()
    {
        string previousName = PlayerSettings.productName; bool previousBackground = PlayerSettings.runInBackground;
        PlayerSettings.productName = "kart-online"; PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultIsNativeResolution = false;
        PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720; PlayerSettings.resizableWindow = true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = PlayerPath, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        PlayerSettings.productName = previousName; PlayerSettings.runInBackground = previousBackground; AssetDatabase.SaveAssets();
        Debug.Log($"ONLINE_WINDOWS {report.summary.result} {report.summary.totalSize} bytes / {report.summary.totalErrors} errors");
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Online player build failed");
    }

    [MenuItem("Kart/Online/Build scene and Windows player")]
    public static void BuildAll() { Build(); Player(); EditorUtility.DisplayDialog("kart-online", "Online scene and Windows player built.", "OK"); }

    [MenuItem("Kart/Online/Build Windows player only")]
    public static void PlayerMenu() { Player(); EditorUtility.DisplayDialog("kart-online", "Windows player built.", "OK"); }
}
