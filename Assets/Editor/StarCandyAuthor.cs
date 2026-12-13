using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using KartUnity.Game;
using KartUnity.Garage;
using Object = UnityEngine.Object;

public static class StarCandyAuthor
{
    const string Art = "Assets/KartGarage/StarCandy/";
    const string Icon = "Assets/KartGarageDemo/Icons/StarCandyUFO.png";
    const string Review = "Builds/StarReview/";
    const int Slot = 8;
    static T Load<T>(string path) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!a) throw new Exception("Missing " + path);
        return a;
    }

    static Material Surface(string name, string shader)
    {
        string path = Art + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        if (ShaderUtil.ShaderHasError(m.shader)) throw new Exception(shader);
        return m;
    }

    static void ImportModel(GarageCatalog catalog)
    {
        var hull = Surface("Stardust", "Kart Garage/Enamel");
        hull.mainTexture = Load<Texture2D>(Art + "Hull.png");
        hull.SetFloat("_Sheen", .5f);
        EditorUtility.SetDirty(hull);
        var model = Load<GameObject>(Art + "StarCandyUFO.fbx");
        var root = new GameObject("StarCandyUFO");
        var body = Object.Instantiate(model, root.transform, false);
        body.name = "Candy";
        foreach (var part in body.GetComponentsInChildren<MeshRenderer>())
        {
            Debug.Log("STARCANDY import " + part.name + " " + part.bounds);
            part.sharedMaterial = part.name == "Saucer" ? hull : Load<Material>("Assets/KartGarage/Materials/Enamel.mat");
        }
        // The high twin fin tips identify the rear after FBX axis conversion.
        var trim = body.GetComponentsInChildren<MeshFilter>().Single(m => m.name == "StarTrim");
        var tip = trim.sharedMesh.vertices.Select(p => trim.transform.TransformPoint(p)).OrderByDescending(p => p.y).First();
        if (tip.y < 1.26f || tip.y > 1.31f || Mathf.Abs(tip.z) < .8f) throw new Exception("Unexpected FBX axes " + tip);
        if (tip.z > 0) body.transform.Rotate(0, 180, 0, Space.World);
        var drive = root.AddComponent<StarDrive>();
        drive.effect = Surface("StarGlow", "Kart Garage/StarDrive");
        drive.hum = Load<AudioClip>(Art + "Orbit.wav");
        drive.chargeLoop = Load<AudioClip>(Art + "Crystal.wav");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, Art + "StarCandyUFO.prefab");
        Object.DestroyImmediate(root);
        if (!prefab || catalog.vehicles.Length < Slot || (catalog.vehicles.Length > Slot && catalog.vehicles[Slot] && catalog.vehicles[Slot] != prefab))
            throw new Exception("Check Star Candy garage slot");
        if (catalog.vehicles.Length == Slot) Array.Resize(ref catalog.vehicles, Slot + 1);
        catalog.vehicles[Slot] = prefab;
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    public static void Snapshot(Camera cam, string path, bool jpeg = false)
    {
        var target = cam.targetTexture;
        var last = RenderTexture.active;
        cam.Render();
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
        image.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
        image.Apply();
        File.WriteAllBytes(path, jpeg ? image.EncodeToJPG(96) : image.EncodeToPNG());
        Object.DestroyImmediate(image);
        RenderTexture.active = last;
    }

    static void Frame(Camera cam, float yaw, float pitch, float height, float rearward)
    {
        var look = new Vector3(0, .77f, -rearward);
        cam.transform.position = look + Quaternion.Euler(-pitch,yaw,0) * Vector3.forward * 8;
        cam.transform.LookAt(look);
        cam.orthographicSize = height;
    }

    static void Record(Camera cam, GarageRig rig, bool film)
    {
        for (int frame = 0; frame < 300; frame++)
        {
            float t = frame / 30f;
            float pace = Mathf.SmoothStep(0, 1, (t - 1.35f) / 1.55f);
            bool drift = t >= 3 && t < 6;
            bool boost = t >= 6 && t < 7.7f;
            bool underwater = t > 8;
            rig.Hover.SetState(boost, drift, drift ? (int)t - 2 : 0, underwater, false);
            rig.Tick(23 * pace, drift ? .75f : 0, 1f/30);
            if (!film && frame != 23 && frame != 76 && frame != 161 && frame != 193 && frame != 272) continue;
            float spin = Mathf.SmoothStep(0, 1, t / 3.8f);
            float sweep = Mathf.SmoothStep(0, 1, (t - 3.8f) / 4.1f);
            float release = Mathf.SmoothStep(0, 1, (t - 7.9f) / 2.1f);
            float zoom = Mathf.SmoothStep(0,1,(t-5.2f)/1.05f) - release;
            Frame(cam, 32 + 126 * spin - 48 * sweep + release * 49, 20 - 8 * spin + 10 * sweep,
                1.17f + .06f * pace + .40f * zoom, .43f * pace + .84f * zoom);
            Snapshot(cam, Review + $"frame{frame:000}.jpg", true);
        }
    }

    public static void Run()
    {
        Directory.CreateDirectory(Review);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var catalog = Load<GarageCatalog>(MenuAuthor.CatalogPath);
        ImportModel(catalog);
        var rig = catalog.Spawn(0, Slot, null);
        var cam = new GameObject("Showroom").AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        cam.targetTexture = new RenderTexture(384, 256, 24) { antiAliasing = 4 };
        rig.pilot.SetActive(false);
        Frame(cam, 137, 22, .91f, 0);
        Snapshot(cam, Icon);
        AssetDatabase.ImportAsset(Icon);
        var importer = (TextureImporter)AssetImporter.GetAtPath(Icon);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        Debug.Log("STAR_ICON " + AssetDatabase.AssetPathToGUID(Icon));
        Object.DestroyImmediate(cam.targetTexture);
        cam.targetTexture = new RenderTexture(1152, 648, 24) { antiAliasing = 4 };
        cam.backgroundColor = new Color(.058f,.068f,.168f,1);
        Frame(cam, 140, 18, 1.04f, 0);
        Snapshot(cam, Review + "tail.png");
        Record(cam, rig, Environment.GetCommandLineArgs().Contains("-starFilm"));
        Object.DestroyImmediate(rig.gameObject);
        for (int i = 0; i < 4; i++)
        {
            rig = catalog.Spawn(i, Slot, null);
            if (rig.Wheels.Length != 0 || rig.Forks.Length != 0 || !rig.Hover) throw new Exception("Wrong rig");
            Frame(cam, i % 2 == 0 ? 27 : 82, 13, 1.39f, 0);
            Snapshot(cam, Review + "driver" + i + ".png");
            Object.DestroyImmediate(rig.gameObject);
        }
        Object.DestroyImmediate(cam.targetTexture);
        Debug.Log("STARCANDY_READY");
        if (Environment.GetCommandLineArgs().Contains("-starAudit")) StarCandyAudit.Run();
        if (Environment.GetCommandLineArgs().Contains("-starBuild")) GameBuild.Build();
    }
}
