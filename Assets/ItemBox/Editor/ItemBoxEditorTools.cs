using System.Collections.Generic;
using System.IO;
using KartUnity.Courses;
using KartUnity.ItemBoxes;
using UnityEditor;
using UnityEngine;

namespace KartUnity.ItemBoxes.Editor
{
    /// <summary>
    /// Unity Editor utilities for generating the 4 sample Chiikawa ItemData assets and
    /// Single/Double ItemBox prefabs (auto-binding imported RewardPouch/SupplyCrate .fbx/.glb models
    /// inside visualRoot or falling back to placeholder slots).
    /// </summary>
    public static class ItemBoxEditorTools
    {
        private const string RootDir = "Assets/ItemBox";
        private const string ResourcesItemsDir = "Assets/ItemBox/Resources/ItemBox/Items";
        private const string IconsDir = "Assets/ItemBox/Icons";
        private const string PrefabsDir = "Assets/ItemBox/Prefabs";
        private const string ModelsDir = "Assets/ItemBox/Models";

        private struct SampleItemSpec
        {
            public string assetFileName;
            public string itemId;
            public string displayName;
            public float weight;
            public Color accentColor;
            public Course03Item mappedCourseItem;
            public string description;
        }

        private static readonly SampleItemSpec[] SampleItems =
        {
            new SampleItemSpec
            {
                assetFileName = "Item_StarCandyBoost",
                itemId = "star_candy_boost",
                displayName = "별사탕 부스트",
                weight = 35f,
                accentColor = new Color(1.00f, 0.88f, 0.45f, 1f),
                mappedCourseItem = Course03Item.Dash,
                description = "달콤한 별사탕을 먹고 순간 가속합니다!"
            },
            new SampleItemSpec
            {
                assetFileName = "Item_RoadsidePuddingTrap",
                itemId = "pudding_trap",
                displayName = "길가 푸딩 함정",
                weight = 30f,
                accentColor = new Color(0.99f, 0.82f, 0.42f, 1f),
                mappedCourseItem = Course03Item.Honey,
                description = "뒤쪽 트랙에 말랑한 푸딩 함정을 떨어뜨립니다."
            },
            new SampleItemSpec
            {
                assetFileName = "Item_SasumataShot",
                itemId = "sasumata_shot",
                displayName = "사스마타 샷",
                weight = 25f,
                accentColor = new Color(0.95f, 0.72f, 0.82f, 1f),
                mappedCourseItem = Course03Item.Sasumata,
                description = "앞뒤로 던질 수 있고 벽에 부딪히면 튕겨요."
            },
            new SampleItemSpec
            {
                assetFileName = "Item_ShootingStarInvincible",
                itemId = "shooting_star_invincible",
                displayName = "별똥별 무적",
                weight = 10f,
                accentColor = new Color(1.00f, 0.78f, 0.36f, 1f),
                mappedCourseItem = Course03Item.Rocket,
                description = "반짝이는 별똥별이 되어 무적 질주를 펼칩니다!"
            }
        };

        [MenuItem("Tools/ItemBox/Create Sample ItemBoxes", priority = 1)]
        public static void CreateSampleItemBoxes()
        {
            EnsureFolders();

            // 1. Ensure 4 sample ItemData ScriptableObjects + Sprite icons
            List<ItemData> createdItems = CreateOrUpdateSampleItemDataAssets();

            // 2. Build/refresh 4 reusable Single & Double ItemBox Prefabs
            GameObject pouchSinglePrefab = BuildItemBoxPrefab("ItemBox_RewardPouch_Single", ItemBoxVisualStyle.RewardPouch, false);
            GameObject pouchDoublePrefab = BuildItemBoxPrefab("ItemBox_RewardPouch_Double", ItemBoxVisualStyle.RewardPouch, true);
            GameObject crateSinglePrefab = BuildItemBoxPrefab("ItemBox_SupplyCrate_Single", ItemBoxVisualStyle.SupplyCrate, false);
            GameObject crateDoublePrefab = BuildItemBoxPrefab("ItemBox_SupplyCrate_Double", ItemBoxVisualStyle.SupplyCrate, true);

            // 3. Place a neat test row in the active scene (ahead of local player kart if present)
            Transform anchorTransform = FindTestPlacementAnchor(out Vector3 origin, out Vector3 forward, out Vector3 right);
            var existingGroup = GameObject.Find("Sample_ItemBoxes");
            if (existingGroup != null)
            {
                Undo.DestroyObjectImmediate(existingGroup);
            }

            var groupGo = new GameObject("Sample_ItemBoxes");
            Undo.RegisterCreatedObjectUndo(groupGo, "Create Sample ItemBoxes");
            groupGo.transform.position = origin;

            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
            SpawnPrefabInScene(pouchSinglePrefab, groupGo.transform, origin + forward * 8f - right * 2.4f + Vector3.up * 1.1f, facing);
            SpawnPrefabInScene(pouchDoublePrefab, groupGo.transform, origin + forward * 8f + right * 2.4f + Vector3.up * 1.1f, facing);
            SpawnPrefabInScene(crateSinglePrefab, groupGo.transform, origin + forward * 14f - right * 2.4f + Vector3.up * 1.1f, facing);
            SpawnPrefabInScene(crateDoublePrefab, groupGo.transform, origin + forward * 14f + right * 2.4f + Vector3.up * 1.1f, facing);

            // 4. Wire KartItemInventory onto local player kart (if in scene)
            EnsurePlayerKartInventory(anchorTransform, createdItems);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeGameObject = groupGo;

            Debug.Log("[ItemBoxEditorTools] Created 4 ItemData assets, 4 ItemBox prefabs (RewardPouch/SupplyCrate Single & Double), and Sample_ItemBoxes in scene.");
        }

        [MenuItem("Tools/ItemBox/Create Sample ItemData Assets Only", priority = 20)]
        public static void CreateSampleItemDataMenu()
        {
            EnsureFolders();
            var items = CreateOrUpdateSampleItemDataAssets();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ItemBoxEditorTools] Generated/updated {items.Count} ItemData assets in {ResourcesItemsDir}.");
        }

        private static List<ItemData> CreateOrUpdateSampleItemDataAssets()
        {
            var results = new List<ItemData>(SampleItems.Length);

            foreach (var spec in SampleItems)
            {
                Sprite iconSprite = EnsureSampleIconSprite(spec);
                string assetPath = $"{ResourcesItemsDir}/{spec.assetFileName}.asset";

                var data = AssetDatabase.LoadAssetAtPath<ItemData>(assetPath);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<ItemData>();
                    AssetDatabase.CreateAsset(data, assetPath);
                }

                data.itemId = spec.itemId;
                data.displayName = spec.displayName;
                data.weight = spec.weight;
                data.accentColor = spec.accentColor;
                data.mappedCourseItem = spec.mappedCourseItem;
                data.description = spec.description;
                if (iconSprite != null)
                {
                    data.icon = iconSprite;
                }

                EditorUtility.SetDirty(data);
                results.Add(data);
            }

            return results;
        }

        private static Sprite EnsureSampleIconSprite(SampleItemSpec spec)
        {
            string pngPath = $"{IconsDir}/Icon_{spec.assetFileName}.png";
            if (!File.Exists(pngPath))
            {
                // Reuse ItemData's Chiikawa-styled procedural icon renderer and bake to PNG
                var tempData = ItemData.CreateRuntimeInstance(
                    spec.itemId,
                    spec.displayName,
                    spec.weight,
                    spec.accentColor,
                    spec.mappedCourseItem,
                    spec.description);
                Sprite generated = tempData.GetDisplaySprite();
                if (generated != null && generated.texture != null)
                {
                    byte[] pngBytes = generated.texture.EncodeToPNG();
                    File.WriteAllBytes(pngPath, pngBytes);
                }
                Object.DestroyImmediate(tempData);
                AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
            }

            var importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        }

        private static GameObject BuildItemBoxPrefab(string prefabName, ItemBoxVisualStyle style, bool isDouble)
        {
            string prefabPath = $"{PrefabsDir}/{prefabName}.prefab";

            var root = new GameObject(prefabName);
            var collider = root.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = isDouble ? new Vector3(2.35f, 1.45f, 1.35f) : new Vector3(1.35f, 1.35f, 1.35f);

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var box = root.AddComponent<ItemBox>();
            box.isDoubleBox = isDouble;
            box.visualStyle = style;
            box.respawnDelay = 3.0f;

            var visualRoot = new GameObject("visualRoot").transform;
            visualRoot.SetParent(root.transform, false);
            box.visualRoot = visualRoot;

            GameObject modelAsset = FindImportedModelAsset(style);

            if (!isDouble)
            {
                AttachModelOrPlaceholder(visualRoot, modelAsset, style);
            }
            else
            {
                var leftSlot = new GameObject("Twin_Left").transform;
                leftSlot.SetParent(visualRoot, false);
                leftSlot.localPosition = new Vector3(-0.56f, 0f, 0f);
                leftSlot.localRotation = Quaternion.Euler(0f, 0f, 13f);
                AttachModelOrPlaceholder(leftSlot, modelAsset, style);

                var rightSlot = new GameObject("Twin_Right").transform;
                rightSlot.SetParent(visualRoot, false);
                rightSlot.localPosition = new Vector3(0.56f, 0f, 0f);
                rightSlot.localRotation = Quaternion.Euler(0f, 0f, -13f);
                AttachModelOrPlaceholder(rightSlot, modelAsset, style);

                box.doubleLeftSlot = leftSlot;
                box.doubleRightSlot = rightSlot;
            }

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static GameObject FindImportedModelAsset(ItemBoxVisualStyle style)
        {
            string baseName = style == ItemBoxVisualStyle.RewardPouch ? "RewardPouch" : "SupplyCrate";
            string[] candidates =
            {
                $"{ModelsDir}/{baseName}.fbx",
                $"{ModelsDir}/{baseName}.glb",
                $"{ModelsDir}/{baseName}.obj",
                $"{ModelsDir}/{baseName}.prefab"
            };

            foreach (string path in candidates)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset != null) return asset;
            }
            return null;
        }

        private static void AttachModelOrPlaceholder(Transform parent, GameObject modelAsset, ItemBoxVisualStyle style)
        {
            if (modelAsset != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, parent);
                instance.name = style == ItemBoxVisualStyle.RewardPouch ? "RewardPouch_Model" : "SupplyCrate_Model";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                // Disable/remove any colliders on imported mesh children so only the root Trigger Collider fires
                foreach (var col in instance.GetComponentsInChildren<Collider>(true))
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(col))
                    {
                        col.enabled = false;
                    }
                    else
                    {
                        Object.DestroyImmediate(col);
                    }
                }
            }
            else
            {
                ItemBox.BuildPlaceholderMesh(parent, style);
            }
        }

        private static void SpawnPrefabInScene(GameObject prefab, Transform parent, Vector3 pos, Quaternion rot)
        {
            if (prefab == null) return;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.SetPositionAndRotation(pos, rot);
            Undo.RegisterCreatedObjectUndo(instance, "Spawn Sample ItemBox");
        }

        private static Transform FindTestPlacementAnchor(out Vector3 origin, out Vector3 forward, out Vector3 right)
        {
            var drives = Object.FindObjectsByType<Course03Drive>(FindObjectsSortMode.None);
            foreach (var d in drives)
            {
                if (d != null && d.humanInput)
                {
                    origin = d.transform.position;
                    forward = Vector3.ProjectOnPlane(d.transform.forward, Vector3.up).normalized;
                    if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                    right = Vector3.Cross(Vector3.up, forward).normalized;
                    return d.transform;
                }
            }

            var tagged = GameObject.FindWithTag("Player");
            if (tagged != null)
            {
                origin = tagged.transform.position;
                forward = Vector3.ProjectOnPlane(tagged.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                right = Vector3.Cross(Vector3.up, forward).normalized;
                return tagged.transform;
            }

            origin = Vector3.zero;
            forward = Vector3.forward;
            right = Vector3.right;
            return null;
        }

        private static KartItemInventory EnsurePlayerKartInventory(Transform playerTransform, List<ItemData> pool)
        {
            if (playerTransform == null) return Object.FindFirstObjectByType<KartItemInventory>();

            var inv = playerTransform.GetComponent<KartItemInventory>();
            if (inv == null)
            {
                inv = Undo.AddComponent<KartItemInventory>(playerTransform.gameObject);
            }
            inv.SetItemPool(pool);
            EditorUtility.SetDirty(inv);
            return inv;
        }

        private static void EnsureFolders()
        {
            EnsureFolderPath(RootDir);
            EnsureFolderPath(RootDir + "/Runtime");
            EnsureFolderPath(RootDir + "/Editor");
            EnsureFolderPath(ModelsDir);
            EnsureFolderPath(IconsDir);
            EnsureFolderPath(PrefabsDir);
            EnsureFolderPath(RootDir + "/Resources");
            EnsureFolderPath(RootDir + "/Resources/ItemBox");
            EnsureFolderPath(ResourcesItemsDir);
        }

        private static void EnsureFolderPath(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolderPath(parent);
            }
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(leaf))
            {
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }
    }
}
