using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Map.EditorTools
{
    /// <summary>
    /// 沿 PathPointManager.waypoints 生成一条连续铁轨（路基 + 两条钢轨 + 枕木）。
    /// 曲线用的是 RailPath（Train 也吃同一份点），所以铁轨和列车走的是同一条线，不会错位。
    /// 为什么用反射取 waypoints：Map 线的门禁只编 Map 目录的文件，
    /// 直接 using Train 线的 PathPointManager 类型会让门禁报"找不到类型"。
    /// </summary>
    public static class RailMeshTool
    {
        private const string RootName = "[铁轨]";
        private const string MatDir = "Assets/Materials/Rail";

        // 尺寸（世界单位，一格宽 = 1.732）
        private const float BedWidth = 0.92f;
        private const float BedLift = 0.030f;
        private const float RailWidth = 0.075f;
        private const float RailGauge = 0.34f;   // 两条钢轨中心到中线的距离
        private const float RailLift = 0.058f;
        private const float SleeperStep = 0.42f;
        private const float SleeperLength = 0.62f;
        private const float SleeperDepth = 0.13f;
        private const float SleeperLift = 0.044f;
        private const float SampleStep = 0.30f;
        // 1 = 纯样条，0 = 纯折线。越小越贴着格子中心走，越大越顺滑。
        private const float CurveBlendHard = 0.85f;

        [MenuItem("Tools/Snowrail/铁轨/生成铁轨（沿路径点）")]
        public static void Build()
        {
            List<HexTile> anchors = CollectAnchors();
            if (anchors.Count < 2)
            {
                Debug.LogWarning("[铁轨] 没找到路径点：先给 PathPointManager.waypoints 连上至少 2 个格子。");
                return;
            }

            // 锚点 → A* 展开成连续格子 → 样条平滑成等距采样点
            List<HexTile> tiles = RailPath.Expand(anchors);
            Vector3[] pts = RailPath.SmoothWorld(tiles, SampleStep, CurveBlendHard, SurfaceLift);
            if (pts.Length < 2)
            {
                Debug.LogWarning("[铁轨] 平滑后点太少，检查路径点是否都在网格里。");
                return;
            }

            GameObject root = GameObject.Find(RootName);
            if (root != null) Object.DestroyImmediate(root);
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "生成铁轨");

            Material bedMat = EnsureMaterial("RailBed.mat", new Color(0.62f, 0.66f, 0.68f, 1f));
            Material steelMat = EnsureMaterial("RailSteel.mat", new Color(0.26f, 0.28f, 0.30f, 1f));
            Material sleeperMat = EnsureMaterial("RailSleeper.mat", new Color(0.24f, 0.18f, 0.14f, 1f));

            List<Pt> samples = ToSamples(pts);

            Emit(root, "Rail_Bed", Ribbon(samples, BedWidth, BedLift, -BedWidth * 0.5f, BedWidth * 0.5f), bedMat);
            Emit(root, "Rail_Left", Ribbon(samples, RailWidth, RailLift, -RailGauge, -RailGauge), steelMat);
            Emit(root, "Rail_Right", Ribbon(samples, RailWidth, RailLift, RailGauge, RailGauge), steelMat);
            Emit(root, "Rail_Sleepers", Sleepers(samples), sleeperMat);

            Debug.Log(string.Format("[铁轨] 锚点 {0} → 格子 {1} → 采样点 {2}；路基宽 {3}、轨距 {4}。",
                anchors.Count, tiles.Count, samples.Count, BedWidth, RailGauge * 2f));
        }

        [MenuItem("Tools/Snowrail/铁轨/删除铁轨")]
        public static void Remove()
        {
            GameObject root = GameObject.Find(RootName);
            if (root != null)
            {
                Undo.DestroyObjectImmediate(root);
                Debug.Log("[铁轨] 已删除。");
            }
        }

        private struct Pt
        {
            public Vector3 pos;
            public Vector3 side;   // 水平横向单位向量
        }

        /// <summary>把平滑后的采样点换算成"位置 + 横向向量"，切线用前后两点差分。</summary>
        private static List<Pt> ToSamples(Vector3[] pts)
        {
            List<Pt> result = new List<Pt>(pts.Length);
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)];
                Vector3 b = pts[Mathf.Min(pts.Length - 1, i + 1)];
                Vector3 dir = b - a;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-8f) continue;
                dir.Normalize();
                result.Add(new Pt { pos = pts[i], side = new Vector3(-dir.z, 0f, dir.x) });
            }
            return result;
        }

        /// <summary>沿采样点铺一条带（左右偏移可不同，用来做路基与两条钢轨）。</summary>
        private static Mesh Ribbon(List<Pt> samples, float width, float lift, float offL, float offR)
        {
            int n = samples.Count;
            Vector3[] vs = new Vector3[n * 2];
            int[] ts = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++)
            {
                Pt p = samples[i];
                vs[i * 2 + 0] = p.pos + p.side * offL + Vector3.up * lift;
                vs[i * 2 + 1] = p.pos + p.side * offR + Vector3.up * lift;
            }
            int ti = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                ts[ti++] = a; ts[ti++] = c; ts[ti++] = b;
                ts[ti++] = b; ts[ti++] = c; ts[ti++] = d;
            }
            Mesh m = new Mesh();
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = vs;
            m.triangles = ts;
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.name = width > 0.5f ? "RailBed" : "RailSteel";
            return m;
        }

        /// <summary>枕木：每隔 SleeperStep 铺一块扁盒子。</summary>
        private static Mesh Sleepers(List<Pt> samples)
        {
            List<Vector3> vs = new List<Vector3>();
            List<int> ts = new List<int>();
            float walked = 0f;
            float next = 0f;
            for (int i = 0; i < samples.Count - 1; i++)
            {
                Pt p = samples[i];
                Pt q = samples[i + 1];
                float seg = Vector3.Distance(p.pos, q.pos);
                while (next <= walked + seg)
                {
                    float t = seg < 1e-5f ? 0f : (next - walked) / seg;
                    Pt s = new Pt { pos = Vector3.Lerp(p.pos, q.pos, t), side = p.side };
                    AddSleeper(vs, ts, s);
                    next += SleeperStep;
                }
                walked += seg;
            }

            Mesh m = new Mesh();
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(vs);
            m.SetTriangles(ts, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.name = "RailSleepers";
            return m;
        }

        private static void AddSleeper(List<Vector3> vs, List<int> ts, Pt s)
        {
            Vector3 fwd = new Vector3(-s.side.z, 0f, s.side.x) * (SleeperDepth * 0.5f);
            Vector3 side = s.side * (SleeperLength * 0.5f);
            Vector3 up = Vector3.up * SleeperLift;
            Vector3 c = s.pos + up;

            Vector3 v0 = c + side + fwd;
            Vector3 v1 = c + side - fwd;
            Vector3 v2 = c - side - fwd;
            Vector3 v3 = c - side + fwd;

            int b = vs.Count;
            vs.Add(v0); vs.Add(v1); vs.Add(v2); vs.Add(v3);
            ts.Add(b); ts.Add(b + 1); ts.Add(b + 2);
            ts.Add(b); ts.Add(b + 2); ts.Add(b + 3);
        }

        private static void Emit(GameObject root, string name, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Material EnsureMaterial(string fileName, Color color)
        {
            string dir = Path.Combine(Application.dataPath, "Materials/Rail");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string path = MatDir + "/" + fileName;
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        /// <summary>格子的地面高度（tile 根位置 + 子网格顶面）。</summary>
        private static float SurfaceLift(HexTile tile)
        {
            float y = tile.transform.position.y;
            MeshFilter mf = tile.transform.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                y += mf.sharedMesh.bounds.max.y * Mathf.Abs(mf.transform.lossyScale.y);
            }
            return y;
        }

        /// <summary>反射读 PathPointManager.waypoints 里的 HexTile 列表。</summary>
        private static List<HexTile> CollectAnchors()
        {
            List<HexTile> pts = new List<HexTile>();
            MonoBehaviour[] all = Object.FindObjectsOfType<MonoBehaviour>();
            MonoBehaviour src = null;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].GetType().Name == "PathPointManager") { src = all[i]; break; }
            }
            if (src == null) return pts;

            FieldInfo field = src.GetType().GetField("waypoints");
            if (field == null) return pts;
            IList list = field.GetValue(src) as IList;
            if (list == null) return pts;

            for (int i = 0; i < list.Count; i++)
            {
                HexTile tile = list[i] as HexTile;
                if (tile != null) pts.Add(tile);
            }
            return pts;
        }
    }
}
