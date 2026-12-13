using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using KartUnity.Game;
using KartUnity.Garage;

// Builds Assets/Game/Scenes/menu.unity: the garage menu (mode, character, vehicle, paint, course) that starts a race.
public static class MenuAuthor
{
    public const string ScenePath = "Assets/Game/Scenes/menu.unity";
    public const string CatalogPath = "Assets/KartGarage/GarageCatalog.asset";
    const string Icons = "Assets/KartGarageDemo/Icons/";
    static readonly string[] DriverIcons = { "Item0", "Item1", "Item2", "Item3", "Shisa" };
    // Vehicle icons in garage order: basic kart, Citrus Comet, Berry Mallow, Volt Fin, Honey Bun, Carrot Cab, Moon Glider, Pudding Wagon, Star Candy UFO.
    static readonly string[] VehicleIcons = { "Item4", "Item8", "Item9", "Item10", "Item11", "Item12", "MoonGlider", "PuddingWagon", "StarCandyUFO" };

    [MenuItem("Kart/Build menu scene")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.86f, .92f, .98f);
        RenderSettings.ambientEquatorColor = new Color(.78f, .82f, .86f);
        RenderSettings.ambientGroundColor = new Color(.55f, .52f, .5f);
        RenderSettings.skybox = null;

        var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = GameUi.Sky; cam.cullingMask = 0;   // the menu is drawn in OnGUI
        cam.gameObject.AddComponent<AudioListener>();

        var key = new GameObject("Key light").AddComponent<Light>();
        key.type = LightType.Directional; key.intensity = 1.15f; key.color = new Color(1f, .97f, .92f); key.shadows = LightShadows.Soft;
        key.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        var fill = new GameObject("Fill light").AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = .45f; fill.color = new Color(.8f, .9f, 1f); fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.Euler(20f, 150f, 0f);

        var menu = new GameObject("Menu").AddComponent<MainMenu>();
        menu.catalog = AssetDatabase.LoadAssetAtPath<GarageCatalog>(CatalogPath);
        menu.driverIcons = DriverIcons.Select(Icon).ToArray();
        menu.vehicleIcons = VehicleIcons.Select(Icon).ToArray();
        menu.coursePreviews = CourseCatalog.Courses.Select(c => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/" + c.id + "-card.png")).ToArray();
        if (!menu.catalog) throw new Exception("Missing " + CatalogPath);
        if (menu.driverIcons.Any(t => !t) || menu.vehicleIcons.Any(t => !t) || menu.coursePreviews.Any(t => !t)) throw new Exception("Missing menu icons");

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("MENU_SCENE_READY " + ScenePath);
    }

    static Texture2D Icon(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Icons + name + ".png");
}
