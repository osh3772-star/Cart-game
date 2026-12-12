using System.Linq;
using UnityEditor;
using UnityEngine;

// One step that (re)builds the playable scenes of this project: the fallback kart prefab, the course03 test-drive
// scene and prefab, the race scene, the menu, and the build scene list.
public static class KartCoreSetup
{
    public static string[] ScenePaths => new[] { MenuAuthor.ScenePath }.Concat(KartUnity.Game.CourseCatalog.Courses.Select(c => "Assets/KartOnline/Scenes/" + c.scene + ".unity")).ToArray();

    [MenuItem("Kart/Rebuild all scenes")]
    public static void BuildAll()
    {
        PlaceholderKart.KartPrefab();
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(PlaceholderKart.CharacterKartPath)) PlaceholderKart.Build();
        // The course meshes are committed; they are rebuilt only when the Blender export is on this PC.
        if (Course03Author.HasExport) Course03Author.Build();
        else Debug.Log("course03: no Blender export in %TEMP%/course03_build, keeping the committed course assets");
        KartOnlineAuthor.Build();
        MeadowAuthor.Build();
        MenuAuthor.Build();
        // The menu starts the game; every race (solo, time attack, online) runs in the online scene. course03.unity stays
        // as the single-kart test drive in the editor.
        EditorBuildSettings.scenes = ScenePaths
            .Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("KART_CORE_READY " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path)));
    }
}
