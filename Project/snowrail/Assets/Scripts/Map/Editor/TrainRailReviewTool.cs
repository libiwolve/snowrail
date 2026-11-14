using System.Collections.Generic;
using System.Globalization;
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
            root.transform.position = Vector3.zero;   // 锚点已是世界坐标，根不用再挪

            var trackGo = new GameObject("轨道 " + group + "[" + index + "] " + path.p.Length + " 格");
            trackGo.transform.SetParent(root.transform, false);
            var track = trackGo.AddComponent<TrainRailTrack>();
            track.anchors = anchors;      // 世界坐标（已含地图根平移）
            track.showLine = true;
            track.Rebuild();

            var convoyGo = new GameObject("列车（占位长方体）");
            convoyGo.transform.SetParent(root.transform, false);
            var convoy = convoyGo.AddComponent<TrainConvoy>();
            convoy.track = track;
            convoy.cars = BuildCars(convoyGo.transform);
            ApplyCarSet(convoy);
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
            return AnchorsOf(map, path, RootOffsetOf(map));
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

        /// <summary>曲线写到哪：按当前地图区域自动拼（换图不用改代码）。</summary>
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
                // ★ 生成端必须把「实际用的参数」写进根级：发布器只读不猜（2026-11-09 Codex §37 / DS §41）
                alignment = "grid-center",
                algorithm = string.Format(CultureInfo.InvariantCulture,
                    "grid-center|step{0:0.###}|blend{1:0.###}|corner{2:0.###}|vsmooth{3:0.###}",
                    CurveStep, CurveBlend, CurveCorner, CurveVertical),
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

        /// <summary>
        /// 发布最终曲线（菜单入口）：只负责「凑输入」，真正的发布逻辑在 <see cref="RailCurvePublisher.Publish"/>，
        /// 外部集成（Codex 的 P1 装载器）调同一个方法，不复制签名实现。
        /// </summary>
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

        /// <summary>
        /// 场景里地图根的世界平移。**优先认 `[PCG]` 根**（各层就是往它下面写格局部坐标），
        /// 其次 PcgMapSystem.Root。两者都没有就返回零并警告 —— 不再用一个写死的偏移量兜底：
        /// 换一张图那个常数立刻是错的，而且错得很安静（2026-11-08 实测把整列车抬到 81 米）。
        /// </summary>
        static Vector3 RootOffsetOf(MapData map)
        {
            Transform root = MapRootInScene();
            if (root != null) return root.position;

            Debug.LogWarning("[列车] 场景里既没有 [PCG] 根也没有 PcgMapSystem，按 (0,0,0) 摆 —— 位置会歪。" +
                             "先把沙盘生成出来，再点这个菜单。");
            return Vector3.zero;
        }

        /// <summary>场景里的地图根（`[PCG]` 优先，其次 PcgMapSystem.Root）。没有就返回 null。</summary>
        static Transform MapRootInScene()
        {
            GameObject pcg = GameObject.Find("[" + "PCG" + "]");
            if (pcg != null) return pcg.transform;
            PcgMapSystem sys = Object.FindObjectOfType<PcgMapSystem>();
            return sys != null ? sys.Root : null;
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

        /// <summary>车厢尺寸配置（没有就返回 null，退回代码里的默认值）。</summary>
        static TrainCarSet LoadCarSet()
        {
            return AssetDatabase.LoadAssetAtPath<TrainCarSet>(CarSetPath);
        }

        /// <summary>新建或定位车厢尺寸配置资产。用户改完尺寸，再点 ①/⑤ 重生成即可看到效果。</summary>
        [MenuItem("Snowrail/列车/⑥ 新建或定位车厢尺寸配置", false, 74)]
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
            // 再退回 PcgMapSystem.Root。★ 2026-11-08 实测坑：Sandbox 里 PcgMapSystem.Root
            // 指到了离地 81 米的物体上，照它对齐会把整列车抬到半空 ⇒ 名字优先，组件其次。
            Transform mapRoot = MapRootInScene();
            Vector3 offset = mapRoot != null ? mapRoot.position : Vector3.zero;
            if (mapRoot == null)
                Debug.LogWarning("[列车] 场景里既没有 [PCG] 也没有 PcgMapSystem，按 (0,0,0) 对齐，位置会歪。");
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

            // ★ 2026-11-08 与 Codex 约定：列车与铺轨读**同一份权威曲线**，不从格心各自重算。
            //   有曲线就用曲线；锚点留作退路（文件缺失/签名不符时列车照样能跑）。
            track.curveFileName = RailCurveContract.FileName;
            track.curvePathId = string.Format("{0}:{1}:{2}-{3}", group, index,
                path.p[0], path.p[path.p.Length - 1]);
            track.Rebuild();

            var convoyGo = new GameObject("列车（占位长方体）");
            convoyGo.transform.SetParent(root.transform, false);
            var convoy = convoyGo.AddComponent<TrainConvoy>();
            convoy.track = track;
            convoy.cars = BuildCars(convoyGo.transform);
            ApplyCarSet(convoy);
            convoy.startOffset = convoy.carSpacing * 2f;   // 开局整列都在轨上，不在起点挤成一坨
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
            convoy.cars = BuildCars(convoyGo.transform, 3);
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

        /// <summary>把配置资产里的编组参数同步到车上（没有资产就不动，保留 Inspector 现值）。</summary>
        static void ApplyCarSet(TrainConvoy convoy)
        {
            TrainCarSet set = LoadCarSet();
            if (set == null || convoy == null) return;
            convoy.carSpacing = set.carSpacing;
            convoy.bogieHalf = set.bogieHalf;
        }

        /// <summary>默认五节。每节下面：Body（Evan 换视觉的地方）+ 前后转向架空节点。</summary>
        static Transform[] BuildCars(Transform parent)
        {
            return BuildCars(parent, 5);
        }

        static Transform[] BuildCars(Transform parent, int count)
        {
            // 尺寸来自 Assets/Settings/TrainCarSet.asset（菜单 ⑥ 新建）；没有资产就退回默认值。
            TrainCarSet set = LoadCarSet();
            float length = set != null ? set.length : 3.6f;
            float width = set != null ? set.width : 1.05f;
            float height = set != null ? set.height : 1.4f;
            float halfGauge = (set != null ? set.gauge : 0.476f) * 0.5f;   // 轮对必须踩在两根钢轨上
            float clearance = set != null ? set.floorClearance : 0.18f;
            var cars = new Transform[count];

            for (int i = 0; i < count; i++)
            {
                var car = new GameObject("Car_" + i).transform;
                car.SetParent(parent, false);

                GameObject body;
                if (set != null && set.carPrefab != null)
                {
                    // 真模型：预制体原点请放在「轨面、车体正中」，根节点契约（Body/Bogie_F/Bogie_R）不变。
                    body = PrefabUtility.InstantiatePrefab(set.carPrefab) as GameObject;
                    body.name = "Body";
                    body.transform.SetParent(car, false);
                    body.transform.localPosition = Vector3.zero;
                    body.transform.localRotation = Quaternion.identity;
                }
                else
                {
                    body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    body.name = "Body";
                    body.transform.SetParent(car, false);
                    // ★ 长轴必须落在局部 +Z：TrainConvoy 用 LookRotation(前转向架 - 后转向架) 定朝向，
                    //   前进方向是 +Z。写成 (length, height, width) 会让 3.6 米那条边横在左右两侧，
                    //   表现就是"车厢横着跑"。
                    body.transform.localScale = new Vector3(width, height, length);
                    // ★ 车根 = 转向架所在高度（= 轨面）。车体要抬到轨面以上：半个车高 + 一点离地。
                    body.transform.localPosition = Vector3.up * (height * 0.5f + clearance);
                }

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
    }
}
