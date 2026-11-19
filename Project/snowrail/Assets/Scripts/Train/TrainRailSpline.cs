using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Train
{
    /// <summary>
    /// 一条**按弧长参数化**的轨道曲线：给定「已走多少米」，直接拿到位置和前进方向。
    ///
    /// 为什么不用「第几个点」：格心是蜂窝排列，逐点走会一顿一顿；而且每节车厢要各自
    /// 落在「车头往前 N 米」的位置上，只有弧长能算。所以这里把稀疏锚点插成密集采样点，
    /// 再累加出一条累计弧长表 —— 之后所有查询都变成「在这张表里找 s 落在哪一段」。
    ///
    /// 纯数据、不碰场景：可以脱离 MonoBehaviour 单独构造和断言（门禁能直接编）。
    /// </summary>
    public sealed class TrainRailSpline
    {
        readonly Vector3[] points;
        readonly float[] cumulative;   // cumulative[i] = 从起点沿曲线走到 points[i] 的米数

        public int Count { get { return points.Length; } }
        public float Length { get { return cumulative.Length > 0 ? cumulative[cumulative.Length - 1] : 0f; } }
        public bool IsUsable { get { return points.Length >= 2 && Length > 0.01f; } }

        public Vector3[] Points { get { return points; } }

        /// <param name="anchors">世界坐标锚点（格心 + 高度），至少两个</param>
        /// <param name="step">重采样步长（米）。越小越顺，0.5 米对 300 米级轨道足够</param>
        /// <param name="blend">1 = 纯样条，0 = 纯折线</param>
        /// <param name="cornerRadius">拐角倒角半径（米）。0 = 不倒角</param>
        /// <param name="verticalSmooth">纵断面平滑窗长（米）。0 = 完全贴着格心高度（会一格一跳）</param>
        public TrainRailSpline(IList<Vector3> anchors, float step = 0.5f, float blend = 1f,
            float cornerRadius = 4f, float verticalSmooth = 6f, int smoothHalf = -1)
        {
            step = Mathf.Max(0.05f, step);
            blend = Mathf.Clamp01(blend);

            var ctrl = new List<Vector3>(anchors == null ? 0 : anchors.Count);
            if (anchors != null)
            {
                for (int i = 0; i < anchors.Count; i++)
                {
                    if (ctrl.Count > 0 && (ctrl[ctrl.Count - 1] - anchors[i]).sqrMagnitude < 1e-6f) continue;
                    ctrl.Add(anchors[i]);
                }
            }

            if (ctrl.Count == 0)
            {
                points = new Vector3[0];
                cumulative = new float[0];
                return;
            }
            if (ctrl.Count == 1)
            {
                points = new[] { ctrl[0] };
                cumulative = new[] { 0f };
                return;
            }

            // ★ 直接采样模式（smoothHalf == 0 且不倒角、不混合）：输入点原样成为采样点，
            //   一个几何操作都不做。给「权威曲线」用 —— 曲线本身已经平滑等距，
            //   再削角或再平滑一次就等于自己又造了一条线，和铺轨那份就对不上了。
            if (smoothHalf == 0 && cornerRadius <= 0.0001f && blend >= 0.999f)
            {
                points = ctrl.ToArray();
                cumulative = new float[points.Length];
                for (int i = 1; i < points.Length; i++)
                    cumulative[i] = cumulative[i - 1] + Vector3.Distance(points[i - 1], points[i]);
                return;
            }

            // ★ 拐角倒角：铁轨格是六边形邻接，逐格铺出来的折线每格最多拐 60 度。
            //   直接拿这种锚点过样条，1.7 米内就要转 60 度 —— 4.2 米间距的车厢会各歪 40~60 度，
            //   看上去像车厢在互相打架。把每个拐点前后各退 cornerRadius 米插两点，
            //   硬拐就摊到 2*cornerRadius 米的弧上（真实铁轨也不可能一格转 60 度）。
            ctrl = Chamfer(ctrl, cornerRadius);

            var pts = new List<Vector3>(ctrl.Count * 8) { ctrl[0] };
            for (int i = 0; i < ctrl.Count - 1; i++)
            {
                Vector3 p0 = ctrl[Mathf.Max(0, i - 1)];
                Vector3 p1 = ctrl[i];
                Vector3 p2 = ctrl[i + 1];
                Vector3 p3 = ctrl[Mathf.Min(ctrl.Count - 1, i + 2)];

                int steps = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(p1, p2) / step));
                for (int k = 1; k <= steps; k++)
                {
                    float t = (float)k / steps;
                    Vector3 straight = Vector3.Lerp(p1, p2, t);
                    Vector3 curved = CatmullRom(p0, p1, p2, p3, t);
                    pts.Add(Vector3.Lerp(straight, curved, blend));
                }
            }

            // ★ 滑动平均：倒角只削掉硬拐，格与格之间的锯齿还在（±30 度的小抖动）。
            //   对采样点做 2 米窗的均值，锯齿被抹平，几何仍贴着轨道。
            int halfWin = smoothHalf >= 0 ? smoothHalf : Mathf.Max(1, Mathf.RoundToInt(2f / step));
            pts = Smooth(pts, halfWin);

            // ★ 纵断面单独平滑：格心高度是逐格离散的，六边形邻接一格高差能到 0.3~0.4 米，
            //   0.5 米一个采样点就是 40%~80% 的局部坡度（2026-11-08 曲线体检实测）。
            //   横向 2 米窗抹不掉这个，必须对 Y 单独用更长的窗（默认 6 米）。
            //   代价：线路会切掉一点山包顶 / 稍微进土，铺轨方用路基与桥隧补 —— 但列车和轨道
            //   吃的是同一条曲线，所以两边永远一致。
            pts = SmoothHeight(pts, Mathf.Max(0, Mathf.RoundToInt(verticalSmooth / step)));

            points = pts.ToArray();
            cumulative = new float[points.Length];
            for (int i = 1; i < points.Length; i++)
                cumulative[i] = cumulative[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        /// <summary>每个拐点前后各退 radius 米插两点，把硬拐摊成弧。radius ≤ 0 时原样返回。</summary>
        static List<Vector3> Chamfer(List<Vector3> src, float radius)
        {
            if (radius <= 0.0001f || src.Count < 3) return src;

            var outPts = new List<Vector3>(src.Count * 2) { src[0] };
            for (int i = 1; i < src.Count - 1; i++)
            {
                Vector3 prev = src[i - 1], cur = src[i], next = src[i + 1];
                Vector3 toPrev = cur - prev, toNext = next - cur;
                float la = toPrev.magnitude, lb = toNext.magnitude;
                if (la < 1e-4f || lb < 1e-4f) continue;

                float ra = Mathf.Min(radius, la * 0.45f);
                float rb = Mathf.Min(radius, lb * 0.45f);
                outPts.Add(cur - toPrev / la * ra);
                outPts.Add(cur + toNext / lb * rb);
            }
            outPts.Add(src[src.Count - 1]);
            return outPts;
        }

        /// <summary>对采样点做 half 个点的滑动平均（首尾固定）。</summary>
        static List<Vector3> Smooth(List<Vector3> src, int half)
        {
            if (half < 1 || src.Count < 2 * half + 3) return src;

            var outPts = new List<Vector3>(src.Count) { src[0] };
            for (int i = 1; i < src.Count - 1; i++)
            {
                int lo = Mathf.Max(0, i - half);
                int hi = Mathf.Min(src.Count - 1, i + half);
                Vector3 sum = Vector3.zero;
                for (int k = lo; k <= hi; k++) sum += src[k];
                outPts.Add(sum / (hi - lo + 1));
            }
            outPts.Add(src[src.Count - 1]);
            return outPts;
        }

        /// <summary>只对 Y 做滑动平均（首尾固定），XZ 一个点都不动。</summary>
        static List<Vector3> SmoothHeight(List<Vector3> src, int half)
        {
            if (half < 1 || src.Count < 2 * half + 3) return src;

            var outPts = new List<Vector3>(src.Count) { src[0] };
            for (int i = 1; i < src.Count - 1; i++)
            {
                int lo = Mathf.Max(0, i - half);
                int hi = Mathf.Min(src.Count - 1, i + half);
                float sum = 0f;
                for (int k = lo; k <= hi; k++) sum += src[k].y;
                Vector3 v = src[i];
                v.y = sum / (hi - lo + 1);
                outPts.Add(v);
            }
            outPts.Add(src[src.Count - 1]);
            return outPts;
        }

        /// <summary>
        /// 把 s 夹进 [0, Length] —— **不绕圈**时用它。
        /// 车厢是用 head - i*spacing 取样的，车头靠近起点时后面的车 s 会变负；
        /// 再走一次 Wrap 就会把它们瞬移到线路另一头（看起来像车厢掉到地图外）。
        /// </summary>
        public float Clamp(float s)
        {
            float len = Length;
            if (len <= 0.0001f) return 0f;
            return s < 0f ? 0f : (s > len ? len : s);
        }

        /// <summary>Catmull-Rom：穿过 p1、p2，p0/p3 只提供切线方向。</summary>
        /// <remarks>故意不走 RailPath —— 那个类还牵着旧的 HexTile 系统，这里只要这一段数学。</remarks>
        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            Vector3 v = p1 * 2f
                        + (p2 - p0) * t
                        + (p0 * 2f - p1 * 5f + p2 * 4f - p3) * t2
                        + (p1 * 3f - p0 - p2 * 3f + p3) * t3;
            return v * 0.5f;
        }

        /// <summary>
        /// 把一个世界坐标投影到曲线上，返回最近的弧长 s。
        /// 站台标记只要摆个大概位置，运行时换算成 s 才能算出「离站还有多少米」。
        /// </summary>
        public float Project(Vector3 world)
        {
            if (!IsUsable) return 0f;

            int best = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                float d = (points[i] - world).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = i; }
            }

            // 最近采样点两侧各取一格再细分，避免站台标记正好卡在两个采样点中间
            int iLo = best - 1;
            if (iLo < 0) iLo = 0;
            int iHi = best + 1;
            if (iHi > cumulative.Length - 1) iHi = cumulative.Length - 1;

            float lo = cumulative[iLo];
            float hi = cumulative[iHi];
            float bestS = cumulative[best];
            const int refine = 16;
            for (int k = 0; k <= refine; k++)
            {
                float s = Mathf.Lerp(lo, hi, (float)k / refine);
                float d = (PositionAt(s) - world).sqrMagnitude;
                if (d < bestDist) { bestDist = d; bestS = s; }
            }
            return bestS;
        }

        /// <summary>按弧长取位置。s 会被**夹到 [0, Length]**（不折回），可传负数（= 车头后面的车厢）。</summary>
        public Vector3 PositionAt(float s)
        {
            Sample(s, out Vector3 p, out _);
            return p;
        }

        /// <summary>按弧长取「位置 + 单位前进方向」。</summary>
        public void Sample(float s, out Vector3 position, out Vector3 forward)
        {
            if (points.Length == 0)
            {
                position = Vector3.zero;
                forward = Vector3.forward;
                return;
            }
            if (points.Length == 1)
            {
                position = points[0];
                forward = Vector3.forward;
                return;
            }

            // ★ 只夹不折：`Wrap` 那套（把 s % Length 折回起点）已整段删除。
            //   原因是 `Length % Length == 0` —— 终点会被折成起点，车头开到尽头就"消失"到地图另一头。
            //   现在超出 [0, Length] 的取样一律贴在端点，物理上也对（那段车还在线上）。
            float target = Clamp(s);

            // 弧长表单调递增 ⇒ 二分找区间。每帧每节车厢各查一次，线性扫在 1000+ 采样点上偏贵。
            int lo = 0, hi = cumulative.Length - 1;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (cumulative[mid] <= target) lo = mid; else hi = mid;
            }

            float segLen = cumulative[hi] - cumulative[lo];
            float t = segLen > 1e-6f ? (target - cumulative[lo]) / segLen : 0f;
            position = Vector3.Lerp(points[lo], points[hi], t);
            forward = (points[hi] - points[lo]).sqrMagnitude < 1e-8f
                ? Vector3.forward
                : (points[hi] - points[lo]).normalized;
        }
    }
}
