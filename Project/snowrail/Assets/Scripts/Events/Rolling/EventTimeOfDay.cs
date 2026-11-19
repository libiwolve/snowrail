// =============================================================================
// EventTimeOfDay.cs - 时段（白天 / 夜晚）
//
// 【为什么需要】权重公式里的 b 要按"时段"查表，而 GameState 只给了 HourOfDay（float 0~24），
//   没有"白天/夜晚"这个概念。分界只在这里定义一处，将来要加"黎明/黄昏"只改这个文件。
//
// 【为什么不是 bool IsNight】JSON 校验要能列出合法取值、日志要能打出 Day/Night；
//   用枚举才能让"枚举名"本身成为配置契约。
//
// 【为什么 FromHour 不做 % 24】GameManager.AdvanceOneMinute 里 HourOfDay 恒在 [0,24)
//   （满 24 就减掉并 DayCount++）。取模会掩盖真实越界，宁可让异常值直接落进 Night。
// =============================================================================

namespace Snowrail.Events
{
    /// <summary>时段。目前只有两档；加值时必须同步 EventTimeOfDayUtility 的分界与内容配置。</summary>
    public enum EventTimeOfDay
    {
        /// <summary>白天：06:00 ≤ h &lt; 18:00。</summary>
        Day = 0,

        /// <summary>夜晚：其余时刻。</summary>
        Night = 1,
    }

    /// <summary>时段与小时的换算。</summary>
    public static class EventTimeOfDayUtility
    {
        /// <summary>白天的开始小时（含）。</summary>
        public const float DayStartHour = 6f;

        /// <summary>夜晚的开始小时（含），即白天的结束。</summary>
        public const float NightStartHour = 18f;

        /// <summary>
        /// 把小时换算成时段。
        /// ★ 越界 / NaN / Infinity 一律当 Night，不抛异常、不取模（见文件头）。
        /// </summary>
        public static EventTimeOfDay FromHour(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return EventTimeOfDay.Night;
            return hour >= DayStartHour && hour < NightStartHour ? EventTimeOfDay.Day : EventTimeOfDay.Night;
        }
    }
}
