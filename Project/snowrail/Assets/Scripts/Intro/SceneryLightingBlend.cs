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
using System;

namespace Snowrail.Intro
{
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

        /// <summary>一条自检问题（与开机界面其它模块共用同一形状）。</summary>
        public struct Issue
        {
            public string Severity;
            public string Message;
            public Issue(string sev, string msg) { Severity = sev; Message = msg; }
            public override string ToString() => $"[{Severity}] {Message}";
        }

        /// <summary>
        /// ★ 权重曲线自检。检查：
        ///  ① 镜头远时：室外光明显大于煤油灯（阳光主导）
        ///  ② 镜头贴近时：煤油灯明显大于室外光（灯主导），但**室外光必须留一点底**（不归零）
        ///  ③ 全程单调、连续、无跳变
        ///  ④ 各类权重始终在 0~1
        ///  ⑤ 环境补光全程有下限（灰盒可读性）
        ///  ⑥ OutdoorMultiplier = 0 时室外光确实为 0（"进山洞"演出要用）
        /// </summary>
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
