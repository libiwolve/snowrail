using System;
using System.Collections;
using System.Collections.Generic;
using Snowrail.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.Interior.EditorTools
{
    /// <summary>One integration check against the actual demo scene, buttons and shared state.</summary>
    public static class InteriorSmokeCheck
    {
        [MenuItem("Tools/Snowrail/T3/Capture Game view (in Play mode)")]
        public static void Capture()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Enter Play mode before capturing.");
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "snowrail-t3-game.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[T3] Game view capture: " + path);
        }

        // Batch entry point without adding a test assembly dependency.
        public static void RunBatch()
        {
            if (!System.IO.File.Exists(InteriorSceneBuilder.ScenePath)) InteriorSceneBuilder.Build();
            else EditorSceneManager.OpenScene(InteriorSceneBuilder.ScenePath);
            SessionState.SetBool("T3.AcceptancePending", true);
            SessionState.SetFloat("T3.AcceptanceDeadline", (float)EditorApplication.timeSinceStartup + 90f);
            EditorApplication.update -= CompleteBatch;
            EditorApplication.update += CompleteBatch;
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void ResumeBatch()
        {
            if (SessionState.GetBool("T3.AcceptancePending", false)) EditorApplication.update += CompleteBatch;
        }

        private static void CompleteBatch()
        {
            if (!EditorApplication.isPlaying || Services.Interior == null)
            {
                if (EditorApplication.timeSinceStartup < SessionState.GetFloat("T3.AcceptanceDeadline", 0)) return;
                Debug.LogError("[T3 CHECK] Play mode failed to initialize within 90 seconds.");
                SessionState.SetBool("T3.AcceptancePending", false);
                EditorApplication.Exit(1);
                return;
            }
            EditorApplication.update -= CompleteBatch;
            SessionState.SetBool("T3.AcceptancePending", false);
            try { Run(); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Tools/Snowrail/T3/Run acceptance check (in Play mode)")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying || !(Services.Interior is InteriorSystem interior))
                throw new InvalidOperationException("Play Interior_Codex.unity before running the check.");
            interior.StartCoroutine(Check(interior));
        }

        private static IEnumerator Check(InteriorSystem interior)
        {
            // UI graphics acquire their raycast depth after a rendered frame, not at SetActive.
            yield return null;
            var manager = GameManager.Instance;
            var state = manager.State;
            var world = state.World;
            var oldScene = state.CurrentScene;
            float oldHour = world.HourOfDay;
            int oldDay = world.DayCount;
            var oldWeather = world.Weather;
            var oldHex = world.CurrentHex;
            var oldMotion = state.Train.Motion;
            bool oldFlow = manager.TimeFlowing;
            var originalMap = Services.Map;
            var map = new CheckMap();
            var clicks = new List<string>();
            Action<string> onClick = id => clicks.Add(id);
            interior.HotspotClicked += onClick;
            var so = new SerializedObject(interior);
            var root = Read<GameObject>(so, "_cutawayRoot");
            var shade = Read<UnityEngine.UI.Image>(so, "_nightShade");
            var sky = Read<UnityEngine.UI.Image>(so, "_sky");
            var curtain = Read<GameObject>(so, "_curtain");
            var storage = Read<GameObject>(so, "_storageRoom");
            var feedback = Read<TMPro.TMP_Text>(so, "_feedback");
            string oldFeedback = feedback.text;
            bool wasCurtainClosed = curtain.activeSelf;
            bool passed = false;
            try
            {
                manager.TimeFlowing = false;
                Services.Register<IMapSystem>(map);
                state.Train.Motion = TrainMotion.Stopped;
                manager.SetScene(GameSceneId.MainMap);
                interior.EnterCarriage("missing-carriage");
                Require(state.CurrentScene == GameSceneId.MainMap, "Unknown carriage must not switch scene.");
                interior.EnterCarriage("passenger-01");
                Require(state.CurrentScene == GameSceneId.InteriorCutaway && root.activeInHierarchy, "Main -> cutaway");
                yield return null;
                Click(Read<UnityEngine.UI.Button>(so, "_leaveButton"));
                yield return null;
                Require(state.CurrentScene == GameSceneId.MainMap && !root.activeSelf, "Cutaway -> main");
                interior.ClickBed();
                Require(clicks.Count == 0, "Hidden scene must not emit hotspot events.");

                // Change the MAIN scene's world, then enter. No local time field is adjusted.
                world.HourOfDay = 12f;
                GameEvents.RaiseWorldChanged(world);
                interior.EnterCarriage("passenger-01");
                float noonAlpha = shade.color.a;
                Color noonSky = sky.color;
                interior.LeaveCarriage();
                world.HourOfDay = 0f;
                GameEvents.RaiseWorldChanged(world);
                interior.EnterCarriage("passenger-01");
                Require(shade.color.a > noonAlpha + 0.3f && sky.color != noonSky, "Midnight changes lighting and sky.");
                Require(!Read<GameObject>(so, "_sun").activeSelf && Read<GameObject>(so, "_moon").activeSelf,
                    "Midnight shows the moon instead of the sun.");

                world.HourOfDay = 12f;
                GameEvents.RaiseTimeAdvanced(world.DayCount, world.HourOfDay);
                Require(Mathf.Approximately(shade.color.a, noonAlpha), "TimeAdvanced refreshes lighting.");
                world.HourOfDay = 23.99f;
                manager.TickTime(1f);
                Require(world.HourOfDay < 1f && world.DayCount == oldDay + 1, "Real GameManager clock crosses midnight.");
                Require(shade.color.a > noonAlpha + 0.3f, "Clock tick alone darkens cutaway.");

                world.CurrentHex = new HexCoord(1, 0);
                GameEvents.RaiseWorldChanged(world);
                Require(map.LastHex == world.CurrentHex, "Terrain lookup uses the shared world hex.");
                Require(ActiveView(so, "_terrains", (int)TerrainType.Mountain), "Mountains visible through window.");
                world.CurrentHex = HexCoord.Zero;
                GameEvents.RaiseTrainEnteredHex(world.CurrentHex);
                Require(ActiveView(so, "_terrains", (int)TerrainType.Forest), "TrainEnteredHex updates scenery.");
                foreach (WeatherType weather in Enum.GetValues(typeof(WeatherType)))
                {
                    world.Weather = weather;
                    GameEvents.RaiseWorldChanged(world);
                    Require(ActiveView(so, "_weatherViews", (int)weather), "Weather layer: " + weather);
                }

                bool closed = curtain.activeSelf;
                yield return null;
                Click(Read<UnityEngine.UI.Button>(so, "_curtainButton"));
                Require(curtain.activeSelf != closed, "Curtain toggles visually.");
                Click(Read<UnityEngine.UI.Button>(so, "_bedButton"));
                Click(Read<UnityEngine.UI.Button>(so, "_storageButton"));
                yield return null;
                Require(storage.activeSelf, "Storage opens.");
                Require(Mathf.Approximately(Read<UnityEngine.UI.Image>(so, "_storageShade").color.a, shade.color.a),
                    "Storage and carriage use the same night lighting.");
                int inStorage = clicks.Count;
                interior.ClickBed();
                Require(clicks.Count == inStorage && !Read<UnityEngine.UI.Button>(so, "_bedButton").interactable,
                    "Storage blocks underlying hotspots and keyboard navigation.");
                Click(Read<UnityEngine.UI.Button>(so, "_storageExitButton"));
                yield return null;
                Require(!storage.activeSelf, "Storage closes.");
                Require(string.Join(",", clicks) == "curtain,bed,storage,storage_exit", "Hotspot IDs fire once each.");

                for (int i = 0; i < 4; i++)
                {
                    interior.LeaveCarriage();
                    interior.EnterCarriage("passenger-01");
                    interior.enabled = false;
                    Require(Services.Interior == null, "Disabled service unregisters.");
                    float disabledAlpha = shade.color.a;
                    world.HourOfDay = i % 2 == 0 ? 12f : 0f;
                    GameEvents.RaiseWorldChanged(world);
                    Require(Mathf.Approximately(shade.color.a, disabledAlpha), "Disabled component unsubscribes.");
                    interior.enabled = true;
                    Require(ReferenceEquals(Services.Interior, interior), "Re-enable registers service.");
                    int before = clicks.Count;
                    yield return null;
                    Click(Read<UnityEngine.UI.Button>(so, "_bedButton"));
                    Require(clicks.Count == before + 1, "Enable cycles must not duplicate button listeners.");
                }
                interior.LeaveCarriage();
                state.Train.Motion = TrainMotion.Moving;
                interior.EnterCarriage("passenger-01");
                Require(state.CurrentScene == GameSceneId.MainMap, "Moving train blocks entry.");
                Services.Unregister<IMapSystem>();
                GameEvents.RaiseWorldChanged(world);
                Require(Read<GameObject>(so, "_unknownTerrain").activeSelf, "Missing map shows an honest placeholder.");
                Require(shade.sprite != null && shade.sprite.name == "carriage_cutaway_v2", "Revised carriage artwork is assigned.");
                passed = true;
                Debug.Log("[T3 CHECK] PASS: scene round-trip, midnight + clock tick, terrain, all weather layers, four hotspots, hidden input, stopped guard, enable cycles and missing map.");
            }
            finally
            {
                interior.HotspotClicked -= onClick;
                if (originalMap != null) Services.Register<IMapSystem>(originalMap);
                else Services.Unregister<IMapSystem>();
                world.HourOfDay = oldHour;
                world.DayCount = oldDay;
                world.Weather = oldWeather;
                world.CurrentHex = oldHex;
                state.Train.Motion = oldMotion;
                manager.TimeFlowing = oldFlow;
                manager.SetScene(oldScene);
                curtain.SetActive(wasCurtainClosed);
                GameEvents.RaiseWorldChanged(world);
                feedback.text = oldFeedback;
                if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
            }
        }

        private static T Read<T>(SerializedObject so, string field) where T : UnityEngine.Object =>
            (T)so.FindProperty(field).objectReferenceValue;

        private static void Click(UnityEngine.UI.Button button)
        {
            Canvas.ForceUpdateCanvases();
            Require(button.IsInteractable() && button.gameObject.activeInHierarchy, button.name + " is interactable.");
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
                button.name + " should be the first raycast target at " + pointer.position +
                "; first hit: " + (hits.Count > 0 ? hits[0].gameObject.name : "none") +
                "; screen: " + Screen.width + "x" + Screen.height + ".");
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static bool ActiveView(SerializedObject so, string field, int expected)
        {
            var array = so.FindProperty(field);
            for (int i = 0; i < array.arraySize; i++)
            {
                var root = (GameObject)array.GetArrayElementAtIndex(i).FindPropertyRelative("Root").objectReferenceValue;
                if (root.activeSelf != (i == expected)) return false;
            }
            return true;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[T3 CHECK] FAIL: " + message);
        }

        private sealed class CheckMap : IMapSystem
        {
            public HexCoord LastHex;
            public string SystemName => "T3CheckMap";
            public void OnRegister(GameManager manager) { }
            public void OnSceneChanged(GameSceneId from, GameSceneId to) { }
            public TerrainType GetTerrain(HexCoord hex)
            { LastHex = hex; return hex.Q == 1 ? TerrainType.Mountain : TerrainType.Forest; }
            public RegionType GetRegion(HexCoord hex) => RegionType.Wilderness;
            public bool IsExplored(HexCoord hex) => true;
            public void RevealAround(HexCoord center, int radius) { }
            public bool TryGetWorldPosition(HexCoord hex, out float x, out float y, out float z)
            { x = y = z = 0f; return false; }
        }
    }
}
