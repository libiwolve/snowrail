// =============================================================================
// EventWeightCalculator.cs - 权重计算（唯一公式）
//
//      权重 w = d(基础) × a(区域) × b(时段) × c(天气)
//
// 【为什么相乘】四个维度是互相独立的放大/抑制因子：
//   "暴雪 + 夜间 + 矿区" 的坍方事件，每一维都该叠加而不是平均。
//   想表达"只在夜间出现"就把 Day 写 0、Night 写 1，乘法天然成立。
//
// 【为什么写 0 就是排除】没有 allowedRegions 那套硬门了，0 是唯一的排除手段。
//
// 【★ 纯函数、无状态】不读 GameState、不打日志、不用 Random。
//   日志由调用方（EventSystem）打；异常值（NaN/Infinity）压成 0 并标记，不在这里刷 Console。
// =============================================================================

namespace Snowrail.Events
{
    /// <summary>四维乘算。</summary>
    public static class EventWeightCalculator
    {
        /// <summary>
        /// 算一份剧情在当前快照下的权重。
        /// 返回值 ≥ 0；<c>0</c> 表示本次绝不会被摇中。
        /// </summary>
        public static float Calc(EventRollingWeight weight, EventWorldSnapshot snapshot)
        {
            return Calc(weight, snapshot, out _);
        }

        /// <summary>
        /// 同上，额外告诉调用方"权重算出了 NaN / Infinity"（配置写坏时会这样）。
        /// 这种情况一律压成 0 —— 宁可本次不出现，也不要一个乱数把抽出概率搅乱。
        /// </summary>
        public static float Calc(EventRollingWeight weight, EventWorldSnapshot snapshot, out bool abnormal)
        {
            abnormal = false;
            if (weight == null) return 0f;

            float value = weight.Base
                        * weight.RegionFactor(snapshot.Region)
                        * weight.TimeFactor(snapshot.TimeOfDay)
                        * weight.WeatherFactor(snapshot.Weather);

            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                abnormal = true;
                return 0f;
            }

            return value > 0f ? value : 0f;
        }

        /// <summary>
        /// 日志用的四维分解，例如 <c>d1 × a1.5 × b2 × c1</c>。
        /// 只在需要定位"是谁把权重推上去的"时用。
        /// </summary>
        public static string Describe(EventRollingWeight weight, EventWorldSnapshot snapshot)
        {
            if (weight == null) return "d- × a- × b- × c-";

            return "d" + Format(weight.Base)
                 + " × a" + Format(weight.RegionFactor(snapshot.Region))
                 + " × b" + Format(weight.TimeFactor(snapshot.TimeOfDay))
                 + " × c" + Format(weight.WeatherFactor(snapshot.Weather));
        }

        private static string Format(float value)
        {
            return value.ToString("0.##");
        }
    }
}
