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
using System;
using System.Collections.Generic;
using System.Text;

namespace Snowrail.Intro
{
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

        /// <summary>一条自检问题（与开机界面其它模块共用同一形状）。</summary>
        public struct Issue
        {
            public string Severity;
            public string Message;
            public Issue(string sev, string msg) { Severity = sev; Message = msg; }
            public override string ToString() => $"[{Severity}] {Message}";
        }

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
}
