// =====================================================================
//  SceneryMath —— 开场风景的**纯逻辑**（不依赖 UnityEngine，可被工具脚本单独编译+断言）
//  2026-10-10：由 SceneryScrollMath.cs / GroundProfile.cs / SceneryLightingBlend.cs
//  三个文件合并（它们本来是同一件事的三块，一个改另一个也得跟着改）。
//  引用它们的只有 SceneryScroller（贴地/回绕）和 IntroLightingDriver（光混合），
//  类名保持原样 ⇒ 调用点一行都不用改。
// =====================================================================
using System;
using System.Collections.Generic;
using System.Text;
using Snowrail.Utils;

namespace Snowrail.Intro
{
    // ---------------------------------------------------------------------
    //  1. 滚动带的回绕数学（带内取模 / 位移 / 相位哈希）
    // ---------------------------------------------------------------------
// =============================================================================
//  SceneryScrollMath.cs —— ★【开始界面】窗外风景滚动的回绕数学（纯逻辑）
//  归属：Scripts/Intro/（开机界面专属；不依赖 UnityEngine，可独立编译 + 跑断言）
//
//  对应需求（Tasks.md）：「开场列车长室：暖色调、煤油灯、锅炉火焰、**窗外移动的雪景**」
//                    「从列车长室（……窗外风景后退……）」
//
//  ---------------------------------------------------------------------------
//  为什么单独抽一个纯逻辑文件：滚动最容易出的 bug 不是「不会动」，而是**绕回那一帧**。
//
//    ✗ 常见写法：`if (a > bandEnd) a -= span;`
//      速度一快、或者某一帧卡了一下（dt 变大），就会**一次跨过好几条带**，
//      物体直接飞到带外，再也不回来。而且只在「卡了一下」的时候复现，极难查。
//
//    ✓ 正确写法：取模（`%`）。一次跨多少圈都能精确落回带内。
//
//  这类问题看不见、也没法「打开 Unity 看一眼」发现，所以放在这里用断言钉死。
//  ---------------------------------------------------------------------------
//
//  ★ 只关心**沿行进方向**的那一个坐标（下称 along）。
//    垂直于方向的偏移（风景离车厢多远、多高）全程不动 —— 所以每块风景
//    只需要记住一个 along 初始值，就能算出它在任意时刻该在哪。
//
//  坐标口径（与 CabinLayout / IntroLightingProfile 一致）：
//    X = 车厢宽度，Y = 高度，Z = 车厢长度；**车头在 −Z**。
//    列车朝 −Z 开 ⇒ 窗外风景相对车厢往 **+Z** 退。
// =============================================================================

    /// <summary>
    /// 循环带：风景在 [Start, End) 这段「沿行进方向的坐标」里循环。
    /// 一块风景走到 End 就瞬移回 Start（视觉上等于「远处又来了一片新风景」）。
    /// </summary>
    public struct ScrollBand
    {
        /// <summary>起点（沿方向的坐标）。风景在这里出现 —— 也就是最远处。</summary>
        public float Start;

        /// <summary>终点。风景走到这里就绕回 Start。</summary>
        public float End;

        public ScrollBand(float start, float end) { Start = start; End = end; }

        /// <summary>带长（米）。</summary>
        public float Span => End - Start;

        /// <summary>带子是否有效（长度必须为正）。</summary>
        public bool IsValid => Span > SceneryScrollMath.MinSpan;

        public override string ToString() => $"[{Start:0.##}, {End:0.##})  长 {Span:0.##}m";
    }

    /// <summary>
    /// ★ 窗外风景滚动的全部数学。没有任何 Unity 依赖 ⇒ 可以被 dotnet 独立编译并**真的跑断言**。
    /// </summary>
    public static class SceneryScrollMath
    {
        /// <summary>带子最短长度（米）。比这还窄就没法摆了，直接判定为无效配置。</summary>
        public const float MinSpan = 1e-4f;

        // ---------------------------------------------------------------------
        //  核心三件套
        // ---------------------------------------------------------------------

        /// <summary>
        /// 把任意 along 收进 [start, end)。
        /// ★ 用取模 —— 传进来的值哪怕比带子长一百倍，也只绕一圈，不会跑到带外。
        /// </summary>
        public static float Wrap(float along, float start, float end)
        {
            float span = end - start;
            if (span <= MinSpan) return start;

            if (float.IsNaN(along) || float.IsInfinity(along)) return start;

            float t = (along - start) % span;
            if (t < 0f) t += span;      // C# 的 % 对负数返回负值，必须补一次

            float r = start + t;
            // 浮点误差兜底：极偶尔会算出正好等于 end 的值，收回去
            if (r >= end) r = start;
            return r;
        }

        /// <summary>
        /// 推进 delta 米后，「已行进距离」travel 的新值。
        /// ★ travel 始终被压在 [0, span) —— 跑一整天也不会因为数值变大而丢精度。
        /// </summary>
        public static float Accumulate(float travel, float delta, float start, float end)
        {
            float span = end - start;
            if (span <= MinSpan) return 0f;
            return Wrap(travel + delta, 0f, span);
        }

        /// <summary>某块风景（初始 along = initialAlong）在走了 travel 米之后，它的 along 在哪。</summary>
        public static float AlongAt(float initialAlong, float travel, float start, float end)
            => Wrap(initialAlong + travel, start, end);

        /// <summary>
        /// 这块风景「相对自己的初始位置」该被平移多少米。
        /// 负数 = 它刚绕过一圈（这就是那一帧的瞬移，不是倒着走）。
        /// </summary>
        public static float Displacement(float initialAlong, float alongNow)
            => alongNow - initialAlong;

        /// <summary>这一帧是不是发生了绕回（along 变小了 ⇒ 刚绕过一圈）。</summary>
        public static bool DidWrap(float prevAlong, float alongNow) => alongNow < prevAlong;

        // ---------------------------------------------------------------------
        //  绕回时用的确定性随机
        //    用「块序号 + 绕回次数」当种子，而不是 Unity 的 Random ——
        //    这样同一份配置每次跑出来的排布完全一样，方便复现问题、也方便截图对稿。
        // ---------------------------------------------------------------------

        /// <summary>确定性伪随机，返回 [0,1)。</summary>
        public static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        /// <summary>确定性伪随机，返回 [−1,1)。</summary>
        public static float HashSigned(int a, int b) => Hash01(a, b) * 2f - 1f;

        // ---------------------------------------------------------------------
        //  自检
        // ---------------------------------------------------------------------


        /// <summary>
        /// ★ 回绕数学自检。检查：
        ///  ① 带子无效（长度 ≤ 0）时不能崩，也不能返回 NaN
        ///  ② 任何输入绕完都**必须落在带内**（含跨多圈、负数、极大值）
        ///  ③ 周期性：多绕整圈和少绕整圈结果完全一样
        ///  ④ travel 始终有界（长期运行不丢精度）
        ///  ⑤ 不推进就不位移（travel=0 ⇒ displacement=0，前提是初始 along 已在带内）
        ///  ⑥ 正常推进时位移**单调增**，不会莫名倒退
        ///  ⑦ 极端输入不产生 NaN / Inf
        ///  ⑧ 绕回判定只在位移变负时触发
        ///  ⑨ Hash01 落在 [0,1) 且同种子同结果（可复现）
        /// </summary>
#if UNITY_EDITOR
        public static List<Issue> Validate()
        {
            var issues = new List<Issue>();

            float start = -20f;
            float end = 8f;
            float span = end - start;

            // --- ① 无效带子 ---
            foreach (var bad in new[] { new ScrollBand(5f, 5f), new ScrollBand(5f, 4f) })
            {
                if (bad.IsValid)
                    issues.Add(new Issue("ERROR", $"长度 ≤ 0 的带子被判定成有效：{bad}"));

                float w = Wrap(3f, bad.Start, bad.End);
                float acc = Accumulate(1f, 1f, bad.Start, bad.End);
                if (float.IsNaN(w) || float.IsInfinity(w) || float.IsNaN(acc) || float.IsInfinity(acc))
                    issues.Add(new Issue("ERROR", $"无效带子产生了 NaN/Inf：Wrap={w} Accumulate={acc}"));
            }

            // --- ②③④⑦ 各种离谱输入都要落回带内 ---
            float[] travels =
            {
                0f, 0.001f, 1f, span * 0.5f, span - 1e-3f, span,
                span * 3.7f, span * 1000f, -0.5f, -span, -span * 7.3f,
                1e6f, -1e6f
            };

            foreach (float travel in travels)
            {
                float acc = Accumulate(0f, travel, start, end);
                if (float.IsNaN(acc) || float.IsInfinity(acc))
                {
                    issues.Add(new Issue("ERROR", $"travel={travel} 让 Accumulate 产生了 NaN/Inf"));
                    continue;
                }
                if (acc < 0f || acc >= span)
                    issues.Add(new Issue("ERROR", $"travel={travel} 之后 travel 跑出 [0,{span})：{acc}"));

                for (float init = start - 5f; init <= end + 5f; init += 1.3f)
                {
                    float along = AlongAt(init, acc, start, end);
                    if (float.IsNaN(along) || float.IsInfinity(along))
                    {
                        issues.Add(new Issue("ERROR", $"初始 {init} / travel={travel} 算出了 NaN/Inf"));
                        continue;
                    }
                    if (along < start || along >= end)
                        issues.Add(new Issue("ERROR",
                            $"初始 {init} / travel={travel} 绕完落在带外：{along:0.###}（带 {start}~{end}）"));
                }
            }

            // ③ 周期性：绕整圈等于没绕
            float baseTravel = 3.3f;
            for (float init = -25f; init <= 12f; init += 1.7f)
            {
                float a1 = AlongAt(init, baseTravel, start, end);
                float a2 = AlongAt(init, baseTravel + span, start, end);
                float a3 = AlongAt(init, baseTravel - span * 4f, start, end);
                if (Math.Abs(a1 - a2) > 1e-3f)
                    issues.Add(new Issue("ERROR", $"绕整圈改变了结果：{a1:0.####} vs {a2:0.####}（初始 {init}）"));
                if (Math.Abs(a1 - a3) > 1e-3f)
                    issues.Add(new Issue("ERROR", $"往回绕 4 圈改变了结果：{a1:0.####} vs {a3:0.####}（初始 {init}）"));
            }

            // ⑤ 不推进就不位移（初始 along 已落在带内时）
            for (float init = start; init < end; init += 1.1f)
            {
                float along = AlongAt(init, 0f, start, end);
                if (Math.Abs(Displacement(init, along)) > 1e-3f)
                    issues.Add(new Issue("ERROR", $"travel=0 却产生了位移：初始 {init} → {along:0.####}"));
            }

            // ⑥ 正常推进：位移单调增，只允许在绕回那一帧跳一次
            var band = new ScrollBand(start, end);
            float initAlong = start + 2f;
            float prevDisp = float.NaN;
            int wraps = 0;
            float walk = 0f;

            for (float t = 0f; t <= span * 2.5f; t += 0.05f)
            {
                walk = Accumulate(walk, 0.05f, band.Start, band.End);
                float along = AlongAt(initAlong, walk, band.Start, band.End);
                float disp = Displacement(initAlong, along);

                if (!float.IsNaN(prevDisp) && disp < prevDisp)
                {
                    wraps++;
                    // 绕回只允许「跳回起点」这一种：跳变幅度应该接近整条带长
                    float back = prevDisp - disp;
                    if (back < band.Span * 0.5f)
                        issues.Add(new Issue("ERROR",
                            $"在 travel={walk:0.###} 处发生了一次「半截倒退」（退了 {back:0.###}m）—— 不是正经绕回"));
                }

                if (float.IsNaN(disp) || float.IsInfinity(disp))
                    issues.Add(new Issue("ERROR", $"travel={walk:0.###} 处位移是 NaN/Inf"));

                prevDisp = disp;
            }

            if (wraps < 2)
                issues.Add(new Issue("ERROR", $"跑了 2.5 圈只绕回 {wraps} 次 —— 绕回逻辑没生效"));

            // ⑧ 绕回判定
            if (DidWrap(5f, 6f))
                issues.Add(new Issue("ERROR", "along 变大时被误判成绕回"));
            if (!DidWrap(7.9f, 0.1f))
                issues.Add(new Issue("ERROR", "along 从带尾跳到带头时没有判定成绕回"));

            // ⑨ Hash01 可复现 + 值域
            for (int a = 0; a < 7; a++)
            {
                for (int b = 0; b < 5; b++)
                {
                    float v1 = Hash01(a, b);
                    float v2 = Hash01(a, b);
                    if (Math.Abs(v1 - v2) > 0f)
                        issues.Add(new Issue("ERROR", $"Hash01({a},{b}) 两次结果不同 —— 不可复现"));
                    if (v1 < 0f || v1 >= 1f)
                        issues.Add(new Issue("ERROR", $"Hash01({a},{b})={v1} 不在 [0,1)"));
                    float s = HashSigned(a, b);
                    if (s < -1f || s >= 1f)
                        issues.Add(new Issue("ERROR", $"HashSigned({a},{b})={s} 不在 [-1,1)"));
                }
            }

            return issues;
        }

#endif
        /// <summary>打一张「走了多远 → 这块风景在哪」的表（文档/日志用）。</summary>
        public static string DescribeTable(float bandStart = -20f, float bandEnd = 8f,
                                           float speed = 6f, float initialAlong = -12f)
        {
            var band = new ScrollBand(bandStart, bandEnd);
            var sb = new StringBuilder();
            sb.AppendLine($"循环带 {band}    速度 {speed:0.##} m/s    这块风景初始 along = {initialAlong:0.##}");
            sb.AppendLine("累计行进(m)  时刻(s)  这块在哪(along)  相对初始位移(m)  备注");
            sb.AppendLine("----------  --------  --------------  --------------  ------------------");

            float total = 0f;
            float prevAlong = float.NaN;
            float stepSeconds = 2f;

            for (float t = 0f; t <= band.Span * 1.5f && t <= 60f; t += stepSeconds)
            {
                float travel = Wrap(total, 0f, band.Span);
                float along = AlongAt(initialAlong, travel, band.Start, band.End);

                string note = "";
                if (!float.IsNaN(prevAlong) && DidWrap(prevAlong, along))
                    note = "← 刚绕回起点（瞬移）";

                sb.AppendLine($"{total,10:0.##}  {t,8:0.##}  {along,14:0.###}  {Displacement(initialAlong, along),14:0.###}  {note}");

                prevAlong = along;
                total += speed * stepSeconds;
            }
            return sb.ToString();
        }
    }

    // ---------------------------------------------------------------------
    //  2. 地面起伏高度场（给风景贴地、压平半径）
    // ---------------------------------------------------------------------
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


        /// <summary>
        /// 自检。检查：
        ///  ① 值域：永远在 ±Amplitude 以内（别把地面顶到天上或挖穿）
        ///  ② 真正的起伏：最大值与最小值之差不小于 Amplitude（否则等于平地）
        ///  ③ 沿 Z 确实在变（**这条是用户那次纠正的护栏** —— 别又做成"只沿 X 起伏"）
        ///  ④ 连续：相邻采样点的落差不超过一个合理上限（否则滚动时会一跳一跳）
        ///  ⑤ 极端输入不产生 NaN / Inf
        /// </summary>
#if UNITY_EDITOR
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

#endif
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

    // ---------------------------------------------------------------------
    //  3. 室外光 / 灯 / 环境光的权重混合（按相机远近）
    // ---------------------------------------------------------------------
// =============================================================================
//  SceneryLightingBlend.cs —— ★【开始界面】的"室外光 ↔ 室内光"权重混合（纯逻辑）
//  归属：Core/Intro/（开机界面专属；不依赖 UnityEngine，可独立编译 + 跑断言）
//
//  解决用户提出的那个问题（原话）：
//    「当我们摄像头真正的移动过去的时候，我们的光线理论上只受到我们桌子左上角的灯光的影响……
//      或者尽量说把窗外光线权重降低、把煤油灯的光线模拟白天黑夜权重升高」
//    以及后来的补充：
//      「正式进入游戏的时候我们还是会考虑室外光，只不过是权重比较小，
//        给人一种**即在车厢里，但又感觉在沙盘上的错觉**」
//
//  ⇒ 结论：**室外光不归零，只降权**。权重不是一个手填的数字，而是**由相机位置推出的**，
//     这样运镜本身就是过渡，不会出现"两张表各调各的、越走越漂"的问题。
//
//  坐标/距离口径：距离 = 相机到沙盘台面中心的距离（米）。
//    相机在车厢里（远）  → outdoor 权重高（阳光主导）
//    相机贴近沙盘（近）  → outdoor 权重降低、lamp 权重升高（煤油灯主导，但室外光留一点底）
// =============================================================================

    /// <summary>某一时刻、某个相机距离下，三类光的权重（全部 0~1）。</summary>
    public struct SceneryLightingWeights
    {
        /// <summary>室外阳光权重。</summary>
        public float Outdoor;
        /// <summary>室内煤油灯权重。</summary>
        public float Lamp;
        /// <summary>环境补光权重。</summary>
        public float Ambient;

        /// <summary>给日志/面板看的一行摘要。</summary>
        public string OneLine() => $"室外 {Outdoor:0.00} / 煤油灯 {Lamp:0.00} / 环境 {Ambient:0.00}";
    }

    /// <summary>运行时想要覆盖"每帧重算权重"时的输入（给相机驱动/编辑器预览用）。</summary>
    public struct SceneryViewInput
    {
        /// <summary>相机到沙盘台面中心的距离（米）。</summary>
        public float DistanceToTable;
        /// <summary>
        /// 额外倍率（默认 1）。临时演出用：
        /// 例如"进山洞"时把室外光临时压到 0.2（0.2 倍），出洞再回 1。
        /// </summary>
        public float OutdoorMultiplier;
    }

    /// <summary>
    /// ★ 权重曲线：把"相机离沙盘多远"翻译成"此刻室外光该占多少"。
    /// 参数都做成常量，方便在编辑器面板上按需改（改完记得跑自检）。
    /// </summary>
    public static class SceneryLightingBlend
    {
        // ---------------------------------------------------------------------
        //  ★ 可调参数（相机距离，米）
        // ---------------------------------------------------------------------

        /// <summary>距离 ≤ 这个值时，室外光取**最大值**（镜头还远在车厢里）。</summary>
        public const float OutdoorNearDistance = 1.7f;

        /// <summary>距离 ≥ 这个值时，室外光降到**最小值**（镜头已贴在沙盘上）。</summary>
        public const float OutdoorFarDistance = 4.0f;

        /// <summary>
        /// ★ 室外光的**最小权重**——这是"既在车厢里、又像在沙盘上"的关键：
        /// 即使镜头贴到沙盘，室外光也不归零，只是退成底噪。
        /// </summary>
        public const float OutdoorMinWeight = 0.18f;

        /// <summary>室外光的最大权重（镜头远时）。</summary>
        public const float OutdoorMaxWeight = 1.0f;

        /// <summary>相机远时煤油灯的权重（室内气氛光，压得很低）。</summary>
        public const float LampWeightWhenFar = 0.25f;

        /// <summary>相机贴近沙盘时煤油灯的权重（主光）。</summary>
        public const float LampWeightWhenNear = 1.0f;

        /// <summary>环境补光在远近两端的权重（它只负责"看得清形状"，不参与氛围叙事）。</summary>
        public const float AmbientWeightWhenFar = 0.9f;
        public const float AmbientWeightWhenNear = 0.75f;

        // ---------------------------------------------------------------------

        /// <summary>按相机距离算权重。</summary>
        public static SceneryLightingWeights Evaluate(float distanceToTable)
        {
            return Evaluate(new SceneryViewInput { DistanceToTable = distanceToTable, OutdoorMultiplier = 1f });
        }

        /// <summary>按相机距离 + 额外倍率算权重。</summary>
        public static SceneryLightingWeights Evaluate(SceneryViewInput input)
        {
            // t = 0 → 镜头远（车厢里）；t = 1 → 镜头近（贴沙盘）
            float t = InverseLerp(OutdoorNearDistance, OutdoorFarDistance, input.DistanceToTable);

            float mul = input.OutdoorMultiplier <= 0f ? 0f : input.OutdoorMultiplier;

            var w = new SceneryLightingWeights();
            w.Outdoor = Clamp01(Lerp(OutdoorMaxWeight, OutdoorMinWeight, t) * mul);
            w.Lamp = Clamp01(Lerp(LampWeightWhenFar, LampWeightWhenNear, t));
            w.Ambient = Clamp01(Lerp(AmbientWeightWhenFar, AmbientWeightWhenNear, t));
            return w;
        }

        /// <summary>把任意数值映射到 [0,1]（相当于 Mathf.InverseLerp，纯逻辑侧自己实现）。</summary>
        public static float InverseLerp(float a, float b, float v)
        {
            if (Math.Abs(b - a) < 1e-6f) return v < a ? 0f : 1f;
            return Clamp01((v - a) / (b - a));
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        // ---------------------------------------------------------------------
        //  自检
        // ---------------------------------------------------------------------


        /// <summary>
        /// ★ 权重曲线自检。检查：
        ///  ① 镜头远时：室外光明显大于煤油灯（阳光主导）
        ///  ② 镜头贴近时：煤油灯明显大于室外光（灯主导），但**室外光必须留一点底**（不归零）
        ///  ③ 全程单调、连续、无跳变
        ///  ④ 各类权重始终在 0~1
        ///  ⑤ 环境补光全程有下限（灰盒可读性）
        ///  ⑥ OutdoorMultiplier = 0 时室外光确实为 0（"进山洞"演出要用）
        /// </summary>
#if UNITY_EDITOR
        public static System.Collections.Generic.List<Issue> Validate()
        {
            var issues = new System.Collections.Generic.List<Issue>();

            // 先取到局部变量再判断：直接写常量会让编译器做常量折叠，
            // 把下面的分支当成恒真/恒假并报 CS0162（实测踩过）。
            float outdoorMin = OutdoorMinWeight;
            float outdoorMax = OutdoorMaxWeight;
            float nearDist = OutdoorNearDistance;
            float farDist = OutdoorFarDistance;
            float ambientFloor = 0.5f;
            float jumpLimit = 0.15f;
            float dominance = 0.3f;
            float zeroish = 0.05f;

            if (!(nearDist < farDist))
                issues.Add(new Issue("ERROR", $"近端距离必须小于远端：{nearDist} vs {farDist}"));
            if (outdoorMin <= zeroish)
                issues.Add(new Issue("ERROR",
                    $"室外光最小权重只有 {outdoorMin} —— 用户要的是「既在车厢里又像在沙盘上」，不能归零"));
            if (outdoorMin >= outdoorMax)
                issues.Add(new Issue("ERROR", "室外光最小权重不小于最大权重，曲线方向反了"));

            var far = Evaluate(nearDist - 0.5f);
            var near = Evaluate(farDist + 0.5f);

            if (!(far.Outdoor > far.Lamp + dominance))
                issues.Add(new Issue("ERROR",
                    $"镜头远（车厢里）时室外光没有明显大于煤油灯：室外 {far.Outdoor:0.##} vs 灯 {far.Lamp:0.##}"));
            if (!(near.Lamp > near.Outdoor + dominance))
                issues.Add(new Issue("ERROR",
                    $"镜头贴近沙盘时煤油灯没有明显大于室外光：灯 {near.Lamp:0.##} vs 室外 {near.Outdoor:0.##}"));
            if (near.Outdoor <= zeroish)
                issues.Add(new Issue("ERROR", $"镜头贴近时室外光几乎归零（{near.Outdoor:0.##}）—— 会失去「还在车厢里」的感觉"));

            float prevOutdoor = float.NaN, prevLamp = float.NaN;

            for (float d = 0f; d <= 8f; d += 0.1f)
            {
                var w = Evaluate(d);

                if (w.Outdoor < 0f || w.Outdoor > 1f || w.Lamp < 0f || w.Lamp > 1f || w.Ambient < 0f || w.Ambient > 1f)
                    issues.Add(new Issue("ERROR", $"距离 {d:0.#} 处有权重越界：{w.OneLine()}"));

                if (!float.IsNaN(prevOutdoor))
                {
                    if (Math.Abs(w.Outdoor - prevOutdoor) > jumpLimit)
                        issues.Add(new Issue("ERROR", $"室外权重在 {d:0.#}m 处跳变过大（{prevOutdoor:0.###} → {w.Outdoor:0.###}）"));
                    if (w.Outdoor > prevOutdoor + 1e-3f)
                        issues.Add(new Issue("ERROR", $"室外权重应随距离**单调下降**，但在 {d:0.#}m 处回升了"));
                    if (Math.Abs(w.Lamp - prevLamp) > jumpLimit)
                        issues.Add(new Issue("ERROR", $"煤油灯权重在 {d:0.#}m 处跳变过大（{prevLamp:0.###} → {w.Lamp:0.###}）"));
                }
                prevOutdoor = w.Outdoor;
                prevLamp = w.Lamp;

                if (w.Ambient < ambientFloor)
                    issues.Add(new Issue("ERROR", $"距离 {d:0.#} 处环境补光权重只有 {w.Ambient:0.##} —— 会看不清形状"));
            }

            var cave = Evaluate(new SceneryViewInput { DistanceToTable = OutdoorFarDistance, OutdoorMultiplier = 0f });
            if (cave.Outdoor > 0.001f)
                issues.Add(new Issue("ERROR", $"「进山洞」用的倍率 0 没有把室外光压到 0（现在是 {cave.Outdoor:0.###}）"));

            return issues;
        }

        /// <summary>打一张"距离 → 权重"的表（文档/日志用）。</summary>
#endif
        public static string DescribeTable()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("相机离沙盘    室外光   煤油灯   环境补光   场景读感");
            sb.AppendLine("-----------  -------  -------  ---------  --------------------");
            float[] ds = { 0.5f, 1.5f, 1.7f, 2.3f, 3.0f, 4.0f, 5.0f };
            foreach (float d in ds)
            {
                var w = Evaluate(d);
                string feel = d <= OutdoorNearDistance ? "在车厢里站着（阳光主导）"
                            : d >= OutdoorFarDistance ? "贴着沙盘看（煤油灯主导，室外光留底）"
                            : "正在飞过去（过渡中）";
                sb.AppendLine($"{d,6:0.0}m      {w.Outdoor:0.00}     {w.Lamp:0.00}     {w.Ambient:0.00}      {feel}");
            }
            return sb.ToString();
        }
    }

}
