// =============================================================================
//  ExpeditionDioramaBuilder.cs —— 【外出探险·纸感沙盘】场景构建器
//  菜单：Tools/Snowrail/探险/Build Expedition Diorama
//
//  这一版把"整张图一个 FBX"换成了「2D 纸面 + 3D 棋子树」的混合搭法：
//    · 地图 = 一张平铺的羊皮纸贴图板（基本是 2D 的，但不做成 sprite，方便 3D 树投影）
//    · 节点 = 平贴在纸上的 2D 圆盘（深墨外圈 + 浅纸内盘），**不做 3D 地标**
//    · 树   = Blender 出的低多边形雪松 FBX，按"棋子"摆法插在纸面上
//    · 路径 = 墨色虚线（程序化生成一张 mesh，不是一个物体一个 dash）
//    · 相机 = 45° 俯视正交
//
//  ★ 为什么地图在 Unity 里搭、而不是像以前那样在 Blender 里整车导出：
//    上一版整图 FBX 导入后 net scale = 100（useFileScale），所有尺寸都得靠猜。
//    这里把板/节点/路径都按 **显式 Unity 单位** 生成，只有树来自 FBX，
//    并且树会做 "fit to height" 归一化 —— 于是 FBX 的单位/轴向再乱也炸不了。
//
//  ★ 可玩性完全复用既有装配：ExplorationGraph + ExplorationSystem +
//    ExpeditionMapPlayableInstaller。节点锚点仍然叫 BP_N_<id>_Top，
//    所以 installer 一行都不用改。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    public static class ExpeditionDioramaBuilder
    {
        private const string ScenePath = "Assets/Scenes/ExpeditionDiorama.unity";
        private const string TreeModelPath = "Assets/Models/ExplorationTree/SnowPine.fbx";

        // ★ 分层创作 · 第 0 层：只用程序化生成的空白羊皮纸，不叠任何地形/图像。
        //   底图由 工具/美术迭代/parchment_gen.py 生成（暖奶油 + 斑驳 + 水渍 + 焦边，无地形）。
        //   之后要叠地形时，把下面这个开关打开、或另写一层构建器往上加东西。
        private const string ParchmentPath = "Assets/Textures/Exploration/ParchmentBase_Cool.png";
        private static readonly bool IncludeTerrainLayer = false;

        // ★ PCG：节点与地形改为**运行时按种子生成**。
        //   开启后场景里不再手摆锚点（否则 BP_N_<id>_Top 会和运行时生成的重复，
        //   installer 可能绑到静止的那个），只留纸面板子和相机。
        private static readonly bool UsePcg = true;
        // 当前唯一在用套图（旧套图 Terrain/Terrain_B/Agnes/Ink/Unified 已归档到 Assets/_UnusedArt/）
        private const string PcgArtDir = "Assets/Textures/Exploration/Terrain_D/";

        // 探险者棋子：2026-11-09 起由"立牌卡"换成 3D 半身像棋子（底座 Ø0.6，总高约 0.93）
        // 探险者棋子（2026-11-09 起替换原卡牌）：运行时由 installer 的 _pawnPrefab 实例化
        private const string PawnPrefabPath = "Assets/Prefabs/Exploration/ExplorerToken.prefab";
        private const string CardModelPath = "Assets/Prefabs/Exploration/ExplorerToken.prefab";
        private const string MatDir = "Assets/Materials/ExplorationDiorama";

        // 地图尺寸（Unity 单位）★ 2026-10-24 起改横版全景：长边在 X
        private const float MapWidth = 25.46f;
        private const float MapLength = 16.26f;
        private const float MapCenterZ = -1.6f;   // 板子中心（和旧图对齐）

        // 相机正交 size（= 半高）。★ 横版全景：16:9 下水平可视 ≈ 2*size*1.78，
        // 取 7.5 → 可视宽 26.7，刚好把 25.46 宽的地图整张装进画面（上下会露出一点桌面）。
        private const float CameraViewSize = 7.5f;

        // 和 ExplorationGraph.BuildDefaultGraph 完全一致的节点布局
        private static readonly (string id, float x, float z)[] Nodes =
        {
            ("start",     -0.3f, -7.0f),
            ("snowfield", -2.7f, -4.3f),
            ("forest",    -1.9f, -0.9f),
            ("summit",    -0.6f,  3.3f),
            ("lake",       2.5f, -3.6f),
            ("ruins",      2.3f, -0.1f),
            ("outpost",    2.8f,  3.8f),
        };

        private static readonly (string a, string b)[] Trails =
        {
            ("start", "snowfield"), ("start", "lake"),
            ("snowfield", "forest"), ("snowfield", "lake"),
            ("forest", "summit"), ("forest", "ruins"),
            ("summit", "ruins"), ("lake", "ruins"),
            ("ruins", "outpost"),
        };

        private static Transform _root;
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Vector3> NodePos = new Dictionary<string, Vector3>();

        [MenuItem("Tools/Snowrail/探险/Build Expedition Diorama")]
        public static void BuildFromMenu() => BuildScene();

        public static void BuildScene()
        {
            EnsureFolders();
            CreateMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _root = new GameObject("ExpeditionDiorama").transform;

            BuildParchmentPlate();
            // 锚点永远要建：installer 靠 BP_N_<id>_Top 找节点，缺了会刷一堆警告。
            // 但**视觉层**（墨圈节点 / 墨线路径 / 棋子树 / 棋子）属于"地形环境"，
            // 第 0 层先不叠 —— 由 IncludeTerrainLayer 控制。
            if (!UsePcg) BuildNodeMarkers(visuals: IncludeTerrainLayer);
            else AttachPcgGenerator();
            if (IncludeTerrainLayer)
            {
                BuildInkPath();
                BuildTrees();
            }
            BuildLightsAndCamera();
            AddPlayableComponents(includePawn: IncludeTerrainLayer);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log(UsePcg
                ? $"[Diorama] 场景已保存：{ScenePath}（纸面 + 相机；节点/地形/道具由 PCG 运行时按种子生成）"
                : (IncludeTerrainLayer
                    ? $"[Diorama] 场景已保存：{ScenePath}（第 0 层 + 地形层：纸面 / 节点 / 墨线 / 树）"
                    : $"[Diorama] 场景已保存：{ScenePath}（**仅第 0 层：空白羊皮纸**，节点/路径/树/棋子未叠）"));
        }

        // ---------------------------------------------------------------------
        //  资源
        // ---------------------------------------------------------------------
        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder(MatDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
                AssetDatabase.CreateFolder("Assets/Materials", "ExplorationDiorama");
            }
        }

        private static void CreateMaterials()
        {
            Mats.Clear();

            var parchmentTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ParchmentPath);
            if (parchmentTex == null)
                Debug.LogWarning($"[Diorama] 找不到底图 {ParchmentPath}，纸面会用纯色。");

            // ★ 纸面用 Unlit：这是"画在纸上"的 2D 底图，不该被 PBR 光照压暗。
            //   （第一版用 Lit + 暖色 _BaseColor 乘贴图，结果整张图被压成灰蓝。）
            var paper = LoadOrCreate("Paper", "Universal Render Pipeline/Unlit");
            paper.SetColor("_BaseColor", Color.white);          // 乘 1 = 保持原画亮度
            if (parchmentTex != null)
            {
                paper.SetTexture("_BaseMap", parchmentTex);
                paper.mainTexture = parchmentTex;
                paper.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
            }
            EditorUtility.SetDirty(paper);
            Mats["Paper"] = paper;

            Mats["NodeInk"] = Mat("NodeInk", new Color(0.18f, 0.15f, 0.12f), 0.1f);
            Mats["NodePaper"] = Mat("NodePaper", new Color(0.95f, 0.92f, 0.83f), 0.1f);
            Mats["Ink"] = Mat("Ink", new Color(0.20f, 0.17f, 0.14f), 0.1f);
            Mats["TreeFoliage"] = Mat("TreeFoliage", new Color(0.055f, 0.135f, 0.175f), 0.25f);
            Mats["TreeSnow"] = Mat("TreeSnow", new Color(0.94f, 0.96f, 0.97f), 0.5f);
            Mats["TreeBark"] = Mat("TreeBark", new Color(0.14f, 0.10f, 0.07f), 0.2f);

            AssetDatabase.SaveAssets();
        }

        /// <summary>按名字拿资源，没有就用指定 shader 新建一个。</summary>
        private static Material LoadOrCreate(string name, string shaderName)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;

            var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material Mat(string name, Color color, float smoothness)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            // 换了 shader（例如从 Lit 改成 Unlit）时，旧资源的 shader 不会自动变 —— 这里强制对齐一次
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null && m.shader != lit) m.shader = lit;
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------------------------------------------------------------
        //  纸面
        // ---------------------------------------------------------------------
        private static void BuildParchmentPlate()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "MapPlate_Parchment";
            go.transform.SetParent(_root, false);
            Object.DestroyImmediate(go.GetComponent<Collider>());

            // Quad 正面朝 -Z；绕 X 转 90° 后正面朝 +Y（朝天）
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(MapWidth, MapLength, 1f);
            go.transform.localPosition = new Vector3(0f, 0f, -1.6f);  // 和旧图同中心
            go.GetComponent<Renderer>().sharedMaterial = Mats["Paper"];
        }

        // ---------------------------------------------------------------------
        //  节点：平贴的 2D 圆盘（深墨外圈 + 浅纸内盘）
        // ---------------------------------------------------------------------
        private static void BuildNodeMarkers(bool visuals)
        {
            var nodesRoot = new GameObject("Nodes").transform;
            nodesRoot.SetParent(_root, false);

            foreach (var n in Nodes)
            {
                var pos = new Vector3(n.x, 0.02f, n.z);
                NodePos[n.id] = pos;

                // ★ 锚点名必须保持 BP_N_<id>_Top —— installer 靠它找节点
                var anchor = new GameObject($"BP_N_{n.id}_Top");
                anchor.transform.SetParent(nodesRoot, false);
                anchor.transform.localPosition = pos;

                // 节点 = 画在纸上的"墨线圈 + 浅纸面"（纯 2D 记号，不做 3D 地标）
                // 圈用环面 mesh 而不是实心圆柱 —— 实心深色圆片会读成"一个洞"。
                // 尺寸刻意压小：节点是"记号"，不该盖住底图的地形。
                // ★ 第 0 层（纯纸）不建这两个视觉件，只留锚点。
                if (!visuals) continue;
                Ring($"NodeRing_{n.id}", anchor.transform, 0.52f, 0.44f, 0.020f, Mats["NodeInk"]);
                Disc($"NodeFace_{n.id}", anchor.transform, 0.44f, 0.010f, 0.014f, Mats["NodePaper"]);
            }
        }

        /// <summary>在 XZ 平面上生成一个圆环（外径 outer、内径 inner），法线朝上。</summary>
        private static void Ring(string name, Transform parent, float outer, float inner, float y, Material mat)
        {
            const int seg = 64;
            var verts = new List<Vector3>(seg * 4);
            var normals = new List<Vector3>(seg * 4);
            var tris = new List<int>(seg * 6);

            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg;
                float a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 o0 = new Vector3(Mathf.Cos(a0) * outer, 0f, Mathf.Sin(a0) * outer);
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * inner, 0f, Mathf.Sin(a0) * inner);
                Vector3 o1 = new Vector3(Mathf.Cos(a1) * outer, 0f, Mathf.Sin(a1) * outer);
                Vector3 i1 = new Vector3(Mathf.Cos(a1) * inner, 0f, Mathf.Sin(a1) * inner);

                int b = verts.Count;
                verts.Add(o0); verts.Add(i0); verts.Add(o1); verts.Add(i1);
                for (int k = 0; k < 4; k++) normals.Add(Vector3.up);

                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 2); tris.Add(b + 1); tris.Add(b + 3);
            }

            var mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Transform Disc(string name, Transform parent, float radius, float height, float y, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            // Cylinder 默认半径 0.5、高 2
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        // ---------------------------------------------------------------------
        //  墨线虚线：一张程序化 mesh
        // ---------------------------------------------------------------------
        private static void BuildInkPath()
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const float dashLen = 0.30f;
            const float gapLen = 0.20f;
            const float halfW = 0.035f;
            const float y = 0.035f;

            foreach (var t in Trails)
            {
                if (!NodePos.TryGetValue(t.a, out var a) || !NodePos.TryGetValue(t.b, out var b)) continue;
                Vector3 flatA = new Vector3(a.x, y, a.z);
                Vector3 flatB = new Vector3(b.x, y, b.z);
                Vector3 dir = flatB - flatA;
                float len = dir.magnitude;
                if (len < 0.001f) continue;
                dir /= len;
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * halfW;

                float step = dashLen + gapLen;
                for (float s = 0f; s + dashLen < len; s += step)
                {
                    Vector3 p0 = flatA + dir * s;
                    Vector3 p1 = flatA + dir * (s + dashLen);
                    int i0 = verts.Count;
                    verts.Add(p0 - side); verts.Add(p0 + side);
                    verts.Add(p1 + side); verts.Add(p1 - side);
                    tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
                    tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
                }
            }

            var mesh = new Mesh { name = "InkPathMesh" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("InkPath");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats["Ink"];
        }

        // ---------------------------------------------------------------------
        //  3D 棋子树
        // ---------------------------------------------------------------------
        private static void BuildTrees()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreeModelPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[Diorama] 找不到树模型 {TreeModelPath}，跳过植树。");
                return;
            }

            var treesRoot = new GameObject("Trees").transform;
            treesRoot.SetParent(_root, false);

            // 森林节点周围一簇（"棋盘上的一小片林子"）
            NodePos.TryGetValue("forest", out var forest);
            var cluster = new Vector2[]
            {
                new Vector2(-0.95f,  0.55f), new Vector2(-0.20f,  0.75f), new Vector2( 0.62f,  0.45f),
                new Vector2(-0.70f, -0.10f), new Vector2( 0.15f, -0.15f), new Vector2( 0.85f, -0.25f),
                new Vector2(-0.30f, -0.85f), new Vector2( 0.55f, -0.95f),
            };
            for (int i = 0; i < cluster.Length; i++)
                PlantTree(prefab, treesRoot, forest + new Vector3(cluster[i].x, 0f, cluster[i].y), 1.55f + (i % 3) * 0.22f, i * 37f);

            // 地图边缘零散几棵，把"雪原上有树"的感觉铺开
            var strays = new (float x, float z, float h, float yaw)[]
            {
                (-4.2f, -6.2f, 1.35f, 12f),
                ( 3.9f, -5.4f, 1.20f, 88f),
                (-4.0f,  2.2f, 1.30f, 145f),
                ( 4.1f,  1.4f, 1.15f, 210f),
                (-3.4f,  5.1f, 1.40f, 33f),
                ( 3.6f,  5.4f, 1.22f, 260f),
            };
            foreach (var s in strays)
                PlantTree(prefab, treesRoot, new Vector3(s.x, 0f, s.z), s.h, s.yaw);
        }

        private static void PlantTree(GameObject prefab, Transform parent, Vector3 pos, float targetHeight, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "Tree_SnowPine";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, 0.01f, pos.z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // ★ fit to height：不管 FBX 的单位/缩放是多少，都归一化到目标高度。
            //   这样 Blender 那边出 100 倍或 0.01 倍都不会影响画面。
            float native = MeasureHeight(go);
            float k = native > 0.0001f ? targetHeight / native : 1f;
            go.transform.localScale = Vector3.one * k;

            // 树的自发光/颜色统一按名字重挂，避免 FBX 材质导入后偏色
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                string n = r.name.ToLowerInvariant();
                if (n.Contains("snow")) r.sharedMaterial = Mats["TreeSnow"];
                else if (n.Contains("bark") || n.Contains("trunk") || n.Contains("base")) r.sharedMaterial = Mats["TreeBark"];
                else r.sharedMaterial = Mats["TreeFoliage"];
            }
        }

        private static float MeasureHeight(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return 0f;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b.size.y;
        }

        // ---------------------------------------------------------------------
        //  灯光 / 相机（45° 正交）
        // ---------------------------------------------------------------------
        private static void BuildLightsAndCamera()
        {
            var warm = new GameObject("KeyLight_Warm", typeof(Light)).GetComponent<Light>();
            warm.transform.SetParent(_root, false);
            warm.type = LightType.Directional;
            warm.color = new Color(1f, 0.88f, 0.70f);
            warm.intensity = 1.25f;
            warm.shadows = LightShadows.Soft;
            warm.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            var fill = new GameObject("FillLight_Cold", typeof(Light)).GetComponent<Light>();
            fill.transform.SetParent(_root, false);
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.68f, 0.9f);
            fill.intensity = 0.40f;
            fill.transform.rotation = Quaternion.Euler(35f, 140f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.50f, 0.46f);

            var camGo = new GameObject("MapViewCamera", typeof(Camera));
            camGo.transform.SetParent(_root, false);
            var cam = camGo.GetComponent<Camera>();

            // 45° 俯视：相机在注视点的「上 + 后」各 D·sin45 / D·cos45 处
            const float D = 31.1f;
            var target = new Vector3(0f, 0f, MapCenterZ);
            cam.transform.localPosition = target + new Vector3(0f, D * Mathf.Sin(45f * Mathf.Deg2Rad), -D * Mathf.Cos(45f * Mathf.Deg2Rad));
            cam.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);

            // ★ 2026-10-26 用户拍板：游戏视角固定用 Perspective（FOV 22）。
            //   原来这里是正交 5.3；透视下 orthographicSize 不生效，相机 rig 的滚轮缩放
            //   仍然是按正交写的（要缩放得改成调 fieldOfView）。
            cam.orthographic = false;
            cam.fieldOfView = 22f;
            cam.orthographicSize = CameraViewSize;   // 保留：将来切回正交时用
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.09f, 0.08f);
            camGo.tag = "MainCamera";

            // 平移装置：注视点被夹在地图范围内，俯角恒为 45°
            var rig = camGo.GetComponent<ExpeditionMapCameraRig>();
            if (rig == null) rig = camGo.AddComponent<ExpeditionMapCameraRig>();
            rig.Configure(new Vector2(0f, MapCenterZ), new Vector2(MapWidth, MapLength),
                          new Vector2(0f, MapCenterZ));
        }

        // ---------------------------------------------------------------------
        //  可玩组件（复用既有装配，installer 不改）
        // ---------------------------------------------------------------------
        /// <summary>
        /// 挂 PCG 生成器并把当前 Terrain 套图（8 张）接进去。
        /// 节点与地形都在运行时按种子生成，场景里只留纸面 / 相机 / 灯。
        /// </summary>
        private static void AttachPcgGenerator()
        {
            var pcg = _root.GetComponent<ExpeditionPCGGenerator>();
            if (pcg == null) pcg = _root.gameObject.AddComponent<ExpeditionPCGGenerator>();

            var so = new SerializedObject(pcg);

            // 生成坐标系必须和纸面板子对齐（R01），否则节点和地形会错位 1.6 个单位
            var center = so.FindProperty("_mapCenterZ");
            if (center != null) center.floatValue = MapCenterZ;
            var derive = so.FindProperty("_useContextSeed");
            if (derive != null) derive.boolValue = true;
            var focus = so.FindProperty("_focusCameraOnStart");
            if (focus != null) focus.boolValue = true;

            void SetTex(string field, string file)
            {
                var prop = so.FindProperty(field);
                if (prop != null)
                    prop.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + file);
            }

            SetTex("_snowTexture", "Ground_Snow.png");
            SetTex("_forestTexture", "Ground_Forest.png");
            var paperProp = so.FindProperty("_paperTexture");
            if (paperProp != null)
                paperProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(ParchmentPath);
            SetTex("_cabinSprite", "Prop_Cabin.png");

            var treeFiles = new[] { "Prop_Pine_A.png", "Prop_Pine_B.png", "Prop_Pine_C.png", "Prop_PineCluster.png",
                                    "Prop_Pine_D.png", "Prop_Pine_E.png" };
            var trees = so.FindProperty("_treeSprites");
            if (trees != null)
            {
                trees.arraySize = treeFiles.Length;
                for (int i = 0; i < treeFiles.Length; i++)
                    trees.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + treeFiles[i]);
            }

            var clumps = so.FindProperty("_forestClumps");
            if (clumps != null)
            {
                var files = new[] { "Prop_ForestClump_A.png", "Prop_ForestClump_B.png", "Prop_ForestClump_C.png" };
                clumps.arraySize = files.Length;
                for (int i = 0; i < files.Length; i++)
                    clumps.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + files[i]);
            }

            var rocks = so.FindProperty("_rockSprites");
            if (rocks != null)
            {
                var files = new[] { "Prop_Rock.png", "Prop_Rock_B.png" };
                rocks.arraySize = files.Length;
                for (int i = 0; i < files.Length; i++)
                    rocks.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + files[i]);
            }

            var mountains = so.FindProperty("_mountainSprites");
            if (mountains != null)
            {
                var files = new[] { "Prop_Mountain_A.png", "Prop_Mountain_B.png", "Prop_Mountain_C.png" };
                mountains.arraySize = files.Length;
                for (int i = 0; i < files.Length; i++)
                    mountains.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + files[i]);
            }
            var lakeProp = so.FindProperty("_lakeSprite");
            if (lakeProp != null)
                lakeProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + "Prop_Lake.png");
            var slopeProp = so.FindProperty("_slopeSprite");
            if (slopeProp != null)
                slopeProp.objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + "Prop_Slope.png");
            var tinyProps = so.FindProperty("_tinySlopes");
            if (tinyProps != null)
            {
                var files = new[] { "Prop_TinySlope_A.png", "Prop_TinySlope_B.png", "Prop_TinySlope_C.png" };
                tinyProps.arraySize = files.Length;
                for (int i = 0; i < files.Length; i++)
                    tinyProps.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + files[i]);
            }

            var poi = so.FindProperty("_poiSprites");
            if (poi != null)
            {
                var files = new[] { "Prop_POI_Camp.png", "Prop_POI_Tower.png", "Prop_POI_Ruins.png",
                                    "Prop_POI_Chapel.png", "Prop_POI_Depot.png", "Prop_POI_Beacon.png" };
                poi.arraySize = files.Length;
                for (int i = 0; i < files.Length; i++)
                    poi.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + files[i]);
            }
            var labels = so.FindProperty("_poiLabels");
            if (labels != null)
            {
                var files = new[] { "Label_Camp.png", "Label_Tower.png", "Label_Ruins.png",
                                    "Label_Chapel.png", "Label_Depot.png", "Label_Beacon.png" };
                labels.arraySize = files.Length;
                for (int i = 0; i < files.Length; i++)
                    labels.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<Texture2D>(PcgArtDir + files[i]);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[Diorama] PCG 生成器已挂载：节点与地形运行时按种子生成（美术用 " + PcgArtDir + "）。");
        }

        private static void AddPlayableComponents(bool includePawn)
        {
            if (_root.GetComponent<ExplorationGraph>() == null) _root.gameObject.AddComponent<ExplorationGraph>();
            if (_root.GetComponent<ExplorationSystem>() == null) _root.gameObject.AddComponent<ExplorationSystem>();
            var installer = _root.GetComponent<ExpeditionMapPlayableInstaller>();
            if (installer == null)
                installer = _root.gameObject.AddComponent<ExpeditionMapPlayableInstaller>();
            // 运行时 pawn 走 installer._pawnPrefab（否则 EnsurePawn 会造红色方块替身）
            var pawnPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PawnPrefabPath);
            if (installer != null && pawnPrefab != null)
            {
                var so = new SerializedObject(installer);
                var prop = so.FindProperty("_pawnPrefab");
                if (prop != null)
                {
                    prop.objectReferenceValue = pawnPrefab;
                    var off = so.FindProperty("_pawnGroundOffset");
                    if (off != null)
                    {
                        // 棋子站在节点正中、底座贴纸面（不再偏到节点前方）
                        off.vector3Value = new Vector3(0f, 0.005f, 0f);
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log("[Diorama] 棋子 -> installer._pawnPrefab = " + PawnPrefabPath +
                              "  offset=" + (off != null ? off.vector3Value.ToString() : "n/a"));
                }
            }

            // 棋子属于"地形层"，第 0 层不摆。
            // ⚠️ 注意：第 0 层点 Play 时，installer 的 EnsurePawn 会自己造一个红色方块替身，
            //    那是运行时行为，不会写进场景 —— 看静态美术层时别被它吓到。
            if (!includePawn) return;

            var card = AssetDatabase.LoadAssetAtPath<GameObject>(CardModelPath);
            if (card == null) return;
            var pawn = (GameObject)PrefabUtility.InstantiatePrefab(card);
            pawn.name = "ExplorerCard_Pawn";
            pawn.transform.SetParent(_root, false);
            if (NodePos.TryGetValue("start", out var start))
                pawn.transform.localPosition = start + new Vector3(0f, 0.30f, -0.95f);
        }
    }
}
