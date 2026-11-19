using Snowrail.Core;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace Snowrail.Interior.EditorTools
{
    /// <summary>Creates only the T3-owned scene. All generated objects remain Inspector-editable.</summary>
    public static class InteriorSceneBuilder
    {
        public const string ScenePath = "Assets/Scripts/Interior/Interior_Codex.unity";
        internal static readonly Color Ink = new Color32(36, 43, 51, 255);
        internal static readonly Color Paper = new Color32(225, 219, 202, 255);
        internal static readonly Color Steel = new Color32(97, 109, 120, 255);
        internal static readonly Color Accent = new Color32(218, 170, 100, 255);

        [MenuItem("Tools/Snowrail/T3/Create cutaway demo scene")]
        public static void Create()
        {
            if (EditorApplication.isPlaying) throw new System.InvalidOperationException("Leave Play mode before creating the scene.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorUtility.DisplayDialog("T3 scene already exists", "Open Interior_Codex.unity. The builder will not overwrite your edits.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new System.InvalidOperationException("Refusing to overwrite " + ScenePath);
            if (TMP_Settings.defaultFontAsset == null)
                throw new System.InvalidOperationException("The project's TMP font is missing.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("T3Camera", typeof(Camera)).GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink;
            camera.orthographic = true;
            camera.transform.position = new Vector3(0, 0, -10);
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).GetComponent<EventSystem>();

            var systems = new GameObject("T3Systems_KeepActive");
            var interior = systems.AddComponent<InteriorSystem>();
            var demo = systems.AddComponent<InteriorDemo>();
            var canvas = new GameObject("T3Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            var stage = Rect("Stage", canvas.transform, 0, 0, 1600, 900);
            stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
            stage.anchoredPosition = Vector2.zero;
            Panel("Background", stage, 0, 0, 1600, 900, Ink);
            Label("Title", stage, "SNOWRAIL / CARRIAGE STUDY", 48, 28, 1000, 42, 30, Paper);
            Label("BuildLabel", stage, "T3  /  CODEX  /  INK STUDY", 1180, 34, 380, 30, 18, Accent);

            var main = Rect("MainMapDemo", stage, 0, 85, 1600, 685);
            Label("MainHeading", main, "MAIN SCENE / TEST MAP", 48, 10, 800, 40, 25, Paper);
            var mainWorld = Label("World", main, "", 48, 58, 1400, 30, 20, Paper);
            var mapSky = Panel("MapSky", main, 48, 115, 1504, 380, new Color32(169, 190, 204, 255));
            mapSky.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var route = new[] { TerrainType.Snowfield, TerrainType.Mountain, TerrainType.Forest };
            var mapViews = new GameObject[route.Length];
            for (int i = 0; i < route.Length; i++)
                mapViews[i] = Scenery(mapSky.transform, route[i], 1504, 380).gameObject;
            var mapShade = Panel("MapNightShade", mapSky.transform, 0, 0, 1504, 380, Color.clear);
            Panel("Track", main, 95, 438, 1410, 10, Ink);
            for (int i = 0; i < 24; i++) Panel("Sleeper", main, 110 + i * 58, 442, 25, 12, Steel);
            Panel("Train", main, 565, 350, 460, 85, Steel);
            for (int i = 0; i < 5; i++) Panel("TrainWindow", main, 590 + i * 85, 370, 55, 28, Paper);
            Label("TrainLabel", main, "PASSENGER 01", 640, 315, 350, 30, 20, Ink);
            var mapTerrain = Label("Terrain", main, "", 48, 510, 1400, 35, 23, Paper);
            Label("MainHint", main, "Use the shared-world controls below, then enter the carriage.\nThis map is a T3 fixture; T1 owns the real main scene.",
                48, 557, 1040, 75, 21, Paper);
            var enter = Button("EnterCarriage", main, "ENTER CARRIAGE  >", 1170, 570, 382, 66);
            UnityEventTools.AddPersistentListener(enter.onClick, demo.Enter);
            eventSystem.firstSelectedGameObject = enter.gameObject;

            var cutaway = Rect("Cutaway", stage, 0, 85, 1600, 685);
            var carriageLabel = Label("Carriage", cutaway, "CARRIAGE / passenger-01", 48, 10, 1080, 38, 25, Paper);
            var leave = Button("ReturnToMap", cutaway, "<  RETURN TO MAP", 1240, 4, 312, 52);
            var worldLabel = Label("World", cutaway, "", 48, 60, 1504, 30, 20, Paper);

            // The artwork has a transparent window; scenery and curtain sit behind its frame/NPCs.
            var carriage = Rect("CarriageSection", cutaway, 92, 110, 1416, 472);
            var sky = Panel("WindowSky", carriage, 374, 128, 595, 109, Color.white);
            sky.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var terrainViews = new GameObject[System.Enum.GetValues(typeof(TerrainType)).Length];
            for (int i = 0; i < terrainViews.Length; i++)
                terrainViews[i] = Scenery(sky.transform, (TerrainType)i, 595, 109).gameObject;
            var unknown = Label("Unmapped", sky.transform, "Scenery awaits Services.Map", 8, 25, 575, 45, 18, Ink).gameObject;
            var sun = Panel("Sun", sky.transform, 510, 12, 20, 20, Accent);
            sun.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var moon = Panel("Moon", sky.transform, 510, 12, 20, 20, Paper);
            moon.sprite = sun.sprite;
            var weatherViews = new GameObject[System.Enum.GetValues(typeof(WeatherType)).Length];
            for (int i = 0; i < weatherViews.Length; i++)
                weatherViews[i] = Weather(sky.transform, (WeatherType)i).gameObject;
            var curtain = Panel("CurtainClosed", sky.transform, 0, 0, 595, 109, Color.white);
            curtain.sprite = LoadArt("curtain_closed");
            var drawing = Panel("CarriageDrawing", carriage, 0, 0, 1416, 472, Color.white);
            drawing.sprite = LoadArt("carriage_cutaway");
            // Same alpha silhouette darkens the carriage without painting a rectangular veil around it.
            var shade = Panel("NightShade", carriage, 0, 0, 1416, 472, Color.clear);
            shade.sprite = drawing.sprite;
            var windowShade = Panel("WindowNightShade", sky.transform, 0, 0, 595, 109, Color.clear);

            var curtainButton = Button("CurtainHotspot", cutaway, "", 466, 238, 595, 109, true);
            var bedButton = Button("BedHotspot", cutaway, "", 157, 344, 243, 117, true);
            var storageButton = Button("StorageHotspot", cutaway, "", 1230, 241, 115, 227, true);
            Label("BedLabel", cutaway, "BED / REST", 157, 583, 250, 30, 19, Accent);
            Label("CurtainLabel", cutaway, "CURTAIN / OPEN OR CLOSE", 620, 583, 390, 30, 19, Accent);
            Label("StorageLabel", cutaway, "STORAGE / ENTER", 1200, 583, 315, 30, 19, Accent);
            var feedback = Label("Feedback", cutaway, "Click the bed, window curtain or storage door. Passengers are illustrated pose placeholders.",
                48, 617, 1504, 28, 19, Paper);

            var storage = Rect("StorageRoom", cutaway, 80, 116, 1440, 480);
            var storageArt = Panel("StorageDrawing", storage, 0, 0, 1440, 480, Color.white);
            storageArt.sprite = LoadArt("storage_room");
            storageArt.raycastTarget = true;
            var storageShade = Panel("StorageNightShade", storage, 0, 0, 1440, 480, Color.clear);
            Label("StorageTitle", storage, "SUPPLY COMPARTMENT", 470, 105, 920, 50, 28, Paper);
            Label("StorageHelp", storage, "Rations, tools and supplies for the journey.", 470, 167, 700, 42, 21, Paper);
            var storageExit = Button("ExitStorage", storage, "<  BACK TO CARRIAGE", 480, 348, 490, 60);
            storage.gameObject.SetActive(false);

            // Reserved integration space, not a second implementation of the shared HUD/hand.
            Panel("SharedHandReservation", stage, 48, 790, 1504, 64, new Color32(48, 57, 66, 255));
            Label("HandReservationLabel", stage, "SHARED HAND / HUD SPACE   -   reserved for T5 + T6", 70, 806, 1440, 35, 20, Paper);
            Control(stage, "Noon", 48, demo.SetNoon);
            Control(stage, "Midnight", 241, demo.SetMidnight);
            Control(stage, "Next weather", 434, demo.NextWeather);
            Control(stage, "Next terrain", 677, demo.NextTerrain);
            Label("ControlHint", stage, "Changes GameManager.State.World\nNo local clock or weather state", 985, 725, 565, 55, 18, Paper);

            var so = new SerializedObject(interior);
            Ref(so, "_cutawayRoot", cutaway.gameObject);
            Ref(so, "_carriageLabel", carriageLabel);
            Ref(so, "_curtainButton", curtainButton);
            Ref(so, "_bedButton", bedButton);
            Ref(so, "_storageButton", storageButton);
            Ref(so, "_storageExitButton", storageExit);
            Ref(so, "_leaveButton", leave);
            Ref(so, "_curtain", curtain.gameObject);
            Ref(so, "_sun", sun.gameObject);
            Ref(so, "_moon", moon.gameObject);
            Ref(so, "_windowShade", windowShade);
            Ref(so, "_storageShade", storageShade);
            Ref(so, "_storageRoom", storage.gameObject);
            Ref(so, "_feedback", feedback);
            Ref(so, "_sky", sky);
            Ref(so, "_nightShade", shade);
            Ref(so, "_worldLabel", worldLabel);
            Ref(so, "_unknownTerrain", unknown);
            BindViews(so.FindProperty("_terrains"), terrainViews, "Terrain");
            BindViews(so.FindProperty("_weatherViews"), weatherViews, "Weather");
            so.ApplyModifiedPropertiesWithoutUndo();
            var demoSo = new SerializedObject(demo);
            Ref(demoSo, "_interior", interior);
            Ref(demoSo, "_mainMap", main.gameObject);
            Ref(demoSo, "_enterButton", enter);
            Ref(demoSo, "_mapSky", mapSky);
            Ref(demoSo, "_mapShade", mapShade);
            Ref(demoSo, "_mapWorldLabel", mainWorld);
            Ref(demoSo, "_mapTerrainLabel", mapTerrain);
            var mapArray = demoSo.FindProperty("_mapScenery");
            mapArray.arraySize = mapViews.Length;
            for (int i = 0; i < mapViews.Length; i++)
            {
                var view = mapArray.GetArrayElementAtIndex(i);
                view.FindPropertyRelative("Root").objectReferenceValue = mapViews[i];
                view.FindPropertyRelative("Terrain").enumValueIndex = (int)route[i];
            }
            demoSo.ApplyModifiedPropertiesWithoutUndo();
            cutaway.gameObject.SetActive(false);
            EditorSceneManager.SaveScene(scene, ScenePath);
            ApplyArtPass();
            Debug.Log("[T3] Created " + ScenePath + ". Press Play, then Enter Carriage.");
        }

        [MenuItem("Tools/Snowrail/T3/Apply revised artwork")]
        public static void ApplyArtPass()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != ScenePath)
                throw new System.InvalidOperationException("Open Interior_Codex in Edit mode first.");
            var stage = GameObject.Find("T3Canvas/Stage").transform;
            var cutaway = stage.Find("Cutaway");
            // After the carriage pass, the passenger room lives under Carriages/passenger-01.
            var room = cutaway.Find("Carriages/" + InteriorCarriageBuilder.PassengerId);
            if (room == null) room = cutaway;
            var carriage = room.Find("CarriageSection");
            var sky = carriage.Find("WindowSky");
            var main = stage.Find("MainMapDemo");
            var interior = Object.FindObjectOfType<InteriorSystem>();
            var demo = Object.FindObjectOfType<InteriorDemo>();

            stage.Find("Background").GetComponent<UnityEngine.UI.Image>().color = new Color32(25, 29, 33, 255);
            RestyleLabel(stage.Find("Title"), "SNOWRAIL", 26);
            foreach (string name in new[] { "BuildLabel", "HandReservationLabel", "ControlHint" })
                stage.Find(name).gameObject.SetActive(false);
            Place(cutaway, 0, 74, 1600, 700);
            RestyleLabel(cutaway.Find("Carriage"), "Passenger carriage", 22);
            Place(cutaway.Find("Carriage"), 48, 0, 1000, 34);
            Place(cutaway.Find("World"), 48, 39, 1200, 28);
            cutaway.Find("World").GetComponent<TMP_Text>().fontSize = 18;
            Place(cutaway.Find("ReturnToMap"), 1280, 0, 272, 44);
            RestyleButton(cutaway.Find("ReturnToMap"), "<  Outside");
            Place(carriage, 60, 77, 1480, 592);
            foreach (string name in new[] { "CarriageDrawing", "NightShade" })
            {
                Place(carriage.Find(name), 0, 0, 1480, 592);
                carriage.Find(name).GetComponent<UnityEngine.UI.Image>().sprite = LoadArt("carriage_cutaway_v2");
            }
            Place(sky, 416, 211, 602, 154);
            foreach (TerrainType terrain in System.Enum.GetValues(typeof(TerrainType)))
            {
                var view = sky.Find(terrain.ToString());
                view.localScale = new Vector3(602f / 595f, 154f / 109f, 1f);
                var panorama = view.GetComponentInChildren<UnityEngine.UI.RawImage>(true);
                if (panorama != null) FitPanorama(panorama, 602, 154);
            }
            foreach (WeatherType weather in System.Enum.GetValues(typeof(WeatherType)))
            {
                sky.Find(weather.ToString()).localScale = new Vector3(602f / 715f, 154f / 130f, 1f);
                foreach (var flake in sky.Find(weather.ToString()).GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    if (flake.name == "Precipitation")
                    {
                        flake.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
                        flake.color = new Color(1f, 1f, 1f, 0.65f);
                    }
            }
            Place(sky.Find("CurtainClosed"), 0, -23, 602, 200.67f);
            Place(sky.Find("WindowNightShade"), 0, 0, 602, 154);
            Place(sky.Find("Sun"), 536, 15, 18, 18);
            Place(sky.Find("Moon"), 536, 15, 18, 18);
            RestyleLabel(sky.Find("Unmapped"), "Beyond the tracks", 18);
            sky.Find("CurtainClosed").gameObject.SetActive(false);
            var lamp = carriage.Find("Lantern");
            if (lamp == null) lamp = Panel("Lantern", carriage, 676, 179, 120, 120, Color.white).transform;
            lamp.GetComponent<UnityEngine.UI.Image>().sprite = LoadArt("lantern");
            lamp.SetAsLastSibling();

            Place(room.Find("BedHotspot"), 112, 430, 290, 171);
            Place(room.Find("CurtainHotspot"), 476, 288, 602, 154);
            Place(room.Find("StorageHotspot"), 1260, 270, 134, 335);
            Place(room.Find("BedLabel"), 155, 652, 260, 32);
            Place(room.Find("CurtainLabel"), 695, 652, 260, 32);
            Place(room.Find("StorageLabel"), 1260, 652, 260, 32);
            RestyleHotspot(room, "Bed", "Rest");
            RestyleHotspot(room, "Curtain", "Curtain");
            RestyleHotspot(room, "Storage", "Supplies");
            Place(cutaway.Find("Feedback"), 48, 696, 1504, 28);
            RestyleLabel(cutaway.Find("Feedback"), "", 17);

            var storage = cutaway.Find("StorageRoom");
            Place(storage, 40, 83, 1520, 612);
            var backdrop = storage.GetComponent<UnityEngine.UI.Image>();
            if (backdrop == null) backdrop = storage.gameObject.AddComponent<UnityEngine.UI.Image>();
            backdrop.color = new Color32(25, 29, 33, 255);
            backdrop.raycastTarget = true;
            Place(storage.Find("StorageDrawing"), 20, 47, 1480, 493.33f);
            Place(storage.Find("StorageNightShade"), 20, 47, 1480, 493.33f);
            storage.Find("StorageNightShade").GetComponent<UnityEngine.UI.Image>().sprite = LoadArt("storage_room");
            Place(storage.Find("StorageTitle"), 40, 0, 780, 36);
            RestyleLabel(storage.Find("StorageTitle"), "Supply compartment", 22);
            storage.Find("StorageHelp").gameObject.SetActive(false);
            Place(storage.Find("ExitStorage"), 1170, 552, 310, 44);
            RestyleButton(storage.Find("ExitStorage"), "<  Back to carriage");

            RestyleLabel(main.Find("MainHeading"), "The frozen railway", 22);
            main.Find("World").GetComponent<TMP_Text>().fontSize = 18;
            foreach (Transform child in main)
                if (child.name == "Sleeper" || child.name == "TrainWindow" || child.name == "TrainLabel" ||
                    child.name == "Track" || child.name == "MainHint" || child.name == "Terrain") child.gameObject.SetActive(false);
            var train = main.Find("Train").GetComponent<UnityEngine.UI.Image>();
            Place(train.transform, 550, 120, 500, 430);
            train.sprite = LoadArt("map_train");
            train.preserveAspect = true;
            train.color = Color.white;
            foreach (var panorama in main.GetComponentsInChildren<UnityEngine.UI.RawImage>(true)) FitPanorama(panorama, 1504, 380);
            Place(main.Find("EnterCarriage"), 1220, 576, 332, 52);
            RestyleButton(main.Find("EnterCarriage"), "Enter carriage  >");

            Place(stage.Find("SharedHandReservation"), 48, 810, 1504, 1);
            stage.Find("SharedHandReservation").GetComponent<UnityEngine.UI.Image>().color = new Color(0.5f, 0.5f, 0.5f, 0.2f);
            var controls = stage.Find("WorldControls");
            if (controls == null) controls = Rect("WorldControls", stage, 48, 837, 1080, 40);
            var controlNames = new[] { "Noon", "Midnight", "Nextweather", "Nextterrain" };
            for (int i = 0; i < controlNames.Length; i++)
            {
                var button = controls.Find(controlNames[i]) ?? stage.Find(controlNames[i]);
                button.SetParent(controls, false);
                Place(button, i * 225, 0, 210, 38);
                RestyleButton(button, button.GetComponentInChildren<TMP_Text>().text);
            }
            controls.gameObject.SetActive(false);
            if (stage.Find("WorldControlsToggle") == null)
            {
                var toggle = Button("WorldControlsToggle", stage, "World controls", 1310, 837, 242, 38);
                UnityEventTools.AddPersistentListener(toggle.onClick, demo.ToggleWorldControls);
                RestyleButton(toggle.transform, "World controls");
            }
            var demoSo = new SerializedObject(demo);
            Ref(demoSo, "_worldControls", controls.gameObject);
            demoSo.ApplyModifiedPropertiesWithoutUndo();
            var so = new SerializedObject(interior);
            so.FindProperty("_nightOpacity").floatValue = 0.46f;
            so.FindProperty("_curtainInitiallyClosed").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            InteriorCarriageBuilder.Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[T3] Revised artwork applied and scene saved.");
        }

        internal static void Place(Transform target, float x, float y, float width, float height)
        {
            var rect = (RectTransform)target;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void FitPanorama(UnityEngine.UI.RawImage panorama, float width, float height)
        {
            var uv = panorama.uvRect;
            float fraction = Mathf.Min(1f, width / height / (panorama.texture.width * 3f / panorama.texture.height));
            panorama.uvRect = new UnityEngine.Rect((1f - fraction) / 2f, uv.y, fraction, 1f / 3f);
        }

        private static void RestyleLabel(Transform target, string text, float size)
        {
            var label = target.GetComponent<TMP_Text>();
            label.text = text;
            label.fontSize = size;
        }

        internal static void RestyleButton(Transform target, string text)
        {
            target.GetComponent<UnityEngine.UI.Image>().color = new Color32(62, 64, 61, 255);
            var label = target.GetComponentInChildren<TMP_Text>();
            label.text = text;
            label.fontSize = 18;
            label.color = Paper;
            Place(label.transform, 8, 0, ((RectTransform)target).sizeDelta.x - 16, ((RectTransform)target).sizeDelta.y);
        }

        private static void RestyleHotspot(Transform cutaway, string name, string text)
        {
            var button = cutaway.Find(name + "Hotspot").GetComponent<UnityEngine.UI.Button>();
            button.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            button.GetComponent<UnityEngine.UI.Outline>().enabled = false;
            var label = cutaway.Find(name + "Label").GetComponent<TMP_Text>();
            label.text = text;
            label.fontSize = 19;
            button.targetGraphic = label;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.65f);
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = Accent;
            button.colors = colors;
        }

        internal static RectTransform Scenery(Transform parent, TerrainType terrain, float width, float height)
        {
            var root = Rect(terrain.ToString(), parent, 0, 0, width, height);
            if (terrain == TerrainType.Snowfield || terrain == TerrainType.Mountain || terrain == TerrainType.Forest)
            {
                var panorama = Rect("DrawnScenery", root, 0, 0, width, height).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                const string atlasPath = "Assets/Art/Interior/window_scenery.png";
                var atlasImporter = (TextureImporter)AssetImporter.GetAtPath(atlasPath);
                if (atlasImporter.mipmapEnabled || atlasImporter.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    atlasImporter.mipmapEnabled = false;
                    atlasImporter.npotScale = TextureImporterNPOTScale.None;
                    atlasImporter.textureCompression = TextureImporterCompression.Uncompressed;
                    atlasImporter.wrapMode = TextureWrapMode.Clamp;
                    atlasImporter.SaveAndReimport();
                }
                panorama.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
                int row = terrain == TerrainType.Forest ? 0 : terrain == TerrainType.Mountain ? 1 : 2;
                panorama.uvRect = new UnityEngine.Rect(0, row / 3f, 1, 1f / 3f);
                panorama.raycastTarget = false;
                return root;
            }
            var horizon = new Color32(119, 139, 153, 255);
            Panel("SnowGround", root, 0, height * 0.76f, width, height * 0.24f, Paper);
            if (terrain == TerrainType.Ruins || terrain == TerrainType.IndustrialSite || terrain == TerrainType.Station)
                for (int i = 0; i < 5; i++)
                {
                    float h = height * (0.25f + (i % 3) * 0.12f);
                    Panel("Building", root, 45 + i * width / 5.5f, height * 0.76f - h, width / 9, h, horizon);
                    if (terrain == TerrainType.IndustrialSite) Panel("Chimney", root, 60 + i * width / 5.5f, height * 0.1f, 12, height * 0.65f, Steel);
                }
            else if (terrain == TerrainType.Ice || terrain == TerrainType.Water)
                Panel("Lake", root, 0, height * 0.72f, width, height * 0.25f, terrain == TerrainType.Ice ? (Color)new Color32(164, 198, 208, 255) : Steel);
            else if (terrain == TerrainType.Rail)
                for (int i = 0; i < 16; i++) Panel("RailSleeper", root, i * width / 16, height * 0.79f, width / 26, 8, Steel);
            return root;
        }

        internal static RectTransform Weather(Transform parent, WeatherType weather)
        {
            var root = Rect(weather.ToString(), parent, 0, 0, 715, 130);
            if (weather == WeatherType.LightSnow || weather == WeatherType.Snowstorm || weather == WeatherType.Blizzard || weather == WeatherType.Hail)
            {
                int count = weather == WeatherType.LightSnow ? 14 : 42;
                for (int i = 0; i < count; i++)
                {
                    float size = weather == WeatherType.Hail ? 7 : 3;
                    var flake = Panel("Precipitation", root, (i * 127) % 705, (i * 37) % 122, size,
                        weather == WeatherType.Blizzard ? 19 : size, Color.white);
                    flake.rectTransform.localRotation = Quaternion.Euler(0, 0, weather == WeatherType.Blizzard ? -35 : 0);
                }
            }
            if (weather == WeatherType.IceFog || weather == WeatherType.Blizzard)
                Panel("Mist", root, 0, 0, 715, 130, new Color(0.81f, 0.85f, 0.89f, 0.55f));
            if (weather == WeatherType.Aurora)
                for (int i = 0; i < 5; i++)
                    Panel("AuroraRibbon", root, i * 135, 12 + i % 2 * 12, 165, 10, new Color(0.4f, 0.8f, 0.65f, 0.7f));
            return root;
        }

        internal static Sprite LoadArt(string name)
        {
            string path = "Assets/Art/Interior/" + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new System.InvalidOperationException("Missing artwork: " + path);
            if (importer.textureType != TextureImporterType.Sprite || importer.textureShape != TextureImporterShape.Texture2D)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 4096;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new System.InvalidOperationException("Artwork did not import as a 2D sprite: " + path);
            return sprite;
        }

        private static void Control(Transform parent, string text, float x, UnityAction action)
        {
            var button = Button(text.Replace(" ", ""), parent, text, x, 747, text.StartsWith("Next") ? 225 : 175, 38);
            UnityEventTools.AddPersistentListener(button.onClick, action);
        }

        internal static void Ref(SerializedObject so, string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
        internal static void BindViews(SerializedProperty array, GameObject[] roots, string enumName)
        {
            array.arraySize = roots.Length;
            for (int i = 0; i < roots.Length; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative(enumName).enumValueIndex = i;
                element.FindPropertyRelative("Root").objectReferenceValue = roots[i];
            }
        }

        internal static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        internal static UnityEngine.UI.Image Panel(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static TMP_Text Label(string name, Transform parent, string text, float x, float y, float w, float h, float size, Color color)
        {
            var label = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            return label;
        }

        internal static UnityEngine.UI.Button Button(string name, Transform parent, string text,
            float x, float y, float w, float h, bool hotspot = false)
        {
            var image = Panel(name, parent, x, y, w, h, hotspot ? Color.white : Accent);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = hotspot ? new Color(1f, 1f, 1f, 0f) : Color.white;
            colors.highlightedColor = new Color(1f, 0.9f, 0.72f, hotspot ? 0.18f : 1f);
            colors.selectedColor = colors.highlightedColor;
            if (hotspot) colors.pressedColor = new Color(1f, 0.8f, 0.5f, 0.3f);
            button.colors = colors;
            if (hotspot)
            {
                // Transparent fill keeps the object visible; outline exposes hover and keyboard focus.
                var outline = image.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = Accent;
                outline.effectDistance = new Vector2(2, -2);
            }
            else
            {
                var label = Label("Label", image.transform, text, 12, 0, w - 24, h, 20, Ink);
                label.alignment = TextAlignmentOptions.Center;
            }
            return button;
        }
    }
}
