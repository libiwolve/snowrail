// =============================================================================
// EventRollingWeight.cs - 一份剧情的"出现倾向"（权重配置）
//
// 【是什么】四维乘算的全部参数，由剧情 JSON 的 rollingWeight 段载入：
//
//      权重 = Base(基础概率 d) × RegionFactor(区域 a) × TimeFactor(时段 b) × WeatherFactor(天气 c)
//
//   三张表都是**稀疏**的：没写的取值用该维 Default（默认 1 = "没意见"）。
//   写 0 表示"这一格绝不出现"——这是**唯一**的排除手段（没有 allowedRegions 那套硬门了）。
//
// 【为什么不用表达式】固定四维乘算是纯函数，O(1) 查表、可解释、可单测；
//   内容作者不需要学语法，日志也能一句话说清"是谁把权重推上去的"。
//
// 【为什么 ExplicitKeyCount】校验器要判断"写了 rollingWeight 段却全是默认值"（等于白写）。
//   Loader 在解析时累加显式出现的键数量（不含 "*"），Validator 只看这个数。
//
// 【★ 共享只读】同一份剧本可以被多次摇中，这里只存模板，运行期不写。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>一份剧情的出现权重：基础概率 + 区域 / 时段 / 天气三张系数表。</summary>
    [Serializable]
    public sealed class EventRollingWeight
    {
        /// <summary>基础概率 d。1 = 常态，0.1 = 稀有，5 = 必出；0 = 不参与随机摇取（只能被指定发布）。</summary>
        public float Base = 1f;

        /// <summary>区域表没写到时的取值（"*"）。</summary>
        public float DefaultRegion = 1f;

        /// <summary>时段表没写到时的取值（"*"）。</summary>
        public float DefaultTime = 1f;

        /// <summary>天气表没写到时的取值（"*"）。</summary>
        public float DefaultWeather = 1f;

        /// <summary>区域系数 a。</summary>
        public Dictionary<RegionType, float> Regions = new Dictionary<RegionType, float>();

        /// <summary>时段系数 b。</summary>
        public Dictionary<EventTimeOfDay, float> Times = new Dictionary<EventTimeOfDay, float>();

        /// <summary>天气系数 c。</summary>
        public Dictionary<WeatherType, float> Weathers = new Dictionary<WeatherType, float>();

        /// <summary>JSON 里到底写没写 <c>rollingWeight</c> 段。没写 = 全 1，且不该拿它去告警"白写"。</summary>
        public bool Present;

        /// <summary>显式写出来的键数量（不含 "*" 与 base）。0 = 整段等于全 1。</summary>
        public int ExplicitKeyCount;

        /// <summary>区域系数（缺省回落到 DefaultRegion）。</summary>
        public float RegionFactor(RegionType region) =>
            Regions != null && Regions.TryGetValue(region, out float value) ? value : DefaultRegion;

        /// <summary>时段系数（缺省回落到 DefaultTime）。</summary>
        public float TimeFactor(EventTimeOfDay time) =>
            Times != null && Times.TryGetValue(time, out float value) ? value : DefaultTime;

        /// <summary>天气系数（缺省回落到 DefaultWeather）。</summary>
        public float WeatherFactor(WeatherType weather) =>
            Weathers != null && Weathers.TryGetValue(weather, out float value) ? value : DefaultWeather;

        /// <summary>三张表都为空且 base 没改过 → 这段配置等于没写。</summary>
        public bool IsAllDefault => ExplicitKeyCount == 0 && Math.Abs(Base - 1f) < 1e-6f;
    }
}
