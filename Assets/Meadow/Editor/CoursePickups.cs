using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace KartUnity.Meadow
{
    // Give each row one silhouette. These are skins for the existing race
    // pickups, so choosing a side never implies a second inventory slot.
    public static class CoursePickups
    {
        public static string Style(int course, int index)
        {
            int row = index / 4;
            bool crate = course switch
            {
                4 => row == 1 || row == 2,    // village freight
                5 => row != 0,                // ore railway
                6 => row == 2,                // book market
                7 => row == 0,                // stage equipment
                10 => row == 1 || row == 2,   // before the drops
                11 => row == 1 || row == 3,   // reef and quay
                _ => row == 1
            };
            return crate ? "SupplyCrate" : "RewardPouch";
        }

        public static void Bind(GameObject go, int course, int index, AssetImportContext context = null)
        {
            string style = Style(course, index);
            string path = "Assets/Tour/Pickups/" + style;
            context?.DependsOnArtifact(path + ".fbx");
            context?.DependsOnArtifact(path + ".mat");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path + ".mat");
            if (!model || !material || !model.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)
                throw new InvalidDataException("Missing course pickup " + path);
            go.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
