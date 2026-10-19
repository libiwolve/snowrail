// =============================================================================
//  TrainBlockoutBuilder.cs — Generate the grey-box train, its test scene and the 3D outside view (Editor-only tool)
//  Owner: Train/Editor.
//
//  Usage:
//    Tools/Snowrail → Build Train Blockout
//        Rebuilds Assets/Scenes/TrainBlockout.unity: the train on a looping track, overview camera.
//    Tools/Snowrail → Add 3D Outside View To Open Interior Scene
//        With Interior_Codex.unity open: replaces the 2D train strip with a live render of
//        the 3D train. Clicking a car calls Services.Interior.EnterCarriage(its ID).
//    Tools/Snowrail → Rebake Train Track
//        Refreshes sleepers/rails after you edit the track spline.
//
//  ★ Destructive: both build commands regenerate the prefabs in Assets/Prefabs/Train
//    (GUIDs are kept, so references survive). Do final art in new prefabs, not these.
//
//  ★ Prefab layout:
//      Train_Chassis      shared frame, bogies, couplers and buffers (6 m)
//      Train_Locomotive   ┐
//      Train_Tender       │
//      Train_PassengerCar ├ variants of Train_Chassis with a "Body" child on top,
//      Train_BunkCar      │ a BoxCollider for clicks, and a re-lengthened chassis
//      Train_SupplyWagon  ┘ (supply wagon has no interior yet, so it is not on the train)
//
//  ★ Scale: 1 unit = 1 m, cars face +Z, pivot at the car centre on the rail top.
//  ★ Camera: perspective, 55° down, per the art bible's main-scene camera.
// =============================================================================
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;
using UnityEngine.UI;

namespace Snowrail.TrainVisuals.EditorTools
{
    public static class TrainBlockoutBuilder
    {
        private const string ScenePath = "Assets/Scenes/TrainBlockout.unity";
        private const string PrefabDir = "Assets/Prefabs/Train";
        internal const string MaterialDir = "Assets/Prefabs/Train/Materials";
        private const string OutsideTexturePath = "Assets/Prefabs/Train/OutsideView.renderTexture";
        private const string OutsideWorldName = "OutsideWorld3D";
        private const string OutsideImageName = "OutsideView3D";

        private const float ChassisLength = 6f;
        private const float CoachLength = 7f;
        private const float Gauge = 1.435f;
        private const float SleeperStep = 0.9f;

        // Far from the interior scene's orthographic UI camera at the origin, so it never sees the 3D world.
        private static readonly Vector3 OutsideWorldOrigin = new Vector3(1000, 0, 0);

        private static readonly Dictionary<string, Material> Mats = new();

        private struct CarSpec
        {
            public GameObject Prefab;
            public float Length;
            public string CarriageId; // matches InteriorCarriageBuilder's IDs
            public bool Reversed;
        }

        // ------------------------------------------------------------------ menus

        [MenuItem("Tools/Snowrail/Build Train Blockout")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Rebuild Train Blockout?",
                    $"This overwrites {ScenePath} and the prefabs in {PrefabDir}.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cars = BuildPrefabs();

            var root = new GameObject("World").transform;
            BuildWorld(root, cars);

            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 30f;
            cam.farClipPlane = 300f;
            cam.transform.eulerAngles = new Vector3(55, 0, 0);
            cam.transform.position = -cam.transform.forward * 75f;

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Train] Blockout built: {ScenePath}. Press Play to run the train.");
        }

        [MenuItem("Tools/Snowrail/Add 3D Outside View To Open Interior Scene")]
        public static void AddOutsideView()
        {
            // Found by name so this tool doesn't depend on the Interior scripts.
            var mapSky = GameObject.Find("MapSky")?.GetComponent<Image>();
            if (mapSky == null)
            {
                EditorUtility.DisplayDialog("Interior Scene Not Open",
                    "Open Assets/Scripts/Interior/Interior_Codex.unity first.", "OK");
                return;
            }

            var cars = BuildPrefabs();

            var oldWorld = GameObject.Find(OutsideWorldName);
            if (oldWorld != null) Object.DestroyImmediate(oldWorld);
            var oldImage = mapSky.transform.Find(OutsideImageName);
            if (oldImage != null) Object.DestroyImmediate(oldImage.gameObject);

            var root = new GameObject(OutsideWorldName).transform;
            root.position = OutsideWorldOrigin;
            var train = BuildWorld(root, cars);

            var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(OutsideTexturePath);
            if (texture == null)
            {
                // Same aspect as the 1504×380 strip, at 1.5× for crisp edges.
                texture = new RenderTexture(2256, 570, 24) { antiAliasing = 4, name = "OutsideView" };
                AssetDatabase.CreateAsset(texture, OutsideTexturePath);
            }

            var cam = new GameObject("OutsideCamera").AddComponent<Camera>();
            cam.transform.SetParent(root, false);
            cam.transform.eulerAngles = new Vector3(55, 0, 0);
            cam.fieldOfView = 25f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.6f, 0.68f);
            cam.targetTexture = texture;

            // Sits above the 2D terrain panoramas but under the night shade, so night still tints it.
            var image = new GameObject(OutsideImageName, typeof(RectTransform)).AddComponent<RawImage>();
            var rect = image.rectTransform;
            rect.SetParent(mapSky.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var shade = mapSky.transform.Find("MapNightShade");
            if (shade != null) rect.SetSiblingIndex(shade.GetSiblingIndex());
            image.texture = texture;

            var view = image.gameObject.AddComponent<TrainOutsideView>();
            var so = new SerializedObject(view);
            so.FindProperty("_camera").objectReferenceValue = cam;
            so.FindProperty("_train").objectReferenceValue = train;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The flat 2D train drawing is replaced by the 3D one.
            var flatTrain = mapSky.transform.parent.Find("Train");
            if (flatTrain != null) flatTrain.gameObject.SetActive(false);

            EditorSceneManager.MarkSceneDirty(mapSky.gameObject.scene);
            EditorSceneManager.SaveScene(mapSky.gameObject.scene);
            Debug.Log("[Train] 3D outside view added. Press Play and click a car to enter it.");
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

        // ---------------------------------------------------------------- prefabs

        private static CarSpec[] BuildPrefabs()
        {
            EnsureFolder(PrefabDir);
            EnsureFolder(MaterialDir);
            Mats.Clear();

            var chassis = SavePrefab(BuildChassis(), "Train_Chassis");
            var loco = SaveVariant(chassis, "Train_Locomotive", 8f, BuildLocomotiveBody);
            var tender = SaveVariant(chassis, "Train_Tender", 5f, BuildTenderBody);
            var passenger = SaveVariant(chassis, "Train_PassengerCar", CoachLength, BuildPassengerBody);
            var bunks = SaveVariant(chassis, "Train_BunkCar", CoachLength, BuildBunkBody);
            SaveVariant(chassis, "Train_SupplyWagon", ChassisLength, BuildSupplyBody);

            // Front to back, matching the interior's carriage order. The tender opens the locomotive (its coal hotspot lives there).
            return new[]
            {
                new CarSpec { Prefab = loco, Length = 8f, CarriageId = "locomotive" },
                new CarSpec { Prefab = tender, Length = 5f, CarriageId = "locomotive" },
                new CarSpec { Prefab = passenger, Length = CoachLength, CarriageId = "passenger-01" },
                new CarSpec { Prefab = bunks, Length = CoachLength, CarriageId = "bunks" },
                new CarSpec { Prefab = loco, Length = 8f, CarriageId = "reverse-locomotive", Reversed = true },
            };
        }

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

        private static void BuildPassengerBody(Transform body) =>
            BuildCoachBody(body, "Wood", new[] { -2.4f, -0.8f, 0.8f, 2.4f });

        private static void BuildBunkBody(Transform body)
        {
            BuildCoachBody(body, "Rust", new[] { -1.8f, 1.8f });
            // The stovepipe marks the car with the stove from the roof-down view.
            Part("Stovepipe", body, new Vector3(0.7f, 4.05f, 1.2f), new Vector3(0.35f, 0.45f, 0.35f), "Dark",
                PrimitiveType.Cylinder);
            Part("Stovepipe_Cap", body, new Vector3(0.7f, 4.52f, 1.2f), new Vector3(0.55f, 0.06f, 0.55f), "Snow",
                PrimitiveType.Cylinder);
        }

        // A closed coach: box body, lit windows down both sides, rounded snowy roof.
        private static void BuildCoachBody(Transform body, string bodyMat, float[] windowZ)
        {
            Part("Walls", body, new Vector3(0, 2.35f, 0), new Vector3(2.7f, 2.2f, CoachLength - 0.4f), bodyMat);
            foreach (var x in new[] { -1.37f, 1.37f })
            foreach (var z in windowZ)
                Part("Window", body, new Vector3(x, 2.6f, z), new Vector3(0.05f, 0.7f, 0.9f), "Lamp");
            Part("Roof", body, new Vector3(0, 3.45f, 0), new Vector3(2.9f, (CoachLength - 0.2f) * 0.5f, 0.8f), "Dark",
                PrimitiveType.Cylinder, new Vector3(90, 0, 0));
            Part("Roof_Snow", body, new Vector3(0, 3.83f, 0), new Vector3(1.8f, 0.08f, CoachLength - 0.8f), "Snow");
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

        // ------------------------------------------------------------------ world

        // Everything is built under root, so the same world can sit at the origin or off to the side of another scene.
        private static TrainFollower BuildWorld(Transform root, CarSpec[] cars)
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.transform.eulerAngles = new Vector3(50, -30, 0);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.6f);

            Part("Ground", root, new Vector3(0, -0.25f, 0), new Vector3(20, 1, 20), "Ground", PrimitiveType.Plane)
                .isStatic = true;

            var track = BuildTrack(root);
            BuildScenery(root, track);
            return BuildTrain(root, track, cars);
        }

        private static SplineContainer BuildTrack(Transform root)
        {
            var track = new GameObject("Track").AddComponent<SplineContainer>();
            track.transform.SetParent(root, false);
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

        // Works in the track's local space, so it is correct wherever the track object sits.
        private static void BakeSleepersAndRails(SplineContainer track)
        {
            var old = track.transform.Find("Baked");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var baked = new GameObject("Baked").transform;
            baked.SetParent(track.transform, false);

            var spline = track.Spline;
            int steps = Mathf.Max(3, Mathf.RoundToInt(spline.GetLength() / SleeperStep));
            var left = new Vector3[steps];
            var right = new Vector3[steps];
            for (int i = 0; i < steps; i++)
            {
                float t = (float)i / steps;
                Vector3 pos = spline.EvaluatePosition(t);
                Vector3 fwd = ((Vector3)spline.EvaluateTangent(t)).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, fwd) * (Gauge * 0.5f);
                left[i] = pos - side;
                right[i] = pos + side;
                var sleeper = Part("Sleeper", baked, pos + Vector3.down * 0.16f, new Vector3(2.6f, 0.12f, 0.25f), "Wood");
                sleeper.transform.localRotation = Quaternion.LookRotation(fwd);
            }

            // Rails are short straight segments between sample points.
            foreach (var rail in new[] { left, right })
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = rail[i], b = rail[(i + 1) % steps];
                var seg = Part("Rail", baked, (a + b) * 0.5f + Vector3.down * 0.05f,
                    new Vector3(0.1f, 0.1f, Vector3.Distance(a, b) + 0.02f), "Metal");
                seg.transform.localRotation = Quaternion.LookRotation(b - a);
            }

            foreach (Transform child in baked) child.gameObject.isStatic = true;
        }

        // Stacked-box pines and a row of mountains; seeded so rebuilds look the same.
        private static void BuildScenery(Transform root, SplineContainer track)
        {
            var scenery = new GameObject("Scenery").transform;
            scenery.SetParent(root, false);

            var trackPoints = new List<Vector3>();
            for (int i = 0; i < 120; i++) trackPoints.Add(track.Spline.EvaluatePosition(i / 120f));

            var rng = new System.Random(7);
            float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            for (int placed = 0, tries = 0; placed < 160 && tries < 2000; tries++)
            {
                var pos = new Vector3(Range(-80, 80), 0, Range(-50, 55));
                bool nearTrack = false;
                foreach (var p in trackPoints)
                    if ((p - pos).sqrMagnitude < 5f * 5f) { nearTrack = true; break; }
                if (nearTrack) continue;

                var tree = new GameObject("Pine").transform;
                tree.SetParent(scenery, false);
                tree.localPosition = pos;
                tree.localEulerAngles = new Vector3(0, Range(0, 90), 0);
                tree.localScale = Vector3.one * Range(0.8f, 1.6f);
                Part("Tier", tree, new Vector3(0, 0.8f, 0), new Vector3(2.2f, 1.3f, 2.2f), "Pine", PrimitiveType.Cube, new Vector3(0, 45, 0));
                Part("Tier", tree, new Vector3(0, 1.9f, 0), new Vector3(1.6f, 1.2f, 1.6f), "Pine", PrimitiveType.Cube, new Vector3(0, 45, 0));
                Part("Tier", tree, new Vector3(0, 2.9f, 0), new Vector3(0.9f, 1.1f, 0.9f), "Pine", PrimitiveType.Cube, new Vector3(0, 45, 0));
                Part("Snow", tree, new Vector3(0, 3.48f, 0), new Vector3(0.6f, 0.12f, 0.6f), "Snow", PrimitiveType.Cube, new Vector3(0, 45, 0));
                placed++;
            }

            for (int i = 0; i < 9; i++)
            {
                float size = Range(22, 36);
                var peak = Part("Mountain", scenery, new Vector3(-90 + i * 22 + Range(-6, 6), -size * 0.25f, Range(62, 75)),
                    Vector3.one * size, "Rock", PrimitiveType.Cube, new Vector3(45, Range(30, 60), 45));
                peak.isStatic = true;
            }

            foreach (Transform child in scenery) child.gameObject.isStatic = true;
        }

        private static TrainFollower BuildTrain(Transform root, SplineContainer track, CarSpec[] cars)
        {
            var train = new GameObject("Train").AddComponent<TrainFollower>();
            train.transform.SetParent(root, false);
            var so = new SerializedObject(train);
            so.FindProperty("_track").objectReferenceValue = track;
            var list = so.FindProperty("_cars");
            list.arraySize = cars.Length;
            for (int i = 0; i < cars.Length; i++)
            {
                var car = (GameObject)PrefabUtility.InstantiatePrefab(cars[i].Prefab);
                car.transform.SetParent(train.transform, false);
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("transform").objectReferenceValue = car.transform;
                element.FindPropertyRelative("length").floatValue = cars[i].Length;
                element.FindPropertyRelative("carriageId").stringValue = cars[i].CarriageId;
                element.FindPropertyRelative("reversed").boolValue = cars[i].Reversed;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Selection.activeGameObject = train.gameObject;
            return train;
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

            // One box around the whole car, so clicks anywhere on it register.
            var renderers = go.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            var box = go.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;

            return SavePrefab(go, name);
        }

        // Shared with Interior3DBuilder. Train parts drop their colliders (only whole cars are clickable);
        // interior walls and furniture keep theirs so the player can't walk through them.
        internal static GameObject Part(string name, Transform parent, Vector3 pos, Vector3 scale, string mat,
            PrimitiveType type = PrimitiveType.Cube, Vector3 euler = default, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(mat);
            return go;
        }

        internal static Material GetMaterial(string name)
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
                "Pine" => new Color(0.2f, 0.27f, 0.28f),
                "Rock" => new Color(0.42f, 0.45f, 0.52f),
                "Player" => new Color(0.85f, 0.55f, 0.2f),
                "Npc" => new Color(0.45f, 0.55f, 0.65f),
                "Fire" => new Color(1f, 0.4f, 0.1f),
                _ => Color.magenta,
            };
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", 0f);
            if (name == "Lamp" || name == "Fire")
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c * 2f);
                // Without this the flag stays EmissiveIsBlack and URP strips _EMISSION when it re-validates the material.
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);

            Mats[name] = mat;
            return mat;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path[..slash]);
            AssetDatabase.CreateFolder(path[..slash], path[(slash + 1)..]);
        }
    }
}
