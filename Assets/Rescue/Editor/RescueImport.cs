using System;
using System.Linq;
using UnityEngine;
using UnityEditor;

// Re-run after baking the rescue models from the Blender master.
// Remap by source material name so paint, ear artwork and outlines match the garage.
public static class RescueImport
{
    [MenuItem("Kart/Rescue/Bind rig clips and paint")]
    public static void Bind()
    {
        for (int seat = 1; seat <= 5; ++seat)
        {
            var path = $"Assets/Rescue/Resources/Rescue/Pilot{seat}.fbx";
            var model = (ModelImporter)AssetImporter.GetAtPath(path);
            model.animationType = ModelImporterAnimationType.Generic;
            model.importAnimation = true;
            model.animationCompression = ModelImporterAnimationCompression.Off;
            model.importCameras = model.importLights = false;
            model.importTangents = ModelImporterTangents.None;
            var take = model.defaultClipAnimations.Single();
            Debug.Log($"Rescue source {seat}: {take.takeName} frames {take.firstFrame}..{take.lastFrame}");
            if (Mathf.Abs(take.lastFrame - take.firstFrame - 102) > .05f)
                throw new InvalidOperationException("Expected 103 frames of the 30 Hz rescue action");
            ModelImporterClipAnimation Cut(string name, int from, int to, bool loop = false)
            {
                var clip = model.defaultClipAnimations.Single();
                clip.name = name;
                clip.firstFrame = take.firstFrame + from;
                clip.lastFrame = take.firstFrame + to;
                clip.loopTime = loop;
                clip.loopPose = false;
                return clip;
            }
            model.clipAnimations = new[] { Cut("Grab", 0, 24), Cut("CarryLoop", 24, 72, true), Cut("Drop", 72, 102) };
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (var m in source.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(x => x.sharedMaterials).Distinct())
            {
                var paint = AssetDatabase.LoadAssetAtPath<Material>($"Assets/KartGarage/Materials/{m.name}.mat");
                if (!paint) throw new InvalidOperationException("Unknown rescue material " + m.name);
                model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), paint);
            }
            model.SaveAndReimport();
            var rig = Resources.Load<GameObject>("Rescue/Pilot" + seat);
            Debug.Log($"Rescue {seat}: " + string.Join(" ", Resources.LoadAll<AnimationClip>("Rescue/Pilot" + seat).Select(c => $"{c.name} {c.length} {c.isLooping}")));
            foreach (var r in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                Debug.Log($"Rescue {r.name} {r.bounds} {r.bones.Length} bones " + string.Join(" ", r.sharedMaterials.Select(x => AssetDatabase.GetAssetPath(x))));
        }
    }
}
