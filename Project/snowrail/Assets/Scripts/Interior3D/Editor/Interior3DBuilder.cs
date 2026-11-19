// =============================================================================
//  Interior3DBuilder.cs — Generate the walk-through 3D carriage scene (Editor-only tool)
//  Owner: Interior3D/Editor.
//
//  Usage: Tools/Snowrail → Build 3D Interior.
//
//  ★ Destructive: rebuilds Assets/Scenes/Interior3D.unity from scratch every run.
//  ★ Grey-box only: walls, floors and furniture are primitives from TrainBlockoutBuilder's
//    shared materials. Replace them with art later; keep the Interactable3D components.
//  ★ Carriage order front to back matches the train exterior and the 2D cutaway:
//      locomotive · passenger-01 · bunks · reverse-locomotive (locked until unlocked)
//  ★ Interiors are roomier than the exterior models on purpose (gameplay space).
// =============================================================================
using System.Collections.Generic;
using Snowrail.Interior;
using Snowrail.TrainVisuals.EditorTools;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Snowrail.Interior3D.EditorTools
{
    public static class Interior3DBuilder
    {
        private const string ScenePath = "Assets/Scenes/Interior3D.unity";
        private const string StoveInteractablePath = "Assets/Data/Interactables/Interactable_Stove.asset";

        private const float Width = 3.2f;     // inside wall to wall
        private const float WallHeight = 2.0f; // low enough that the 55° camera sees over end walls
        private const float Gap = 1.2f;        // gangway between carriages
        private const float DoorWidth = 1.2f;

        private struct Spec
        {
            public string Id, Title, WallMat;
            public float Length;
            public bool Locked;
            public System.Action<Transform, float, List<Transform>> Furnish;
        }

        [MenuItem("Tools/Snowrail/Build 3D Interior")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
                !EditorUtility.DisplayDialog("Rebuild 3D Interior?", $"This overwrites {ScenePath}.", "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            TrainBlockoutBuilder.EnsureFolder(TrainBlockoutBuilder.MaterialDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.0f;
            light.shadows = LightShadows.Soft;
            light.transform.eulerAngles = new Vector3(50, -30, 0);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.6f);

            Part("Snow", null, new Vector3(0, -0.6f, -20), new Vector3(10, 1, 10), "Ground", PrimitiveType.Plane);

            var specs = new[]
            {
                new Spec { Id = "locomotive", Title = "Locomotive", WallMat = "Metal", Length = 8f, Furnish = FurnishLocomotive },
                new Spec { Id = "passenger-01", Title = "Passenger car", WallMat = "Rust", Length = 12f, Furnish = FurnishPassenger },
                new Spec { Id = "bunks", Title = "Crew bunks", WallMat = "Wood", Length = 12f, Furnish = FurnishBunks },
                new Spec { Id = "reverse-locomotive", Title = "Rear locomotive", WallMat = "Metal", Length = 8f, Locked = true, Furnish = FurnishRearLocomotive },
            };

            var root = new GameObject("Carriages").transform;
            var carriages = new Interior3DSystem.Carriage[specs.Length];
            var bunkSlots = new List<Transform>();
            float front = 0f; // carriages run from z = 0 towards -Z, front to back
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                float back = front - s.Length;
                var car = new GameObject("Carriage_" + s.Id).transform;
                car.SetParent(root, false);
                car.localPosition = new Vector3(0, 0, (front + back) * 0.5f);

                BuildShell(car, s, hasFront: i > 0, hasBack: i < specs.Length - 1);
                s.Furnish(car, s.Length, bunkSlots);

                var spawn = new GameObject("Spawn").transform;
                spawn.SetParent(car, false);
                spawn.localPosition = Vector3.zero;

                GameObject lockedDoor = null;
                if (i > 0)
                {
                    float gz = front + Gap * 0.5f - car.localPosition.z; // gangway centre in car space
                    var gangway = new GameObject("Gangway").transform;
                    gangway.SetParent(car, false);
                    gangway.localPosition = new Vector3(0, 0, gz);
                    Part("Floor", gangway, new Vector3(0, -0.1f, 0), new Vector3(DoorWidth + 0.4f, 0.2f, Gap), "Dark", keepCollider: true);
                    foreach (var x in new[] { -1f, 1f })
                        Part("Bellows", gangway, new Vector3(x * (DoorWidth * 0.5f + 0.2f), WallHeight * 0.5f, 0),
                            new Vector3(0.15f, WallHeight, Gap), "Tarp", keepCollider: true);
                    if (s.Locked)
                        lockedDoor = Part("FrozenDoor", gangway, new Vector3(0, 1f, 0), new Vector3(DoorWidth, 2f, 0.12f), "Snow", keepCollider: true);
                }

                carriages[i] = new Interior3DSystem.Carriage
                {
                    Id = s.Id, Title = s.Title, Spawn = spawn,
                    ZMin = back - (i < specs.Length - 1 ? Gap * 0.5f : 1f),
                    ZMax = front + (i > 0 ? Gap * 0.5f : 1f),
                    LockedDoor = lockedDoor, RequiresReverseLocomotive = s.Locked,
                };
                front = back - Gap;
            }

            var player = BuildPlayer();
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.fieldOfView = 40f;
            cam.transform.eulerAngles = new Vector3(55, 0, 0);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);

            var ui = BuildUi();

            var systems = new GameObject("Interior3D");
            var interior = systems.AddComponent<Interior3DSystem>();
            var so = new SerializedObject(interior);
            so.FindProperty("_player").objectReferenceValue = player;
            so.FindProperty("_camera").objectReferenceValue = cam;
            so.FindProperty("_npcMaterial").objectReferenceValue = TrainBlockoutBuilder.GetMaterial("Npc");
            so.FindProperty("_locationLabel").objectReferenceValue = ui.location;
            so.FindProperty("_promptLabel").objectReferenceValue = ui.prompt;
            so.FindProperty("_messageLabel").objectReferenceValue = ui.message;
            var list = so.FindProperty("_carriages");
            list.arraySize = carriages.Length;
            for (int i = 0; i < carriages.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Id").stringValue = carriages[i].Id;
                e.FindPropertyRelative("Title").stringValue = carriages[i].Title;
                e.FindPropertyRelative("Spawn").objectReferenceValue = carriages[i].Spawn;
                e.FindPropertyRelative("ZMin").floatValue = carriages[i].ZMin;
                e.FindPropertyRelative("ZMax").floatValue = carriages[i].ZMax;
                e.FindPropertyRelative("LockedDoor").objectReferenceValue = carriages[i].LockedDoor;
                e.FindPropertyRelative("RequiresReverseLocomotive").boolValue = carriages[i].RequiresReverseLocomotive;
            }
            var slots = so.FindProperty("_bunkSlots");
            slots.arraySize = bunkSlots.Count;
            for (int i = 0; i < bunkSlots.Count; i++) slots.GetArrayElementAtIndex(i).objectReferenceValue = bunkSlots[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            var walker = new SerializedObject(player);
            walker.FindProperty("_interior").objectReferenceValue = interior;
            walker.ApplyModifiedPropertiesWithoutUndo();

            // Stove → Hot Stew, via the same reward listener the 2D cutaway uses.
            var stove = AssetDatabase.LoadAssetAtPath<CarriageInteractable>(StoveInteractablePath);
            var rewards = new SerializedObject(systems.AddComponent<CarriageInteractableRewards>());
            var rewardList = rewards.FindProperty("_interactables");
            rewardList.arraySize = stove != null ? 1 : 0;
            if (stove != null) rewardList.GetArrayElementAtIndex(0).objectReferenceValue = stove;
            rewards.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[Interior3D] Built {ScenePath}. Press Play: WASD to walk, E to interact.");
        }

        // ----------------------------------------------------------------- shell

        private static void BuildShell(Transform car, Spec s, bool hasFront, bool hasBack)
        {
            float half = s.Length * 0.5f, side = Width * 0.5f + 0.075f;
            Part("Floor", car, new Vector3(0, -0.1f, 0), new Vector3(Width + 0.3f, 0.2f, s.Length), "Wood", keepCollider: true);
            foreach (var x in new[] { -side, side })
            {
                Part("Wall", car, new Vector3(x, WallHeight * 0.5f, 0), new Vector3(0.15f, WallHeight, s.Length), s.WallMat, keepCollider: true);
                for (float z = -half + 2f; z <= half - 1.5f; z += 2.5f)
                    Part("Window", car, new Vector3(x - Mathf.Sign(x) * 0.08f, 1.3f, z), new Vector3(0.02f, 0.6f, 1.0f), "Snow");
            }
            EndWall(car, s.WallMat, half, hasFront);
            EndWall(car, s.WallMat, -half, hasBack);
        }

        // An end wall, with a door gap when another carriage connects there.
        private static void EndWall(Transform car, string mat, float z, bool door)
        {
            float full = Width + 0.3f;
            if (!door)
            {
                Part("EndWall", car, new Vector3(0, WallHeight * 0.5f, z), new Vector3(full, WallHeight, 0.15f), mat, keepCollider: true);
                return;
            }
            float piece = (full - DoorWidth) * 0.5f;
            foreach (var sign in new[] { -1f, 1f })
                Part("EndWall", car, new Vector3(sign * (DoorWidth + piece) * 0.5f, WallHeight * 0.5f, z),
                    new Vector3(piece, WallHeight, 0.15f), mat, keepCollider: true);
        }

        // -------------------------------------------------------------- furniture

        private static void FurnishLocomotive(Transform car, float length, List<Transform> slots)
        {
            float half = length * 0.5f;
            Item(Part("Firebox", car, new Vector3(0, 0.6f, half - 0.6f), new Vector3(1.4f, 1.2f, 0.8f), "Fire", keepCollider: true),
                "firebox", "Firebox", "Stoke", "The firebox glows. Feed it to keep the boiler hot.");
            Item(Part("Gauge", car, new Vector3(-1.5f, 1.4f, half - 1.8f), new Vector3(0.1f, 0.45f, 0.45f), "Brass", keepCollider: true),
                "gauge", "Gauges", "Read", "");
            Item(Part("CoalBunker", car, new Vector3(1.0f, 0.45f, -1.0f), new Vector3(1.0f, 0.9f, 2.4f), "Coal", keepCollider: true),
                "coal", "Coal bunker", "Inspect", "The coal bunker. Fuel for the firebox.");
        }

        private static void FurnishPassenger(Transform car, float length, List<Transform> slots)
        {
            foreach (var x in new[] { -1.05f, 1.05f })
            foreach (var z in new[] { 4.2f, 2.4f, -0.6f })
                Part("Bench", car, new Vector3(x, 0.25f, z), new Vector3(0.9f, 0.5f, 0.6f), "WoodLight", keepCollider: true);

            var curtain = Part("Curtain", car, new Vector3(-1.5f, 1.3f, 3.3f), new Vector3(0.05f, 0.9f, 1.1f), "Tarp");
            curtain.SetActive(false);
            var window = Item(new GameObject("WindowSeat"), "curtain", "Window", "Draw curtain", "You pull the curtain.");
            window.transform.SetParent(car, false);
            window.transform.localPosition = new Vector3(-1.2f, 0, 3.3f);
            window.GetComponent<Interactable3D>().Toggles = curtain;

            Item(Part("Bed", car, new Vector3(1.05f, 0.25f, -4.5f), new Vector3(1.0f, 0.5f, 2.0f), "Tarp", keepCollider: true),
                "bed", "Bed", "Rest", "You lie down for a while.");
            Item(Part("Storage", car, new Vector3(-1.25f, 0.8f, -4.5f), new Vector3(0.6f, 1.6f, 1.2f), "Wood", keepCollider: true),
                "storage", "Supply locker", "Open", "The supply locker. Crates, rope and tins.");
            Item(Part("OutsideDoor", car, new Vector3(1.6f, 0.95f, 1.0f), new Vector3(0.06f, 1.9f, 1.0f), "Dark"),
                Interior3DSystem.ExitHotspot, "Door", "Go outside", "");
        }

        private static void FurnishBunks(Transform car, float length, List<Transform> slots)
        {
            float half = length * 0.5f;
            foreach (var x in new[] { -1.1f, 1.1f })
            foreach (var z in new[] { 3.0f, -2.0f })
            {
                Part("Bunk", car, new Vector3(x, 0.8f, z), new Vector3(1.0f, 1.6f, 2.0f), "Wood", keepCollider: true);
                Part("Blanket", car, new Vector3(x, 0.52f, z), new Vector3(0.9f, 0.08f, 1.8f), "Tarp");
            }
            // NPCs stand in the gaps between bunks so the aisle stays clear.
            foreach (var x in new[] { -1.1f, 1.1f })
            foreach (var z in new[] { 0.5f, -4.5f })
            {
                var slot = new GameObject("NpcSlot").transform;
                slot.SetParent(car, false);
                slot.localPosition = new Vector3(x, 0, z);
                slots.Add(slot);
            }
            var stove = Part("Stove", car, new Vector3(1.1f, 0.45f, half - 0.8f), new Vector3(0.8f, 0.9f, 0.8f), "Dark", keepCollider: true);
            Item(stove, "stove", "Stove", "Cook", "The stove crackles. You cook a pot of stew.");
            Part("StoveFire", car, new Vector3(0.68f, 0.35f, half - 0.8f), new Vector3(0.05f, 0.3f, 0.4f), "Fire");
            Part("Stovepipe", car, new Vector3(1.1f, 1.5f, half - 0.8f), new Vector3(0.2f, 0.6f, 0.2f), "Dark", PrimitiveType.Cylinder);
        }

        private static void FurnishRearLocomotive(Transform car, float length, List<Transform> slots)
        {
            float half = length * 0.5f;
            Part("ColdFirebox", car, new Vector3(0, 0.6f, -half + 0.6f), new Vector3(1.4f, 1.2f, 0.8f), "Snow", keepCollider: true);
            var lever = Item(Part("ReverseControls", car, new Vector3(0, 0.5f, -half + 1.6f), new Vector3(0.3f, 1.0f, 0.3f), "Brass", keepCollider: true),
                "reverse_controls", "Rear controls", "Use", "The rear controls answer. The train can run backwards.");
            lever.GetComponent<Interactable3D>().RequiresReverseLocomotive = true;
        }

        // --------------------------------------------------------- player and UI

        private static PlayerWalker BuildPlayer()
        {
            var player = new GameObject("Player");
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0, 0.9f, 0);
            Part("Body", player.transform, new Vector3(0, 0.9f, 0), new Vector3(0.7f, 0.9f, 0.7f), "Player", PrimitiveType.Capsule);
            Part("Facing", player.transform, new Vector3(0, 1.4f, 0.32f), new Vector3(0.3f, 0.15f, 0.15f), "Dark");
            return player.AddComponent<PlayerWalker>();
        }

        private static (TMP_Text location, TMP_Text prompt, TMP_Text message) BuildUi()
        {
            var canvas = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;

            TMP_Text Label(string name, Vector2 anchor, Vector2 pos, float size, TextAlignmentOptions align)
            {
                var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                t.rectTransform.SetParent(canvas.transform, false);
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = anchor;
                t.rectTransform.anchoredPosition = pos;
                t.rectTransform.sizeDelta = new Vector2(1200, 80);
                t.fontSize = size;
                t.alignment = align;
                t.color = new Color(0.95f, 0.92f, 0.85f);
                t.raycastTarget = false;
                t.text = "";
                return t;
            }

            var location = Label("Location", new Vector2(0, 1), new Vector2(40, -30), 30, TextAlignmentOptions.TopLeft);
            var prompt = Label("Prompt", new Vector2(0.5f, 0), new Vector2(0, 150), 30, TextAlignmentOptions.Center);
            var message = Label("Message", new Vector2(0.5f, 0), new Vector2(0, 70), 24, TextAlignmentOptions.Center);
            Label("Controls", new Vector2(1, 1), new Vector2(-40, -30), 20, TextAlignmentOptions.TopRight).text = "WASD walk  ·  E interact";
            return (location, prompt, message);
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject Part(string name, Transform parent, Vector3 pos, Vector3 scale, string mat,
            PrimitiveType type = PrimitiveType.Cube, bool keepCollider = false) =>
            TrainBlockoutBuilder.Part(name, parent, pos, scale, mat, type, default, keepCollider);

        private static GameObject Item(GameObject go, string id, string label, string verb, string message)
        {
            var item = go.AddComponent<Interactable3D>();
            item.HotspotId = id;
            item.Label = label;
            item.Verb = verb;
            item.Message = message;
            return go;
        }
    }
}
