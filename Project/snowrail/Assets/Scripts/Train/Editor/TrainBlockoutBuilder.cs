// =============================================================================
//  TrainBlockoutBuilder.cs — Generate the grey-box train test scene (Editor-only tool)
//  Owner: Train/Editor.
//
//  Usage: Tools/Snowrail → Build Train Blockout.
//
//  ★ Destructive: rebuilds Assets/Scenes/TrainBlockout.unity and the prefabs in
//    Assets/Prefabs/Train from scratch every run. Prefab GUIDs are kept, so
//    references to them survive. Do final art in new prefabs, not these.
//
//  ★ Prefab layout:
//      Train_Chassis     shared frame, bogies, couplers and buffers (6 m)
//      Train_Locomotive  ┐
//      Train_Tender      ├ variants of Train_Chassis with a "Body" child on top
//      Train_SupplyWagon ┘ (the variant re-lengthens the chassis)
//
//  ★ Scale: 1 unit = 1 m, cars face +Z, pivot at the car centre on the rail top.
//  ★ Camera: perspective, 55° down, per the art bible's main-scene camera.
//  ★ Track sleepers/rails are baked; after editing the spline, run
//    Tools/Snowrail → Rebake Train Track to refresh them.
// =============================================================================
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

namespace Snowrail.Train.EditorTools
{
    public static class TrainBlockoutBuilder
    {
        private const string ScenePath = "Assets/Scenes/TrainBlockout.unity";
        private const string PrefabDir = "Assets/Prefabs/Train";
        private const string MaterialDir = "Assets/Prefabs/Train/Materials";

        private const float ChassisLength = 6f;
        private const float Gauge = 1.435f;
        private const float SleeperStep = 0.9f;

        private static readonly Dictionary<string, Material> Mats = new();

        [MenuItem("Tools/Snowrail/Build Train Blockout")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Rebuild Train Blockout?",
                    $"This overwrites {ScenePath} and the prefabs in {PrefabDir}.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(PrefabDir);
            EnsureFolder(MaterialDir);
            Mats.Clear();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var chassis = SavePrefab(BuildChassis(), "Train_Chassis");
            var loco = SaveVariant(chassis, "Train_Locomotive", 8f, BuildLocomotiveBody);
            var tender = SaveVariant(chassis, "Train_Tender", 5f, BuildTenderBody);
            var supply = SaveVariant(chassis, "Train_SupplyWagon", ChassisLength, BuildSupplyBody);

            BuildEnvironment();
            var track = BuildTrack();
            BuildTrain(track, (loco, 8f), (tender, 5f), (supply, ChassisLength), (supply, ChassisLength));

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Train] Blockout built: {ScenePath}. Press Play to run the train.");
        }

        [MenuItem("Tools/Snowrail/Rebake Train Track")]
        public static void RebakeTrack()
        {
            var track = Object.FindObjectOfType<SplineContainer>();
            if (track == null)
            {
                EditorUtility.DisplayDialog("Track Not Found", $"Open {ScenePath} first.", "OK");
                return;
            }
            BakeSleepersAndRails(track);
            EditorSceneManager.MarkSceneDirty(track.gameObject.scene);
        }

        // ---------------------------------------------------------------- chassis

        private static GameObject BuildChassis()
        {
            var root = new GameObject("Train_Chassis");
            Part("Frame", root.transform, new Vector3(0, 1.1f, 0), new Vector3(2.6f, 0.3f, 1f), "Dark");

            foreach (var name in new[] { "Bogie_Front", "Bogie_Back" })
            {
                var bogie = new GameObject(name).transform;
                bogie.SetParent(root.transform, false);
                Part("Block", bogie, new Vector3(0, 0.75f, 0), new Vector3(2.0f, 0.35f, 2.0f), "Dark");
                foreach (var x in new[] { -0.72f, 0.72f })
                foreach (var z in new[] { -0.6f, 0.6f })
                    Part("Wheel", bogie, new Vector3(x, 0.45f, z), new Vector3(0.9f, 0.06f, 0.9f), "Rust",
                        PrimitiveType.Cylinder, new Vector3(0, 0, 90));
            }

            foreach (var name in new[] { "End_Front", "End_Back" })
            {
                var end = new GameObject(name).transform;
                end.SetParent(root.transform, false);
                Part("Coupler", end, new Vector3(0, 1.0f, 0.2f), new Vector3(0.3f, 0.25f, 0.4f), "Dark");
                foreach (var x in new[] { -0.8f, 0.8f })
                    Part("Buffer", end, new Vector3(x, 1.1f, 0.12f), new Vector3(0.35f, 0.12f, 0.35f), "Metal",
                        PrimitiveType.Cylinder, new Vector3(90, 0, 0));
            }

            LayoutChassis(root.transform, ChassisLength);
            return root;
        }

        // Re-lengthens the chassis; variants call this so the stretch is stored as a prefab override.
        private static void LayoutChassis(Transform root, float length)
        {
            var frame = root.Find("Frame");
            frame.localScale = new Vector3(frame.localScale.x, frame.localScale.y, length);
            float bogieZ = length * 0.5f - 1.3f;
            root.Find("Bogie_Front").localPosition = new Vector3(0, 0, bogieZ);
            root.Find("Bogie_Back").localPosition = new Vector3(0, 0, -bogieZ);
            root.Find("End_Front").localPosition = new Vector3(0, 0, length * 0.5f);
            var back = root.Find("End_Back");
            back.localPosition = new Vector3(0, 0, -length * 0.5f);
            back.localEulerAngles = new Vector3(0, 180, 0);
        }

        // ----------------------------------------------------------------- bodies

        private static void BuildLocomotiveBody(Transform body)
        {
            Part("Boiler", body, new Vector3(0, 2.15f, 0.9f), new Vector3(1.8f, 2.5f, 1.8f), "Metal",
                PrimitiveType.Cylinder, new Vector3(90, 0, 0));
            Part("Boiler_Snow", body, new Vector3(0, 3.07f, 0.9f), new Vector3(0.9f, 0.06f, 4.6f), "Snow");
            Part("Smokestack", body, new Vector3(0, 3.4f, 2.7f), new Vector3(0.7f, 0.6f, 0.7f), "Dark",
                PrimitiveType.Cylinder);
            Part("Smokestack_Cap", body, new Vector3(0, 4.05f, 2.7f), new Vector3(1.0f, 0.08f, 1.0f), "Snow",
                PrimitiveType.Cylinder);
            Part("Dome", body, new Vector3(0, 3.2f, 0.6f), new Vector3(0.7f, 0.3f, 0.7f), "Brass",
                PrimitiveType.Cylinder);
            Part("Headlamp", body, new Vector3(0, 3.1f, 3.5f), new Vector3(0.45f, 0.45f, 0.45f), "Lamp");
            Part("Cab", body, new Vector3(0, 2.4f, -2.8f), new Vector3(2.6f, 2.3f, 2.2f), "Rust");
            Part("Cab_Roof", body, new Vector3(0, 3.65f, -2.8f), new Vector3(2.9f, 0.2f, 2.6f), "Dark");
            Part("Cab_Roof_Snow", body, new Vector3(0, 3.79f, -2.8f), new Vector3(2.6f, 0.08f, 2.2f), "Snow");
            Part("Cowcatcher", body, new Vector3(0, 0.55f, 4.4f), new Vector3(2.4f, 0.15f, 1.2f), "Rust",
                PrimitiveType.Cube, new Vector3(30, 0, 0));
        }

        private static void BuildTenderBody(Transform body)
        {
            Part("Bunker", body, new Vector3(0, 2.0f, 0), new Vector3(2.6f, 1.5f, 4.6f), "Metal");
            Part("Bunker_Rim", body, new Vector3(0, 2.8f, 0), new Vector3(2.7f, 0.12f, 4.7f), "Rust");
            Part("Coal", body, new Vector3(0, 2.9f, 0.5f), new Vector3(2.2f, 0.35f, 3.2f), "Coal");
            Part("Snow", body, new Vector3(0, 2.88f, -1.7f), new Vector3(2.4f, 0.08f, 0.9f), "Snow");
        }

        private static void BuildSupplyBody(Transform body)
        {
            foreach (var x in new[] { -1.22f, 1.22f })
                Part("Side", body, new Vector3(x, 1.65f, 0), new Vector3(0.15f, 0.8f, 5.8f), "Wood");
            foreach (var z in new[] { -2.85f, 2.85f })
                Part("End", body, new Vector3(0, 1.65f, z), new Vector3(2.6f, 0.8f, 0.15f), "Wood");

            Part("Tarp", body, new Vector3(0, 1.9f, -0.3f), new Vector3(2.3f, 2.1f, 1.7f), "Tarp",
                PrimitiveType.Cylinder, new Vector3(90, 0, 0));
            Part("Tarp_Snow", body, new Vector3(0, 2.76f, -0.3f), new Vector3(1.4f, 0.08f, 3.8f), "Snow");
            foreach (var z in new[] { -1.6f, -0.3f, 1.0f })
                Part("Rope", body, new Vector3(0, 2.8f, z), new Vector3(1.9f, 0.06f, 0.1f), "Rope");

            Part("Crate_A", body, new Vector3(-0.5f, 1.7f, 2.2f), new Vector3(1.0f, 0.9f, 0.9f), "WoodLight");
            Part("Crate_B", body, new Vector3(0.55f, 1.6f, 2.25f), new Vector3(0.8f, 0.7f, 0.8f), "WoodLight");
            Part("Lantern_Post", body, new Vector3(-1.2f, 2.3f, 2.85f), new Vector3(0.12f, 1.4f, 0.12f), "Wood");
            Part("Lantern", body, new Vector3(-1.2f, 2.9f, 3.0f), new Vector3(0.25f, 0.3f, 0.25f), "Lamp");
        }

        // ------------------------------------------------------------------ scene

        private static void BuildEnvironment()
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.transform.eulerAngles = new Vector3(50, -30, 0);

            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 30f;
            cam.farClipPlane = 300f;
            cam.transform.eulerAngles = new Vector3(55, 0, 0);
            cam.transform.position = -cam.transform.forward * 75f;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.6f);

            var ground = Part("Ground", null, new Vector3(0, -0.25f, 0), new Vector3(15, 1, 15), "Ground",
                PrimitiveType.Plane);
            ground.isStatic = true;
        }

        private static SplineContainer BuildTrack()
        {
            var track = new GameObject("Track").AddComponent<SplineContainer>();
            var spline = track.Spline;
            const int knots = 10;
            for (int i = 0; i < knots; i++)
            {
                float a = i * Mathf.PI * 2f / knots;
                float wobble = 1f + 0.12f * Mathf.Sin(a * 3f); // a lumpy loop so the train shows several curves
                spline.Add(new BezierKnot(new float3(Mathf.Cos(a) * 24f * wobble, 0, Mathf.Sin(a) * 13f * wobble)),
                    TangentMode.AutoSmooth);
            }
            spline.Closed = true;

            BakeSleepersAndRails(track);
            return track;
        }

        private static void BakeSleepersAndRails(SplineContainer track)
        {
            var old = track.transform.Find("Baked");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var baked = new GameObject("Baked").transform;
            baked.SetParent(track.transform, false);

            float length = track.CalculateLength();
            int steps = Mathf.Max(3, Mathf.RoundToInt(length / SleeperStep));
            var left = new Vector3[steps];
            var right = new Vector3[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = (float)i / steps;
                Vector3 pos = track.EvaluatePosition(t);
                Vector3 fwd = ((Vector3)track.EvaluateTangent(t)).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, fwd) * (Gauge * 0.5f);
                left[i] = pos - side;
                right[i] = pos + side;
                var sleeper = Part("Sleeper", baked, pos + Vector3.down * 0.16f, new Vector3(2.6f, 0.12f, 0.25f), "Wood");
                sleeper.transform.rotation = Quaternion.LookRotation(fwd);
            }

            // Rails are short straight segments between sample points.
            foreach (var rail in new[] { left, right })
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = rail[i], b = rail[(i + 1) % steps];
                var seg = Part("Rail", baked, (a + b) * 0.5f + Vector3.down * 0.05f,
                    new Vector3(0.1f, 0.1f, Vector3.Distance(a, b) + 0.02f), "Metal");
                seg.transform.rotation = Quaternion.LookRotation(b - a);
            }

            foreach (Transform child in baked) child.gameObject.isStatic = true;
        }

        private static void BuildTrain(SplineContainer track, params (GameObject prefab, float length)[] cars)
        {
            var train = new GameObject("Train").AddComponent<TrainFollower>();
            var so = new SerializedObject(train);
            so.FindProperty("_track").objectReferenceValue = track;
            var list = so.FindProperty("_cars");
            list.arraySize = cars.Length;
            for (int i = 0; i < cars.Length; i++)
            {
                var car = (GameObject)PrefabUtility.InstantiatePrefab(cars[i].prefab);
                car.transform.SetParent(train.transform, false);
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("transform").objectReferenceValue = car.transform;
                element.FindPropertyRelative("length").floatValue = cars[i].length;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Selection.activeGameObject = train.gameObject;
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject SavePrefab(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // Saving a prefab instance as a new asset makes it a variant of the source.
        private static GameObject SaveVariant(GameObject chassis, string name, float length, System.Action<Transform> buildBody)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(chassis);
            go.name = name;
            LayoutChassis(go.transform, length);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            buildBody(body);
            return SavePrefab(go, name);
        }

        private static GameObject Part(string name, Transform parent, Vector3 pos, Vector3 scale, string mat,
            PrimitiveType type = PrimitiveType.Cube, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>()); // blockout is visual only
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(mat);
            return go;
        }

        private static Material GetMaterial(string name)
        {
            if (Mats.TryGetValue(name, out var cached)) return cached;

            string path = $"{MaterialDir}/Blockout_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            Color c = name switch
            {
                "Metal" => new Color(0.42f, 0.44f, 0.48f),
                "Dark" => new Color(0.18f, 0.18f, 0.2f),
                "Rust" => new Color(0.55f, 0.25f, 0.15f),
                "Brass" => new Color(0.7f, 0.55f, 0.3f),
                "Wood" => new Color(0.4f, 0.31f, 0.24f),
                "WoodLight" => new Color(0.62f, 0.48f, 0.33f),
                "Tarp" => new Color(0.78f, 0.74f, 0.65f),
                "Rope" => new Color(0.55f, 0.45f, 0.3f),
                "Coal" => new Color(0.08f, 0.08f, 0.08f),
                "Snow" => new Color(0.93f, 0.95f, 0.98f),
                "Lamp" => new Color(1f, 0.75f, 0.3f),
                "Ground" => new Color(0.66f, 0.7f, 0.78f),
                _ => Color.magenta,
            };
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", 0f);
            if (name == "Lamp")
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c * 2f);
            }
            EditorUtility.SetDirty(mat);

            Mats[name] = mat;
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path[..slash]);
            AssetDatabase.CreateFolder(path[..slash], path[(slash + 1)..]);
        }
    }
}
