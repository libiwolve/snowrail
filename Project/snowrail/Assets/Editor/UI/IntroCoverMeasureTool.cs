// =============================================================================
//  IntroCoverMeasureTool.cs —— 测量开场封面两块字板的长宽比
//  归属：UI/Editor。
//
//  用法：选中场景里盖住字板区域的物体（临时 Quad 也行），
//        然后 Tools/Snowrail/UI/测量开场封面长宽比（选中物体）
//
//  原理：把物体的网格包围盒 8 个角点转到世界空间，
//        分别投影到它自己的 right / up / forward 三个轴上取跨度，
//        取最大的两个作为"字板的宽和高"，与物体朝向无关。
//        （Quad 的正面是 +Z、Unity Plane 是 +Y，都能正确取到。）
//
//  输出：宽 × 高（米）、长宽比、以及按 2^n / 3·2^n 取整的建议交付尺寸。
// =============================================================================
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Snowrail.UI.EditorTools
{
    public static class IntroCoverMeasureTool
    {
        /// <summary>工程约定的 UI/贴图尺寸表：2^n 与 3·2^n。</summary>
        private static readonly int[] AllowedSizes =
        {
            64, 96, 128, 192, 256, 384, 512, 768, 1024, 1536, 2048, 3072, 4096,
        };

        [MenuItem("Tools/Snowrail/UI/测量开场封面长宽比（选中物体）")]
        public static void Run()
        {
            var selected = Selection.gameObjects;
            if (selected == null || selected.Length == 0)
            {
                Debug.LogWarning("[封面测量] 先在场景里选中盖住字板区域的物体（临时 Quad 也可以）。");
                return;
            }

            var report = new StringBuilder("[封面测量]\n");
            foreach (var go in selected)
            {
                if (go == null) continue;

                if (!TryMeasure(go, out float w, out float h, out string axisHint))
                {
                    report.AppendLine($"· {go.name}：没有可测量的网格（或尺寸为 0）。");
                    continue;
                }

                float aspect = h > 0.0001f ? w / h : 0f;
                report.AppendLine($"· {go.name}");
                report.AppendLine($"    宽 × 高 = {w:0.###} × {h:0.###} 米（{axisHint}）");
                report.AppendLine($"    长宽比 = {aspect:0.####} : 1");
                report.AppendLine($"    建议交付尺寸：{SuggestSizes(aspect)}");
            }

            Debug.Log(report.ToString());
        }

        /// <summary>取包围盒最大的两个轴向跨度，作为字板的宽高。</summary>
        private static bool TryMeasure(GameObject go, out float width, out float height, out string hint)
        {
            width = height = 0f;
            hint = string.Empty;

            var filter = go.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;

            Bounds localBounds;
            if (mesh != null)
            {
                localBounds = mesh.bounds;
            }
            else
            {
                var renderer = go.GetComponent<Renderer>();
                if (renderer == null) return false;
                // 没有 MeshFilter（如 SkinnedMeshRenderer）：用世界包围盒近似
                localBounds = new Bounds(renderer.bounds.center, renderer.bounds.size);
                Vector3 ws = renderer.bounds.size;
                float[] mags = { Mathf.Abs(ws.x), Mathf.Abs(ws.y), Mathf.Abs(ws.z) };
                int first = 0, second = 1;
                if (mags[1] > mags[0]) { first = 1; second = 0; }
                if (mags[2] > mags[first]) { second = first; first = 2; }
                else if (mags[2] > mags[second]) { second = 2; }
                width = mags[first]; height = mags[second];
                hint = "世界包围盒";
                return width > 0.0001f && height > 0.0001f;
            }

            Vector3 center = localBounds.center;
            Vector3 extents = localBounds.extents;
            Transform tr = go.transform;

            Vector3[] axes = { tr.right, tr.up, tr.forward };
            string[] axisNames = { "right(X)", "up(Y)", "forward(Z)" };
            float[] spans = new float[3];

            for (int a = 0; a < 3; a++)
            {
                float min = float.MaxValue, max = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = center + new Vector3(
                        ((i & 1) == 0 ? -1 : 1) * extents.x,
                        ((i & 2) == 0 ? -1 : 1) * extents.y,
                        ((i & 4) == 0 ? -1 : 1) * extents.z);
                    Vector3 world = tr.TransformPoint(corner);
                    float d = Vector3.Dot(world, axes[a]);
                    if (d < min) min = d;
                    if (d > max) max = d;
                }
                spans[a] = max - min;
            }

            int big = 0, small = 1;
            if (spans[1] > spans[0]) { big = 1; small = 0; }
            if (spans[2] > spans[big]) { small = big; big = 2; }
            else if (spans[2] > spans[small]) { small = 2; }

            width = spans[big];
            height = spans[small];
            hint = $"沿 {axisNames[big]} × {axisNames[small]}";
            return width > 0.0001f && height > 0.0001f;
        }

        /// <summary>按长宽比给出几个落在尺寸表内的交付尺寸，横版/竖版各一组。</summary>
        private static string SuggestSizes(float aspect)
        {
            if (aspect <= 0.0001f) return "（比例无效）";

            var sb = new StringBuilder();
            sb.Append(FitAt(1024, aspect)).Append(" 或 ").Append(FitAt(2048, aspect));

            float inv = 1f / aspect;
            sb.Append("；竖版：").Append(FitAt(1024, inv)).Append(" 或 ").Append(FitAt(2048, inv));
            return sb.ToString();
        }

        /// <summary>固定长边像素，另一边按比例取最近的合法尺寸。</summary>
        private static string FitAt(int longEdge, float aspect)
        {
            int shortEdge = NearestAllowed(Mathf.RoundToInt(longEdge / aspect));
            return aspect >= 1f ? $"{longEdge} × {shortEdge}" : $"{shortEdge} × {longEdge}";
        }

        private static int NearestAllowed(int value)
        {
            int best = AllowedSizes[0];
            int bestDelta = Mathf.Abs(value - best);
            foreach (int size in AllowedSizes)
            {
                int delta = Mathf.Abs(value - size);
                if (delta < bestDelta) { best = size; bestDelta = delta; }
            }
            return best;
        }
    }
}
