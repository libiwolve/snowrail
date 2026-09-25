// =============================================================================
//  GroundProfile.cs —— ★【开始界面】窗外雪原的「地面高度」（纯逻辑，不依赖 Unity）
//  归属：Scripts/Intro/
//
//  用户 2026-09-23 的原话（两次）：
//    「4.也许我们可以给 plane 做点起伏，大平原让树都在一个平面上显得很假」
//    「啊不对忘记给你说了，我们的**Y轴才是上端**，所以**不应该沿着 x 轴**」
//  ⇒ 他要的是**地形沿 Z（列车前进方向）起伏**，而不是沿 X（垂直铁路方向）。
//
//  ---------------------------------------------------------------------------
//  ★★ 为什么必须把"高度"变成一个**独立的、共同的**函数：
//
//    地形网格是**静止**的，而树是**沿 Z 滚动**的。高度一旦依赖 Z，
//    树滚走之后就会浮空 / 陷进地里 —— 因为写死在它身上的那个 Y 跟不上地形。
//
//    ⇒ 解法：**高度只有一个真相源（本文件的 `Height(x, z)`）**，然后三处共用：
//       ① `ForestScatterer` 生成地形网格的顶点高度；
//       ② `ForestScatterer` 撒树时的初始 Y；
//       ③ **`SceneryScroller` 每帧把每棵树按它当前的世界坐标重新贴一次地**。
//       三条路走同一个函数 ⇒ 永远咬合，不需要 Raycast、不需要物理。
//
//  ★ 波形：三个**不成整数比**的正弦叠加（沿 Z 的波长约 140m / 330m / 78m）
//    ⇒ 有大缓坡也有小起伏，且看不出周期。
//    X 上只给一点点分量（波长 200~900m）—— 这点分量**不是为了起伏，是为了让波前"斜着走"**：
//    如果高度完全与 X 无关，从行驶中的车窗望出去会看到一条条**垂直于运动方向的横杠**，
//    那种"不动的横纹"反而比平地更假。斜一点，读起来才像真正的地形。
// =============================================================================
using System;

namespace Snowrail.Intro
{
    /// <summary>窗外雪原的地面高度（纯逻辑，可独立编译 + 跑断言）。</summary>
    public static class GroundProfile
    {
        /// <summary>起伏幅度（米）。峰值 ⇒ 最高与最低差约 2 倍。</summary>
        public const float Amplitude = 2.2f;

        /// <summary>
        /// 地面高度（米）。坐标系与 `CabinLayout` 一致：**地面是 XZ 平面、Y 是上端**。
        ///
        /// ★ **X 和 Z 两维都参与**（频率相当、方向各不相同）—— 只要有一个轴完全不参与，
        ///   地形就会退化成"一条条平行的棱"，从运动中的车窗看像被拖拽的条纹。
        ///
        /// ★★ **波长必须和"观看距离"同量级**（这条是 2026-09-23 用户报"结果还是一个平面"之后改的）：
        ///   第一版我把波长写成 80~270m，而观看距离只有 11~26m、地面也只有 68×92m
        ///   ⇒ 视野里连**一个坡**都没走完 ⇒ 局部几乎就是平的，**看着当然还是平面**。
        ///   现在波长 **18 ~ 100m**（和距离同量级）⇒ 视野里能看到 2~5 个起伏。
        /// </summary>
        public static float Height(float x, float z)
        {
            double h = Math.Sin(x * 0.180 + z * 0.150) * 0.50
                     + Math.Sin(x * 0.075 - z * 0.230 + 1.7) * 0.30
                     + Math.Sin(x * 0.340 + z * 0.062 + 3.1) * 0.16;
            return (float)h * Amplitude;
        }

        // ---------------------------------------------------------------------
        //  自检
        // ---------------------------------------------------------------------

        /// <summary>一条自检问题（与其它模块共用同一形状）。</summary>
        public struct Issue
        {
            public string Severity;
            public string Message;
            public Issue(string sev, string msg) { Severity = sev; Message = msg; }
            public override string ToString() => $"[{Severity}] {Message}";
        }

        /// <summary>
        /// 自检。检查：
        ///  ① 值域：永远在 ±Amplitude 以内（别把地面顶到天上或挖穿）
        ///  ② 真正的起伏：最大值与最小值之差不小于 Amplitude（否则等于平地）
        ///  ③ 沿 Z 确实在变（**这条是用户那次纠正的护栏** —— 别又做成"只沿 X 起伏"）
        ///  ④ 连续：相邻采样点的落差不超过一个合理上限（否则滚动时会一跳一跳）
        ///  ⑤ 极端输入不产生 NaN / Inf
        /// </summary>
        public static System.Collections.Generic.List<Issue> Validate()
        {
            var issues = new System.Collections.Generic.List<Issue>();

            float amp = Amplitude;
            if (amp <= 0.01f)
                issues.Add(new Issue("ERROR", $"起伏幅度只有 {amp} —— 等于平地"));

            float min = float.MaxValue, max = float.MinValue;
            for (float z = -60f; z <= 120f; z += 0.5f)
            {
                float h = Height(0f, z);
                if (float.IsNaN(h) || float.IsInfinity(h))
                {
                    issues.Add(new Issue("ERROR", $"z={z} 处高度是 NaN/Inf"));
                    continue;
                }
                if (h < -amp - 0.001f || h > amp + 0.001f)
                    issues.Add(new Issue("ERROR", $"z={z} 处高度 {h:0.###} 超出 ±{amp}"));
                if (h < min) min = h;
                if (h > max) max = h;
            }

            if (max - min < amp)
                issues.Add(new Issue("ERROR",
                    $"整个区间的起伏只有 {max - min:0.##}m（幅度是 {amp}）—— 看不出地形"));

            // ③ ★ **X 和 Z 两维都必须真的参与**（用户 2026-09-23 第二次澄清：
            //    「我们的地面是 XZ 平面，向上是 Y，我指的是你让 plane 高低起伏，
            //      然后树木沿着这个 plane 分布」）。
            //    ⇒ 哪个轴不参与，那个轴就会变成"一条条平行的棱"。
            float zMin = float.MaxValue, zMax = float.MinValue;
            for (float z = -30f; z <= 60f; z += 1f)
            {
                float h = Height(0f, z);
                if (h < zMin) zMin = h;
                if (h > zMax) zMax = h;
            }
            if (zMax - zMin < 0.5f)
                issues.Add(new Issue("ERROR", $"沿 Z 的起伏只有 {zMax - zMin:0.###}m —— 太平"));

            float xMin = float.MaxValue, xMax = float.MinValue;
            for (float x = -30f; x <= 30f; x += 1f)
            {
                float h = Height(x, 0f);
                if (h < xMin) xMin = h;
                if (h > xMax) xMax = h;
            }
            if (xMax - xMin < 0.5f)
                issues.Add(new Issue("ERROR",
                    $"沿 X 几乎没起伏（{xMax - xMin:0.###}m）—— 会做成一条条平行的棱，不像地形"));

            // ④ 连续性（0.5m 一步的落差 ≤ 0.35m，约 35° 坡）
            float prev = float.NaN;
            for (float z = -60f; z <= 120f; z += 0.5f)
            {
                float h = Height(0f, z);
                if (!float.IsNaN(prev) && Math.Abs(h - prev) > 0.35f)
                    issues.Add(new Issue("ERROR", $"z={z} 处高度跳变 {Math.Abs(h - prev):0.###}m —— 坡太陡或曲线断开"));
                prev = h;
            }

            // ⑤ 极端输入
            foreach (float bad in new[] { -1e6f, 1e6f })
            {
                float h = Height(bad, bad);
                if (float.IsNaN(h) || float.IsInfinity(h))
                    issues.Add(new Issue("ERROR", $"极端输入 {bad} 产生了 NaN/Inf"));
            }

            return issues;
        }

        /// <summary>打一张「沿 Z 走 → 地面多高」的表（文档/日志用）。</summary>
        public static string DescribeTable(float x = -17f)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"地面高度（x = {x:0.#}，沿 Z 走）：");
            sb.AppendLine("   z(m)    高度(m)");
            sb.AppendLine("  ------  --------");
            for (float z = -30f; z <= 60f; z += 10f)
                sb.AppendLine($"  {z,6:0.#}  {Height(x, z),8:0.###}");
            return sb.ToString();
        }
    }
}
