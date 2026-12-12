using UnityEditor;
using UnityEngine;

// Stand-in kart until the character karts are merged (PROMPT_unity_rebuild.md step 1: simple shapes,
// one colour per slot). It has the same pivots the drive code animates: Wheel_FL/FR/RL/RR, Steer_Front_L/R
// (rotate about local Z) and Steering_Pivot. "Body" takes the slot colour.
public static class PlaceholderKart
{
    public const string PrefabPath = "Assets/KartCore/Prefabs/Kart_Placeholder.prefab";
    public const string CharacterKartPath = "Assets/KartRacers/Prefabs/Racer_01.prefab";

    // The kart the course scenes use: the character kart once it is merged, the placeholder until then.
    public static GameObject KartPrefab()
    {
        var character = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterKartPath);
        if (character) return character;
        var placeholder = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        return placeholder ? placeholder : Build();
    }

    [MenuItem("Kart/Build placeholder kart")]
    public static GameObject Build()
    {
        foreach (var folder in new[] { "Assets/KartCore/Prefabs", "Assets/KartCore/Materials" })
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/KartCore", folder.Substring("Assets/KartCore/".Length));
        var body = Material("Kart_Body", new Color(.94f, .55f, .47f));
        var trim = Material("Kart_Trim", new Color(.98f, .93f, .82f));
        var dark = Material("Kart_Tire", new Color(.18f, .2f, .23f));
        var driver = Material("Kart_Driver", new Color(.97f, .96f, .93f));

        var root = new GameObject("Kart_Placeholder");
        Part(root.transform, "Body", PrimitiveType.Cube, new Vector3(0, .34f, -.05f), Vector3.zero, new Vector3(1.05f, .26f, 1.75f), body);
        Part(root.transform, "Nose", PrimitiveType.Cube, new Vector3(0, .3f, .95f), Vector3.zero, new Vector3(.8f, .18f, .45f), trim);
        Part(root.transform, "Bumper", PrimitiveType.Cube, new Vector3(0, .25f, -.98f), Vector3.zero, new Vector3(1.25f, .16f, .2f), dark);
        Part(root.transform, "Seat", PrimitiveType.Cube, new Vector3(0, .62f, -.42f), new Vector3(-12, 0, 0), new Vector3(.6f, .5f, .14f), trim);
        Part(root.transform, "Driver", PrimitiveType.Capsule, new Vector3(0, .82f, -.2f), Vector3.zero, new Vector3(.55f, .32f, .5f), driver);
        Part(root.transform, "Head", PrimitiveType.Sphere, new Vector3(0, 1.3f, -.16f), Vector3.zero, new Vector3(.62f, .58f, .6f), driver);

        var helm = new GameObject("Steering_Pivot").transform;
        helm.SetParent(root.transform, false); helm.localPosition = new Vector3(0, .78f, .32f); helm.localRotation = Quaternion.Euler(-35, 0, 0);
        Part(helm, "Steering_Wheel_Mesh", PrimitiveType.Cylinder, Vector3.zero, new Vector3(90, 0, 0), new Vector3(.36f, .02f, .36f), dark);

        foreach (var (name, x, z, front) in new[] { ("FL", -.62f, .62f, true), ("FR", .62f, .62f, true), ("RL", -.62f, -.62f, false), ("RR", .62f, -.62f, false) })
        {
            Transform parent = root.transform;
            if (front)
            {
                // Steering turns about the pivot's local Z, so that axis points up.
                var steer = new GameObject("Steer_Front_" + name.Substring(1)).transform;
                steer.SetParent(root.transform, false); steer.localPosition = new Vector3(x, .247f, z); steer.localRotation = Quaternion.Euler(-90, 0, 0);
                parent = steer;
            }
            var wheel = new GameObject("Wheel_" + name).transform;        // rolls about local X
            wheel.SetParent(parent, false);
            if (front) wheel.localRotation = Quaternion.Euler(90, 0, 0); else wheel.localPosition = new Vector3(x, .247f, z);
            Part(wheel, "Wheel_" + name + "_Mesh", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0, 0, 90), new Vector3(.494f, .11f, .494f), dark);
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("PLACEHOLDER_KART " + PrefabPath);
        return prefab;
    }

    static Material Material(string name, Color color)
    {
        string path = "Assets/KartCore/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = color; m.SetFloat("_Glossiness", .25f); EditorUtility.SetDirty(m);
        return m;
    }

    static void Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 euler, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(euler); go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }
}
