using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Snowrail.TrainVisuals.EditorTools
{
    /// <summary>Finished train art lives separately from the regeneratable blockout prefabs.</summary>
    public static class TrainArtUpgrade
    {
        public const string ScenePath = "Assets/Scenes/TrainBlockout.unity";
        public const string LocomotivePrefab = "Assets/Prefabs/train/Finished/Train_LocomotiveV2.prefab";
        private const string MeshDir = "Assets/Art/Meshes/TrainDetail";
        private const string MatDir = "Assets/Materials/TrainArt";
        private const string LowName = "SnowrailLocomotiveBodyV2";
        private const string HighName = "SnowrailLocomotiveBodyV2_High";
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        private static Mesh _rim, _center, _roof;

        [MenuItem("Tools/Snowrail/Art/Prepare Finished Train Assets")]
        public static void PrepareAssets()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play mode before preparing train assets.");
            EnsureFolder(MeshDir);
            EnsureFolder(MatDir);
            EnsureFolder("Assets/Prefabs/train/Finished");
            Materials.Clear();
            Solid("Iron", new Color(0.085f, 0.10f, 0.115f), 0.65f, 0.28f);
            Solid("Tread", new Color(0.33f, 0.36f, 0.39f), 0.85f, 0.48f);
            Solid("CoachBlue", new Color(0.23f, 0.31f, 0.36f), 0.25f, 0.25f);
            Solid("Roof", new Color(0.16f, 0.21f, 0.25f), 0.40f, 0.30f);
            Solid("Ivory", new Color(0.70f, 0.68f, 0.58f), 0.10f, 0.24f);
            Solid("Brass", new Color(0.43f, 0.31f, 0.17f), 0.65f, 0.30f);
            Solid("Coal", new Color(0.035f, 0.04f, 0.045f), 0.0f, 0.14f);
            var glass = Solid("WarmGlass", new Color(0.58f, 0.40f, 0.18f), 0.2f, 0.45f);
            glass.EnableKeyword("_EMISSION");
            glass.SetColor("_EmissionColor", new Color(0.32f, 0.18f, 0.055f));
            Materials[LowName] = Textured(LowName);
            bool hasHigh = LoadModel(HighName) != null && File.Exists(Full("Assets/Textures/" + HighName + "_BaseColor.png"));
            if (hasHigh) Materials[HighName] = Textured(HighName);

            _rim = SaveMesh(Lathe(new[] {
                new Vector2(-0.10f, 0.355f), new Vector2(-0.10f, 0.465f),
                new Vector2(-0.08f, 0.48f), new Vector2(-0.06f, 0.48f),
                new Vector2(-0.045f, 0.455f), new Vector2(0.075f, 0.455f),
                new Vector2(0.10f, 0.435f), new Vector2(0.10f, 0.355f)
            }, 96), "RailWheelRim");
            var hub = Lathe(new[] {
                new Vector2(-0.13f, 0.05f), new Vector2(-0.13f, 0.10f),
                new Vector2(-0.10f, 0.14f), new Vector2(0.10f, 0.14f),
                new Vector2(0.13f, 0.10f), new Vector2(0.13f, 0.05f)
            }, 96);
            var spokes = Spokes();
            var center = new Mesh();
            center.CombineMeshes(new[] { new CombineInstance { mesh = hub }, new CombineInstance { mesh = spokes } }, true, false);
            _center = SaveMesh(center, "RailWheelCenter");
            Object.DestroyImmediate(hub);
            Object.DestroyImmediate(spokes);
            _roof = SaveMesh(CoachRoof(), "CoachBarrelRoof");

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject("Train_LocomotiveV2");
                SceneManager.MoveGameObjectToScene(root, preview);
                var low = FitBody(root.transform, LowName, "Body_LOD1", Materials[LowName]);
                if (hasHigh)
                {
                    var high = FitBody(root.transform, HighName, "Body_LOD0", Materials[HighName]);
                    var lod = root.AddComponent<LODGroup>();
                    lod.SetLODs(new[] { new LOD(0.45f, high.GetComponentsInChildren<Renderer>()), new LOD(0.025f, low.GetComponentsInChildren<Renderer>()) });
                    lod.RecalculateBounds();
                }
                Box("Chassis", root.transform, new Vector3(0, 0.98f, 0), new Vector3(2.15f, 0.18f, 7.1f), Materials["Iron"]);
                AddWheels(root.transform, 8f);
                AddCouplings(root.transform, Materials["Iron"], Materials["Tread"]);
                var lamp = new GameObject("Headlight").AddComponent<Light>();
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.localPosition = new Vector3(0, 2.1f, 3.85f);
                lamp.type = LightType.Spot;
                lamp.range = 14f;
                lamp.spotAngle = 48f;
                lamp.intensity = 2.3f;
                lamp.color = new Color(1f, 0.78f, 0.42f);
                lamp.shadows = LightShadows.None;
                var bounds = BoundsIn(root.transform);
                var collider = root.AddComponent<BoxCollider>();
                collider.center = bounds.center;
                collider.size = bounds.size;
                if (PrefabUtility.SaveAsPrefabAsset(root, LocomotivePrefab) == null) throw new InvalidOperationException("Could not save finished locomotive prefab.");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            AssetDatabase.SaveAssets();
            Debug.Log("[TrainArtUpgrade] Finished locomotive, round wheels, carriage roof, and materials prepared.");
        }

        [MenuItem("Tools/Snowrail/Art/Upgrade Open Train Scene")]
        public static void UpgradeOpenTrain()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play mode before editing train art.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new InvalidOperationException("Open " + ScenePath + " first.");
            var train = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TrainFollower>()).Single();
            PrepareAssets();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LocomotivePrefab);
            var serialized = new SerializedObject(train);
            var cars = serialized.FindProperty("_cars");
            for (int i = 0; i < cars.arraySize; i++)
            {
                var entry = cars.GetArrayElementAtIndex(i);
                var old = entry.FindPropertyRelative("transform").objectReferenceValue as Transform;
                if (old == null) throw new InvalidOperationException("A train car reference is missing.");
                string id = entry.FindPropertyRelative("carriageId").stringValue;
                float length = entry.FindPropertyRelative("length").floatValue;
                if ((id == "locomotive" && length > 6f) || id == "reverse-locomotive")
                {
                    if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(old.gameObject) != LocomotivePrefab)
                    {
                        var replacement = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.parent);
                        replacement.name = id == "reverse-locomotive" ? "RearLocomotive_Meshy" : "FrontLocomotive_Meshy";
                        replacement.transform.SetPositionAndRotation(old.position, old.rotation);
                        Undo.RegisterCreatedObjectUndo(replacement, "Replace locomotive art");
                        entry.FindPropertyRelative("transform").objectReferenceValue = replacement.transform;
                        Undo.DestroyObjectImmediate(old.gameObject);
                    }
                }
                else
                {
                    Undo.RecordObject(old.gameObject, "Detail train carriage");
                    foreach (var t in old.GetComponentsInChildren<Transform>())
                        if (t.name == "Wheel" || (t.name == "Block" && t.parent != null && t.parent.name.StartsWith("Bogie_")))
                            foreach (var r in t.GetComponents<Renderer>()) { Undo.RecordObject(r, "Replace bogie blockout"); r.enabled = false; }
                    AddWheels(old, length);
                    DetailCarriage(old, id);
                }
            }
            serialized.ApplyModifiedProperties();
            var camera = Camera.main;
            if (camera != null)
            {
                Undo.RecordObject(camera, "Frame finished train");
                camera.fieldOfView = 42f;
                var follow = camera.GetComponent<TrainOverviewCamera>();
                if (follow == null) follow = Undo.AddComponent<TrainOverviewCamera>(camera.gameObject);
                follow.Configure(train);
                var offset = new Vector3(22f, 19f, -28f);
                camera.transform.SetPositionAndRotation(train.Center + Vector3.up * 1.7f + offset, Quaternion.LookRotation(-offset));
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Saving the upgraded train scene failed.");
            Debug.Log("[TrainArtUpgrade] Saved train scene with Meshy locomotives, rolling round wheels, and detailed coaches.");
        }

        public static void AddCouplings(Transform root, Material iron, Material tread)
        {
            foreach (float sign in new[] { -1f, 1f })
            {
                Box("BufferBeam", root, new Vector3(0, 1.0f, sign * 3.55f), new Vector3(2.05f, 0.28f, 0.22f), iron);
                Box("Coupler", root, new Vector3(0, 0.95f, sign * 3.98f), new Vector3(0.22f, 0.18f, 0.94f), iron);
                foreach (float x in new[] { -0.8f, 0.8f })
                {
                    Cylinder("BufferShaft", root, new Vector3(x, 1.08f, sign * 3.80f), new Vector3(0.16f, 0.25f, 0.16f), iron);
                    Cylinder("BufferFace", root, new Vector3(x, 1.08f, sign * 4.06f), new Vector3(0.34f, 0.045f, 0.34f), tread);
                }
            }
        }

        private static GameObject Cylinder(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localEulerAngles = new Vector3(90f, 0, 0);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void AddWheels(Transform car, float length)
        {
            var previous = car.Find("RoundWheelAssembly");
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
            var assembly = new GameObject("RoundWheelAssembly").transform;
            assembly.SetParent(car, false);
            var pivots = new List<Transform>();
            float bogie = Mathf.Max(1.15f, length * 0.5f - 1.7f);
            foreach (float z in new[] { -bogie, bogie })
            {
                Box("BogieBolster", assembly, new Vector3(0, 0.83f, z), new Vector3(1.45f, 0.17f, 0.5f), Materials["Iron"]);
                foreach (float x in new[] { -0.75f, 0.75f })
                {
                    Box("BogieSideFrame", assembly, new Vector3(x, 0.72f, z), new Vector3(0.12f, 0.16f, 1.75f), Materials["Iron"]);
                    for (int leaf = 0; leaf < 3; leaf++)
                        Box("LeafSpring", assembly, new Vector3(x, 0.84f + leaf * 0.035f, z), new Vector3(0.10f, 0.027f, 0.72f - leaf * 0.12f), Materials["Tread"]);
                }
            }
            foreach (float z in new[] { -bogie - 0.62f, -bogie + 0.62f, bogie - 0.62f, bogie + 0.62f })
            {
                Box("Axle", assembly, new Vector3(0, 0.455f, z), new Vector3(1.5f, 0.11f, 0.11f), Materials["Iron"]);
                foreach (float sign in new[] { -1f, 1f })
                {
                    var pivot = new GameObject("WheelPivot").transform;
                    pivot.SetParent(assembly, false);
                    pivot.localPosition = new Vector3(sign * 0.7175f, 0.455f, z);
                    var orientation = new GameObject("Wheel").transform;
                    orientation.SetParent(pivot, false);
                    if (sign < 0) orientation.localEulerAngles = new Vector3(0, 180, 0);
                    MeshObject("SteelRim", orientation, _rim, Materials["Tread"]);
                    MeshObject("SpokesAndHub", orientation, _center, Materials["Iron"]);
                    pivots.Add(pivot);
                }
            }
            var animation = car.GetComponent<TrainWheelVisuals>();
            if (animation == null) animation = car.gameObject.AddComponent<TrainWheelVisuals>();
            animation.Configure(pivots.ToArray(), 0.455f);
            EditorUtility.SetDirty(animation);
        }

        private static void DetailCarriage(Transform car, string id)
        {
            var previous = car.Find("CarriageArtDetails");
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
            var details = new GameObject("CarriageArtDetails").transform;
            details.SetParent(car, false);
            var body = car.Find("Body");
            if (body == null) return;
            if (id == "passenger-01" || id == "bunks")
            {
                foreach (var part in body.Cast<Transform>())
                {
                    var renderer = part.GetComponent<Renderer>();
                    if (renderer == null) continue;
                    Undo.RecordObject(renderer, "Detail coach finish");
                    if (part.name == "Roof" || part.name == "Roof_Snow") renderer.enabled = false;
                    if (part.name == "Walls") renderer.sharedMaterial = Materials["CoachBlue"];
                    if (part.name == "Window")
                    {
                        renderer.sharedMaterial = Materials["WarmGlass"];
                        var pos = part.localPosition + new Vector3(Mathf.Sign(part.localPosition.x) * 0.035f, 0, 0);
                        foreach (float y in new[] { -0.42f, 0.42f }) Box("WindowFrame", details, pos + Vector3.up * y, new Vector3(0.08f, 0.07f, 1.05f), Materials["Ivory"]);
                        foreach (float z in new[] { -0.49f, 0.49f }) Box("WindowFrame", details, pos + Vector3.forward * z, new Vector3(0.08f, 0.8f, 0.07f), Materials["Ivory"]);
                    }
                }
                var roof = MeshObject("SmoothRoof", details, _roof, Materials["Roof"]);
                roof.transform.localPosition = new Vector3(0, 3.43f, 0);
                foreach (float sign in new[] { -1f, 1f })
                {
                    Box("WindowBand", details, new Vector3(sign * 1.364f, 2.58f, 0), new Vector3(0.025f, 1.23f, 6.59f), Materials["Ivory"]);
                    Box("LowerTrim", details, new Vector3(sign * 1.388f, 1.85f, 0), new Vector3(0.035f, 0.045f, 6.6f), Materials["Brass"]);
                    Box("EndDoor", details, new Vector3(0, 2.15f, sign * 3.312f), new Vector3(0.85f, 1.73f, 0.025f), Materials["Roof"]);
                    Box("DoorGlass", details, new Vector3(0, 2.58f, sign * 3.332f), new Vector3(0.5f, 0.55f, 0.02f), Materials["WarmGlass"]);
                }
            }
            else
            {
                foreach (Transform part in body)
                {
                    var renderer = part.GetComponent<Renderer>();
                    if (renderer == null) continue;
                    Undo.RecordObject(renderer, "Detail tender finish");
                    if (part.name == "Bunker") renderer.sharedMaterial = Materials["CoachBlue"];
                    if (part.name == "Bunker_Rim") renderer.sharedMaterial = Materials["Iron"];
                    if (part.name == "Coal") renderer.enabled = false;
                }
                var random = new System.Random(47);
                for (int i = 0; i < 30; i++)
                {
                    float x = (float)random.NextDouble() * 1.9f - 0.95f;
                    float z = (float)random.NextDouble() * 3.2f - 1.6f;
                    var coal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    coal.name = "CoalChunk";
                    coal.transform.SetParent(details, false);
                    coal.transform.localPosition = new Vector3(x, 2.95f + 0.2f * (1f - Mathf.Abs(x)), z);
                    coal.transform.localScale = new Vector3(0.55f, 0.32f, 0.62f);
                    coal.transform.localEulerAngles = new Vector3(0, (float)random.NextDouble() * 180f, 15f);
                    coal.GetComponent<Renderer>().sharedMaterial = Materials["Coal"];
                    Object.DestroyImmediate(coal.GetComponent<Collider>());
                }
            }
        }

        private static GameObject FitBody(Transform parent, string modelName, string objectName, Material material)
        {
            var source = LoadModel(modelName);
            if (source == null) throw new InvalidOperationException("Missing train model: " + modelName);
            var anchor = new GameObject(objectName);
            anchor.transform.SetParent(parent, false);
            var orientation = new GameObject("Orientation").transform;
            orientation.SetParent(anchor.transform, false);
            orientation.localEulerAngles = new Vector3(0, -90, 0);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(source, orientation);
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>()) renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            foreach (var collider in visual.GetComponentsInChildren<Collider>()) collider.enabled = false;
            var bounds = BoundsIn(anchor.transform);
            orientation.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            anchor.transform.localScale = new Vector3(2.65f / bounds.size.x, 3.2f / bounds.size.y, 8.25f / bounds.size.z);
            anchor.transform.localPosition = Vector3.up * 0.55f;
            return anchor;
        }

        private static Material Textured(string name)
        {
            var material = Solid(name, Color.white, 1f, 0.75f);
            string prefix = "Assets/Textures/" + name;
            ImportTexture(prefix + "_BaseColor.png", true, false);
            ImportTexture(prefix + "_Normal.png", false, true);
            string packed = prefix + "_MetallicSmoothness.png";
            PackMetallicSmoothness(prefix + "_Metallic.png", prefix + "_Roughness.png", packed);
            ImportTexture(packed, false, false);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_BaseColor.png"));
            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_BaseColor.png"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_Normal.png"));
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(packed));
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void PackMetallicSmoothness(string metalPath, string roughPath, string output)
        {
            if (!File.Exists(Full(metalPath)) || !File.Exists(Full(roughPath))) throw new InvalidOperationException("Missing PBR maps for " + output);
            var metal = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            var rough = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Texture2D packed = null;
            try
            {
                ImageConversion.LoadImage(metal, File.ReadAllBytes(Full(metalPath)));
                ImageConversion.LoadImage(rough, File.ReadAllBytes(Full(roughPath)));
                var m = metal.GetPixels32(); var r = rough.GetPixels32();
                var pixels = new Color32[m.Length];
                for (int y = 0; y < metal.height; y++) for (int x = 0; x < metal.width; x++)
                {
                    int index = y * metal.width + x;
                    int other = (y * rough.height / metal.height) * rough.width + x * rough.width / metal.width;
                    pixels[index] = new Color32(m[index].r, 0, 0, (byte)(255 - r[other].r));
                }
                packed = new Texture2D(metal.width, metal.height, TextureFormat.RGBA32, false, true);
                packed.SetPixels32(pixels); packed.Apply();
                File.WriteAllBytes(Full(output), ImageConversion.EncodeToPNG(packed));
                AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                Object.DestroyImmediate(metal); Object.DestroyImmediate(rough);
                if (packed != null) Object.DestroyImmediate(packed);
            }
        }

        private static void ImportTexture(string path, bool srgb, bool normal)
        {
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing texture: " + path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = true;
            importer.isReadable = false;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }

        private static Material Solid(string name, Color color, float metallic, float smoothness)
        {
            string path = MatDir + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            Materials[name] = material;
            return material;
        }

        private static Mesh Lathe(Vector2[] profile, int segments)
        {
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            for (int ring = 0; ring < profile.Length; ring++)
            {
                Vector2 tangent = (profile[(ring + 1) % profile.Length] - profile[(ring + profile.Length - 1) % profile.Length]).normalized;
                for (int side = 0; side <= segments; side++)
                {
                    float angle = side * Mathf.PI * 2f / segments;
                    float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                    vertices.Add(new Vector3(profile[ring].x, profile[ring].y * c, profile[ring].y * s));
                    normals.Add(new Vector3(-tangent.y, tangent.x * c, tangent.x * s).normalized);
                    uv.Add(new Vector2((float)side / segments, (float)ring / profile.Length));
                    if (side == segments) continue;
                    int a = ring * (segments + 1) + side, b = a + 1;
                    int next = ((ring + 1) % profile.Length) * (segments + 1) + side;
                    triangles.AddRange(new[] { a, b, next, b, next + 1, next });
                }
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Spokes()
        {
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int spoke = 0; spoke < 8; spoke++)
            {
                var rotation = Quaternion.AngleAxis(spoke * 45f, Vector3.right);
                Vector3[] corners = {
                    new Vector3(-0.04f, 0.11f, -0.045f), new Vector3(0.04f, 0.11f, -0.045f),
                    new Vector3(0.04f, 0.37f, -0.032f), new Vector3(-0.04f, 0.37f, -0.032f),
                    new Vector3(-0.04f, 0.11f, 0.045f), new Vector3(0.04f, 0.11f, 0.045f),
                    new Vector3(0.04f, 0.37f, 0.032f), new Vector3(-0.04f, 0.37f, 0.032f)
                };
                int[][] faces = { new[] {0,3,2,1}, new[] {4,5,6,7}, new[] {0,1,5,4}, new[] {3,7,6,2}, new[] {0,4,7,3}, new[] {1,2,6,5} };
                foreach (var face in faces)
                {
                    int n = vertices.Count;
                    foreach (int index in face) vertices.Add(rotation * corners[index]);
                    triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                }
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CoachRoof()
        {
            const int segments = 48;
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * i / segments;
                vertices.Add(new Vector3(Mathf.Cos(a) * 1.45f, Mathf.Sin(a) * 0.55f, -3.4f));
                vertices.Add(new Vector3(Mathf.Cos(a) * 1.45f, Mathf.Sin(a) * 0.55f, 3.4f));
                if (i < segments) { int n = i * 2; triangles.AddRange(new[] { n, n + 2, n + 1, n + 2, n + 3, n + 1 }); }
            }
            foreach (float sign in new[] { -1f, 1f })
            for (int i = 0; i < segments; i++)
            {
                float a = Mathf.PI * i / segments, b = Mathf.PI * (i + 1) / segments;
                int n = vertices.Count;
                vertices.Add(new Vector3(0, 0, sign * 3.4f));
                vertices.Add(new Vector3(Mathf.Cos(a) * 1.45f, Mathf.Sin(a) * 0.55f, sign * 3.4f));
                vertices.Add(new Vector3(Mathf.Cos(b) * 1.45f, Mathf.Sin(b) * 0.55f, sign * 3.4f));
                if (sign > 0) triangles.AddRange(new[] { n, n + 1, n + 2 });
                else triangles.AddRange(new[] { n, n + 2, n + 1 });
            }
            var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = MeshDir + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); return existing;
        }

        private static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false); go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localScale = scale; go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>()); return go;
        }

        private static Bounds BoundsIn(Transform space)
        {
            var renderers = space.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) throw new InvalidOperationException("No renderers in " + space.name);
            var bounds = new Bounds(space.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (var renderer in renderers) for (int i = 0; i < 8; i++)
                bounds.Encapsulate(space.InverseTransformPoint(renderer.bounds.center + Vector3.Scale(renderer.bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return bounds;
        }

        private static GameObject LoadModel(string name) => AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Meshes/" + name + ".fbx");
        private static string Full(string assetPath) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int split = path.LastIndexOf('/'); EnsureFolder(path.Substring(0, split)); AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }
    }
}
