using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Snowrail.Exploration.MapArt
{
    /// <summary>
    /// Builds the "frozen expedition diorama on parchment" 3D map scene.
    /// Landmarks sit at the same coordinates as the P0 exploration graph, so
    /// this map stays structurally consistent with the playable board.
    /// Run from the menu (Tools ▸ Snowrail ▸ 探险 ▸ Build Expedition Map 3D) or headless via
    /// -executeMethod Snowrail.Exploration.MapArt.ExpeditionMapBuilder.BuildScene
    /// </summary>
    public static class ExpeditionMapBuilder
    {
        private const string MaterialFolder = "Assets/Materials/ExpeditionMap";
        private const string ScenePath = "Assets/Scenes/ExpeditionMap3D.unity";
        private const string ModelPath = "Assets/Models/ExpeditionMap/ExpeditionMap.fbx";
        private const string CardModelPath = "Assets/Prefabs/Exploration/ExplorerToken.prefab";

        // Same layout as ExplorationGraph.BuildDefaultGraph (x, z): vertical
        // scroll, start at the bottom (z = -7) up to the outpost (z = 3.8).
        private static readonly (string id, string kind, float x, float z)[] Landmarks =
        {
            ("start",     "camp",      -0.3f, -7.0f),
            ("snowfield", "snowfield", -2.7f, -4.3f),
            ("forest",    "forest",    -1.9f, -0.9f),
            ("summit",    "summit",    -0.6f,  3.3f),
            ("lake",      "lake",       2.5f, -3.6f),
            ("ruins",     "ruins",      2.3f, -0.1f),
            ("outpost",   "outpost",    2.8f,  3.8f),
        };

        private static readonly (string a, string b)[] Trails =
        {
            ("start", "snowfield"), ("start", "lake"),
            ("snowfield", "forest"), ("snowfield", "lake"),
            ("forest", "summit"), ("forest", "ruins"),
            ("summit", "ruins"), ("lake", "ruins"),
            ("ruins", "outpost"),
        };

        private static readonly Dictionary<string, Vector3> Positions = new Dictionary<string, Vector3>();
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static Transform _root;

        [MenuItem("Tools/Snowrail/探险/Build Expedition Map 3D")]
        public static void BuildFromMenu() => BuildScene();

        public static void BuildScene()
        {
            EnsureFolders();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _root = new GameObject("ExpeditionMap3D").transform;

            // Prefer the Blender-built model when it has been exported; fall back
            // to the primitive construction so the scene always builds.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.name = "ExpeditionMapModel";
                instance.transform.SetParent(_root, false);
                // Blender FBX arrives yaw-flipped ((x,y) -> (-x,-z)); rotate 180° so
                // landmarks land exactly on the ExplorationGraph node positions.
                instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                CreateMaterials();
                RemapBlenderMaterials(instance);
                SetupLightingAndCamera();
                AddPlayableComponents();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[ExpeditionMapBuilder] Scene saved to {ScenePath} (Blender model, playable)");
                return;
            }

            CreateMaterials();
            BuildParchmentBoard();
            foreach (var lm in Landmarks)
            {
                Positions[lm.id] = new Vector3(lm.x, 0f, lm.z);
                BuildLandmark(lm);
            }
            BuildTrails();
            ScatterDecorations();
            SetupLightingAndCamera();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ExpeditionMapBuilder] Scene saved to {ScenePath} (primitive fallback)");
        }

        /// <summary>
        /// FBX imports lose emission, so re-assign the glow materials by name.
        /// </summary>
        private static void RemapBlenderMaterials(GameObject instance)
        {
            foreach (var r in instance.GetComponentsInChildren<Renderer>())
            {
                string n = r.gameObject.name;
                if (n.StartsWith("BP_Route")) r.sharedMaterial = Mats["TrailIce"];
                // Flat ink-dash path mesh (Slay-the-Spire style scroll): opaque
                // dark ink, no glow. FBX import dulls the base color, so pin it.
                else if (n.StartsWith("BP_PathInk")) r.sharedMaterial = Mats["InkDark"];
                else if (n.Contains("fire_flame") || n.Contains("fire_Flame")) r.sharedMaterial = Mats["FireGlow"];
                else if (n.Contains("crack")) r.sharedMaterial = Mats["CrackWhite"];
            }
        }

        /// <summary>
        /// Makes the art scene playable: exploration services on the root, and the
        /// 3D explorer card placed at the start node when the model asset exists.
        /// At runtime the installer binds node positions to the landmark anchors.
        /// </summary>
        private static void AddPlayableComponents()
        {
            if (_root.GetComponent<ExplorationGraph>() == null)
                _root.gameObject.AddComponent<ExplorationGraph>();
            if (_root.GetComponent<ExplorationSystem>() == null)
                _root.gameObject.AddComponent<ExplorationSystem>();
            if (_root.GetComponent<ExpeditionMapPlayableInstaller>() == null)
                _root.gameObject.AddComponent<ExpeditionMapPlayableInstaller>();

            var cardAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CardModelPath);
            if (cardAsset == null)
            {
                Debug.LogWarning("[ExpeditionMapBuilder] Explorer card model not found at " + CardModelPath +
                                 "; the installer will use a primitive fallback pawn.");
                return;
            }
            if (_root.Find("ExplorerCard_Pawn") != null) return;
            var pawn = (GameObject)PrefabUtility.InstantiatePrefab(cardAsset);
            pawn.name = "ExplorerCard_Pawn";
            pawn.transform.SetParent(_root, false);
            // Start node (-0.3, -7.0) + installer ground offset (0, 0.28, -1.0).
            pawn.transform.localPosition = new Vector3(-0.3f, 0.28f, -8.0f);
            if (pawn.GetComponent<ExplorationPawnView>() == null)
                pawn.AddComponent<ExplorationPawnView>();
        }

        // ---------- materials ----------

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "ExpeditionMap");
        }

        private static Material Mat(string name, Color color, float emission = 0f, float smoothness = 0.35f)
        {
            if (Mats.TryGetValue(name, out var existing) && existing != null) return existing;
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            mat.SetFloat("_Smoothness", smoothness);
            if (emission > 0f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emission);
            }
            Mats[name] = mat;
            return mat;
        }

        private static void CreateMaterials()
        {
            Mat("Parchment", new Color(0.72f, 0.63f, 0.47f), 0f, 0.15f);
            Mat("WoodBase", new Color(0.38f, 0.27f, 0.16f), 0f, 0.2f);
            Mat("Snow", new Color(0.93f, 0.95f, 1.00f), 0.05f, 0.5f);
            Mat("TrailIce", new Color(0.35f, 0.60f, 0.78f), 1.8f, 0.6f);
            Mat("PineTrunk", new Color(0.30f, 0.20f, 0.12f), 0f, 0.15f);
            Mat("PineFoliage", new Color(0.13f, 0.25f, 0.18f), 0f, 0.25f);
            Mat("IceLake", new Color(0.42f, 0.62f, 0.78f), 0.5f, 0.85f);
            Mat("CrackWhite", new Color(0.95f, 0.98f, 1.00f), 0.8f, 0.6f);
            Mat("RockGrey", new Color(0.42f, 0.44f, 0.48f), 0f, 0.2f);
            Mat("RuinStone", new Color(0.55f, 0.53f, 0.48f), 0f, 0.25f);
            Mat("TentCloth", new Color(0.55f, 0.38f, 0.24f), 0f, 0.2f);
            Mat("FireGlow", new Color(1.00f, 0.55f, 0.15f), 2.5f, 0.4f);
            Mat("IcePeak", new Color(0.65f, 0.80f, 0.95f), 0.25f, 0.7f);
            Mat("FlagBlue", new Color(0.20f, 0.35f, 0.65f), 0.3f, 0.3f);
            Mat("InkDark", new Color(0.24f, 0.20f, 0.16f), 0f, 0.1f);
        }

        // ---------- board ----------

        private static void BuildParchmentBoard()
        {
            // Vertical scroll page matching the Blender board (11.5 × 18).
            var board = Prim(PrimitiveType.Cube, "ParchmentBoard", _root,
                new Vector3(0f, -0.35f, -1.6f), new Vector3(11.5f, 0.5f, 18f), Quaternion.identity, Mats["Parchment"]);
            board.GetComponent<Renderer>().sharedMaterial = Mats["Parchment"];
        }

        // ---------- landmarks ----------

        private static void BuildLandmark((string id, string kind, float x, float z) lm)
        {
            var group = new GameObject("Node_" + lm.id).transform;
            group.SetParent(_root, false);
            group.localPosition = new Vector3(lm.x, 0f, lm.z);

            // Raised wooden disc base + snow cap, common to every node.
            Prim(PrimitiveType.Cylinder, "WoodDisc", group,
                Vector3.zero, new Vector3(1.5f, 0.14f, 1.5f), Quaternion.identity, Mats["WoodBase"]);
            Prim(PrimitiveType.Cylinder, "SnowCap", group,
                new Vector3(0f, 0.15f, 0f), new Vector3(1.42f, 0.05f, 1.42f), Quaternion.identity, Mats["Snow"]);

            switch (lm.kind)
            {
                case "camp":      BuildCamp(group); break;
                case "snowfield": BuildSnowfield(group); break;
                case "forest":    BuildForest(group); break;
                case "summit":    BuildSummit(group); break;
                case "lake":      BuildLake(group); break;
                case "ruins":     BuildRuins(group); break;
                case "outpost":   BuildOutpost(group); break;
            }
        }

        private static void BuildCamp(Transform g)
        {
            // A-frame tent: two sloped planks.
            Prim(PrimitiveType.Cube, "TentL", g, new Vector3(-0.22f, 0.42f, 0f),
                new Vector3(0.05f, 0.55f, 0.5f), Quaternion.Euler(0f, 0f, 35f), Mats["TentCloth"]);
            Prim(PrimitiveType.Cube, "TentR", g, new Vector3(0.22f, 0.42f, 0f),
                new Vector3(0.05f, 0.55f, 0.5f), Quaternion.Euler(0f, 0f, -35f), Mats["TentCloth"]);
            // Campfire.
            Prim(PrimitiveType.Sphere, "Fire", g, new Vector3(0.55f, 0.25f, 0.35f),
                Vector3.one * 0.14f, Quaternion.identity, Mats["FireGlow"]);
            Prim(PrimitiveType.Cylinder, "Log1", g, new Vector3(0.55f, 0.20f, 0.35f),
                new Vector3(0.05f, 0.16f, 0.05f), Quaternion.Euler(80f, 0f, 20f), Mats["PineTrunk"]);
            // Flag.
            Prim(PrimitiveType.Cylinder, "Pole", g, new Vector3(-0.55f, 0.55f, -0.35f),
                new Vector3(0.03f, 0.45f, 0.03f), Quaternion.identity, Mats["PineTrunk"]);
            Prim(PrimitiveType.Cube, "Flag", g, new Vector3(-0.42f, 0.88f, -0.35f),
                new Vector3(0.24f, 0.14f, 0.02f), Quaternion.identity, Mats["FlagBlue"]);
        }

        private static void BuildSnowfield(Transform g)
        {
            Prim(PrimitiveType.Sphere, "Dome", g, new Vector3(0f, 0.05f, 0f),
                new Vector3(1.15f, 0.35f, 1.15f), Quaternion.identity, Mats["Snow"]);
            Prim(PrimitiveType.Sphere, "Mound1", g, new Vector3(0.5f, 0.2f, 0.4f),
                Vector3.one * 0.18f, Quaternion.identity, Mats["Snow"]);
            Prim(PrimitiveType.Sphere, "Mound2", g, new Vector3(-0.45f, 0.2f, -0.3f),
                Vector3.one * 0.13f, Quaternion.identity, Mats["Snow"]);
        }

        private static void BuildForest(Transform g)
        {
            BuildPine(g, new Vector3(-0.45f, 0f, -0.35f), 0.9f);
            BuildPine(g, new Vector3(0.4f, 0f, -0.45f), 0.75f);
            BuildPine(g, new Vector3(0.1f, 0f, 0.35f), 1.0f);
            BuildPine(g, new Vector3(-0.5f, 0f, 0.45f), 0.65f);
        }

        private static void BuildPine(Transform parent, Vector3 pos, float s)
        {
            Prim(PrimitiveType.Cylinder, "Trunk", parent, pos + new Vector3(0f, 0.30f * s, 0f),
                new Vector3(0.07f * s, 0.15f * s, 0.07f * s), Quaternion.identity, Mats["PineTrunk"]);
            Prim(PrimitiveType.Cylinder, "FoliageLow", parent, pos + new Vector3(0f, 0.55f * s, 0f),
                new Vector3(0.5f * s, 0.28f * s, 0.5f * s), Quaternion.identity, Mats["PineFoliage"])
                .transform.localRotation = Quaternion.identity; // cylinder as cone-ish silhouette base
            var mid = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mid.name = "FoliageMid";
            mid.transform.SetParent(parent, false);
            mid.transform.localPosition = pos + new Vector3(0f, 0.75f * s, 0f);
            mid.transform.localScale = new Vector3(0.55f * s, 0.5f * s, 0.55f * s);
            mid.GetComponent<Renderer>().sharedMaterial = Mats["PineFoliage"];
            StripCollider(mid);
            Prim(PrimitiveType.Sphere, "SnowTip", parent, pos + new Vector3(0f, 0.98f * s, 0f),
                Vector3.one * 0.16f * s, Quaternion.identity, Mats["Snow"]);
        }

        private static void BuildSummit(Transform g)
        {
            // Tapering stack of cylinders approximates a conical peak.
            Prim(PrimitiveType.Cylinder, "PeakBase", g, new Vector3(0f, 0.35f, 0f),
                new Vector3(1.05f, 0.16f, 1.05f), Quaternion.identity, Mats["IcePeak"]);
            Prim(PrimitiveType.Cylinder, "PeakMid", g, new Vector3(0f, 0.62f, 0f),
                new Vector3(0.7f, 0.14f, 0.7f), Quaternion.identity, Mats["IcePeak"]);
            Prim(PrimitiveType.Cylinder, "PeakTop", g, new Vector3(0f, 0.85f, 0f),
                new Vector3(0.4f, 0.12f, 0.4f), Quaternion.identity, Mats["IcePeak"]);
            Prim(PrimitiveType.Sphere, "SnowTip", g, new Vector3(0f, 1.0f, 0f),
                new Vector3(0.3f, 0.26f, 0.3f), Quaternion.identity, Mats["Snow"]);
            // Smaller side peak.
            Prim(PrimitiveType.Cylinder, "SideBase", g, new Vector3(0.7f, 0.28f, 0.4f),
                new Vector3(0.5f, 0.11f, 0.5f), Quaternion.identity, Mats["IcePeak"]);
            Prim(PrimitiveType.Cylinder, "SideTop", g, new Vector3(0.7f, 0.46f, 0.4f),
                new Vector3(0.28f, 0.09f, 0.28f), Quaternion.identity, Mats["IcePeak"]);
            Prim(PrimitiveType.Sphere, "SideSnow", g, new Vector3(0.7f, 0.58f, 0.4f),
                new Vector3(0.18f, 0.15f, 0.18f), Quaternion.identity, Mats["Snow"]);
        }

        private static void BuildLake(Transform g)
        {
            Prim(PrimitiveType.Cylinder, "IceSheet", g, new Vector3(0f, 0.22f, 0f),
                new Vector3(1.2f, 0.03f, 1.2f), Quaternion.identity, Mats["IceLake"]);
            // Crack lines: thin white bars across the ice.
            Prim(PrimitiveType.Cube, "Crack1", g, new Vector3(0f, 0.26f, 0f),
                new Vector3(1.0f, 0.015f, 0.035f), Quaternion.Euler(0f, 25f, 0f), Mats["CrackWhite"]);
            Prim(PrimitiveType.Cube, "Crack2", g, new Vector3(0.15f, 0.26f, 0.1f),
                new Vector3(0.7f, 0.015f, 0.03f), Quaternion.Euler(0f, -40f, 0f), Mats["CrackWhite"]);
            Prim(PrimitiveType.Cube, "Crack3", g, new Vector3(-0.2f, 0.26f, -0.15f),
                new Vector3(0.55f, 0.015f, 0.028f), Quaternion.Euler(0f, 70f, 0f), Mats["CrackWhite"]);
        }

        private static void BuildRuins(Transform g)
        {
            Prim(PrimitiveType.Cylinder, "Column1", g, new Vector3(-0.45f, 0.45f, -0.2f),
                new Vector3(0.16f, 0.28f, 0.16f), Quaternion.identity, Mats["RuinStone"]);
            Prim(PrimitiveType.Cylinder, "Column2", g, new Vector3(0.05f, 0.55f, 0.15f),
                new Vector3(0.16f, 0.38f, 0.16f), Quaternion.identity, Mats["RuinStone"]);
            Prim(PrimitiveType.Cylinder, "Column3", g, new Vector3(0.5f, 0.35f, -0.25f),
                new Vector3(0.16f, 0.18f, 0.16f), Quaternion.identity, Mats["RuinStone"]);
            // Fallen column.
            Prim(PrimitiveType.Cylinder, "Fallen", g, new Vector3(-0.1f, 0.22f, 0.55f),
                new Vector3(0.15f, 0.4f, 0.15f), Quaternion.Euler(0f, 20f, 85f), Mats["RuinStone"]);
            Prim(PrimitiveType.Cube, "Slab", g, new Vector3(0.2f, 0.19f, -0.55f),
                new Vector3(0.5f, 0.06f, 0.35f), Quaternion.Euler(0f, 15f, 0f), Mats["RuinStone"]);
        }

        private static void BuildOutpost(Transform g)
        {
            // Palisade arc: four wall segments.
            for (int i = 0; i < 4; i++)
            {
                float ang = Mathf.PI * (0.15f + 0.23f * i);
                var p = new Vector3(Mathf.Cos(ang) * 0.95f, 0.4f, Mathf.Sin(ang) * 0.95f);
                Prim(PrimitiveType.Cube, "Wall" + i, g, p,
                    new Vector3(0.5f, 0.45f, 0.08f), Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f), Mats["PineTrunk"]);
            }
            // Two small tents.
            Prim(PrimitiveType.Cube, "Tent1L", g, new Vector3(-0.35f, 0.35f, 0.25f),
                new Vector3(0.04f, 0.4f, 0.35f), Quaternion.Euler(0f, 0f, 35f), Mats["TentCloth"]);
            Prim(PrimitiveType.Cube, "Tent1R", g, new Vector3(-0.12f, 0.35f, 0.25f),
                new Vector3(0.04f, 0.4f, 0.35f), Quaternion.Euler(0f, 0f, -35f), Mats["TentCloth"]);
            Prim(PrimitiveType.Sphere, "Fire", g, new Vector3(0.3f, 0.24f, 0.3f),
                Vector3.one * 0.11f, Quaternion.identity, Mats["FireGlow"]);
            Prim(PrimitiveType.Cylinder, "Pole", g, new Vector3(0.45f, 0.5f, -0.3f),
                new Vector3(0.03f, 0.4f, 0.03f), Quaternion.identity, Mats["PineTrunk"]);
            Prim(PrimitiveType.Cube, "Flag", g, new Vector3(0.57f, 0.78f, -0.3f),
                new Vector3(0.22f, 0.12f, 0.02f), Quaternion.identity, Mats["FlagBlue"]);
        }

        // ---------- trails ----------

        private static void BuildTrails()
        {
            var trailsRoot = new GameObject("Trails").transform;
            trailsRoot.SetParent(_root, false);
            foreach (var (a, b) in Trails)
            {
                Vector3 pa = Positions[a], pb = Positions[b];
                Vector3 delta = pb - pa;
                var t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                t.name = $"Trail_{a}_{b}";
                t.transform.SetParent(trailsRoot, false);
                t.transform.position = (pa + pb) * 0.5f + Vector3.up * 0.06f;
                t.transform.up = delta.normalized;
                t.transform.localScale = new Vector3(0.14f, (delta.magnitude - 2.6f) * 0.5f, 0.14f);
                t.GetComponent<Renderer>().sharedMaterial = Mats["TrailIce"];
                StripCollider(t);
            }
        }

        // ---------- decoration ----------

        private static void ScatterDecorations()
        {
            var decor = new GameObject("Decorations").transform;
            decor.SetParent(_root, false);
            var rng = new System.Random(20261009);
            for (int i = 0; i < 26; i++)
            {
                float x = Mathf.Lerp(-4.6f, 4.6f, (float)rng.NextDouble());
                float z = Mathf.Lerp(-8.2f, 4.8f, (float)rng.NextDouble());
                // Keep clear of landmark discs and the route corridors.
                bool clear = true;
                foreach (var p in Positions.Values)
                    if (Vector3.Distance(new Vector3(x, 0f, z), p) < 2.1f) { clear = false; break; }
                if (!clear) continue;
                double roll = rng.NextDouble();
                if (roll < 0.4)
                    BuildPine(decor, new Vector3(x, 0f, z), Mathf.Lerp(0.4f, 0.7f, (float)rng.NextDouble()));
                else if (roll < 0.7)
                    Prim(PrimitiveType.Sphere, "Rock", decor, new Vector3(x, 0.08f, z),
                        Vector3.one * Mathf.Lerp(0.1f, 0.25f, (float)rng.NextDouble()),
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Mats["RockGrey"]);
                else
                    Prim(PrimitiveType.Sphere, "SnowDrift", decor, new Vector3(x, 0.03f, z),
                        new Vector3(0.5f, 0.12f, 0.5f), Quaternion.identity, Mats["Snow"]);
            }
        }

        // ---------- light & camera ----------

        private static void SetupLightingAndCamera()
        {
            var warm = new GameObject("KeyLight_Warm", typeof(Light)).GetComponent<Light>();
            warm.transform.SetParent(_root, false);
            warm.type = LightType.Directional;
            warm.color = new Color(1f, 0.86f, 0.66f);
            warm.intensity = 1.15f;
            warm.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            var fill = new GameObject("FillLight_Cold", typeof(Light)).GetComponent<Light>();
            fill.transform.SetParent(_root, false);
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.68f, 0.9f);
            fill.intensity = 0.45f;
            fill.transform.rotation = Quaternion.Euler(35f, 140f, 0f);

            RenderSettings.ambientLight = new Color(0.35f, 0.4f, 0.5f);

            var cam = new GameObject("MapViewCamera", typeof(Camera)).GetComponent<Camera>();
            cam.transform.SetParent(_root, false);
            // Vertical scroll: steep top-down angle centred on the Blender page
            // (the FBX board is 18 units long, centred at z = 0), framed so the
            // portrait render shows parchment edge-to-edge top and bottom.
            cam.transform.localPosition = new Vector3(0f, 17f, -11.9f);
            cam.transform.rotation = Quaternion.Euler(55f, 0f, 0f);
            cam.orthographic = true;
            cam.orthographicSize = 7.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.1f, 0.09f);
            // OnMouse* click events are only raised for the MainCamera-tagged camera.
            cam.gameObject.tag = "MainCamera";
        }

        // ---------- helpers ----------

        /// <summary>Renders the built scene to a PNG for headless preview.</summary>
        public static void CapturePreview()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var cam = Object.FindObjectOfType<Camera>();
            if (cam == null) { Debug.LogError("[ExpeditionMapBuilder] No camera in scene."); return; }
            const int w = 1152, h = 2048; // portrait frame for the vertical scroll map
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../../ExpeditionMap3D_预览.png"));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Debug.Log($"[ExpeditionMapBuilder] Preview saved to {outPath}");
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent,
            Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.transform.localRotation = localRot;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            StripCollider(go);
            return go;
        }

        private static void StripCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }
    }
}
