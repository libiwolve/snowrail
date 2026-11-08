using UnityEngine;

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
        [Tooltip("世界坐标锚点（由菜单从现役铁路 JSON 写入）。至少两个。")]
        public Vector3[] anchors = new Vector3[0];

        [Tooltip("轨面相对曲线 y 的抬升（米）。与铺轨共用 RailCurveContract.RailTopOffset，别两边各写一个数。")]
        public float liftY = RailCurveContract.RailTopOffset;

        [Tooltip("重采样步长（米）。0.5 对 300 米级轨道足够顺；太小只是白占内存。")]
        [Range(0.1f, 2f)] public float sampleStep = 0.5f;

        [Tooltip("1 = 纯样条（顺），0 = 纯折线（贴着格心拐硬角）。")]
        [Range(0f, 1f)] public float blend = 1f;

        [Tooltip("纵断面平滑窗长（米）。格心高度是离散的，0 会让列车一格一跳；6 是实测舒服的值。")]
        [Range(0f, 24f)] public float verticalSmooth = 6f;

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
            int n = anchors == null ? 0 : anchors.Length;
            if (n < 2) { spline = new TrainRailSpline(null); return; }

            var lifted = new Vector3[n];
            for (int i = 0; i < n; i++)
                lifted[i] = anchors[i] + Vector3.up * liftY;

            spline = new TrainRailSpline(lifted, sampleStep, blend, 4f, verticalSmooth);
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
