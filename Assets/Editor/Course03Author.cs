using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using KartUnity.Courses;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;

// Builds Assets/Course03 from the Blender export (meshes.bin + unityroute.json) and packages it.
public static class Course03Author
{
    const string Root = "Assets/Course03";
    static readonly string Work = Path.Combine(Path.GetTempPath(), "course03_build");   // written by source/layout.py and build.py
    [Serializable] class Layout { public float length; public Vector3[] nodes; public float[] bank; public int[] fence; public float[] pads; public float[] itemRows; }

    // True when the Blender export exists on this PC (Tools/course03/build_course03.ps1 writes it).
    public static bool HasExport => File.Exists(Work + "/meshes.bin") && File.Exists(Work + "/unityroute.json");

    public static void Build()
    {
        foreach (var folder in new[] { "Art", "Prefabs", "Scenes" })
            if (!AssetDatabase.IsValidFolder(Root + "/" + folder)) AssetDatabase.CreateFolder(Root, folder);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("course03");
        var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Work + "/unityroute.json"));
        var route = root.AddComponent<Course03Track>();
        route.SetLayout(layout.nodes, layout.length, layout.bank, layout.fence, layout.pads);
        var shader = Shader.Find("KartUnity/Course03 Pastel");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new Exception("Course03 shader import failed");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Art/course03.mat");
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, Root + "/Art/course03.mat"); }
        material.shader = shader; EditorUtility.SetDirty(material);
        var colliderNames = new HashSet<string> { "Road", "Verge", "Ground", "Bridge", "StartGate", "Hut", "Fences", "Trees", "LandmarkTree", "Wayfinding" };
        var parts = new Dictionary<string, GameObject>();
        var props = new Dictionary<string, Mesh>();
        using (var reader = new BinaryReader(new GZipStream(File.OpenRead(Work + "/meshes.bin"), CompressionMode.Decompress)))
        {
            int count = reader.ReadInt32();
            for (int j = 0; j < count; j++)
            {
                int len = reader.ReadInt32(); string name = Encoding.UTF8.GetString(reader.ReadBytes(len));
                int vertices = reader.ReadInt32(), indexCount = reader.ReadInt32();
                var points = new Vector3[vertices]; var normals = new Vector3[vertices]; var colors = new Color32[vertices]; var triangles = new int[indexCount];
                for (int k = 0; k < vertices; k++)
                {
                    points[k] = ReadV(reader); normals[k] = ReadV(reader);
                    colors[k] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                }
                for (int k = 0; k < indexCount; k++) triangles[k] = reader.ReadInt32();
                string path = Root + "/Art/" + name + ".asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh) mesh.Clear(); else { mesh = new Mesh { name = name }; AssetDatabase.CreateAsset(mesh, path); }
                mesh.indexFormat = vertices > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.vertices = points; mesh.normals = normals; mesh.colors32 = colors; mesh.triangles = triangles; mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh);
                if (name.StartsWith("Prop_")) { props[name] = mesh; continue; }   // instanced at runtime, not placed
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); part.transform.SetParent(root.transform, false);
                part.GetComponent<MeshFilter>().sharedMesh = mesh; part.GetComponent<MeshRenderer>().sharedMaterial = material;
                if (name == "DistantHills") part.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (colliderNames.Contains(name)) part.AddComponent<MeshCollider>().sharedMesh = mesh;
                parts[name] = part;
            }
        }
        var grid = new GameObject("Grid").transform; grid.SetParent(root.transform, false);
        for (int i = 0; i < 4; i++)
        {
            float s = -4f - 3 * (i / 2), lateral = (i % 2 == 0 ? 1 : -1) * 2.45f; var tangent = route.Forward(s);
            var marker = new GameObject("P" + (i + 1)).transform; marker.SetParent(grid, false);
            Vector3 p = route.Sample(s) + Vector3.Cross(Vector3.up, tangent).normalized * lateral;
            p.y = route.SurfaceHeight(s, lateral) + .015f;
            marker.position = p; marker.rotation = Quaternion.LookRotation(tangent);
        }
        var markers = new GameObject("Checkpoints").transform; markers.SetParent(root.transform, false);
        for (int i = 0; i < Course03Drive.CheckpointCount; i++)
        {
            float s = route.Length * i / Course03Drive.CheckpointCount;
            var marker = new GameObject(i == 0 ? "StartFinish" : "CP_" + i.ToString("00")); marker.transform.SetParent(markers, false);
            marker.transform.SetPositionAndRotation(route.Sample(s) + Vector3.up * .9f, Quaternion.LookRotation(route.Forward(s)));
            var trigger = marker.AddComponent<BoxCollider>(); trigger.isTrigger = true; trigger.size = new Vector3(12f, 1.8f, .42f);
        }
        // Item pods: a row of four star candies across the road at each item station.
        var itemsGo = new GameObject("Items"); itemsGo.transform.SetParent(root.transform, false);
        var items = itemsGo.AddComponent<Course03Items>(); items.course = route; items.honeyMesh = props["Prop_Honey"]; items.material = material;
        foreach (float s in layout.itemRows)
            foreach (float lateral in new[] { -4.2f, -1.4f, 1.4f, 4.2f })
            {
                var pod = new GameObject($"Pod {s:0}m {lateral:+0.0;-0.0}", typeof(MeshFilter), typeof(MeshRenderer));
                pod.transform.SetParent(itemsGo.transform, false);
                pod.GetComponent<MeshFilter>().sharedMesh = props["Prop_ItemPod"]; pod.GetComponent<MeshRenderer>().sharedMaterial = material;
                var entry = new Course03Items.Pod { visual = pod.transform, station = s, lateral = lateral };
                pod.transform.position = items.PodPosition(entry);
                items.pods.Add(entry);
            }
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, Root + "/Prefabs/course03.prefab", InteractionMode.AutomatedAction);
        // Lighting is tuned for the course03 shader: authored vertex colours read at their own value in sunlight.
        var sun = new GameObject("Valley morning").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = 1f; sun.shadowNormalBias = .25f;
        sun.intensity = 1.0f; sun.color = new Color(1f, .955f, .87f); sun.transform.rotation = Quaternion.LookRotation(new Vector3(.41f, -.92f, .59f)); RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.74f, .82f, .88f); RenderSettings.ambientEquatorColor = new Color(.60f, .68f, .62f); RenderSettings.ambientGroundColor = new Color(.50f, .50f, .44f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 150; RenderSettings.fogEndDistance = 680; RenderSettings.fogColor = new Color(.80f, .89f, .93f);
        var skyShader = Shader.Find("KartUnity/Course03 Sky"); if (!skyShader || ShaderUtil.ShaderHasError(skyShader)) throw new Exception("Course03 sky shader import failed");
        var sky = new Material(skyShader); sky.SetColor("_Horizon", new Color(.84f, .92f, .94f)); sky.SetColor("_Below", RenderSettings.fogColor);
        string skyPath = Root + "/Art/MorningSky.mat"; var savedSky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (savedSky) { EditorUtility.CopySerialized(sky, savedSky); UnityEngine.Object.DestroyImmediate(sky); } else { AssetDatabase.CreateAsset(sky, skyPath); savedSky = sky; }
        RenderSettings.skybox = savedSky;
        var camera = new GameObject("Chase camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.tag = "MainCamera"; camera.nearClipPlane = .055f; camera.farClipPlane = 900; camera.fieldOfView = 64; camera.allowHDR = false; camera.backgroundColor = RenderSettings.fogColor;
        var player = new GameObject("P1 - Course test"); var prefab = PlaceholderKart.KartPrefab();   // the character kart once merged, a placeholder until then
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.transform);
        var phone = new GameObject("Phone controller").AddComponent<Course03PhonePad>();
        var sparkMat = SaveMaterial("Spark", "KartUnity/Course03 Spark"); var bubbleMat = SaveMaterial("Bubble", "KartUnity/Course03 Bubble");
        var shell = new GameObject("Bubble shield", typeof(MeshFilter), typeof(MeshRenderer));
        shell.transform.SetParent(player.transform, false); shell.transform.localPosition = new Vector3(0, .78f, -.05f);
        shell.GetComponent<MeshFilter>().sharedMesh = props["Prop_Bubble"]; shell.GetComponent<MeshRenderer>().sharedMaterial = bubbleMat;
        shell.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; shell.SetActive(false);
        var drive = player.AddComponent<Course03Drive>(); drive.course = route; drive.chaseCamera = camera; drive.spawn = grid.GetChild(0);
        drive.items = items; drive.phone = phone; drive.body = visual.transform; drive.bubble = shell.transform; drive.sparkMaterial = sparkMat;
        drive.cameraFloor = new[] { "Ground", "Verge", "Road" }.Select(n => (Collider)parts[n].GetComponent<MeshCollider>()).ToArray();
        var transforms = visual.GetComponentsInChildren<Transform>(true);
        drive.wheels = transforms.Where(t => t.name.Contains("Wheel_") && !t.name.Contains("Mesh") && !t.GetComponent<MeshFilter>()).ToArray();
        drive.frontSteering = transforms.Where(t => t.name.Contains("Steer_Front") && !t.name.Contains("Mesh")).ToArray();
        drive.steeringWheel = transforms.First(t => t.name.Contains("Steering_Pivot") && !t.name.Contains("Mesh"));
        if (drive.wheels.Length != 4 || drive.frontSteering.Length != 2) throw new Exception("Missing kart pivots");
        player.transform.SetPositionAndRotation(drive.spawn.position, drive.spawn.rotation); drive.UpdateCamera(1f);
        string scenePath = Root + "/Scenes/course03.unity"; EditorSceneManager.SaveScene(scene, scenePath);
        if (!EditorBuildSettings.scenes.Any(entry => entry.path == scenePath))
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Concat(new[] { new EditorBuildSettingsScene(scenePath, true) }).ToArray();
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        string[] own = AssetDatabase.FindAssets("", new[] { Root, "Assets/StreamingAssets/course03-controller" }).Select(AssetDatabase.GUIDToAssetPath).Where(x => !AssetDatabase.IsValidFolder(x)).ToArray();
        var all = own.Concat(AssetDatabase.GetDependencies(own, true)).Where(x => x.StartsWith("Assets/")).Distinct().ToArray();
        // This repository does not write the course03 delivery package; set KART_EXPORT_COURSE03=1 to export one into Builds/.
        if (Environment.GetEnvironmentVariable("KART_EXPORT_COURSE03") == "1") { Directory.CreateDirectory("Builds"); AssetDatabase.ExportPackage(all, "Builds/course03.unitypackage", ExportPackageOptions.Default); }
        Preview(route, camera, player.transform, drive);
        Debug.Log("AUTHORED " + scenePath + " / packaged " + all.Length + " assets: " + string.Join(", ", all));
    }

    static Material SaveMaterial(string name, string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new Exception(shaderName + " import failed");
        string path = Root + "/Art/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader; EditorUtility.SetDirty(m); return m;
    }

    // Look-dev stills for iteration (not part of the delivery).
    static void Preview(Course03Track route, Camera camera, Transform kart, Course03Drive drive)
    {
        Shoot(camera, Work + "/preview_grid.png");
        foreach (var (name, s) in new[] { ("esses", 150f), ("ridge", 262f), ("hairpin", 318f), ("bridge", 528f) })
        {
            kart.SetPositionAndRotation(route.Sample(s) + Vector3.up * .015f, Quaternion.LookRotation(route.Forward(s)));
            drive.UpdateCamera(1f); Shoot(camera, Work + "/preview_" + name + ".png");
        }
        kart.SetPositionAndRotation(drive.spawn.position, drive.spawn.rotation); drive.UpdateCamera(1f);
    }

    static void Shoot(Camera cam, string path)
    {
        var target = new RenderTexture(960, 540, 24) { antiAliasing = 4 };
        cam.targetTexture = target; cam.Render(); RenderTexture.active = target;
        var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); tex.Apply(); File.WriteAllBytes(path, tex.EncodeToPNG());
        cam.targetTexture = null; RenderTexture.active = null; UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(target);
    }

    static Vector3 ReadV(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
