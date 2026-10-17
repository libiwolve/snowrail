// =============================================================================
//  HexTreeScatter.cs —— 沙盘装饰层：往六边形地块上撒手绘树面片
//
//  为什么要「按世界坐标撒」而不是「按格撒」（2026-10-17 定案）：
//    如果每格都在自己格子里均匀撒，格与格的边界会形成一圈空带，
//    远看就是一张蜂窝网。所以这里每格撒点的圆半径是 cloudRadius（略大于内切圆 0.866），
//    允许越界 —— 相邻两格的树自然连成一片，看不出格子。
//
//  几何：每棵树 = 十字交叉的两块面片（4 三角），随机朝向，
//        所有树合并成**一个 mesh**（不逐棵实例化，784 格几千棵也是 1 次 draw）。
//  材质：unlit 手绘面片（Snowrail/TreeBillboard），3 个变体随机分配。
//
//  怎么用：菜单 Tools ▸ Snowrail ▸ 装饰层 ▸ 生成装饰树（会自动建好物体和材质），
//          或者把本组件挂到 HexGrid 下的空物体上，右键「重新生成装饰树」。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

[ExecuteInEditMode]
[DisallowMultipleComponent]
public class HexTreeScatter : MonoBehaviour
{
    [Header("材质（按变体顺序，一般 A/B/C 三个）")]
    public Material[] variants = new Material[0];

    [Header("撒点")]
    [Tooltip("随机种子。同一个种子 = 逐棵一模一样的结果；换个数字就换一片林子。")]
    public int seed = 20261017;

    [Tooltip("同一格内两棵树的最小间距（米）。格心间距是 1.732，0.30 左右比较自然。")]
    public float minDistance = 0.30f;

    [Tooltip("撒点圆半径（米）。必须大于内切圆 0.866，才会越界连片、不出蜂窝网。")]
    public float cloudRadius = 1.05f;

    [Header("密度：每格最多几棵")]
    public int snowCount = 8;        // 雪原：成林
    public int grassCount = 5;       // 草地：疏林
    public int standardCount = 2;    // 裸地/石地：零星

    [Header("尺寸（米）")]
    public float widthMin = 0.34f;
    public float widthMax = 0.56f;

    [Tooltip("高 / 宽。树贴图本身是 3:5 的竖长条，1.45 左右看着舒服。")]
    public float heightRatio = 1.45f;

    [Header("落位")]
    [Tooltip("往地里压多少，防止悬空。")]
    public float sink = 0.02f;

    private const string ChildPrefix = "Trees_";

    [ContextMenu("重新生成装饰树")]
    public void Rebuild()
    {
        if (variants == null || variants.Length == 0)
        {
            Debug.LogWarning("[装饰树] 没有材质，先跑一遍菜单 Tools ▸ Snowrail ▸ 装饰层 ▸ 生成装饰树。", this);
            return;
        }

        HexTile[] tiles = Object.FindObjectsOfType<HexTile>();
        if (tiles == null || tiles.Length == 0)
        {
            Debug.LogWarning("[装饰树] 场景里找不到 HexTile，啥也没做。", this);
            return;
        }

        ClearChildren();

        int n = variants.Length;
        var verts = new List<Vector3>[n];
        var uvs = new List<Vector2>[n];
        var cols = new List<Color>[n];
        var tris = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            verts[i] = new List<Vector3>();
            uvs[i] = new List<Vector2>();
            cols[i] = new List<Color>();
            tris[i] = new List<int>();
        }

        int total = 0;
        Vector3[] accepted = new Vector3[64];

        foreach (HexTile tile in tiles)
        {
            if (tile == null) continue;

            int want = CountFor(tile.tileType);
            if (want <= 0) continue;

            // 每格一个独立随机流：由种子 + 格坐标派生 ⇒ 地图重生成后树不会乱跳
            System.Random rnd = new System.Random(
                seed ^ (tile.offsetCoordinate.x * 73856093) ^ (tile.offsetCoordinate.y * 19349663));

            Vector3 center = tile.transform.position;
            center.y -= sink;

            int placed = 0;
            int attempts = want * 16;
            for (int a = 0; a < attempts && placed < want; a++)
            {
                // 撒点：半径上做 sqrt 变换，让点在圆内均匀分布（否则全挤在中心）
                double ang = rnd.NextDouble() * Mathf.PI * 2.0;
                double rad = Mathf.Sqrt((float)rnd.NextDouble()) * cloudRadius;
                Vector3 p = new Vector3(
                    center.x + (float)(System.Math.Cos(ang) * rad),
                    center.y,
                    center.z + (float)(System.Math.Sin(ang) * rad));

                // 最小间距（泊松式拒绝）：防止两棵树叠成一张黑团
                bool tooClose = false;
                for (int k = 0; k < placed; k++)
                {
                    if ((accepted[k] - p).sqrMagnitude < minDistance * minDistance) { tooClose = true; break; }
                }
                if (tooClose) continue;

                if (placed < accepted.Length) accepted[placed] = p;
                placed++;

                float w = Mathf.Lerp(widthMin, widthMax, (float)rnd.NextDouble());
                float h = w * heightRatio * Mathf.Lerp(0.9f, 1.15f, (float)rnd.NextDouble());
                float yaw = (float)(rnd.NextDouble() * 360.0);
                float shade = Mathf.Lerp(0.86f, 1.10f, (float)rnd.NextDouble());

                int v = rnd.Next(n);
                AddCross(verts[v], uvs[v], cols[v], tris[v], p, w, h, yaw, shade);
                total++;
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (verts[i].Count == 0) continue;
            Mesh m = new Mesh();
            m.name = ChildPrefix + i;
            m.SetVertices(verts[i]);
            m.SetUVs(0, uvs[i]);
            m.SetColors(cols[i]);
            m.SetTriangles(tris[i], 0);
            m.RecalculateBounds();

            GameObject go = new GameObject(ChildPrefix + i);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = variants[i];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(go, "生成装饰树");
#endif
        }

        Debug.Log(string.Format("[装饰树] {0} 格 → {1} 棵，合并成 {2} 个 mesh。", tiles.Length, total, n), this);
    }

    private int CountFor(HexTileGenerationSettings.TileType type)
    {
        switch (type)
        {
            case HexTileGenerationSettings.TileType.Snow: return snowCount;
            case HexTileGenerationSettings.TileType.Grass: return grassCount;
            default: return standardCount;
        }
    }

    /// <summary>加一棵十字面片树：两块竖直四边形，绕 Y 轴相差 90°。</summary>
    private static void AddCross(List<Vector3> v, List<Vector2> uv, List<Color> col,
                                 List<int> tri, Vector3 basePos, float w, float h, float yawDeg, float shade)
    {
        Color c = new Color(shade, shade, shade, 1f);
        for (int q = 0; q < 2; q++)
        {
            float yaw = (yawDeg + q * 90f) * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * (w * 0.5f);
            int i0 = v.Count;

            v.Add(basePos - right);                      // 左下
            v.Add(basePos + right);                      // 右下
            v.Add(basePos + right + Vector3.up * h);     // 右上
            v.Add(basePos - right + Vector3.up * h);     // 左上

            uv.Add(new Vector2(0f, 0f));
            uv.Add(new Vector2(1f, 0f));
            uv.Add(new Vector2(1f, 1f));
            uv.Add(new Vector2(0f, 1f));

            col.Add(c); col.Add(c); col.Add(c); col.Add(c);

            tri.Add(i0 + 0); tri.Add(i0 + 2); tri.Add(i0 + 1);
            tri.Add(i0 + 0); tri.Add(i0 + 3); tri.Add(i0 + 2);
        }
    }

    private void ClearChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (!child.name.StartsWith(ChildPrefix)) continue;
            if (Application.isPlaying) Object.Destroy(child.gameObject);
            else Object.DestroyImmediate(child.gameObject);
        }
    }
}
