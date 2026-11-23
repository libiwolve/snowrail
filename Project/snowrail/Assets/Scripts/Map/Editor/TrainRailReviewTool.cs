using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Train;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 把现役铁路 JSON 里最长的一条连续线路**烘进一个独立验收场景**，配一列长方体车厢。
    ///
    /// 为什么单独开场景：主 Sandbox 有一千多兆的生成物、而且是 Codex 在集成的共享文件；
    /// 列车运动只需要一条曲线，不该拿主场景当试验场。这里生成的场景自带走、零依赖。
    ///
    /// 车厢是占位长方体，Evan 之后只替换每节下面的 Body 子节点，运动与转向架锚点不动。
    /// </summary>
    public static class TrainRailReviewTool
    {
        const string ScenePath = "Assets/Scenes/TrainRailReview.unity";

        /// <summary>主地图根 [PCG] 的实际平移（第一阶段验收记录给出的实测值）。</summary>
        static readonly Vector3 MapRootOffset = new Vector3(-262.68747f, 0f, -161.7625f);

        [MenuItem("Snowrail/列车/① 生成列车验收场景", false, 70)]
        public static void BuildReviewScene()
        {
            MapData map = MapDataLoader.LoadFromStreamingAssets();
            RailLayer.RailDto rail = LoadRail();
            if (map == null || rail == null)
            {
                EditorUtility.DisplayDialog("列车验收", "读不到地图或铁路数据，先看 Console 里的路径。", "好");
                return;
            }

            RailLayer.PathDto path = LongestPath(rail, out string group, out int index);
            Vector3[] anchors = path == null ? new Vector3[0] : AnchorsOf(map, path);
            if (anchors.Length < 2)
            {
                EditorUtility.DisplayDialog("列车验收", "铁路数据里没有可用的连续线路（至少两格）。", "好");
                return;
            }

            UnityEngine.SceneManagement.Scene scene =
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("[列车验收]");
            root.transform.position = MapRootOffset;

            var trackGo = new GameObject("轨道 " + group + "[" + index + "] " + path.p.Length + " 格");
            trackGo.transform.SetParent(root.transform, false);
            var track = trackGo.AddComponent<TrainRailTrack>();
            track.anchors = anchors;      // 世界坐标，已经含 MapRootOffset
            track.showLine = true;
            track.Rebuild();

            var convoyGo = new GameObject("列车");
            convoyGo.transform.SetParent(root.transform, false);
            var convoy = convoyGo.AddComponent<TrainConvoy>();
            convoy.track = track;
            BuildConvoyCars(convoy, 5, true);
            // ★ 编辑期就摆一次：否则保存的场景里所有车厢都叠在世界原点，进 Play 第一帧才瞬移到轨道上（肉眼看到的就是"闪现一下又没了"）
            convoy.Place();

            BuildCamera(anchors);
            BuildLight();

            string dir = Path.GetDirectoryName(ScenePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeObject = convoyGo;

            Debug.Log(string.Format(
                "[列车验收] 已生成 {0}：线路 {1}[{2}] {3} 格 / 锚点 {4} / 曲线 {5:0.0} 米 / 车厢 {6} 节",
                ScenePath, group, index, path.p.Length, anchors.Length, track.Length, convoy.cars.Length));
        }

        [MenuItem("Snowrail/列车/② 只重建当前场景的轨道锚点", false, 71)]
        public static void RebakeAnchorsInPlace()
        {
            TrainRailTrack track = Object.FindObjectOfType<TrainRailTrack>();
            if (track == null)
            {
                EditorUtility.DisplayDialog("列车验收", "当前场景里没有 TrainRailTrack。", "好");
                return;
            }
            MapData map = MapDataLoader.LoadFromStreamingAssets();
            RailLayer.RailDto rail = LoadRail();
            if (map == null || rail == null) return;

            RailLayer.PathDto path = LongestPath(rail, out string group, out int index);
            if (path == null) return;

            track.anchors = AnchorsOf(map, path);
            track.Rebuild();
            EditorUtility.SetDirty(track);
            Debug.Log(string.Format("[列车验收] 锚点已重建：{0}[{1}] {2} 个 / {3:0.0} 米",
                group, index, track.anchors.Length, track.Length));
        }

        static RailLayer.RailDto LoadRail()
        {
            string p = Path.Combine(Application.streamingAssetsPath, RailLayer.FileName);
            if (!File.Exists(p)) { Debug.LogError("[列车验收] 找不到铁路数据：" + p); return null; }
            return JsonUtility.FromJson<RailLayer.RailDto>(File.ReadAllText(p));
        }

        /// <summary>在四组里挑**格数最多**的一条 —— 它最可能同时含长直道和连续弯。</summary>
        static RailLayer.PathDto LongestPath(RailLayer.RailDto rail, out string group, out int index)
        {
            RailLayer.PathDto best = null;
            string bestGroup = "trunk";
            int bestIndex = -1;
            int bestCount = 0;

            // ★ 不用本地函数：out 参数不能跨本地函数赋值（CS1628），直接线性扫四组。
            for (int pass = 0; pass < 4; pass++)
            {
                RailLayer.PathDto[] list =
                    pass == 0 ? rail.trunk :
                    pass == 1 ? rail.branches :
                    pass == 2 ? rail.loops : rail.dead_ends;
                if (list == null) continue;
                for (int i = 0; i < list.Length; i++)
                {
                    if (list[i] == null || list[i].p == null) continue;
                    if (list[i].p.Length <= bestCount) continue;
                    bestCount = list[i].p.Length;
                    best = list[i];
                    bestGroup = pass == 0 ? "trunk" : pass == 1 ? "branches" : pass == 2 ? "loops" : "dead_ends";
                    bestIndex = i;
                }
            }

            group = bestGroup;
            index = bestIndex;
            return best;
        }

        /// <summary>格号 → 世界坐标。★ 地图根平移只加这一次，之后全是世界坐标。</summary>
        static Vector3[] AnchorsOf(MapData map, RailLayer.PathDto path)
        {
            return AnchorsOf(map, path, MapRootOffset);
        }

        /// <summary>同上，但地图根的平移由调用方给 —— 主场景的根位置以 PcgMapSystem.Root 为准，不是常数。</summary>
        static Vector3[] AnchorsOf(MapData map, RailLayer.PathDto path, Vector3 offset)
        {
            var list = new List<Vector3>(path.p.Length);
            for (int i = 0; i < path.p.Length; i++)
            {
                int id = path.p[i];
                if (map.Cells == null || id < 0 || id >= map.Cells.Length) continue;
                MapCell c = map.Cells[id];
                if (c == null) continue;
                list.Add(new Vector3(c.X, c.Height, c.Z) + offset);
            }
            return list.ToArray();
        }

        // ---- 曲线导出：一份曲线，两个消费者（列车 + 铺轨） -------------------------
        //
        // 为什么要有这一步：现役轨道是照「格心折线」铺的 mesh，而列车必须走平滑曲线。
        // 两条线在 60° 急弯处最多差 1.19 米（车宽才 1.05）⇒ 车会甩出轨道。
        // 唯一的根治办法是让两边用同一份采样点，所以这里把曲线导出来给铺轨工具吃。
        //
        // 数据类在运行时程序集（`Assets/Scripts/Train/RailCurveSource.cs`）里，
        // 导出端与读端共用同一份定义 —— 别在这里再声明一遍 DTO。

        public static string CurvePath { get { return "Assets/StreamingAssets/" + RailCurveContract.FileName; } }

        const float CurveStep = 0.5f;
        const float CurveBlend = 1f;
        const float CurveCorner = 4f;
        const float CurveVertical = 6f;

        [MenuItem("Snowrail/列车/③ 导出轨道平滑曲线（给铺轨用）", false, 72)]
        public static void ExportCurves()
        {
            MapData map = MapDataLoader.LoadFromStreamingAssets();
            RailLayer.RailDto rail = LoadRail();
            if (map == null || rail == null)
            {
                EditorUtility.DisplayDialog("导出曲线", "读不到地图或铁路数据，先看 Console 里的路径。", "好");
                return;
            }

            // ★ 签名要和铁路外观对得上，就必须先有统一布局（PcgBakedRailAppearance.Signature 会读 data.Layout）。
            //   直接 LoadFromStreamingAssets 得到的 MapData 没有布局，这里补一次，口径与 PcgMapGenerator 一致。
            if (map.Layout == null)
            {
                PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings.asset");
                if (settings == null)
                {
                    EditorUtility.DisplayDialog("导出曲线",
                        "没找到 Assets/Settings/PcgSettings.asset，无法计算统一布局签名。\n" +
                        "没有签名的曲线读端会直接拒绝，所以这次不导出。", "好");
                    return;
                }
                PcgLayoutPreparation.Apply(map, settings);
            }

            Vector3 rootOffset = RootOffsetOf(map);
            var ids = new HashSet<string>();
            var list = new List<RailCurve>();
            AddCurves(map, "trunk", rail.trunk, list, ids);
            AddCurves(map, "branches", rail.branches, list, ids);
            AddCurves(map, "loops", rail.loops, list, ids);
            AddCurves(map, "dead_ends", rail.dead_ends, list, ids);

            var file = new RailCurveFile
            {
                schemaVersion = RailCurveContract.SchemaVersion,
                map = RailCurveContract.MapName,
                cols = map.Cols,
                rows = map.Rows,
                cellW = map.CellW,
                signature = RailCurveContract.Compute(map, CurveStep, CurveBlend, CurveCorner, CurveVertical, rootOffset),
                rootOffset = new[] { rootOffset.x, rootOffset.y, rootOffset.z },
                railTopOffset = RailCurveContract.RailTopOffset,
                step = CurveStep,
                blend = CurveBlend,
                verticalSmooth = CurveVertical,
                curves = list.ToArray()
            };

            string full = Path.GetFullPath(CurvePath);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(full, JsonUtility.ToJson(file, true), new System.Text.UTF8Encoding(false));
            AssetDatabase.Refresh();

            float total = 0f;
            for (int i = 0; i < list.Count; i++) total += list[i].length;
            Debug.Log(string.Format("[轨道曲线] 已导出 {0}：{1} 条线路 / 总长 {2:0.0} 米 / 采样 {3} 米 / 削角 {4} 米 / 纵断面 {5} 米 / 版本 {6}",
                CurvePath, list.Count, total, CurveStep, CurveCorner, CurveVertical, RailCurveContract.SchemaVersion));
            Debug.Log("[轨道曲线] signature " + file.signature + "（地图/路网/参数任一变化都会变，旧曲线会被读端拒绝）");
        }

        static void AddCurves(MapData map, string group, RailLayer.PathDto[] paths, List<RailCurve> into, HashSet<string> ids)
        {
            if (paths == null) return;
            for (int i = 0; i < paths.Length; i++)
            {
                Vector3[] anchors = AnchorsOf(map, paths[i]);
                if (anchors.Length < 2) continue;

                var spline = new TrainRailSpline(anchors, CurveStep, CurveBlend, CurveCorner, CurveVertical);
                if (!spline.IsUsable) continue;

                int n = Mathf.Max(2, Mathf.CeilToInt(spline.Length / CurveStep) + 1);
                // 点距取"实际等分距"而不是名义 0.5：消费方要能用 s = k * step 直接算弧长，
                // 写名义值会让 200 米的线累计偏差半格。（2026-11-08 体检发现）
                float realStep = spline.Length / (n - 1);
                var p = new float[n * 3];
                var t = new float[n * 2];
                for (int k = 0; k < n; k++)
                {
                    float s = spline.Length * k / (n - 1);
                    Vector3 pos, fwd;
                    spline.Sample(s, out pos, out fwd);
                    p[k * 3] = pos.x; p[k * 3 + 1] = pos.y; p[k * 3 + 2] = pos.z;
                    t[k * 2] = fwd.x; t[k * 2 + 1] = fwd.z;
                }

                int[] cells = paths[i].p;
                string pathId = string.Format("{0}:{1}:{2}-{3}", group, i, cells[0], cells[cells.Length - 1]);
                if (!ids.Add(pathId))
                {
                    Debug.LogError("[轨道曲线] pathId 撞车：" + pathId + " —— 同一组内同名路径不能共存，检查 rail json。");
                    pathId = pathId + "#" + i;
                    ids.Add(pathId);
                }

                into.Add(new RailCurve
                {
                    pathId = pathId,
                    group = group,
                    index = i,
                    cells = cells.Length,
                    sourceCellIds = cells,
                    length = spline.Length,
                    step = realStep,
                    cornerRadius = CurveCorner,
                    p = p,
                    t = t
                });
            }
        }

        /// <summary>地图根的世界偏移（导出曲线时实际用的那个，写进文件供校验）。</summary>
        static Vector3 RootOffsetOf(MapData map)
        {
            PcgMapSystem sys = Object.FindObjectOfType<PcgMapSystem>();
            if (sys != null) return sys.Root.position;
            return MapRootOffset;
        }

        /// <summary>
        /// 「到站减速」试验场：同一个场景里放两条互不相干的试验线。
        /// 甲 = 平地（先确认停得准）；乙 = 起伏（再确认坡上停得住、会不会溜）。
        /// 只用合成锚点，不读地图、不碰主 Sandbox —— 验完这一整个场景可以直接删。
        /// </summary>
        [MenuItem("Snowrail/列车/④ 生成「到站减速」试验场景（平地 + 起伏）", false, 72)]
        public static void BuildStopLabScene()
        {
            UnityEngine.SceneManagement.Scene scene =
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("[到站减速试验]");

            // 甲 平地：全平，只有缓弯
            Vector3[] flat = new Vector3[41];
            for (int i = 0; i < flat.Length; i++)
                flat[i] = new Vector3(i * 3f, 0f, 6f * Mathf.Sin(i * 0.24f));

            // 乙 起伏：两个周期的长坡 + 高频小起伏，坡度换着来
            Vector3[] hilly = new Vector3[41];
            for (int i = 0; i < hilly.Length; i++)
                hilly[i] = new Vector3(i * 3f,
                                       3.4f * Mathf.Sin(i * 0.17f) + 1.1f * Mathf.Sin(i * 0.55f),
                                       6f * Mathf.Sin(i * 0.24f + 1.1f));

            float[] stops = { 0.30f, 0.58f, 0.86f };

            float flatLen = BuildLabLine(root.transform, "甲 平地", flat, stops, true);
            float hillyLen = BuildLabLine(root.transform, "乙 起伏", Offset(hilly, new Vector3(0f, 0f, 34f)), stops, false);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.farClipPlane = 3000f;
            camGo.transform.position = new Vector3(62f, 46f, -70f);
            camGo.transform.LookAt(new Vector3(62f, 1f, 16f));
            BuildLight();

            string dir = Path.GetDirectoryName(StopLabPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            EditorSceneManager.SaveScene(scene, StopLabPath);
            Selection.activeObject = root;

            // 刹车距离 = v² / (2a)。这个数比参数本身有用：能一眼看出站间距够不够。
            float brake = 8f * 8f / (2f * 1.2f);
            Debug.Log(string.Format(
                "[到站减速试验] 已生成 {0}\n  甲 平地 曲线 {1:0.0} 米 / 乙 起伏 曲线 {2:0.0} 米\n" +
                "  站位于 30% / 58% / 86%（第一站必须离起点够远：8 米/秒 要 27 米才刹得住），各停 2.5 秒\n" +
                "  参考：8 米/秒 + 减速度 1.2 ⇒ 刹车距离 {3:0.0} 米（站间距必须比它长）",
                StopLabPath, flatLen, hillyLen, brake));
        }

        const string StopLabPath = "Assets/Scenes/TrainStopLab.unity";

        // ---- 主场景插入 ------------------------------------------------------------
        //
        // 主场景由 Codex 集成，所以这里**不自动改任何场景**：用户在主场景里点一下，
        // 才插/刷新一份 [列车]。反复点是安全的（先删旧的那份再建）。

        const string TrainRootName = "[列车]";
        const string CarSetPath = "Assets/Settings/TrainCarSet.asset";

        [MenuItem("Snowrail/列车/⑤ 在当前场景插入/刷新列车（主场景用）", false, 73)]
        public static void InsertTrainIntoCurrentScene()
        {
            UnityEngine.SceneManagement.Scene scene =
                UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("列车", "请先打开主场景（SandboxMap）再点这个菜单。", "好");
                return;
            }

            MapData map = MapDataLoader.LoadFromStreamingAssets();
            RailLayer.RailDto rail = LoadRail();
            if (map == null || rail == null)
            {
                EditorUtility.DisplayDialog("列车", "读不到地图或铁路数据，先看 Console 里的路径。", "好");
                return;
            }

            // 地图根的平移：先认场景里那个叫 [PCG] 的根（各层就是往它下面写格局部坐标），
            // 再退回 PcgMapSystem.Root，最后才退回验收场景用的常数。
            // ★ 2026-11-08 实测坑：Sandbox 里 PcgMapSystem.Root 指到了离地 81 米的物体上，
            //   照它对齐会把整列车抬到半空 ⇒ 名字优先，组件其次。
            Transform mapRoot = null;
            GameObject pcgRoot = GameObject.Find("[" + "PCG" + "]");
            if (pcgRoot != null) mapRoot = pcgRoot.transform;
            if (mapRoot == null)
            {
                PcgMapSystem system = Object.FindObjectOfType<PcgMapSystem>();
                if (system != null) mapRoot = system.Root;
            }

            Vector3 offset = mapRoot != null ? mapRoot.position : MapRootOffset;
            if (mapRoot == null)
                Debug.LogWarning("[列车] 场景里既没有 [PCG] 也没有 PcgMapSystem，按常数 " + offset + " 对齐，位置可能整体偏掉。");
            else if (Mathf.Abs(offset.y) > 20f)
                Debug.LogWarning("[列车] 对齐用的根 " + mapRoot.name + " 在 y=" + offset.y + "，比地形高得多，位置大概率会歪。");

            RailLayer.PathDto path = LongestPath(rail, out string group, out int index);
            Vector3[] anchors = path == null ? new Vector3[0] : AnchorsOf(map, path, offset);
            if (anchors.Length < 2)
            {
                EditorUtility.DisplayDialog("列车", "铁路数据里没有可用的连续线路（至少两格）。", "好");
                return;
            }

            // 幂等：先清掉上一次插进去的（含子树），否则点两次会有两列车在跑
            GameObject old = GameObject.Find(TrainRootName);
            while (old != null)
            {
                Object.DestroyImmediate(old);
                old = GameObject.Find(TrainRootName);
            }

            var root = new GameObject(TrainRootName);
            root.transform.position = offset;

            var trackGo = new GameObject("轨道 " + group + "[" + index + "] " + path.p.Length + " 格");
            trackGo.transform.SetParent(root.transform, false);
            var track = trackGo.AddComponent<TrainRailTrack>();
            track.anchors = anchors;
            track.showLine = false;      // 主场景里已经有铺好的轨，参考线只会碍眼
            track.Rebuild();

            var convoyGo = new GameObject("列车");
            convoyGo.transform.SetParent(root.transform, false);
            var convoy = convoyGo.AddComponent<TrainConvoy>();
            convoy.track = track;
            BuildConvoyCars(convoy, 5, true);
            // ★ startOffset 由 BuildConvoyCars 依實測車距設好（= carSpacing × 2），
            //   否則車尾的 s 會是負的被夾到 0，開局五節車疊在起點。
            convoy.Place();              // 编辑期就摆好，进 Play 不会闪一下

            // 高度自检：列车是在 cell.Height 上跑的，万一场景地形与 JSON 不是同一版
            // （重新生成过地图但没重建场景），车就会整列浮在地面上方或埋进地里。
            float yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 0; i < anchors.Length; i++)
            {
                if (anchors[i].y < yMin) yMin = anchors[i].y;
                if (anchors[i].y > yMax) yMax = anchors[i].y;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeObject = convoyGo;
            EditorGUIUtility.PingObject(convoyGo);

            Debug.Log(string.Format(
                "[列车] 已插入 {0}：线路 {1}[{2}] {3} 格 / 锚点 {4} / 曲线 {5:0.0} 米 / 车厢 {6} 节\n" +
                "  地图根 = {7}（PcgMapSystem.Root {8}）\n" +
                "  高度自检：锚点 Y {9:F2} ~ {10:F2}；JSON 地形 Y {11:F2} ~ {12:F2}（两者应当大致吻合）\n" +
                "  主场景没有站台标记 ⇒ 这一列只会一路跑到终点停住。要减速到站，把带 TrainStation 的空物体摆到轨道旁边再重建。",
                scene.name, group, index, path.p.Length, anchors.Length, track.Length, convoy.cars.Length,
                offset, mapRoot != null ? mapRoot.name : "（无）",
                yMin, yMax, map.MinHeight, map.MaxHeight));
        }

        static Vector3[] Offset(Vector3[] src, Vector3 d)
        {
            var dst = new Vector3[src.Length];
            for (int i = 0; i < src.Length; i++) dst[i] = src[i] + d;
            return dst;
        }

        /// <summary>铺一条试验线：轨道 + 3 节占位车 + 3 个站台标记。返回曲线长度。</summary>
        static float BuildLabLine(Transform parent, string label, Vector3[] world, float[] stops, bool flatGround)
        {
            var line = new GameObject(label);
            line.transform.SetParent(parent, false);

            var trackGo = new GameObject("轨道");
            trackGo.transform.SetParent(line.transform, false);
            var track = trackGo.AddComponent<TrainRailTrack>();
            track.anchors = world;
            track.showLine = true;
            track.Rebuild();

            if (!track.Spline.IsUsable)
            {
                Debug.LogWarning("[到站减速试验] " + label + " 曲线不可用，跳过。");
                return 0f;
            }

            BuildGround(line.transform, world, flatGround);

            var convoyGo = new GameObject("列车（3 节）");
            convoyGo.transform.SetParent(line.transform, false);
            var convoy = convoyGo.AddComponent<TrainConvoy>();
            convoy.track = track;
            // ④ 是平地 + 起伏的調參場：固定 3 節占位車，不吃整列 prefab（真車廂會擋住看輪子與停準）
            convoy.cars = BuildPlaceholderCars(convoyGo.transform, 3);
            ApplyCarSet(convoy);
            convoy.logStops = true;
            // ★ 试验线是**开放轨道**（首尾没接上）：不绕圈，跑到底就停。
            //   一绕圈 headS 一 Wrap 就会从终点瞬移到起点，看上去就是"列车闪一下"。
            // ★ 开局让整列都在轨上：车尾的 s = startOffset - 2*carSpacing，太小会被夹到 0 而叠在车头处
            convoy.startOffset = convoy.carSpacing * 2f;

            var marks = new List<TrainStation>(stops.Length);
            for (int i = 0; i < stops.Length; i++)
            {
                float s = stops[i] * track.Length;
                Vector3 p = track.Spline.PositionAt(s);

                var go = new GameObject(string.Format("站{0} @{1:0}米", (char)('A' + i), s));
                go.transform.SetParent(line.transform, false);
                go.transform.position = p + Vector3.up * 0.4f;

                var station = go.AddComponent<TrainStation>();
                station.stationName = label + " 站" + (char)('A' + i);
                station.dwell = 2.5f;
                marks.Add(station);

                // 站台：贴着轨道的一块矮台，肉眼判断"停没停准"就看车头对没对上它
                GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                platform.name = "站台";
                platform.transform.SetParent(go.transform, false);
                platform.transform.localPosition = new Vector3(1.7f, -0.15f, 0f);
                platform.transform.localScale = new Vector3(1.2f, 0.5f, 4.6f);
            }
            convoy.stations = marks.ToArray();
            // ★ 编辑期就摆一次：否则保存的场景里所有车厢都叠在世界原点，进 Play 第一帧才瞬移到轨道上（肉眼看到的就是"闪现一下又没了"）
            convoy.Place();

            Debug.Log(string.Format("[到站减速试验] {0}：锚点 {1} / 曲线 {2:0.0} 米 / 站 {3} 个",
                label, world.Length, track.Length, marks.Count));
            return track.Length;
        }

        /// <summary>平地铺一整块底板；起伏线逐锚点铺小台，好看出轨道是贴着地形走的。</summary>
        static void BuildGround(Transform parent, Vector3[] world, bool flatGround)
        {
            if (flatGround)
            {
                GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slab.name = "地面（平地）";
                slab.transform.SetParent(parent, false);
                Vector3 mid = world[world.Length / 2];
                slab.transform.position = new Vector3(mid.x, -0.6f, mid.z);
                slab.transform.localScale = new Vector3(world[world.Length - 1].x - world[0].x + 12f, 1f, 26f);
                return;
            }

            for (int i = 0; i < world.Length; i += 2)
            {
                GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = "地面_" + i;
                plate.transform.SetParent(parent, false);
                plate.transform.position = world[i] + Vector3.down * 0.75f;
                plate.transform.localScale = new Vector3(7f, 1.2f, 8.5f);
            }
        }

        // ─────────────────────────────────────────────────────────────
        // 列車視覺：優先採用 Assets/Settings/Train/TrainConsist.asset 裡指定的「整列 prefab」，
        // 沒有才生成占位長方體。結構契約見 Docs/列车-脚本与交接-2026-11-08.md §2。
        // ─────────────────────────────────────────────────────────────

        /// <summary>整列車 prefab 的配置資產。固定路徑 —— 靜態菜單沒有別的辦法找到它。</summary>
        const string ConsistPath = "Assets/Settings/Train/TrainConsist.asset";

        static TrainConsist LoadConsist()
        {
            TrainConsist kit = AssetDatabase.LoadAssetAtPath<TrainConsist>(ConsistPath);
            if (kit == null)
                Debug.LogWarning("[列车] 找不到 " + ConsistPath + "：这次用占位长方体。要放真车厢，先建这个资产并指定整列 prefab。");
            return kit;
        }

        /// <summary>
        /// 给一列车上车厢，并按 prefab 实测尺寸校正 carSpacing / bogieHalf / startOffset。
        /// ① 验收场景与 ⑤ 主场景插入共用这一条，两处不会再各写一套。
        /// </summary>
        static void BuildConvoyCars(TrainConvoy convoy, int placeholderCount, bool allowConsist)
        {
            TrainConsist kit = allowConsist ? LoadConsist() : null;
            convoy.cars = BuildCars(convoy.transform, placeholderCount, kit, out bool usesConsist);
            if (convoy.cars == null) convoy.cars = new Transform[0];

            if (usesConsist && convoy.cars.Length >= 2) FitMotionToCars(convoy, convoy.cars, kit);
            else ApplyCarSet(convoy);

            // ★ 开局整列都要在轨上：车尾的 s = startOffset - i*carSpacing，不设就是负的、
            //   被 Clamp 到 0 ⇒ 开局五节车叠在起点。放这里，①②⑤ 都不會再漏。
            convoy.startOffset = convoy.carSpacing * 2f;

            // ★ 先自己摆一次再做过道：过道要量「车在轨道上的实际端面」，
            //   车还在 prefab 快照位置时量出来的接点会落在旧地方。
            convoy.Place();

            // 過道要在車擺好之後才生（見上）。
            if (usesConsist && convoy.cars.Length >= 2 && kit.makeGangways) BuildGangways(convoy, kit);
        }

        /// <summary>建车厢：有整列 prefab 就用它；prefab 結構不對時按配置決定報錯還是退回占位。</summary>
        static Transform[] BuildCars(Transform convoyParent, int placeholderCount, TrainConsist kit, out bool usesConsist)
        {
            usesConsist = false;
            if (kit != null && kit.trainPrefab != null)
            {
                Transform[] fromPrefab = BuildCarsFromConsist(convoyParent, kit);
                if (fromPrefab != null && fromPrefab.Length > 0) { usesConsist = true; return fromPrefab; }

                if (!kit.usePlaceholderWhenInvalid)
                {
                    EditorUtility.DisplayDialog("列车",
                        "整列 prefab 的结构不对：找不到 Car_0 / Car_1 … 车厢节点。\n\n"
                        + "结构照 Docs/列车-脚本与交接-2026-11-08.md §2：prefab 根 → Car_N → Body（＋ Bogie_F / Bogie_R）。\n"
                        + "暂时不想换：把 " + ConsistPath + " 的 trainPrefab 清空，菜单会改回占位长方体。", "好");
                    return new Transform[0];
                }
                Debug.LogWarning("[列车] 整列 prefab 结构不对，按配置退回占位长方体。");
            }
            else if (kit != null)
            {
                Debug.Log("[列车] " + ConsistPath + " 还没指定 trainPrefab：这次仍用占位长方体。"
                    + "做好整列 prefab 后把它拖进该资产的 trainPrefab 字段，再点一次菜单 ⑤。");
            }
            return BuildPlaceholderCars(convoyParent, placeholderCount);
        }

        /// <summary>把配置好的整列 prefab 實例化進 [列车]，再從裡面收出 Car_*。失敗回 null。</summary>
        static Transform[] BuildCarsFromConsist(Transform convoyParent, TrainConsist kit)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(kit.trainPrefab, convoyParent) as GameObject;
            if (instance == null) return null;

            // prefab 自己的根位移不參與計算（車廂的世界位姿每幀由 TrainConvoy 寫死）；
            // 縮放保留作者設定，不擅自改成 1 —— 有人整套模型是 0.01 比例做的。
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            // prefab 若自帶運動 / 軌道元件，會和 [列车] 這一套互相搶位置 —— 一律拆掉並講出來，
            // 免得日後有人在 prefab 上調參卻毫無效果。
            TrainConvoy[] fights = instance.GetComponentsInChildren<TrainConvoy>(true);
            for (int i = 0; i < fights.Length; i++)
            {
                Debug.LogWarning("[列车] prefab 里的 TrainConvoy 已移除：" + fights[i].name + "（运动统一由 [列车]/Convoy 驱动）");
                Object.DestroyImmediate(fights[i]);
            }
            TrainRailTrack[] tracks = instance.GetComponentsInChildren<TrainRailTrack>(true);
            for (int i = 0; i < tracks.Length; i++)
            {
                Debug.LogWarning("[列车] prefab 里的 TrainRailTrack 已移除：" + tracks[i].name + "（轨道用当前场景现烘的这一条）");
                Object.DestroyImmediate(tracks[i]);
            }
            LineRenderer[] lines = instance.GetComponentsInChildren<LineRenderer>(true);
            for (int i = 0; i < lines.Length; i++) Object.DestroyImmediate(lines[i]);

            List<Transform> cars = CollectCars(instance.transform);
            if (cars.Count == 0)
            {
                Debug.LogError("[列车] " + kit.trainPrefab.name + " 里找不到 Car_0 / Car_1 …：结构不符合契约，整列没有生成。");
                Object.DestroyImmediate(instance);
                return null;
            }

            for (int i = 0; i < cars.Count; i++)
            {
                Transform car = cars[i];
                if (car.childCount == 0)
                    Debug.LogWarning("[列车] " + car.name + " 底下是空的：应该有 Body（车体）。");
                else if (car.Find("Body") == null)
                    Debug.LogWarning("[列车] " + car.name + " 找不到子物体 Body：车体会跟着车根走，但契约要求车体挂在 Body 下。");
                if (car.Find("Bogie_F") == null || car.Find("Bogie_R") == null)
                    Debug.Log("[列车] " + car.name + " 没有完整的 Bogie_F / Bogie_R：转向架不会被摆到轨上（车体照常沿轨道走）。");
            }

            Debug.Log(string.Format("[列车] 使用整列 prefab：{0}（车厢 {1} 节）", kit.trainPrefab.name, cars.Count));
            return cars.ToArray();
        }

        /// <summary>收 prefab 裡的 Car_N，按 N 排序。只看名字 —— 腳本本身就是靠名字找的。</summary>
        static List<Transform> CollectCars(Transform root)
        {
            var found = new List<Transform>();
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == root) continue;
                int index;
                if (!CarIndex(all[i].name, out index)) continue;
                found.Add(all[i]);
            }
            found.Sort(delegate (Transform a, Transform b)
            {
                int ia, ib;
                CarIndex(a.name, out ia);
                CarIndex(b.name, out ib);
                if (ia != ib) return ia.CompareTo(ib);
                return a.GetSiblingIndex().CompareTo(b.GetSiblingIndex());
            });
            return found;
        }

        /// <summary>"Car_3" ⇒ 3。名字不符回 false。</summary>
        static bool CarIndex(string name, out int index)
        {
            index = -1;
            if (string.IsNullOrEmpty(name) || !name.StartsWith("Car_", System.StringComparison.Ordinal)) return false;
            return int.TryParse(name.Substring(4), out index);
        }

        /// <summary>
        /// 用 prefab 的實測尺寸校正運動參數：車距太小過彎會穿插，bogieHalf 太大車會「軟」。
        /// 量不到的項目一律保留預設值並警告，不猜。
        /// </summary>
        static void FitMotionToCars(TrainConvoy convoy, Transform[] cars, TrainConsist kit)
        {
            // 1) 車距 = 相鄰兩節車心的平均距離
            float sum = 0f;
            int pairs = 0;
            for (int i = 1; i < cars.Length; i++)
            {
                if (cars[i] == null || cars[i - 1] == null) continue;
                sum += Vector3.Distance(cars[i].position, cars[i - 1].position);
                pairs++;
            }
            float measuredSpacing = pairs > 0 ? sum / pairs : 0f;

            // 2) 車長 = 每節車所有 Renderer 包圍盒的 max(X,Z) 的中位數（「⑥ 正規化」用同一把尺）
            float carLength = MedianCarLength(cars);

            // 3) 轉向架半距（＝車心到前/後轉向架的距離，也是定車身朝向的基線）。
            //    先量 prefab 自己的 Bogie_F–Bogie_R：在 Car_N 的**局部座標**量，不受快照旋轉影響。
            //    但量到的值要合理（0.30~0.55 個車長）才採用 —— 太短車會用很短的基線定方向，
            //    車頭車尾在彎道上會掃出去，看起來就是互插。
            var halves = new List<float>();
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                Transform f = cars[i].Find("Bogie_F");
                Transform r = cars[i].Find("Bogie_R");
                if (f == null || r == null) continue;
                float half = Vector3.Distance(f.localPosition, r.localPosition) * 0.5f;
                if (half > 0.05f) halves.Add(half);
            }
            float measuredHalf = 0f;
            if (halves.Count > 0)
            {
                halves.Sort();
                measuredHalf = halves[halves.Count / 2];
            }

            bool halfInBand = carLength > 0.05f
                && measuredHalf >= carLength * 0.30f
                && measuredHalf <= carLength * 0.55f;

            if (kit != null && kit.bogieHalfOverride > 0.001f)
                convoy.bogieHalf = kit.bogieHalfOverride;
            else if (halfInBand)
                convoy.bogieHalf = measuredHalf;
            else if (carLength > 0.05f)
                convoy.bogieHalf = carLength * 0.48f;   // 轉向架擺在車頭/車尾內側一點

            // 4) 車距 = 相鄰兩節車心在**軌道上**的弧長差。只認「車長 + 淨空」。
            //    ★ 刻意不去量 prefab 裡 Car_N 的間隔：很多人是把跑起來的列車直接複製成 prefab，
            //      Car_N 帶著快照當下的位置與旋轉（甚至兩節重疊），量到的數字不可信 ——
            //      上一版就是照它排，結果 3.6 米的車只隔 2.6 米，整列插在一起。
            //    ★ 淨空取 0.18 × 車長：車身是「兩轉向架連線」的弦，彎道上車頭車尾會往內切，
            //      切進去的量約 bogieHalf²/(2R)；R 最小的彎也吃得下 0.18L 這個餘裕。
            float clearance = kit != null && kit.carGap > 0.001f
                ? kit.carGap
                : Mathf.Clamp(carLength * 0.18f, 0.35f, 1.5f);

            float required = carLength > 0.05f ? carLength + clearance : 0f;
            float spacing = required > 0.05f ? required : measuredSpacing;
            if (spacing > 0.05f) convoy.carSpacing = spacing;

            Debug.Log(string.Format(
                "[列车] prefab 实测：车长 {0:F2} 米 / Bogie 半距 {1:F2} 米（{2}）/ prefab 里 Car_N 间距 {3:F2} 米（不采用）\n"
                + "  ⇒ carSpacing {4:F2} 米（车长 + 净空 {5:F2} 米）、bogieHalf {6:F2} 米。",
                carLength,
                measuredHalf,
                halfInBand ? "在合理范围，采用" : "不合理（应约车长一半），改用 0.48 × 车长",
                measuredSpacing,
                convoy.carSpacing, clearance, convoy.bogieHalf));

            if (carLength <= 0.05f)
            {
                Debug.LogWarning("[列车] prefab 里量不到车体尺寸（没有 Renderer）：车长/车距保持默认，可能会插。");
            }
        }

        /// <summary>
        /// 車長 = 每節車所有 Renderer 包圍盒的 max(X, Z)，取中位數（避免某一節特別怪帶偏）。
        /// 用 max 而不是只看 Z：有人會在 prefab 裡把某節車轉 90 度擺。量不到回 0。
        /// </summary>
        static float MedianCarLength(Transform[] cars)
        {
            var lengths = new List<float>();
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                float len = 0f;
                Renderer[] rs = cars[i].GetComponentsInChildren<Renderer>(true);
                for (int k = 0; k < rs.Length; k++)
                {
                    float x = rs[k].bounds.size.x;
                    float z = rs[k].bounds.size.z;
                    float longest = x > z ? x : z;
                    if (longest <= 0.0001f)
                    {
                        MeshFilter mf = rs[k].GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                            longest = mf.sharedMesh.bounds.size.z * Mathf.Abs(rs[k].transform.lossyScale.z);
                    }
                    if (longest > len) len = longest;
                }
                if (len > 0.01f) lengths.Add(len);
            }
            if (lengths.Count == 0) return 0f;
            lengths.Sort();
            return lengths[lengths.Count / 2];
        }

        /// <summary>
        /// ⑥ 把 prefab 裡的 Car_N 重新排成「沿 +Z、等距、不旋轉」，間距 = 車長 + 淨空。
        ///
        /// 為什麼要做：很多人是把跑起來的列車直接複製成 prefab，Car_N 帶著快照當下的位置與旋轉，
        /// 甚至兩節疊在同一個點。執行期無所謂（Place() 每幀用曲線覆寫），但編輯器裡看 prefab 很亂，
        /// 而且任何「讀 Car_N 位置」的邏輯都會被它騙。排過之後 prefab 自己就是可讀的。
        /// </summary>
        [MenuItem("Snowrail/列车/⑥ 正规化 prefab 的 Car_N 间距", false, 74)]
        public static void NormalizePrefabLayout()
        {
            TrainConsist kit = AssetDatabase.LoadAssetAtPath<TrainConsist>(ConsistPath);
            GameObject target = kit != null ? kit.trainPrefab : null;

            if (target == null)
            {
                // 還沒指定就吃 Project 視窗選到的那份 prefab，方便「先整理、再指定」。
                GameObject sel = Selection.activeObject as GameObject;
                if (sel != null)
                {
                    string sp = AssetDatabase.GetAssetPath(sel);
                    if (!string.IsNullOrEmpty(sp) && sp.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
                        target = sel;
                }
            }

            if (target == null)
            {
                EditorUtility.DisplayDialog("列车", "没有可整理的 prefab。\n先在 " + ConsistPath
                    + " 指定 trainPrefab，或在 Project 视窗选中一份 prefab 再点这个菜单。", "好");
                return;
            }

            string path = AssetDatabase.GetAssetPath(target);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("列车", "这个对象不是 prefab 资产：" + target.name, "好");
                return;
            }

            if (!EditorUtility.DisplayDialog("列车",
                "会直接改写这份 prefab 里 Car_N 的位置与旋转：\n\n" + path
                + "\n\n间距 = 实测车长 + 净空。建议先确认这份 prefab 已经存好（这个操作没有预览）。", "改", "取消"))
                return;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                List<Transform> cars = CollectCars(root.transform);
                if (cars.Count == 0)
                {
                    EditorUtility.DisplayDialog("列车", "这份 prefab 里找不到 Car_0 / Car_1 …，没有东西可排。", "好");
                    return;
                }

                float carLength = MedianCarLength(cars.ToArray());
                float gap = kit != null && kit.carGap > 0.001f
                    ? kit.carGap
                    : Mathf.Clamp(carLength * 0.18f, 0.35f, 1.5f);
                float spacing = carLength > 0.05f ? carLength + gap : 4.2f;

                for (int i = 0; i < cars.Count; i++)
                {
                    cars[i].localPosition = new Vector3(0f, 0f, -i * spacing);
                    cars[i].localRotation = Quaternion.identity;
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);

                Debug.Log(string.Format(
                    "[列车] ⑥ 已正规化 {0}：{1} 节车沿 +Z 等距排开，间距 {2:F2} 米（车长 {3:F2} + 净空 {4:F2} 米）。",
                    path, cars.Count, spacing, carLength, gap));

                Transform parent = cars[0].parent;
                if (parent != null && parent != root.transform)
                    Debug.Log("[列车] 注意：Car_N 的父物体是「" + parent.name
                        + "」，它的位移/旋转没有动 —— 编辑期看到整列偏一边是它造成的，进 Play 后 Place() 会盖掉。");

                AssetDatabase.SaveAssets();
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>做一個過道「半截」：有 prefab 就實例化，沒有就生占位長方體（占位體不吃碰撞）。</summary>
        static Transform MakeGangwayPart(TrainConvoy convoy, TrainConsist kit, string name)
        {
            GameObject go;
            if (kit.gangwayPrefab != null)
            {
                go = PrefabUtility.InstantiatePrefab(kit.gangwayPrefab, convoy.transform) as GameObject;
                if (go == null) return null;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(convoy.transform, false);
                go.transform.localScale = new Vector3(kit.gangwayWidth, kit.gangwayHeight, 1f);
                // 占位體不吃碰撞：現在只是看的，真正走動的碰撞由車內那套系統決定
                Collider col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
            }

            go.name = name;
            return go.transform;
        }

        /// <summary>做一個「橡膠套」空物件：只有 MeshFilter + MeshRenderer，頂點由 TrainGangways 每幀算。</summary>
        static Transform MakeSleevePart(TrainConvoy convoy, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(convoy.transform, false);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>();
            return go.transform;
        }

        /// <summary>
        /// 在車廂之間鋪過道（風擋）。冪等：已有的先拆掉再建。
        /// 過道本體由 <see cref="TrainGangways"/> 每幀擺到兩節車之間並沿 Z 伸縮；
        /// 這裡只負責生物件、接線、把尺寸填進去。
        /// </summary>
        static void BuildGangways(TrainConvoy convoy, TrainConsist kit)
        {
            // 舊的先拆（可能來自上一次菜單、或 prefab 裡帶進來的）
            TrainGangways old = convoy.GetComponent<TrainGangways>();
            if (old != null)
            {
                if (old.links != null)
                {
                    for (int i = 0; i < old.links.Length; i++)
                        if (old.links[i] != null && old.links[i].gameObject != convoy.gameObject)
                            Object.DestroyImmediate(old.links[i].gameObject);
                }
                if (old.collars != null)
                {
                    for (int i = 0; i < old.collars.Length; i++)
                        if (old.collars[i] != null && old.collars[i].gameObject != convoy.gameObject)
                            Object.DestroyImmediate(old.collars[i].gameObject);
                }
                Object.DestroyImmediate(old);
            }

            int seams = convoy.cars.Length - 1;
            if (seams <= 0) return;

            // 一條縫：一根主體（你的 prefab／占位長方體）+ 兩個程序生成的橡膠套
            var links = new Transform[seams];
            var collars = new Transform[seams * 2];
            for (int i = 0; i < seams; i++)
            {
                links[i] = MakeGangwayPart(convoy, kit, "Gangway_" + i);
                collars[i * 2] = MakeSleevePart(convoy, "Gangway_" + i + "_sleeveA");
                collars[i * 2 + 1] = MakeSleevePart(convoy, "Gangway_" + i + "_sleeveB");
            }

            TrainGangways sys = convoy.gameObject.AddComponent<TrainGangways>();
            sys.Bind(convoy, links, MedianCarLength(convoy.cars));
            sys.collars = collars;
            sys.collarSleeves = true;
            sys.sleeveLength = kit.gangwaySleeveLength;
            sys.sleeveMaterial = kit.gangwaySleeveMaterial;
            sys.tuck = kit.gangwayTuck;
            sys.halvesOverlap = kit.gangwayOverlap;
            sys.splitHalves = true;
            // 占位長方體 → 寬高照每節車的實測斷面自動定；有造型的 prefab → 只拉長度，截面照 prefab。
            sys.autoCrossSection = kit.gangwayPrefab == null;
            sys.crossShrink = kit.gangwayCrossShrink;
            sys.Place();
            sys.LogExtents();

            Debug.Log(string.Format(
                "[列车] 已生成 {0} 段过道：每缝 1 根主体（{1}）+ 2 个程序橡胶套（各让出 {2:F2} 米），"
                + "按每节车的实测端面接。截面{3}。",
                seams,
                kit.gangwayPrefab != null ? kit.gangwayPrefab.name : "占位长方体",
                kit.gangwaySleeveLength,
                kit.gangwayPrefab != null
                    ? "照 prefab 自己的造型，只拉长度"
                    : string.Format("照车体实测自动定宽高（占 {0:P0}）", Mathf.Clamp(kit.gangwayCrossShrink, 0.2f, 1f))));
        }

        /// <summary>占位長方體：默认五节，每节下面 Body（换视觉的地方）+ 前后转向架空节点。</summary>
        static Transform[] BuildPlaceholderCars(Transform parent, int count)
        {
            // ★ 车宽 1.05 = 2.2 × 现役轨距 0.476（收窄后），接近真实列车的车宽/轨距比。
            //   这是**美术试用比例**，不是定稿尺寸 —— 换真模型时只替换 Body，根节点契约不变。
            const float length = 3.6f, width = 1.05f, height = 1.4f;
            const float halfGauge = 0.238f;   // = 0.476 / 2，轮对必须踩在两根钢轨上
            var cars = new Transform[count];

            for (int i = 0; i < count; i++)
            {
                var car = new GameObject("Car_" + i).transform;
                car.SetParent(parent, false);

                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = "Body";
                body.transform.SetParent(car, false);
                // ★ 长轴必须落在局部 +Z：TrainConvoy 用 LookRotation(前转向架 - 后转向架) 定朝向，
                //   前进方向是 +Z。写成 (length, height, width) 会让 3.6 米那条边横在左右两侧，
                //   表现就是"车厢横着跑"。
                body.transform.localScale = new Vector3(width, height, length);
                // ★ 车根 = 转向架所在高度（= 轨面）。车体要抬到轨面以上：半个车高 + 一点离地。
                body.transform.localPosition = Vector3.up * (height * 0.5f + 0.18f);

                var bogieF = MakeBogie(car, "Bogie_F", halfGauge);
                var bogieR = MakeBogie(car, "Bogie_R", halfGauge);
                bogieF.localPosition = new Vector3(0f, 0f, 0f);
                bogieR.localPosition = new Vector3(0f, 0f, 0f);

                cars[i] = car;
            }
            return cars;
        }

        /// <summary>一个转向架 = 一个空节点 + 左右两个轮位（横向 ±半轨距，踩在钢轨上）。</summary>
        static Transform MakeBogie(Transform car, string name, float halfGauge)
        {
            var bogie = new GameObject(name).transform;
            bogie.SetParent(car, false);

            var left = new GameObject("Wheel_L").transform;
            left.SetParent(bogie, false);
            left.localPosition = new Vector3(-halfGauge, 0f, 0f);

            var right = new GameObject("Wheel_R").transform;
            right.SetParent(bogie, false);
            right.localPosition = new Vector3(halfGauge, 0f, 0f);

            return bogie;
        }

        static void BuildCamera(Vector3[] anchors)
        {
            Vector3 mid = anchors[anchors.Length / 2];

            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.farClipPlane = 3000f;
            go.transform.position = mid + new Vector3(34f, 38f, -34f);
            go.transform.LookAt(mid + Vector3.up * 2f);
        }

        static void BuildLight()
        {
            var go = new GameObject("Directional Light");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            go.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
        }

        // ────────────────────────────────────────────────────────────
        // 以下由 main 併入：曲線發布（⑦⑧⑨）與車廂尺寸配置（⑩）
        // ────────────────────────────────────────────────────────────

        [MenuItem("Snowrail/列车/⑦ 发布最终曲线（重算 pHash + 签名）", false, 75)]
        public static void PublishFinalCurves()
        {
            MapData map = MapDataLoader.LoadFromStreamingAssets();
            if (map != null && map.Layout == null)
            {
                PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings.asset");
                if (settings != null) PcgLayoutPreparation.Apply(map, settings);
            }

            var input = new RailCurvePublishInput
            {
                inputPath = Path.GetFullPath(CurvePath),
                outputPath = Path.GetFullPath(CurvePath),
                mapName = RailCurveContract.MapName,
                rootOffset = map != null ? RootOffsetOf(map) : Vector3.zero,
                terrainRevision = ReadTerrainRevision(),
                algorithm = "",   // 沿用生成端写进文件根级的实际参数，不在菜单里猜
                stationsPath = ""
            };

            RailCurveFile file;
            string message;
            if (!RailCurvePublisher.Publish(map, input, out file, out message))
            {
                EditorUtility.DisplayDialog("发布曲线", message, "好");
                Debug.LogWarning("[轨道曲线] 发布失败：" + message);
                return;
            }
            AssetDatabase.Refresh();
            Debug.Log("[轨道曲线] " + message);
        }

        /// <summary>发布到指定文件（给 Codex 的 P1 集成用：输入是它烘好的曲线，输出进它的包）。</summary>
        [MenuItem("Snowrail/列车/⑧ 发布到指定文件…", false, 76)]
        public static void PublishFinalCurvesTo()
        {
            string pick = EditorUtility.OpenFilePanel("选择要发布的曲线（已含最终点数组）", "Assets/StreamingAssets", "json");
            if (string.IsNullOrEmpty(pick)) return;
            string rel = pick.Replace('\\', '/');
            int idx = rel.IndexOf("Assets/", System.StringComparison.Ordinal);
            if (idx < 0)
            {
                EditorUtility.DisplayDialog("发布曲线", "只能发布 Assets 目录下的文件。", "好");
                return;
            }
            string assetPath = rel.Substring(idx);

            // 可选：同时盖站区表（曲线与站区必须同 pHash，2026-11-09 Codex §26）
            string pickStations = EditorUtility.OpenFilePanel("选择要一起盖 pHash 的站区表（取消 = 跳过）", "Assets/StreamingAssets", "json");
            string stationsAsset = "";
            if (!string.IsNullOrEmpty(pickStations))
            {
                string srel = pickStations.Replace('\\', '/');
                int sidx = srel.IndexOf("Assets/", System.StringComparison.Ordinal);
                if (sidx >= 0) stationsAsset = srel.Substring(sidx);
            }

            MapData map = MapDataLoader.LoadFromStreamingAssets();
            if (map != null && map.Layout == null)
            {
                PcgSettings settings = AssetDatabase.LoadAssetAtPath<PcgSettings>("Assets/Settings/PcgSettings.asset");
                if (settings != null) PcgLayoutPreparation.Apply(map, settings);
            }

            var input = new RailCurvePublishInput
            {
                inputPath = Path.GetFullPath(assetPath),
                outputPath = Path.GetFullPath(assetPath),
                mapName = "",
                rootOffset = map != null ? RootOffsetOf(map) : Vector3.zero,
                terrainRevision = ReadTerrainRevision(),
                algorithm = "",
                stationsPath = string.IsNullOrEmpty(stationsAsset) ? "" : Path.GetFullPath(stationsAsset)
            };

            RailCurveFile file;
            string message;
            if (!RailCurvePublisher.Publish(map, input, out file, out message))
            {
                EditorUtility.DisplayDialog("发布曲线", message, "好");
                return;
            }
            AssetDatabase.Refresh();
            Debug.Log("[轨道曲线] " + message);
        }

        /// <summary>读 Codex 的地形归档 revision；没有归档就返回空串（不伪造）。</summary>
        /// <summary>
        /// 发布 P1 长途曲线：地图不读 DefaultFileName，而是读 <c>MapArchives/P1/manifest.json</c>，
        /// 布局用 P1 的 settlement / rail 两份真实 DTO 装配（与运行时装载器同一套类），
        /// 一次把曲线 + 站区 + crossings 绑成同一个 pHash。
        /// </summary>
        [MenuItem("Snowrail/列车/⑨ 发布 P1 长途曲线（绑定站区与 crossings）", false, 77)]
        public static void PublishP1Curves()
        {
            const string dir = "Assets/StreamingAssets/";
            string manifest = Path.GetFullPath(dir + "MapArchives/P1/manifest.json");
            if (!File.Exists(manifest))
            {
                EditorUtility.DisplayDialog("发布 P1 曲线", "找不到 " + manifest + "\n先让 Codex 打包 P1 地形档案。", "好");
                return;
            }

            MapData map = PcgMapArchive.Load(manifest);
            if (map == null)
            {
                EditorUtility.DisplayDialog("发布 P1 曲线", "P1 地形档案读不出来：" + manifest, "好");
                return;
            }

            string settlementPath = Path.GetFullPath(dir + "long_settlement_p1.json");
            string railPath = Path.GetFullPath(dir + "long_rail_p1.json");
            string curvePath = Path.GetFullPath(dir + "long_rail_curve_p1.json");
            string stationsPath = Path.GetFullPath(dir + "long_stations_p1.json");
            if (!File.Exists(settlementPath) || !File.Exists(railPath) || !File.Exists(curvePath))
            {
                EditorUtility.DisplayDialog("发布 P1 曲线",
                    "缺文件：long_settlement_p1.json / long_rail_p1.json / long_rail_curve_p1.json 必须同时在 StreamingAssets。", "好");
                return;
            }

            SettlementLayer.SettlementDto settlements =
                JsonUtility.FromJson<SettlementLayer.SettlementDto>(File.ReadAllText(settlementPath));
            RailLayer.RailDto railway = JsonUtility.FromJson<RailLayer.RailDto>(File.ReadAllText(railPath));
            PcgLayoutPreparation.Attach(map, new PcgWorldLayout(map, settlements, railway), null);

            string terrain = ReadTerrainRevision("P1");
            if (string.IsNullOrEmpty(terrain))
            {
                EditorUtility.DisplayDialog("发布 P1 曲线", "读不到 P1 的 mapRevision（manifest 里没有？）。", "好");
                return;
            }

            var input = new RailCurvePublishInput
            {
                inputPath = curvePath,
                outputPath = curvePath,
                mapName = "p1",
                rootOffset = Vector3.zero,          // P1 的根偏移就是 0（p 已是世界坐标）
                terrainRevision = terrain,
                algorithm = "",                     // 读文件根级，不猜
                stationsPath = File.Exists(stationsPath) ? stationsPath : "",
                railPath = railPath
            };

            RailCurveFile file;
            string message;
            if (!RailCurvePublisher.Publish(map, input, out file, out message))
            {
                EditorUtility.DisplayDialog("发布 P1 曲线", message, "好");
                Debug.LogWarning("[轨道曲线] P1 发布失败：" + message);
                return;
            }

            AssetDatabase.Refresh();
            Debug.Log("[轨道曲线] " + message);
        }

        static string ReadTerrainRevision()
        {
            return ReadTerrainRevision(RailCurveContract.MapName);
        }

        static string ReadTerrainRevision(string mapName)
        {
            string p = "Assets/StreamingAssets/MapArchives/" + mapName + "/manifest.json";
            if (!File.Exists(Path.GetFullPath(p))) return "";
            string txt = File.ReadAllText(Path.GetFullPath(p));
            var m = System.Text.RegularExpressions.Regex.Match(txt, "\"mapRevision\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value : "";
        }


        static TrainCarSet LoadCarSet()
        {
            return AssetDatabase.LoadAssetAtPath<TrainCarSet>(CarSetPath);
        }

        /// <summary>新建或定位车厢尺寸配置资产。用户改完尺寸，再点 ①/⑤ 重生成即可看到效果。</summary>
        /// <summary>新建或定位车厢尺寸配置资产。用户改完尺寸，再点 ①/⑤ 重生成即可看到效果。</summary>
        [MenuItem("Snowrail/列车/⑩ 新建或定位车厢尺寸配置", false, 78)]
        static void CreateOrSelectCarSet()
        {
            var current = LoadCarSet();
            if (current == null)
            {
                current = ScriptableObject.CreateInstance<TrainCarSet>();
                if (!AssetDatabase.IsValidFolder("Assets/Settings"))
                    AssetDatabase.CreateFolder("Assets", "Settings");
                AssetDatabase.CreateAsset(current, CarSetPath);
                AssetDatabase.SaveAssets();
                Debug.Log("[列车] 已新建 " + CarSetPath + "：改里面的长/宽/高/轨距，再点 ① 或 ⑤ 重生成车厢。");
            }
            else
            {
                Debug.Log("[列车] 车厢尺寸配置在 " + CarSetPath + "：改完点 ① 或 ⑤ 重生成车厢。");
            }

            Selection.activeObject = current;
            EditorGUIUtility.PingObject(current);
        }

        static void ApplyCarSet(TrainConvoy convoy)
        {
            TrainCarSet set = LoadCarSet();
            if (set == null || convoy == null) return;
            convoy.carSpacing = set.carSpacing;
            convoy.bogieHalf = set.bogieHalf;
        }

        /// <summary>默认五节。每节下面：Body（Evan 换视觉的地方）+ 前后转向架空节点。</summary>
        // ─────────────────────────────────────────────────────────────
        //  ⑪ 抽出「單節車廂」prefab
        //     沙盤的 SandboxTrainSetup.cars[i].prefab 要的是「一節車廂」，
        //     不是我們整列 [列车].prefab（那個是五節）。這支從整列裡抽 Car_0 出來存成單節。
        // ─────────────────────────────────────────────────────────────
        const string SingleCarPath = "Assets/Prefabs/train/Car.prefab";

        [MenuItem("Snowrail/列车/⑪ 抽出單節車廂 prefab（給沙盤換外觀用）", false, 79)]
        public static void ExtractSingleCarPrefab()
        {
            TrainConsist kit = LoadConsist();
            GameObject trainPrefab = kit != null ? kit.trainPrefab : null;
            if (trainPrefab == null)
            {
                EditorUtility.DisplayDialog("列车",
                    "TrainConsist 裡沒有指定整列 prefab（" + ConsistPath + "）。先指定再抽單節車廂。", "好");
                return;
            }

            Transform source = null;
            Transform[] all = trainPrefab.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == "Car_0") { source = all[i]; break; }
            }
            if (source == null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.StartsWith("Car_")) { source = all[i]; break; }
                }
            }
            if (source == null)
            {
                EditorUtility.DisplayDialog("列车", "找不到 Car_N（整列 prefab 裡沒有單節車廂可抽）。", "好");
                return;
            }

            GameObject copy = Object.Instantiate(source.gameObject);
            copy.name = "Car";
            copy.transform.position = Vector3.zero;
            copy.transform.rotation = Quaternion.identity;

            // 量一下實際尺寸，方便決定沙盤那邊要縮多少
            Renderer[] renderers = copy.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = new Bounds(copy.transform.position, Vector3.zero);
            bool has = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] is ParticleSystemRenderer || renderers[i] is TrailRenderer || renderers[i] is LineRenderer) continue;
                if (!has) { bounds = renderers[i].bounds; has = true; }
                else bounds.Encapsulate(renderers[i].bounds);
            }

            string dir = System.IO.Path.GetDirectoryName(SingleCarPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Prefabs", "train");

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(copy, SingleCarPath);
            Object.DestroyImmediate(copy);

            if (saved == null)
            {
                EditorUtility.DisplayDialog("列车", "存 prefab 失敗：" + SingleCarPath, "好");
                return;
            }

            AssetDatabase.SaveAssets();
            Selection.activeObject = saved;
            EditorGUIUtility.PingObject(saved);

            string size = has
                ? string.Format("實測尺寸 {0:0.00} × {1:0.00} × {2:0.00} 公尺（寬 × 高 × 長）",
                    bounds.size.x, bounds.size.y, bounds.size.z)
                : "（量不到尺寸：沒有可用的 Renderer）";

            Debug.Log("[列车] 已抽出單節車廂：" + SingleCarPath + "；" + size
                + "\n  沙盤換外觀：把這個 prefab 拖到 Assets/Resources/Sandbox/TrainSetup.asset 的 cars[i].prefab（幾節就填幾個）。"
                + "\n  沙盤的車距是 spacing = 1.8 公尺；如果這節車比 1.8 公尺長很多，把 cars[i].scale 調小（例如 3.19 公尺的車 → scale ≈ 0.56）。");
        }
    }
}
