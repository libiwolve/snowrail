// =============================================================================
//  HexTreeScatter.cs —— 沙盘装饰层：往六边形地块上撒手绘树面片
//
//  为什么要「按世界坐标撒」而不是「按格撒」（2026-10-17 定案）：
//    如果每格都在自己格子里均匀撒，格与格的边界会形成一圈空带，
//    远看就是一张蜂窝网。所以这里每格撒点的圆半径是 cloudRadius（略大于内切圆 0.866），
//    允许越界 —— 相邻两格的树自然连成一片，看不出格子。
//
//  几何（两种模式，Inspector 里填不填 treeMesh 决定）：
//    ① 面片模式（treeMesh 为空）：每棵树 = 十字交叉的两块面片（4 三角），随机朝向，
//       按材质变体合并成 3 个 mesh，3 次 draw call。
//    ② 3D 模式（treeMesh = Assets/Models/Props/pine_snow.glb 里的网格）：
//       把整棵 620 面低模按世界变换烘进 mesh，**同一个 Chunk 的树合并成一份 mesh**
//       ⇒ 每块 1 次 draw call，且离屏的块可以被整体剔除。
//  材质：面片模式用 unlit 手绘材质（Snowrail/TreeBillboard）；3D 模式用 glb 自带的材质。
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

    [Tooltip("同一格内两棵树的最小间距（米）。格心间距是 1.732，0.34 左右比较自然。")]
    public float minDistance = 0.34f;

    [Tooltip("撒点圆半径（米）。必须大于内切圆 0.866，才会越界连片、不出蜂窝网。")]
    public float cloudRadius = 1.05f;

    [Header("密度：每格最多几棵")]
    public int snowCount = 8;        // 雪原：成林
    public int grassCount = 5;       // 草地：疏林
    public int standardCount = 2;    // 裸地/石地：零星

    [Header("尺寸（米）")]
    [Tooltip("树宽下限/上限。一格宽 1.732，0.46~0.72 就是格宽的 27%~42%（试片里 0.63 那一版最像）。")]
    public float widthMin = 0.46f;
    public float widthMax = 0.72f;

    [Tooltip("高 / 宽。树贴图本身是 3:5 的竖长条，1.45 左右看着舒服。")]
    public float heightRatio = 1.45f;

    [Header("体积感（面片是平的，全靠这两条假明暗撑起来）")]
    [Tooltip("假想的太阳方向（世界空间）。十字面片两块朝向不同，按这个方向算出不同亮度 ⇒ 一眼就有立体感。")]
    public Vector3 sunDirection = new Vector3(0.35f, 0.80f, 0.45f);

    [Tooltip("背光面保留多少亮度。0.72 = 背光的树只有迎光面的 72%，太大就没对比、太小发黑。")]
    [Range(0.4f, 1f)]
    public float backShade = 0.72f;

    [Tooltip("树顶比树底亮多少。饥荒那种手绘感靠这个「上亮下暗」撑体积。")]
    [Range(0f, 0.5f)]
    public float verticalShade = 0.22f;

    [Header("落位")]
    [Tooltip("往地里压多少，防止悬空。")]
    public float sink = 0.02f;

    [Header("3D 模式（留空 = 走面片模式）")]
    [Tooltip("3D 树的网格。填 Assets/Models/Props/pine_snow.glb 展开后的网格（620 面，pivot 在底面中心）。")]
    public Mesh treeMesh;

    [Tooltip("3D 树的材质。用 glb 自带的那个材质即可。")]
    public Material treeMaterial;

    [Tooltip("3D 树的目标高度（米）。一格宽 1.732，0.80~0.90 大约到格宽的 46%~52%。")]
    public float treeHeight = 0.85f;

    [Tooltip("3D 模式的密度倍率：3D 树有体积，同样棵数会比面片显得挤，0.4~0.5 比较自然。")]
    [Range(0.05f, 1.5f)]
    public float densityScale3D = 0.45f;

    [Tooltip("按 Chunk（每个格子的父物体）分别合并 mesh，配合视锥剔除。关掉就整张图合并成一份。")]
    public bool splitByChunk = true;

    [Tooltip("合并块的大小（格）：4 = 每 4×4 格合成一份 mesh。块越小剔除越精细，draw call 越多。")]
    [Range(1, 24)] public int mergeBlockCells = 4;

    // ── 森林分布：不是全图均匀撒，而是成片的林子最密、其余荒野零星 ──────────────
    // 为什么不用「按格随机多撒几棵」：均匀随机只会得到一张均匀的点阵，
    // 远看是满屏颗粒、没有「这里是一片林子」的读图感。真实林地是**低频成片**的。
    [Header("森林分布（成片的林子最密，其余荒野零星）")]
    [Tooltip("林地占全图的比例。注意：日志里的「林地 %」还把林缘算进去，会比这个数字大；0.22 ≈ 看起来三成。")]
    [Range(0.05f, 0.8f)]
    public float forestCoverage = 0.22f;

    [Tooltip("一片林子大约跨几格。8~14 格才像真林子；太小会碎成斑点。")]
    [Range(2f, 30f)]
    public float forestPatchCells = 11f;

    [Tooltip("森林噪声的种子。和撒点种子分开：换它只改林子的形状，不动每棵树的位置。")]
    public int forestSeed = 7788;

    [Tooltip("林缘过渡宽度（噪声值域）。0.05 是硬边，0.2 慢慢淡出；0.3 以上就糊了。")]
    [Range(0.02f, 0.6f)]
    public float forestEdge = 0.15f;

    [Header("每格树数（林地核心 / 林缘 / 荒野）")]
    [Tooltip("林地核心：密到看不见地面，这才是「航拍大树林」的观感。")]
    public int forestCoreCount = 16;
    [Tooltip("林缘：往里能看到地面，往外是零星的几棵。")]
    public int forestEdgeCount = 5;
    [Tooltip("荒野：只有孤零零几棵。")]
    public int wildCount = 1;

    [Tooltip("荒野格长树的概率：荒野不是「一格一棵」满地图撒豆子，而是三三两两成小丛。")]
    [Range(0f, 1f)] public float wildChance = 0.35f;

    [Header("LOD（按屏幕像素切，不按绝对距离 —— 缩放视角时观感才一致）")]
    [Tooltip("开关 LOD。默认关：编辑时在 Scene 视图里相机离得远，会把树整片关掉、只剩地面片（看着像「树没了」）。等地图定稿再开。")]
    public bool enableLod = false;

    [Tooltip("一格在屏幕上小于这个像素宽 ⇒ 整块的树关掉，只留贴地林冠色块（远看仍是一片深绿）。")]
    public float lodHideCellPixels = 30f;

    [Tooltip("滞回带，防止镜头在阈值附近抖时来回闪。")]
    public float lodHysteresis = 6f;

    [Tooltip("远处代替树的林冠材质（深绿、无光、双面）。留空则由菜单自动建 TreeCanopy.mat。")]
    public Material canopyMaterial;

    [Header("3D 树的层次（治「一地同色小黑点」）")]
    [Tooltip("三档树材质：同一张贴图、不同 _BaseColor 色调。按树序轮换，远看不会是一地同色。留空 = 全用 treeMaterial。")]
    public Material[] treeVariantMaterials;

    [Tooltip("树脚下的深色接触片材质（旧：每棵树一个圆片）。现在改用「按格子铺六边形片」，见下面 treeFootMaterials。留空 = 不生成。")]
    public Material treeFootMaterial;

    [Tooltip("树脚六边形片的三档材质（浅 / 中 / 深），按「这一格实际种了几棵树 / 这格的目标树数」分档。留空 = 不生成树脚。")]
    public Material[] treeFootMaterials;

    [Tooltip("树脚六边形片的半径系数（× 格宽）。1.0 = 正好铺满整格；略小于 1 会露出格缝。")]
    [Range(0.6f, 1.05f)]
    public float treeFootHexScale = 0.98f;

    [Tooltip("这一格种到几棵开始用「中」档颜色（绝对棵数，不是比例）。")]
    public int footMidFrom = 4;

    [Tooltip("这一格种到几棵开始用「深」档颜色（绝对棵数）。")]
    public int footDeepFrom = 9;

    [Tooltip("接触片半径系数（× 树自身宽度）。0.6 左右刚好压在枝影范围内，太大就成黑饼了。")]
    [Range(0.3f, 1.2f)]
    public float treeFootRadius = 0.62f;

    [Tooltip("林地地面片总开关。只铺林地核心（不给林缘铺），否则整张图会被一片深绿吃掉。")]
    public bool enableForestGround = true;

    [Tooltip("林地地面片的材质。让「绿」跟着林子走，而不是跟着 Grass 地块类型走。留空则退回 canopyMaterial。")]
    public Material forestGroundMaterial;

    [Tooltip("林地预览用的亮色材质（菜单「预览林地格子」会用到）。")]
    public Material forestPreviewMaterial;

    [Tooltip("林地地面片半径系数（× 一格的外接圆半径）。0.96 = 正好铺满一格又不漏缝；调小就露出雪地。")]
    [Range(0.5f, 1.1f)]
    public float forestGroundRadius = 0.96f;

    // LOD 运行时缓存（Rebuild 时填，按 Chunk 一块一条）
    [SerializeField] private MeshRenderer[] lodTrees;
    [SerializeField] private MeshRenderer[] lodCanopy;
    [SerializeField] private Vector3[] lodCenters;
    [SerializeField] private bool[] lodFar;

    private const float CellWidth = 1.732f;   // 六边形格心间距（世界单位）

    private const string ChildPrefix = "Trees_";
    private const string PreviewName = "Trees_ForestPreview";

    [ContextMenu("重新生成装饰树")]
    public void Rebuild()
    {
        if (treeMesh != null && treeMaterial != null)
        {
            Rebuild3D();
            return;
        }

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

        // ★ 关键：格子坐标是「世界坐标」，但顶点是写进 mesh 的「本地坐标」。
        //   Decor_Trees 挂在 HexGrid（某个 Chunk）下面，而 Chunk 又在 MapManager / Manager 下面，
        //   这一串父级的位移加起来有几十米 —— 直接拿世界坐标当本地坐标用，树会被整个家族再平移一次，
        //   于是"树飘到别的地方去了"。所以这里先取一个世界→本地的矩阵，逐顶点换算。
        Matrix4x4 toLocal = transform.worldToLocalMatrix;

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
                AddCross(verts[v], uvs[v], cols[v], tris[v], p, w, h, yaw, shade, toLocal,
                         sunDirection, backShade, verticalShade);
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

    // ── 林地预览：把「哪些格被判定成林地」直接画出来 ────────────────────────────
    /// <summary>给每个林地格贴一块亮色六边形（只是预览，不参与正式渲染）。
    /// 参数调半天不知道林子长啥样，就是因为这个判定一直是隐形的。</summary>
    [ContextMenu("预览林地格子")]
    public void BuildForestPreview()
    {
        ClearForestPreview();

        HexTile[] tiles = Object.FindObjectsOfType<HexTile>();
        if (tiles == null || tiles.Length == 0) { Debug.LogWarning("[林地预览] 找不到 HexTile。", this); return; }

        Dictionary<HexTile, float> field = BuildForestField(tiles);
        Matrix4x4 toLocal = transform.worldToLocalMatrix;

        var pv = new Dictionary<string, List<Vector3>>();
        var pt = new Dictionary<string, List<int>>();
        int core = 0, edge = 0;
        foreach (HexTile t in tiles)
        {
            if (t == null) continue;
            float d;
            if (!field.TryGetValue(t, out d)) continue;
            if (d < 0.35f) continue;
            if (d >= 0.72f) core++; else edge++;
            Vector3 c = t.transform.position;
            c.y += SurfaceLift(t) + 0.02f;
            AppendHex(pv, pt, "preview", c, CellWidth * 0.96f, toLocal);
        }

        List<Vector3> vs = pv["preview"];
        List<int> ts = pt["preview"];
        if (vs.Count == 0) { Debug.Log("[林地预览] 没有林地格。", this); return; }

        Mesh m = new Mesh();
        m.name = PreviewName;
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(vs);
        m.SetTriangles(ts, 0);
        m.RecalculateBounds();

        GameObject go = new GameObject(PreviewName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = forestPreviewMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        Debug.Log(string.Format(
            "[林地预览] 共 {0} 格（核心 {1} / 林缘 {2}，占全图 {3:P0}）。调 forestCoverage / forestPatchCells 看这块亮绿怎么变。",
            core + edge, core, edge, (float)(core + edge) / tiles.Length), this);
    }

    [ContextMenu("清除林地预览")]
    public void ClearForestPreview()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform ch = transform.GetChild(i);
            if (ch != null && ch.name == PreviewName)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying) UnityEditor.Undo.DestroyObjectImmediate(ch.gameObject);
                else
#endif
                    DestroyImmediate(ch.gameObject);
            }
        }
    }

    /// <summary>正六边形面片（pointy-top，与 MapUtils 的格子朝向一致）。</summary>
    private static void AppendHex(Dictionary<string, List<Vector3>> verts,
                                  Dictionary<string, List<int>> tris,
                                  string key, Vector3 centerWorld, float radius, Matrix4x4 toLocal)
    {
        List<Vector3> v;
        if (!verts.TryGetValue(key, out v))
        {
            v = new List<Vector3>();
            verts.Add(key, v);
            tris.Add(key, new List<int>());
        }
        List<int> t = tris[key];

        const int seg = 6;
        int i0 = v.Count;
        v.Add(toLocal.MultiplyPoint3x4(centerWorld));
        for (int k = 0; k < seg; k++)
        {
            float a = (90f + k * 60f) * Mathf.Deg2Rad;
            v.Add(toLocal.MultiplyPoint3x4(
                centerWorld + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius)));
        }
        for (int k = 0; k < seg; k++)
        {
            int a = i0 + 1 + k;
            int b = i0 + 1 + ((k + 1) % seg);
            t.Add(i0); t.Add(b); t.Add(a);
        }
    }

    // ── 3D 模式：把整棵低模按世界变换烘进 mesh，同一个 Chunk 合并成一份 ──────────
    private void Rebuild3D()
    {
        HexTile[] tiles = Object.FindObjectsOfType<HexTile>();
        if (tiles == null || tiles.Length == 0)
        {
            Debug.LogWarning("[装饰树·3D] 场景里找不到 HexTile，啥也没做。", this);
            return;
        }

        ClearChildren();

        // ★ 2026-10-18 修「树东倒西歪」：不能再假设模型的本地 Y 轴就是竖直轴。
        //   导进来的资产可能是 Z-up（Blender 习惯），这时按 Y 轴绕 yaw 一转，整棵树就被放平了。
        //   判据用几何本身：树一定最长的那根轴是竖轴（松树 1.73 高 > 1.40 宽），据此自动立正。
        Vector3 msz = treeMesh.bounds.size;
        int upAxis;              // 0 = X-up，1 = Y-up（Unity 常态），2 = Z-up（Blender 导出常见）
        if (msz.y >= msz.x && msz.y >= msz.z) upAxis = 1;
        else if (msz.z >= msz.x) upAxis = 2;
        else upAxis = 0;

        Quaternion stand = Quaternion.identity;
        float upLen = msz.y;
        if (upAxis == 2) { stand = Quaternion.Euler(-90f, 0f, 0f); upLen = msz.z; }
        else if (upAxis == 0) { stand = Quaternion.Euler(0f, 0f, 90f); upLen = msz.x; }

        float meshH = Mathf.Max(1e-4f, upLen);
        float scale = treeHeight / meshH;
        int trisPerTree = treeMesh.triangles.Length / 3;

        // 格子坐标是世界坐标，顶点写进 mesh 的是本地坐标 ⇒ 先备一个世界→本地矩阵（同面片模式）
        Matrix4x4 toLocal = transform.worldToLocalMatrix;

        // 先把「哪里有林子」算出来：全图 784 格的噪声值排一次序，按森林覆盖率反解阈值，
        // 这样 forestCoverage 是个**能对得上的数字**（0.3 = 真的三成地块被划进林地）。
        Dictionary<HexTile, float> field = BuildForestField(tiles);

        // 三档树材质：同一张贴图、不同 _BaseColor ⇒ 按树序轮换，远看不是「一地同色小黑点」
        bool hasVariants = treeVariantMaterials != null && treeVariantMaterials.Length > 0;
        int variantCount = hasVariants ? treeVariantMaterials.Length : 1;
        Material[] mats = new Material[variantCount];
        for (int i = 0; i < variantCount; i++)
            mats[i] = hasVariants ? treeVariantMaterials[i] : treeMaterial;

        float meshW = Mathf.Max(msz.x, msz.z);

        var groups = new Dictionary<string, List<CombineInstance>[]>();
        // 树脚改成「按格子铺」：每格一片六边形，用这一格自己的地表高度，深浅由这格的树数决定。
        // 原来是「每棵树一个圆片」：圆片是平的、不跟地形起伏（坡地的树脚下会露雪），
        // 圆片还会互相重叠成一坨、密度越高越黑，读不出「这片林子密」这个信息。
        var keyOf = new Dictionary<HexTile, string>();
        var placedOf = new Dictionary<HexTile, int>();
        var wantOf = new Dictionary<HexTile, int>();
        int total = 0;
        Vector3[] accepted = new Vector3[64];

        // 先算「哪片林子是哪片」：同一片林地连成一个块，mesh 的包围盒天然只盖住林子本身。
        // 光按 Chunk 切的话，一块 mesh 会把整块 Chunk（49 格）都圈进去，看着就"一个 mesh 顶半张地图"。
        int[] patchOf = BuildForestPatches(tiles, field);

        for (int ti = 0; ti < tiles.Length; ti++)
        {
            HexTile tile = tiles[ti];
            if (tile == null) continue;

            int want = WantFor(tile, field, true);
            if (want <= 0) continue;

            // 分组：林地片 id + 块坐标。片保证「只覆盖林子」，块保证「一片林子也别太大」。
            int pid = patchOf[ti];
            int bs = Mathf.Max(1, mergeBlockCells);
            // ★ 分块坐标必须按**世界坐标**算，不能用 offsetCoordinate：
            //   offsetCoordinate 是每块 Chunk 内部的局部坐标，16 个 Chunk 各自从 0 开始 ⇒
            //   直接拿它分桶会把不同 Chunk 里的同号块并进同一张 mesh，一张 mesh 横跨半张地图
            //   （「格子六边形怎么这么大」「树脚地面片盖住全图」「树看着满天飞」都是这一个根因）。
            Vector3 wpos = tile.transform.position;
            int bx = Mathf.FloorToInt(wpos.x / (CellWidth * bs));
            int by = Mathf.FloorToInt(wpos.z / (CellWidth * bs));
            string key = (pid >= 0 ? "P" + pid : "W") + "|" + bx + "_" + by;
            List<CombineInstance>[] slots;
            if (!groups.TryGetValue(key, out slots))
            {
                slots = new List<CombineInstance>[variantCount];
                for (int i = 0; i < variantCount; i++) slots[i] = new List<CombineInstance>();
                groups.Add(key, slots);
            }

            System.Random rnd = new System.Random(
                seed ^ (tile.offsetCoordinate.x * 73856093) ^ (tile.offsetCoordinate.y * 19349663)
                     ^ (Mathf.RoundToInt(wpos.x * 100f) * 83492791) ^ (Mathf.RoundToInt(wpos.z * 100f) * 26544357));

            // ★ 落在格子的**上表面**：tile 子物体的 mesh 顶点是相对它自己的，
            //   根节点的 y 只是高度场值，真正的地表在 mesh 的 bounds.max.y 处。
            //   不补这一段，树就一律栽进格子里（低洼格尤其明显）。
            Vector3 center = tile.transform.position;
            center.y += SurfaceLift(tile) - sink;

            int placed = 0;
            int attempts = want * 16;
            for (int a = 0; a < attempts && placed < want; a++)
            {
                double ang = rnd.NextDouble() * Mathf.PI * 2.0;
                double rad = Mathf.Sqrt((float)rnd.NextDouble()) * cloudRadius;
                Vector3 p = new Vector3(
                    center.x + (float)(System.Math.Cos(ang) * rad),
                    center.y,
                    center.z + (float)(System.Math.Sin(ang) * rad));

                bool tooClose = false;
                for (int k = 0; k < placed && k < accepted.Length; k++)
                {
                    if ((accepted[k] - p).sqrMagnitude < minDistance * minDistance) { tooClose = true; break; }
                }
                if (tooClose) continue;
                if (placed < accepted.Length) accepted[placed] = p;
                placed++;

                // 大小拉开到 0.78~1.26：全一样大的树，再密也像复制粘贴
                float s = scale * Mathf.Lerp(0.78f, 1.26f, (float)rnd.NextDouble());
                float yaw = (float)(rnd.NextDouble() * 360.0);
                int vi = rnd.Next(variantCount);

                CombineInstance ci = new CombineInstance();
                ci.mesh = treeMesh;
                ci.subMeshIndex = 0;
                // 先立正（stand），再绕世界竖直轴随机转向（yaw）—— 顺序反了就会放倒
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f) * stand;
                ci.transform = toLocal * Matrix4x4.TRS(p, rot, Vector3.one * s);
                slots[vi].Add(ci);

                total++;
            }

            keyOf[tile] = key;
            placedOf[tile] = placed;
            wantOf[tile] = want;
        }

        // 林地地面片：让「绿」跟着林子走，而不是跟着 Grass 地块类型走。
        // 这两件事不解耦，草地边界和林子边界就永远对不上 —— 玩家会读成「地面是画上去的、树是贴上去的」。
        // 用圆片而不是六边形：相邻圆片天然重叠，不会像六边形那样在格缝里漏出地面。
        Material groundMat = forestGroundMaterial != null ? forestGroundMaterial : canopyMaterial;
        int canopyTiles = 0;
        if (groundMat != null && enableForestGround)
        {
            var gv = new Dictionary<string, List<Vector3>>();
            var gt = new Dictionary<string, List<int>>();
            gv["ground"] = new List<Vector3>();
            gt["ground"] = new List<int>();
            foreach (HexTile tile in tiles)
            {
                if (tile == null) continue;
                float d;
                // 只铺林地**核心**：林缘也铺的话，圆片会连成一整块深绿把地图吃掉
                if (!field.TryGetValue(tile, out d) || d < 0.55f) continue;

                Vector3 c = tile.transform.position;
                c.y += SurfaceLift(tile) + 0.004f;
                AppendHex(gv, gt, "ground", c, CellWidth * forestGroundRadius, toLocal);
                canopyTiles++;
            }

            List<Vector3> gvv = gv["ground"];
            if (gvv.Count > 0)
            {
                Mesh gm = new Mesh();
                gm.name = ChildPrefix + "ForestGround";
                gm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                gm.SetVertices(gvv);
                gm.SetTriangles(gt["ground"], 0);
                gm.RecalculateBounds();

                GameObject ggo = new GameObject(gm.name);
                ggo.transform.SetParent(transform, false);
                ggo.AddComponent<MeshFilter>().sharedMesh = gm;
                MeshRenderer gmr = ggo.AddComponent<MeshRenderer>();
                gmr.sharedMaterial = groundMat;
                gmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                gmr.receiveShadows = false;
#if UNITY_EDITOR
                if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(ggo, "生成装饰树");
#endif
            }
        }

        int meshes = 0;
        // 树脚六边形片：逐格铺，用该格自己的地表高度，深浅由这格的树数分三档。
        // 这样坡地上不会露雪，密度信息也能直接看出来（浅 / 中 / 深）。
        var footHexV = new Dictionary<string, List<Vector3>>();
        var footHexT = new Dictionary<string, List<int>>();
        var footTier = new Dictionary<string, int>();
        int footTiles = 0;
        if (treeFootMaterials != null && treeFootMaterials.Length > 0)
        {
            foreach (HexTile tile in tiles)
            {
                if (tile == null) continue;
                int placed;
                string k;
                if (!placedOf.TryGetValue(tile, out placed) || placed <= 0) continue;
                if (!keyOf.TryGetValue(tile, out k)) continue;

                // ★ 分档必须按「这格实际种了几棵树」的**绝对数**，不能按 placed/want 的比例：
                //   荒野格 want=1，种 1 棵就是 100%「满」，会跟林地核心 16 棵一个色 —— 密度信息直接废掉。
                int tier = placed >= footDeepFrom ? 2 : (placed >= footMidFrom ? 1 : 0);
                if (tier > treeFootMaterials.Length - 1) tier = treeFootMaterials.Length - 1;
                if (treeFootMaterials[tier] == null) tier = 0;

                string fk = k + "|T" + tier;
                Vector3 c = tile.transform.position;
                c.y += SurfaceLift(tile) + 0.008f;
                AppendHex(footHexV, footHexT, fk, c, CellWidth * treeFootHexScale, toLocal);
                footTier[fk] = tier;
                footTiles++;
            }
        }

        var footKeys = new List<string>(footHexV.Keys);
        footKeys.Sort(System.String.CompareOrdinal);
        for (int fi = 0; fi < footKeys.Count; fi++)
        {
            string fk = footKeys[fi];
            List<Vector3> fvv = footHexV[fk];
            if (fvv.Count == 0) continue;

            Mesh fm = new Mesh();
            fm.name = ChildPrefix + "Foot_" + fk.Replace("|", "_");
            fm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            fm.SetVertices(fvv);
            fm.SetTriangles(footHexT[fk], 0);
            fm.RecalculateBounds();

            GameObject fgo = new GameObject(fm.name);
            fgo.transform.SetParent(transform, false);
            fgo.AddComponent<MeshFilter>().sharedMesh = fm;
            MeshRenderer fmr = fgo.AddComponent<MeshRenderer>();
            fmr.sharedMaterial = treeFootMaterials[footTier[fk]];
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fmr.receiveShadows = false;
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(fgo, "生成装饰树");
#endif
            meshes++;
        }

        var keys = new List<string>();
        foreach (KeyValuePair<string, List<CombineInstance>[]> kv in groups)
        {
            keys.Add(kv.Key);
        }
        keys.Sort(System.String.CompareOrdinal);

        var treeRenderers = new List<MeshRenderer>();
        var treeCenters = new List<Vector3>();
        for (int ki = 0; ki < keys.Count; ki++)
        {
            string key = keys[ki];
            List<CombineInstance>[] slots = groups[key];
            string chunkName = key.Replace("|", "_");

            for (int vi = 0; vi < variantCount; vi++)
            {
                if (slots[vi].Count == 0) continue;

                Mesh m = new Mesh();
                m.name = ChildPrefix + "3D_" + chunkName + "_" + vi;
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.CombineMeshes(slots[vi].ToArray(), true, true);
                m.RecalculateBounds();

                GameObject go = new GameObject(m.name);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[vi];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;   // 接收场景阴影，但自己不投影（几千棵投影太贵）
#if UNITY_EDITOR
                if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(go, "生成装饰树");
#endif
                treeRenderers.Add(mr);
                treeCenters.Add(transform.TransformPoint(m.bounds.center));
                meshes++;
            }
        }

        lodTrees = treeRenderers.ToArray();
        lodCenters = treeCenters.ToArray();
        lodCanopy = null;
        lodFar = new bool[lodTrees.Length];

        int forestTiles = 0;
        foreach (KeyValuePair<HexTile, float> kv in field) if (kv.Value >= 0.35f) forestTiles++;

        Debug.Log(string.Format(
            "[装饰树·3D] {0} 格 → {1} 棵（林地 {7} 格 = {8:P0}，林冠 {9} 格），合并成 {2} 个 mesh；"
            + "每棵 {3} 三角面，合计约 {4} 万三角面。模型竖轴 = {5}（bounds {6}）。",
            tiles.Length, total, meshes, trisPerTree,
            Mathf.RoundToInt(total * trisPerTree / 10000f),
            upAxis == 1 ? "Y-up（未转）" : (upAxis == 2 ? "Z-up（绕 X 转 -90°）" : "X-up（绕 Z 转 +90°）"),
            string.Format("{0:F3}×{1:F3}×{2:F3}", msz.x, msz.y, msz.z),
            forestTiles,
            tiles.Length > 0 ? (float)forestTiles / tiles.Length : 0f,
            canopyTiles), this);
    }

    // ── 森林分布场 ────────────────────────────────────────────────────────────
    /// <summary>算全图的「林地密度」：0 = 荒野，1 = 林地核心。
    /// 关键点：阈值不是拍脑袋定的，而是把全图噪声值排序后按 forestCoverage 取分位数 ——
    /// 这样「林地占三成」是个真能对上的数字，而不是"看起来差不多"。
    /// 噪声用两倍频叠加且只保留低频（一片林子跨 8~14 格），高频细节交给每格自己的撒点。</summary>
    private Dictionary<HexTile, float> BuildForestField(HexTile[] tiles)
    {
        var raw = new float[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            Vector3 p = tiles[i] != null ? tiles[i].transform.position : Vector3.zero;
            raw[i] = ForestNoise(p);
        }

        float[] sorted = (float[])raw.Clone();
        System.Array.Sort(sorted);
        int idx = Mathf.Clamp(
            Mathf.RoundToInt((1f - forestCoverage) * (sorted.Length - 1)), 0, sorted.Length - 1);
        float cut = sorted[idx];

        float band = Mathf.Max(1e-3f, forestEdge);
        var map = new Dictionary<HexTile, float>(tiles.Length);
        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] == null) continue;
            float d = Mathf.InverseLerp(cut - band, cut + band, raw[i]);
            map[tiles[i]] = Mathf.SmoothStep(0f, 1f, d);
        }
        return map;
    }

    private float ForestNoise(Vector3 p)
    {
        // 频率按「一片林子跨几格」换算成世界单位：patchCells=11 ⇒ 一圈约 19 米
        float f = 1f / Mathf.Max(0.5f, forestPatchCells * CellWidth);
        float ox = forestSeed * 0.0137f;
        float oz = forestSeed * 0.0071f;
        float n = Mathf.PerlinNoise(p.x * f + ox, p.z * f + oz) * 0.72f
                + Mathf.PerlinNoise(p.x * f * 2.7f + ox, p.z * f * 2.7f + oz) * 0.21f
                + Mathf.PerlinNoise(p.x * f * 6.1f + ox, p.z * f * 6.1f + oz) * 0.07f;
        return n;
    }

    /// <summary>这一格撒几棵：先看它在不在林子里（林地核心 / 林缘 / 荒野），再按地表类型微调。</summary>
    /// <summary>把林地格连成片：返回每格所属的片 id（-1 = 不是林地）。
    /// 用洪水填充 + 格心距判邻（格心距 = CellWidth ≈ 1.732），不依赖 HexTile 上有没有邻接表。
    /// 用途是给 mesh 分组 —— 一片林子一份 mesh，包围盒才会贴着林子走。</summary>
    private int[] BuildForestPatches(HexTile[] tiles, Dictionary<HexTile, float> field)
    {
        int n = tiles.Length;
        int[] patch = new int[n];
        for (int i = 0; i < n; i++) patch[i] = -1;

        float step = CellWidth * 1.08f;
        float stepSqr = step * step;
        var stack = new System.Collections.Generic.Stack<int>();
        int id = 0;

        for (int i = 0; i < n; i++)
        {
            if (patch[i] >= 0 || tiles[i] == null) continue;
            float d0;
            if (!field.TryGetValue(tiles[i], out d0) || d0 < 0.35f) continue;

            patch[i] = id;
            stack.Push(i);
            while (stack.Count > 0)
            {
                int cur = stack.Pop();
                Vector3 c = tiles[cur].transform.position;
                for (int j = 0; j < n; j++)
                {
                    if (patch[j] >= 0 || tiles[j] == null) continue;
                    float dj;
                    if (!field.TryGetValue(tiles[j], out dj) || dj < 0.35f) continue;
                    Vector3 p = tiles[j].transform.position;
                    float dx = p.x - c.x;
                    float dz = p.z - c.z;
                    if (dx * dx + dz * dz > stepSqr) continue;
                    patch[j] = id;
                    stack.Push(j);
                }
            }
            id++;
        }
        return patch;
    }

    /// <summary>格子表面相对根节点高出多少。
    /// 本工程的格子是「HexTile 根节点 y = 高度场高度，六边形模型挂在它下面的 tile 子物体」，
    /// 真正踩得到的地表在子物体 mesh 的 bounds.max.y ⇒ 树要补这一段才长得在面上。</summary>
    private static float SurfaceLift(HexTile tile)
    {
        if (tile == null || tile.tile == null) return 0f;
        MeshFilter mf = tile.tile.transform.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return 0f;
        return mf.sharedMesh.bounds.max.y * Mathf.Abs(mf.transform.lossyScale.y);
    }

    private int WantFor(HexTile tile, Dictionary<HexTile, float> field, bool threeD)
    {
        float d;
        if (!field.TryGetValue(tile, out d)) d = 0f;

        int baseCount;
        if (d >= 0.72f) baseCount = forestCoreCount;
        else if (d >= 0.35f) baseCount = forestEdgeCount;
        else
        {
            // 荒野：按格子哈希抽签。每格都长一棵的结果就是「雪原上满地小白点」
            if (Hash01(tile) > wildChance) return 0;
            baseCount = wildCount;
        }

        // 地表类型只做轻微偏好：草地上更容易长树，裸石地零星
        float typeBias = 1f;
        if (tile.tileType == HexTileGenerationSettings.TileType.Grass) typeBias = 1.15f;
        else if (tile.tileType != HexTileGenerationSettings.TileType.Snow) typeBias = 0.55f;

        float scaled = baseCount * typeBias * (threeD ? densityScale3D : 1f);
        return Mathf.RoundToInt(scaled);
    }

    /// <summary>格子哈希 → [0,1)。用来做「这一格要不要长东西」的稳定抽签。</summary>
    private static float Hash01(HexTile tile)
    {
        int h = (tile.offsetCoordinate.x * 73856093) ^ (tile.offsetCoordinate.y * 19349663);
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h & 0x7fffffff) % 10000) / 10000f;
    }

    /// <summary>往某一块的林冠里加一个 8 边形圆片（世界坐标 → 本地坐标）。</summary>
    private static void AppendDisc(Dictionary<string, List<Vector3>> verts,
                                   Dictionary<string, List<int>> tris,
                                   string key, Vector3 centerWorld, float radius, Matrix4x4 toLocal)
    {
        List<Vector3> v;
        if (!verts.TryGetValue(key, out v))
        {
            v = new List<Vector3>();
            verts.Add(key, v);
            tris.Add(key, new List<int>());
        }
        List<int> t = tris[key];

        const int seg = 8;
        int i0 = v.Count;
        v.Add(toLocal.MultiplyPoint3x4(centerWorld));
        for (int k = 0; k < seg; k++)
        {
            float a = (k / (float)seg) * Mathf.PI * 2f;
            v.Add(toLocal.MultiplyPoint3x4(
                centerWorld + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius)));
        }
        for (int k = 0; k < seg; k++)
        {
            int a = i0 + 1 + k;
            int b = i0 + 1 + ((k + 1) % seg);
            t.Add(i0); t.Add(b); t.Add(a);
        }
    }

    // ── LOD：一格在屏幕上占多少像素决定画什么 ─────────────────────────────────
    private static Camera ActiveCamera()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.SceneView sv = UnityEditor.SceneView.lastActiveSceneView;
            if (sv != null && sv.camera != null) return sv.camera;
        }
#endif
        return Camera.main;
    }

    private void Update()
    {
        if (!enableLod) return;
        if (lodTrees == null || lodTrees.Length == 0) return;

        Camera cam = ActiveCamera();
        if (cam == null) return;

        int screenH = Screen.height;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.SceneView sv = UnityEditor.SceneView.lastActiveSceneView;
            if (sv != null) screenH = Mathf.Max(1, Mathf.RoundToInt((float)sv.position.height));
        }
#endif
        if (screenH <= 0) return;

        // 距离 d 处，屏幕竖直方向覆盖 2*d*tan(fov/2) 个世界单位 ⇒ 一格占多少像素就有了
        float th = 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 camPos = cam.transform.position;

        for (int i = 0; i < lodTrees.Length; i++)
        {
            MeshRenderer trees = lodTrees[i];
            if (trees == null) continue;

            float dist = Mathf.Max(0.05f, Vector3.Distance(camPos, lodCenters[i]));
            float cellPx = CellWidth / (th * dist) * screenH;

            bool far = lodFar[i]
                ? cellPx < lodHideCellPixels + lodHysteresis
                : cellPx < lodHideCellPixels - lodHysteresis;
            lodFar[i] = far;

            trees.enabled = !far;
            MeshRenderer canopy = (lodCanopy != null && i < lodCanopy.Length) ? lodCanopy[i] : null;
            if (canopy != null) canopy.enabled = far;
        }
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

    /// <summary>加一棵十字面片树：两块竖直四边形，绕 Y 轴相差 90°。
    /// basePos 是**世界坐标**，四角在世界空间算好后统一用 toLocal 换成本地坐标。
    /// 面片是平的、材质又不吃光，所以体积感全靠顶点色里这两条假明暗：
    /// ①两块面片朝向不同 ⇒ 按 sunDirection 算不同亮度（背光面压到 backShade）；
    /// ②同一块面片上「树顶亮、树底暗」（verticalShade），吃出上亮下暗的手绘感。</summary>
    private static void AddCross(List<Vector3> v, List<Vector2> uv, List<Color> col,
                                 List<int> tri, Vector3 basePos, float w, float h, float yawDeg, float shade,
                                 Matrix4x4 toLocal, Vector3 sunDir, float backShade, float verticalShade)
    {
        Vector3 sun = sunDir.sqrMagnitude > 1e-6f ? sunDir.normalized : Vector3.up;
        Vector3 up = Vector3.up * h;
        for (int q = 0; q < 2; q++)
        {
            float yaw = (yawDeg + q * 90f) * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * (w * 0.5f);

            // 这块面片的法线（水平方向）。双面渲染，所以取 |dot|，正反两面一起亮。
            Vector3 nrm = new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            float facing = Mathf.Abs(Vector3.Dot(nrm, sun));
            float faceShade = Mathf.Lerp(backShade, 1f, facing) * shade;

            float bBot = Mathf.Clamp(faceShade * (1f - verticalShade), 0f, 2f);
            float bTop = Mathf.Clamp(faceShade * (1f + verticalShade * 0.35f), 0f, 2f);
            Color cBot = new Color(bBot, bBot, bBot, 1f);
            Color cTop = new Color(bTop, bTop, bTop, 1f);

            int i0 = v.Count;

            v.Add(toLocal.MultiplyPoint3x4(basePos - right));                  // 左下
            v.Add(toLocal.MultiplyPoint3x4(basePos + right));                  // 右下
            v.Add(toLocal.MultiplyPoint3x4(basePos + right + up));             // 右上
            v.Add(toLocal.MultiplyPoint3x4(basePos - right + up));             // 左上

            uv.Add(new Vector2(0f, 0f));
            uv.Add(new Vector2(1f, 0f));
            uv.Add(new Vector2(1f, 1f));
            uv.Add(new Vector2(0f, 1f));

            col.Add(cBot); col.Add(cBot); col.Add(cTop); col.Add(cTop);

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
