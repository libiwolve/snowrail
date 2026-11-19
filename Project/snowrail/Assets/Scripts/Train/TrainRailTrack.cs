using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Train
{
    /// <summary>
    /// 一条**烘进场景**的列车轨道：只存世界坐标锚点，不读文件、不依赖 PCG 生成。
    ///
    /// 为什么烘进场景而不是运行时读 JSON：验收场景要能单独打开就动，不必先跑一遍
    /// 六万格的地图生成；锚点由编辑器菜单从现役 `rail_*.json` 取一次写进来。
    /// 换路线 = 重跑一次菜单，运行时零 IO。
    ///
    /// 锚点的 y 已经包含地形高度，所以列车会跟着上下坡；如果轨道要整体抬高（比如给
    /// 立体钢轨让位），用 liftY 而不是去改每个点。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainRailTrack : MonoBehaviour
    {
        [Tooltip("世界坐标锚点（由菜单从现役铁路 JSON 写入）。至少两个。curveFileName 为空时才用它。")]
        public Vector3[] anchors = new Vector3[0];

        [Tooltip("权威曲线文件名（StreamingAssets 下，和铺轨读的是同一份）。留空 = 只用锚点。")]
        public string curveFileName = "";

        [Tooltip("读哪条曲线（pathId）。留空 = 自动挑离 anchors[0] 最近的一条。")]
        public string curvePathId = "";

        [Tooltip("轨面相对曲线 y 的抬升（米）。与铺轨共用 RailCurveContract.RailTopOffset，别两边各写一个数。")]
        public float liftY = RailCurveContract.RailTopOffset;

        [Tooltip("读权威曲线时是否核对地图签名。场景里找不到 PcgMapSystem 时会退化成只校验版本与字段，并打黄字。")]
        public bool strictSignature = true;

        [Tooltip("重采样步长（米）。0.5 对 300 米级轨道足够顺；太小只是白占内存。")]
        [Range(0.1f, 2f)] public float sampleStep = 0.5f;

        [Tooltip("1 = 纯样条（顺），0 = 纯折线（贴着格心拐硬角）。")]
        [Range(0f, 1f)] public float blend = 1f;

        [Tooltip("纵断面平滑窗长（米）。格心高度是离散的，0 会让列车一格一跳；6 是实测舒服的值。")]
        [Range(0f, 24f)] public float verticalSmooth = 6f;

        [Tooltip("在 Console 打一行：这条线是从权威曲线直接采样来的还是退回场景锚点。")]
        public bool debugCurve = true;

        [Tooltip("在场景里画一条参考线，方便肉眼核对列车是不是真的在轨道上。")]
        public bool showLine = true;

        public Color lineColor = new Color(0.30f, 0.26f, 0.22f, 1f);

        TrainRailSpline spline;
        LineRenderer line;

        /// <summary>弧长曲线。第一次访问时构建，改 anchors 后调 Rebuild()。</summary>
        public TrainRailSpline Spline
        {
            get
            {
                if (spline == null) Build();
                return spline;
            }
        }

        public float Length { get { return Spline == null ? 0f : Spline.Length; } }

        void Awake() { Rebuild(); }   // 进 Play 就要有参考线，否则只建了曲线不画

        void OnValidate()
        {
            // 编辑模式下改了参数要能立刻看到，但别在 OnValidate 里动组件层级。
            spline = null;
            Build();
            RefreshLine();
        }

        public void Rebuild()
        {
            spline = null;
            Build();
            RefreshLine();
        }

        void Build()
        {
            if (TryBuildFromCurve()) return;

            int n = anchors == null ? 0 : anchors.Length;
            if (n < 2) { spline = new TrainRailSpline(null); return; }

            var lifted = new Vector3[n];
            for (int i = 0; i < n; i++)
                lifted[i] = anchors[i] + Vector3.up * liftY;

            spline = new TrainRailSpline(lifted, sampleStep, blend, 4f, verticalSmooth);
        }

        /// <summary>场景里现成的地图数据，用来核对权威曲线的 signature；没有就返回 null。</summary>
        static MapData ResolveMap()
        {
            PcgMapSystem sys = Object.FindObjectOfType<PcgMapSystem>();
            return sys == null ? null : sys.Data;
        }

        /// <summary>
        /// 优先读**权威曲线**（和铺轨同一份文件）：曲线点已经平滑等距，直接当锚点用，
        /// 不再削角/平滑 —— 再加工一次等于自己又造一条线，两边就分叉了。
        /// 读不到（没文件 / 签名不符 / 字段坏）就退回场景锚点，不让列车因为缺文件就不动。
        /// </summary>
        bool TryBuildFromCurve()
        {
            if (string.IsNullOrEmpty(curveFileName)) return false;

            MapData map = ResolveMap();
            RailCurveSource src = RailCurveSource.Load(map, curveFileName);
            if (map == null && strictSignature)
                Debug.LogWarning("[列车] 场景里没有 PcgMapSystem，权威曲线只校验了版本与字段，签名未核对 —— 严格同源验收请在沙盘场景里跑。");
            if (!src.IsValid)
            {
                Debug.LogWarning("[列车] 权威曲线用不了：" + src.Reject + " —— 退回场景锚点。");
                return false;
            }

            RailCurve c = src.Find(curvePathId);
            if (c == null && anchors != null && anchors.Length > 0)
                c = src.Nearest(anchors[0]);
            if (c == null) c = src.Curves[0];
            if (c == null) return false;

            int m = c.p.Length / 3;
            var pts = new Vector3[m];
            for (int i = 0; i < m; i++)
                pts[i] = new Vector3(c.p[i * 3], c.p[i * 3 + 1] + liftY, c.p[i * 3 + 2]);

            // ★ 直接采样：曲线点原样成为采样点（smoothHalf = 0 + 不倒角 + 不混合），
            //   这里只做一次 +liftY 平移，几何一点没动 —— 和铺轨那份是同一批点。
            spline = new TrainRailSpline(pts, Mathf.Max(0.2f, c.step), 1f, 0f, 0f, 0);
            if (spline.IsUsable && spline.Points.Length != m)
                Debug.LogWarning(string.Format("[列车] 权威曲线 {0} 点被改写成 {1} 点。", m, spline.Points.Length));
            else if (spline.IsUsable && debugCurve)
                Debug.Log(string.Format("[列车] 权威曲线直接采样：{0} 点，弧长 {1:F1} 米，未倒角/未平滑/未重采样。", m, spline.Length));
            return spline.IsUsable;
        }

        /// <summary>把弧长曲线画成 LineRenderer。位置放在本物体上，坐标就是世界坐标。</summary>
        public void RefreshLine()
        {
            if (!Application.isPlaying) { /* 编辑模式也允许，方便直接看 */ }
            if (!showLine || spline == null || !spline.IsUsable)
            {
                if (line != null) line.positionCount = 0;
                return;
            }

            if (line == null)
            {
                line = GetComponent<LineRenderer>();
                if (line == null) line = gameObject.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.textureMode = LineTextureMode.Stretch;
                line.numCornerVertices = 2;
                line.numCapVertices = 2;
            }

            Vector3[] pts = spline.Points;
            line.positionCount = pts.Length;
            line.SetPositions(pts);
            line.startWidth = 0.09f;
            line.endWidth = 0.09f;
            line.startColor = lineColor;
            line.endColor = lineColor;

            if (line.sharedMaterial == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Unlit");
                if (s == null) s = Shader.Find("Sprites/Default");
                if (s != null) line.sharedMaterial = new Material(s) { hideFlags = HideFlags.DontSave };
            }
        }

        void OnDrawGizmosSelected()
        {
            if (anchors == null || anchors.Length < 2) return;
            Gizmos.color = new Color(1f, 0.35f, 0.15f, 0.9f);
            for (int i = 0; i < anchors.Length - 1; i++)
                Gizmos.DrawLine(anchors[i], anchors[i + 1]);
        }
    }
}
