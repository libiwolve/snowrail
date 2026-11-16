// =============================================================================
// EventWorldSnapshot.cs - 一次摇取看到的世界（值快照）
//
// 【为什么是快照】摇取全程只读一份快照：中途重读 GameState 会出现
//   "同一张候选表里混了两个时刻"的诡异结果，且日志无法复现。
//
// 【★ 故意不含地形】地形（TerrainType）不参与摇取：CurrentTerrain() 现在恒返回 Snowfield，
//   放进来只是一个永远不变的乘法因子。见 2026-11-03 设计文档第二节。
//
// 【纯 C#】不 using UnityEngine —— 计算与摇取都要能脱离引擎单测/自检。
// =============================================================================
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>摇取用的世界快照：区域 / 小时 / 时段 / 天气。构造时就把时段算好。</summary>
    public struct EventWorldSnapshot
    {
        /// <summary>区域（= 地点）。权重里的 a。</summary>
        public RegionType Region;

        /// <summary>原始小时（0~24），只用于日志与派生 TimeOfDay。</summary>
        public float Hour;

        /// <summary>时段（Day / Night）。权重里的 b。</summary>
        public EventTimeOfDay TimeOfDay;

        /// <summary>天气。权重里的 c。</summary>
        public WeatherType Weather;

        public EventWorldSnapshot(RegionType region, float hour, WeatherType weather)
        {
            Region = region;
            Hour = hour;
            TimeOfDay = EventTimeOfDayUtility.FromHour(hour);
            Weather = weather;
        }

        /// <summary>日志用的一行描述，例如 <c>Wilderness / Night (21h) / Snowstorm</c>。</summary>
        public override string ToString()
        {
            return Region + " / " + TimeOfDay + " (" + Hour.ToString("0.#") + "h) / " + Weather;
        }
    }
}
