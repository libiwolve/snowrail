using System.Collections.Generic;
using Snowrail.Core;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Snowrail.Interior.EditorTools.InteriorSceneBuilder;
using Frac = UnityEngine.Rect;

namespace Snowrail.Interior.EditorTools
{
    /// <summary>
    /// Adds the locomotive, crew bunks and rear locomotive around the passenger carriage.
    /// Each carriage uses its PNG from Assets/Art/Interior when present, otherwise a grey-box stand-in.
    /// Rerunning rebuilds the generated carriages; the passenger carriage is only regrouped.
    /// Layout fractions below are the contract the image prompts in README.md follow.
    /// </summary>
    public static class InteriorCarriageBuilder
    {
        public const string PassengerId = "passenger-01";
        public const string LocomotiveId = "locomotive";
        public const string BunksId = "bunks";
        public const string RearId = "reverse-locomotive";
        // Same drawing rectangle as the passenger carriage inside Cutaway (2.5:1).
        private const float SX = 60, SY = 77, W = 1480, H = 592, CaptionY = 652;

        // Locomotive layout, fractions of the drawing (x0, y0, x1, y1), measured from the generated art.
        private static readonly Frac LocoWindow = R(0.08f, 0.29f, 0.255f, 0.50f);
        private static readonly Frac LocoCoal = R(0.05f, 0.55f, 0.25f, 0.88f);
        private static readonly Frac LocoGauge = R(0.32f, 0.25f, 0.46f, 0.49f);
        private static readonly Frac LocoFirebox = R(0.32f, 0.52f, 0.46f, 0.84f);
        private static readonly Frac LocoFireMouth = R(0.34f, 0.57f, 0.385f, 0.82f);
        private static readonly Frac LocoBackhead = R(0.275f, 0.22f, 0.48f, 0.88f);
        // Crew bunks layout.
        private static readonly Frac BunkWindow = R(0.36f, 0.23f, 0.52f, 0.45f);
        private static readonly Frac[] Bunks = { R(0.05f, 0.28f, 0.34f, 0.53f), R(0.05f, 0.59f, 0.34f, 0.81f), R(0.67f, 0.55f, 0.95f, 0.81f) };
        private static readonly Frac Stove = R(0.52f, 0.47f, 0.64f, 0.89f);

        private static readonly Color Wood = new Color32(96, 84, 70, 255);
        private static readonly Color DarkWood = new Color32(64, 56, 48, 255);
        private static readonly Color Iron = new Color32(66, 74, 84, 255);
        private static readonly Color Wool = new Color32(150, 148, 140, 255);
        private static readonly Color Slate = new Color32(78, 92, 110, 255);
        private static readonly Color Frost = new Color(0.55f, 0.68f, 0.85f, 0.75f);

        private sealed class Window
        {
            public UnityEngine.UI.Image Sky, Shade;
            public GameObject Sun, Moon, Unknown;
            public GameObject[] Terrains, Weathers;
        }

        private sealed class Carriage
        {
            public string Id, Title, Short;
            public GameObject Root, Locked;
            public UnityEngine.UI.Image Shade;
            public UnityEngine.UI.Button Strip;
            public bool Reverse;
            public readonly List<(string id, UnityEngine.UI.Button button, string message)> Hotspots =
                new List<(string, UnityEngine.UI.Button, string)>();
            public readonly List<Window> Windows = new List<Window>();
        }

        [MenuItem("Tools/Snowrail/T3/Rebuild train carriages")]
        public static void Rebuild()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != ScenePath)
                throw new System.InvalidOperationException("Open Interior_Codex in Edit mode first.");
            Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[T3] Train carriages rebuilt and scene saved.");
        }

        // Batch entry: -executeMethod Snowrail.Interior.EditorTools.InteriorCarriageBuilder.RunBatch
        public static void RunBatch()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Rebuild();
            EditorApplication.Exit(0);
        }

        internal static void Apply()
        {
            var stage = GameObject.Find("T3Canvas/Stage").transform;
            var cutaway = stage.Find("Cutaway");
            var interior = Object.FindObjectOfType<InteriorSystem>();
            var demo = Object.FindObjectOfType<InteriorDemo>();

            var carriages = cutaway.Find("Carriages");
            if (carriages == null) carriages = Rect("Carriages", cutaway, 0, 0, 1600, 700);
            if (cutaway.Find("CarriageSection") != null)
                carriages.SetSiblingIndex(cutaway.Find("CarriageSection").GetSiblingIndex());
            foreach (string id in new[] { LocomotiveId, BunksId, RearId })
                if (carriages.Find(id) != null) Object.DestroyImmediate(carriages.Find(id).gameObject);
            foreach (string name in new[] { "TrainStrip", "PreviousCarriage", "NextCarriage" })
                if (cutaway.Find(name) != null) Object.DestroyImmediate(cutaway.Find(name).gameObject);

            var passenger = Passenger(cutaway, carriages);
            var loco = Locomotive(carriages, out var fireGlow);
            var bunks = CrewBunks(carriages, out var bunkViews);
            var rear = RearLocomotive(carriages);
            var train = new[] { loco, passenger, bunks, rear };

            // Header: a strip of the whole train beside the carriage title.
            Place(cutaway.Find("Carriage"), 48, 0, 560, 34);
            var strip = Rect("TrainStrip", cutaway, 620, 2, 640, 34);
            for (int i = 0; i < train.Length; i++)
            {
                train[i].Strip = Button("Car_" + train[i].Id, strip, train[i].Short, i * 162, 0, 152, 32);
                RestyleButton(train[i].Strip.transform, train[i].Short);
                train[i].Strip.GetComponentInChildren<TMP_Text>().alignment = TextAlignmentOptions.Center;
                train[i].Strip.GetComponentInChildren<TMP_Text>().fontSize = 16;
            }
            // Footer: gangway doors to the neighbouring carriages, beside the feedback line.
            Place(cutaway.Find("Feedback"), 48, 696, 930, 28);
            var previous = Button("PreviousCarriage", cutaway, "", 996, 690, 272, 40);
            RestyleButton(previous.transform, "<");
            previous.GetComponentInChildren<TMP_Text>().alignment = TextAlignmentOptions.MidlineLeft;
            var next = Button("NextCarriage", cutaway, "", 1280, 690, 272, 40);
            RestyleButton(next.transform, ">");
            next.GetComponentInChildren<TMP_Text>().alignment = TextAlignmentOptions.MidlineRight;
            cutaway.Find("StorageRoom").SetAsLastSibling();

            var so = new SerializedObject(interior);
            Ref(so, "_previousButton", previous);
            Ref(so, "_nextButton", next);
            Ref(so, "_fireGlow", fireGlow);
            so.FindProperty("_defaultCarriageId").stringValue = PassengerId;
            var array = so.FindProperty("_carriages");
            array.arraySize = train.Length;
            for (int i = 0; i < train.Length; i++) Write(array.GetArrayElementAtIndex(i), train[i]);
            var bunkArray = so.FindProperty("_bunks");
            bunkArray.arraySize = bunkViews.Length;
            for (int i = 0; i < bunkViews.Length; i++)
            {
                var element = bunkArray.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("Button").objectReferenceValue = bunkViews[i].button;
                element.FindPropertyRelative("Sleeper").objectReferenceValue = bunkViews[i].sleeper;
                element.FindPropertyRelative("NameLabel").objectReferenceValue = bunkViews[i].label;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // Demo-only control for the locked rear locomotive.
            var controls = stage.Find("WorldControls");
            if (controls != null && controls.Find("Reverseloco") == null)
            {
                var toggle = Button("Reverseloco", controls, "Reverse loco", 900, 0, 210, 38);
                RestyleButton(toggle.transform, "Reverse loco");
                UnityEventTools.AddPersistentListener(toggle.onClick, demo.ToggleReverseLocomotive);
                ((RectTransform)controls).sizeDelta = new Vector2(1120, 40);
            }
            foreach (var c in train) c.Root.SetActive(c.Id == PassengerId);
        }

        private static Carriage Passenger(Transform cutaway, Transform carriages)
        {
            var group = carriages.Find(PassengerId);
            if (group == null) group = Rect(PassengerId, carriages, 0, 0, 1600, 700);
            foreach (string name in new[] { "CarriageSection", "BedHotspot", "CurtainHotspot", "StorageHotspot",
                         "BedLabel", "CurtainLabel", "StorageLabel" })
                if (cutaway.Find(name) != null) cutaway.Find(name).SetParent(group, false);
            return new Carriage
            {
                Id = PassengerId, Title = "Passenger carriage", Short = "Passenger", Root = group.gameObject,
                Shade = group.Find("CarriageSection/NightShade").GetComponent<UnityEngine.UI.Image>()
            };
        }

        private static Carriage Locomotive(Transform carriages, out UnityEngine.UI.Image fireGlow)
        {
            var c = new Carriage { Id = LocomotiveId, Title = "Locomotive cab", Short = "Locomotive" };
            var group = Rect(LocomotiveId, carriages, 0, 0, 1600, 700);
            c.Root = group.gameObject;
            var section = Section(group, "CarriageSection", false);
            c.Shade = Body(section, "carriage_locomotive", LocoWindow, c.Windows, LocoGreybox);
            fireGlow = Box(section, "FireGlow", LocoFireMouth, Accent);
            fireGlow.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            c.Hotspots.Add(("coal", Hotspot(group, "Coal", "Coal", LocoCoal, false),
                "The coal bunker. Fuel comes from the train's stores."));
            c.Hotspots.Add((InteriorSystem.GaugeHotspot, Hotspot(group, "Gauge", "Gauges", LocoGauge, true), ""));
            c.Hotspots.Add(("firebox", Hotspot(group, "Firebox", "Firebox", LocoFirebox, false),
                "The firebox roars. Keep it fed or the boiler goes cold."));
            return c;
        }

        private static Carriage CrewBunks(Transform carriages,
            out (UnityEngine.UI.Button button, GameObject sleeper, TMP_Text label)[] bunks)
        {
            var c = new Carriage { Id = BunksId, Title = "Crew bunks", Short = "Crew bunks" };
            var group = Rect(BunksId, carriages, 0, 0, 1600, 700);
            c.Root = group.gameObject;
            var section = Section(group, "CarriageSection", false);
            var sleeperArt = TryArt("bunk_sleeper");
            c.Shade = Body(section, "carriage_bunks", BunkWindow, c.Windows, BunksGreybox, s =>
            {
                // Sleepers sit under the night shade so they darken with the room.
                for (int i = 0; i < Bunks.Length; i++)
                {
                    var b = Bunks[i];
                    var sleeper = Box(s, "Sleeper" + (i + 1), R(b.xMin + 0.02f, b.yMin + (b.height * 0.12f),
                        b.xMax - 0.05f, b.yMin + (b.height * 0.62f)), sleeperArt != null ? Color.white : Wool);
                    sleeper.sprite = sleeperArt != null ? sleeperArt : AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
                    sleeper.preserveAspect = sleeperArt != null;
                }
            });
            bunks = new (UnityEngine.UI.Button, GameObject, TMP_Text)[Bunks.Length];
            for (int i = 0; i < Bunks.Length; i++)
            {
                var button = Hotspot(group, "Bunk" + (i + 1), "Empty bunk", Bunks[i], true);
                bunks[i] = (button, section.Find("Sleeper" + (i + 1)).gameObject, (TMP_Text)button.targetGraphic);
            }
            c.Hotspots.Add(("stove", Hotspot(group, "Stove", "Stove", Stove, false),
                "The stove ticks with heat. Everyone crowds a little closer."));
            return c;
        }

        // The rear engine reuses the locomotive drawing, mirrored to face backwards.
        private static Carriage RearLocomotive(Transform carriages)
        {
            var c = new Carriage { Id = RearId, Title = "Rear locomotive", Short = "Rear engine", Reverse = true };
            var group = Rect(RearId, carriages, 0, 0, 1600, 700);
            c.Root = group.gameObject;
            var section = Section(group, "CarriageSection", true);
            c.Shade = Body(section, "carriage_locomotive", LocoWindow, c.Windows, LocoGreybox);
            // RectMask2D clips everything under a negative scale, so the window stays unmirrored.
            var sky = section.Find("WindowSky");
            bool hasArt = section.Find("CarriageDrawing").GetComponent<UnityEngine.UI.Image>().enabled;
            sky.SetParent(group, false);
            if (hasArt) sky.SetSiblingIndex(section.GetSiblingIndex());
            Place(sky, SX + (1f - LocoWindow.xMax) * W, SY + LocoWindow.yMin * H, LocoWindow.width * W, LocoWindow.height * H);
            c.Hotspots.Add(("reverse_controls", Hotspot(group, "ReverseControls", "Reverse controls", Mirror(LocoBackhead), false),
                "The reverse regulator turns. The train can run backward."));

            var overlay = Rect("FrozenOverlay", group, 0, 0, 1600, 700);
            var frost = Section(overlay, "Frost", true);
            var art = TryArt("carriage_locomotive");
            var ice = Box(frost, "Ice", art != null ? R(0, 0, 1, 1) : R(0, 0.06f, 1, 0.94f), Frost);
            ice.sprite = art;
            var label = Label("FrozenLabel", overlay, "Frozen shut", SX, SY + 250, W, 60, 34, Paper);
            label.alignment = TextAlignmentOptions.Center;
            c.Locked = overlay.gameObject;
            return c;
        }

        /// <summary>Builds window, drawing (or grey box), extras and night shade in the right draw order.</summary>
        private static UnityEngine.UI.Image Body(RectTransform section, string artName, Frac window, List<Window> windows,
            System.Action<RectTransform> greybox, System.Action<RectTransform> beforeShade = null)
        {
            var art = TryArt(artName);
            // Real art has a transparent aperture, so its window sits behind the drawing.
            if (art != null) windows.Add(SceneryWindow(section, window));
            var drawing = Box(section, "CarriageDrawing", R(0, 0, 1, 1), Color.white);
            drawing.sprite = art;
            drawing.enabled = art != null;
            if (art == null)
            {
                var grey = Rect("Greybox", section, 0, 0, W, H);
                greybox(grey);
            }
            beforeShade?.Invoke(section);
            var shade = Box(section, "NightShade", art != null ? R(0, 0, 1, 1) : R(0, 0.06f, 1, 0.94f), Color.clear);
            shade.sprite = art;
            if (art == null)
            {
                Box(section, "WindowFrame", R(window.xMin - 0.006f, window.yMin - 0.012f, window.xMax + 0.006f, window.yMax + 0.012f), Ink);
                windows.Add(SceneryWindow(section, window));
            }
            return shade;
        }

        private static void LocoGreybox(RectTransform g)
        {
            Box(g, "Cab", R(0.01f, 0.10f, 0.46f, 0.90f), Wood, true);
            Box(g, "Boiler", R(0.45f, 0.24f, 0.97f, 0.80f), Iron, true);
            for (int i = 0; i < 4; i++) Box(g, "Band", R(0.55f + i * 0.11f, 0.24f, 0.565f + i * 0.11f, 0.80f), Steel);
            Box(g, "Smokestack", R(0.86f, 0.02f, 0.92f, 0.24f), Iron, true);
            Box(g, "Roof", R(0.0f, 0.06f, 0.47f, 0.12f), Steel, true);
            Box(g, "Floor", R(0.0f, 0.88f, 1.0f, 0.94f), Ink);
            Box(g, "Coal", LocoCoal, new Color32(40, 40, 44, 255), true);
            Box(g, "Backhead", LocoBackhead, DarkWood, true);
            var gauge = Box(g, "Gauge", R(0.32f, 0.17f, 0.40f, 0.33f), Paper, true);
            gauge.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            gauge.preserveAspect = true;
            Box(g, "FireboxDoor", LocoFirebox, Ink, true);
        }

        private static void BunksGreybox(RectTransform g)
        {
            Box(g, "Walls", R(0.0f, 0.08f, 1.0f, 0.92f), Wood, true);
            Box(g, "Roof", R(0.0f, 0.04f, 1.0f, 0.10f), Steel, true);
            Box(g, "Floor", R(0.0f, 0.90f, 1.0f, 0.96f), Ink);
            foreach (var b in Bunks)
            {
                Box(g, "BunkFrame", b, DarkWood, true);
                Box(g, "Mattress", R(b.xMin + 0.01f, b.yMin + b.height * 0.45f, b.xMax - 0.01f, b.yMax - b.height * 0.12f), Slate);
            }
            Box(g, "Stove", Stove, new Color32(45, 45, 48, 255), true);
            Box(g, "Stovepipe", R(0.565f, 0.08f, 0.595f, 0.42f), Iron, true);
            Box(g, "StoveFire", R(0.55f, 0.66f, 0.61f, 0.76f), Accent);
        }

        private static Window SceneryWindow(RectTransform section, Frac f)
        {
            float x = f.xMin * W, y = f.yMin * H, w = f.width * W, h = f.height * H;
            var sky = Panel("WindowSky", section, x, y, w, h, Color.white);
            sky.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var window = new Window { Sky = sky };
            var terrains = System.Enum.GetValues(typeof(TerrainType));
            window.Terrains = new GameObject[terrains.Length];
            foreach (TerrainType terrain in terrains)
            {
                var view = Scenery(sky.transform, terrain, w, h);
                var panorama = view.GetComponentInChildren<UnityEngine.UI.RawImage>(true);
                if (panorama != null) FitPanorama(panorama, w, h);
                window.Terrains[(int)terrain] = view.gameObject;
            }
            window.Unknown = Label("Unmapped", sky.transform, "Beyond the tracks", 6, 0, w - 12, h, 14, Ink).gameObject;
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var sun = Panel("Sun", sky.transform, w - 26, 10, 14, 14, Accent);
            var moon = Panel("Moon", sky.transform, w - 26, 10, 14, 14, Paper);
            sun.sprite = moon.sprite = knob;
            window.Sun = sun.gameObject;
            window.Moon = moon.gameObject;
            var weathers = System.Enum.GetValues(typeof(WeatherType));
            window.Weathers = new GameObject[weathers.Length];
            foreach (WeatherType weather in weathers)
            {
                var view = Weather(sky.transform, weather);
                view.localScale = new Vector3(w / 715f, h / 130f, 1f);
                foreach (var flake in view.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    if (flake.name == "Precipitation")
                    {
                        flake.sprite = knob;
                        flake.color = new Color(1f, 1f, 1f, 0.65f);
                    }
                window.Weathers[(int)weather] = view.gameObject;
            }
            window.Shade = Panel("WindowNightShade", sky.transform, 0, 0, w, h, Color.clear);
            return window;
        }

        /// <summary>Invisible hit area with a hover/focus caption, matching the passenger carriage hotspots.</summary>
        private static UnityEngine.UI.Button Hotspot(Transform group, string name, string caption, Frac f, bool captionAbove)
        {
            var button = Button(name + "Hotspot", group, "", SX + f.xMin * W, SY + f.yMin * H, f.width * W, f.height * H, true);
            button.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            button.GetComponent<UnityEngine.UI.Outline>().enabled = false;
            float labelY = captionAbove ? SY + f.yMin * H - 30 : CaptionY;
            var label = Label(name + "Label", group, caption, SX + f.center.x * W - 140, labelY, 280, 30,
                captionAbove ? 17 : 19, captionAbove ? Paper : Accent);
            label.alignment = TextAlignmentOptions.Center;
            button.targetGraphic = label;
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.65f);
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = Accent;
            button.colors = colors;
            return button;
        }

        private static RectTransform Section(Transform parent, string name, bool mirrored)
        {
            var section = Rect(name, parent, SX, SY, W, H);
            if (!mirrored) return section;
            section.pivot = new Vector2(0.5f, 0.5f);
            section.anchoredPosition = new Vector2(SX + W / 2f, -(SY + H / 2f));
            section.localScale = new Vector3(-1f, 1f, 1f);
            return section;
        }

        private static UnityEngine.UI.Image Box(Transform parent, string name, Frac f, Color color, bool inked = false)
        {
            var image = Panel(name, parent, f.xMin * W, f.yMin * H, f.width * W, f.height * H, color);
            if (inked)
            {
                var outline = image.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectColor = Ink;
                outline.effectDistance = new Vector2(3, -3);
            }
            return image;
        }

        private static void Write(SerializedProperty e, Carriage c)
        {
            e.FindPropertyRelative("Id").stringValue = c.Id;
            e.FindPropertyRelative("Title").stringValue = c.Title;
            e.FindPropertyRelative("Root").objectReferenceValue = c.Root;
            e.FindPropertyRelative("NightShade").objectReferenceValue = c.Shade;
            e.FindPropertyRelative("StripButton").objectReferenceValue = c.Strip;
            e.FindPropertyRelative("RequiresReverseLocomotive").boolValue = c.Reverse;
            e.FindPropertyRelative("LockedOverlay").objectReferenceValue = c.Locked;
            var hotspots = e.FindPropertyRelative("Hotspots");
            hotspots.arraySize = c.Hotspots.Count;
            for (int i = 0; i < c.Hotspots.Count; i++)
            {
                var h = hotspots.GetArrayElementAtIndex(i);
                h.FindPropertyRelative("Id").stringValue = c.Hotspots[i].id;
                h.FindPropertyRelative("Button").objectReferenceValue = c.Hotspots[i].button;
                h.FindPropertyRelative("Message").stringValue = c.Hotspots[i].message;
            }
            var windows = e.FindPropertyRelative("Windows");
            windows.arraySize = c.Windows.Count;
            for (int i = 0; i < c.Windows.Count; i++)
            {
                var w = windows.GetArrayElementAtIndex(i);
                w.FindPropertyRelative("Sky").objectReferenceValue = c.Windows[i].Sky;
                w.FindPropertyRelative("Shade").objectReferenceValue = c.Windows[i].Shade;
                w.FindPropertyRelative("Sun").objectReferenceValue = c.Windows[i].Sun;
                w.FindPropertyRelative("Moon").objectReferenceValue = c.Windows[i].Moon;
                w.FindPropertyRelative("Unknown").objectReferenceValue = c.Windows[i].Unknown;
                BindViews(w.FindPropertyRelative("Terrains"), c.Windows[i].Terrains, "Terrain");
                BindViews(w.FindPropertyRelative("Weathers"), c.Windows[i].Weathers, "Weather");
            }
        }

        private static Sprite TryArt(string name) =>
            AssetImporter.GetAtPath("Assets/Art/Interior/" + name + ".png") != null ? LoadArt(name) : null;

        private static Frac R(float x0, float y0, float x1, float y1) => Frac.MinMaxRect(x0, y0, x1, y1);
        private static Frac Mirror(Frac f) => Frac.MinMaxRect(1f - f.xMax, f.yMin, 1f - f.xMin, f.yMax);
    }
}
