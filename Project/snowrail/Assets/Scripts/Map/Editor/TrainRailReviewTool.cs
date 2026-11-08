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

            var convoyGo = new GameObject("列车（占位长方体）");
            convoyGo.transform.SetParent(root.transform, false);
            var convoy = convoyGo.AddComponent<TrainConvoy>();
            convoy.track = track;
            convoy.cars = BuildCars(convoyGo.transform);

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
            var list = new List<Vector3>(path.p.Length);
            for (int i = 0; i < path.p.Length; i++)
            {
                int id = path.p[i];
                if (map.Cells == null || id < 0 || id >= map.Cells.Length) continue;
                MapCell c = map.Cells[id];
                if (c == null) continue;
                list.Add(new Vector3(c.X, c.Height, c.Z) + MapRootOffset);
            }
            return list.ToArray();
        }

        // ---- 曲线导出：一份曲线，两个消费者（列车 + 铺轨） -------------------------
        //
        // 为什么要有这一步：现役轨道是照「格心折线」铺的 mesh，而列车必须走平滑曲线。
        // 两条线在 60° 急弯处最多差 1.19 米（车宽才 1.05）⇒ 车会甩出轨道。
        // 唯一的根治办法是让两边用同一份采样点，所以这里把曲线导出来给铺轨工具吃。

        [System.Serializable]
        sealed class CurveDto
        {
            public string group;
            public int index;
            public int cells;
            public float length;
            public float step;
            public float cornerRadius;
            public float[] p;   // x,y,z 交错
            public float[] t;   // tx,tz 交错（水平单位切线）
        }

        [System.Serializable]
        sealed class CurveFileDto
        {
            public string map;
            public int cols;
            public int rows;
            public float cellW;
            public CurveDto[] curves;
        }

        public const string CurvePath = "Assets/StreamingAssets/rail_curve_winter304x216.json";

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

            var list = new List<CurveDto>();
            AddCurves(map, "trunk", rail.trunk, list);
            AddCurves(map, "branches", rail.branches, list);
            AddCurves(map, "loops", rail.loops, list);
            AddCurves(map, "dead_ends", rail.dead_ends, list);

            var file = new CurveFileDto
            {
                map = "winter304x216",
                cols = map.Cols,
                rows = map.Rows,
                cellW = map.CellW,
                curves = list.ToArray()
            };

            string full = Path.GetFullPath(CurvePath);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(full, JsonUtility.ToJson(file, true), new System.Text.UTF8Encoding(false));
            AssetDatabase.Refresh();

            float total = 0f;
            for (int i = 0; i < list.Count; i++) total += list[i].length;
            Debug.Log(string.Format("[轨道曲线] 已导出 {0}：{1} 条线路 / 总长 {2:0.0} 米 / 0.5 米采样",
                CurvePath, list.Count, total));
        }

        static void AddCurves(MapData map, string group, RailLayer.PathDto[] paths, List<CurveDto> into)
        {
            if (paths == null) return;
            for (int i = 0; i < paths.Length; i++)
            {
                Vector3[] anchors = AnchorsOf(map, paths[i]);
                if (anchors.Length < 2) continue;

                var spline = new TrainRailSpline(anchors, 0.5f, 1f, 4f);
                if (!spline.IsUsable) continue;

                int n = Mathf.Max(2, Mathf.CeilToInt(spline.Length / 0.5f) + 1);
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

                into.Add(new CurveDto
                {
                    group = group,
                    index = i,
                    cells = paths[i].p.Length,
                    length = spline.Length,
                    step = 0.5f,
                    cornerRadius = 4f,
                    p = p,
                    t = t
                });
            }
        }

        /// <summary>五节长方体。每节下面：Body（Evan 换视觉的地方）+ 前后转向架空节点。</summary>
        static Transform[] BuildCars(Transform parent)
        {
            const int count = 5;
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
    }
}
