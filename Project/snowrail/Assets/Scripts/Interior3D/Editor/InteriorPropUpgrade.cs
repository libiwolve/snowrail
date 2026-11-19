using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Snowrail.Interior3D.EditorTools
{
    /// <summary>Adds finished props without rebuilding the carriage layout or its interactions.</summary>
    public static class InteriorPropUpgrade
    {
        public const string ScenePath = "Assets/Scenes/Interior3D.unity";
        public const string CratePrefabPath = "Assets/Prefabs/Interior3D/TrainStorageCrate.prefab";
        private const string MeshFolder = "Assets/Art/Meshes/";
        private const string ArtGroup = "InteriorPropArt";

        [MenuItem("Tools/Snowrail/Art/Prepare Storage Crate Prefab")]
        public static void PrepareCratePrefab()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play mode before preparing prop assets.");
            var model = RequireModel("TrainStorageCrate");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TrainStorageCrate.mat");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/TrainStorageCrate_BaseColor.png");
            if (material == null || texture == null) throw new InvalidOperationException("The crate material or base-color texture is missing.");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("The project URP/Lit shader is unavailable.");
            material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.15f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            EnsureFolder("Assets/Prefabs/Interior3D");

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("TrainStorageCrate");
                SceneManager.MoveGameObjectToScene(root, preview);
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                visual.name = "Visual";
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                var bounds = BoundsIn(root.transform);
                float scale = 0.45f / bounds.size.y;
                visual.transform.localScale *= scale;
                bounds = BoundsIn(root.transform);
                visual.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                bounds = BoundsIn(root.transform);
                var box = root.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
                if (PrefabUtility.SaveAsPrefabAsset(root, CratePrefabPath) == null)
                    throw new InvalidOperationException("Saving the storage crate prefab failed.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.SaveAssets();
            Debug.Log("[InteriorPropUpgrade] Storage crate prefab prepared, 45 cm tall with a box collider.");
        }

        [MenuItem("Tools/Snowrail/Art/Upgrade Open 3D Interior Props")]
        public static void UpgradeOpenInterior()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play mode before editing the interior.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new InvalidOperationException("Open " + ScenePath + " before applying the prop upgrade.");
            var carriages = scene.GetRootGameObjects().SingleOrDefault(g => g.name == "Carriages");
            if (carriages == null) throw new InvalidOperationException("The scene's Carriages root is missing.");
            var passenger = carriages.transform.Find("Carriage_passenger-01");
            var bunks = carriages.transform.Find("Carriage_bunks");
            if (passenger == null || bunks == null) throw new InvalidOperationException("Expected passenger and bunk carriages were not found.");
            var storage = passenger.Find("Storage");
            if (storage == null || storage.GetComponent<Interactable3D>() == null)
                throw new InvalidOperationException("The existing storage interaction is missing.");
            PrepareCratePrefab();
            var crate = AssetDatabase.LoadAssetAtPath<GameObject>(CratePrefabPath);

            Undo.RecordObject(storage, "Place storage crate");
            storage.localScale = Vector3.one;
            storage.localPosition = new Vector3(-1.15f, 0f, -4.5f);
            foreach (var renderer in storage.GetComponents<Renderer>())
            {
                Undo.RecordObject(renderer, "Replace storage blockout");
                renderer.enabled = false;
            }
            foreach (var collider in storage.GetComponents<Collider>())
            {
                Undo.RecordObject(collider, "Replace storage collider");
                collider.enabled = false;
            }
            var previous = storage.Find("MeshyStorageCrate");
            if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);
            var placedCrate = (GameObject)PrefabUtility.InstantiatePrefab(crate, storage);
            placedCrate.name = "MeshyStorageCrate";
            placedCrate.transform.localPosition = Vector3.zero;
            placedCrate.transform.localRotation = Quaternion.identity;
            Undo.RegisterCreatedObjectUndo(placedCrate, "Place storage crate");
            var interaction = storage.GetComponent<Interactable3D>();
            Undo.RecordObject(interaction, "Name storage crate interaction");
            interaction.Label = "Storage crate";
            interaction.Verb = "Open";

            foreach (Transform carriage in carriages.transform)
            {
                var old = carriage.Find(ArtGroup);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
                var art = new GameObject(ArtGroup).transform;
                art.SetParent(carriage, false);
                Undo.RegisterCreatedObjectUndo(art.gameObject, "Furnish carriage");
                var lamp = FitModel("DoorLantern", art, "CarriageLantern", new Vector3(1.42f, 1.25f, 0),
                    new Vector3(0.2f, 0.42f, 0.22f), new Vector3(0, -90, 0));
                var light = new GameObject("WarmCabinLight").AddComponent<Light>();
                light.transform.SetParent(art, false);
                light.transform.localPosition = new Vector3(0, 1.65f, 0);
                light.type = LightType.Point;
                light.color = new Color(1f, 0.76f, 0.48f);
                light.intensity = 0.7f;
                light.range = 6f;
                light.shadows = LightShadows.None;
            }

            var passengerArt = passenger.Find(ArtGroup);
            FitModel("StorageCabinet", passengerArt, "SupplyCabinet", new Vector3(-1.3f, 0, -2.5f),
                new Vector3(0.5f, 1.25f, 0.9f), new Vector3(0, 90, 0));
            FitModel("Books", passengerArt, "SupplyBooks", new Vector3(-1.3f, 1.25f, -2.5f),
                new Vector3(0.22f, 0.22f, 0.4f), Vector3.zero);

            foreach (var bench in passenger.Cast<Transform>().Where(t => t.name == "Bench").ToArray())
                ReplaceBlockout(bench, "Sofa", new Vector3(0.85f, 0.85f, 1.25f),
                    new Vector3(0, bench.localPosition.x < 0 ? 90 : -90, 0), 0.25f);
            var stove = bunks.Find("Stove");
            if (stove != null)
            {
                ReplaceBlockout(stove, "Stove", new Vector3(0.72f, 0.9f, 0.72f), new Vector3(0, -90, 0), 0.45f);
                FitModel("Kettle", bunks.Find(ArtGroup), "StoveKettle", new Vector3(1.1f, 0.9f, 5.2f),
                    new Vector3(0.25f, 0.25f, 0.25f), Vector3.zero);
            }
            var spare = (GameObject)PrefabUtility.InstantiatePrefab(crate, bunks.Find(ArtGroup));
            spare.name = "SpareSupplyCrate";
            spare.transform.localPosition = new Vector3(-1.13f, 0, 5.1f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Saving the upgraded interior failed.");
            Selection.activeGameObject = placedCrate;
            Debug.Log("[InteriorPropUpgrade] Saved the furnished interior. Storage, stove, doors, and carriage scripts are preserved.");
        }

        private static void ReplaceBlockout(Transform root, string model, Vector3 size, Vector3 angles, float bottomOffset)
        {
            Undo.RecordObject(root, "Replace blockout prop");
            root.localScale = Vector3.one;
            foreach (var renderer in root.GetComponents<Renderer>())
            {
                Undo.RecordObject(renderer, "Replace blockout renderer");
                renderer.enabled = false;
            }
            var box = root.GetComponent<BoxCollider>();
            if (box != null)
            {
                Undo.RecordObject(box, "Fit prop collision");
                box.center = new Vector3(0, size.y * 0.5f - bottomOffset, 0);
                box.size = size;
            }
            var old = root.Find("FinishedVisual");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            FitModel(model, root, "FinishedVisual", Vector3.down * bottomOffset, size, angles);
        }

        private static GameObject FitModel(string modelName, Transform parent, string name, Vector3 bottom, Vector3 size, Vector3 angles)
        {
            var anchor = new GameObject(name);
            anchor.transform.SetParent(parent, false);
            var oriented = new GameObject("Orientation").transform;
            oriented.SetParent(anchor.transform, false);
            oriented.localEulerAngles = angles;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(RequireModel(modelName), oriented);
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var bounds = BoundsIn(anchor.transform);
            if (bounds.size.x < 0.0001f || bounds.size.y < 0.0001f || bounds.size.z < 0.0001f)
                throw new InvalidOperationException(modelName + " has invalid bounds.");
            oriented.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            anchor.transform.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            anchor.transform.localPosition = bottom;
            return anchor;
        }

        private static GameObject RequireModel(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MeshFolder + name + ".fbx");
            if (model == null) throw new InvalidOperationException("Missing model: " + name);
            return model;
        }

        private static Bounds BoundsIn(Transform space)
        {
            var renderers = space.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException(space.name + " has no renderers.");
            var bounds = new Bounds(space.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (var renderer in renderers)
            {
                var b = renderer.bounds;
                for (int i = 0; i < 8; i++)
                    bounds.Encapsulate(space.InverseTransformPoint(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            }
            return bounds;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }
    }
}
