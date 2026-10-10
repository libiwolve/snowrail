// =============================================================================
//  DeskInstrumentMath.cs —— ★【桌面三件套】钟表 / 温度计 / 天气球 的纯逻辑
//  归属：Scripts/Interior/（开场车厢与主场景沙盘共用）
//
//  对应需求（用户原话）：「桌面上的天气球 / 温度计 / 钟表必须和全局挂钩 ——
//  天气球按天气换样子、温度计接 GameState 的温度、钟表接时间；整个游戏里面玩家要看这个」。
//
//  ---------------------------------------------------------------------------
//  为什么单独抽一个纯逻辑文件（与 SceneryMath.cs 里的回绕数学同一个理由）：
//    仪表最容易出的 bug 不是「不动」，而是**规格算错**：
//      · 8:30 时：时针该指 255°（8 格 × 30° + 30 分 × 0.5°），不是 240°
//        —— 少算那半小时，时针就"卡在整点上"，真表不是这样
//      · 温度 −30℃、量程 −60~20℃ 时：水银柱该在 37.5%，不是"最底下一格"
//        —— 量程写反就整根反着跑
//      · 暴雪（枚举第 3 种天气）时：晶体该切到第 3 帧，不是第 0 帧
//        —— 枚举下标差一位，全天气错位
//    这三类错误在屏幕上只表现为"看着不太对"，肉眼判不了对错；
//    但它们**是纯数学**，可以拿断言钉死。
//    ⇒ 算角度/算比例放这里，Unity 那边只负责"把算出来的角度填进 transform"。
//  ---------------------------------------------------------------------------
//
//  ★ 本文件不依赖 UnityEngine（可独立编译 + 跑断言），也不持有任何状态。
//    时间/温度/天气的唯一写入者永远是 GameManager（架构四原则：单一数据源 / 读自由写受控）。
// =============================================================================
using System;

namespace Snowrail.Interior
{
    /// <summary>桌面仪表的算法（纯函数，无副作用、无状态）。</summary>
    public static class DeskInstrumentMath
    {
        // ---------------------------------------------------------------------
        //  角度 / 时间
        // ---------------------------------------------------------------------

        /// <summary>把任意时刻折算进 [0,24)：负数、超过一天、NaN 都能收进来。</summary>
        public static float Wrap24(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return 0f;
            return (float)(hour - 24.0 * Math.Floor(hour / 24.0));
        }

        /// <summary>把任意角度折算进 [0,360)。</summary>
        public static float Wrap360(float deg)
        {
            if (float.IsNaN(deg) || float.IsInfinity(deg)) return 0f;
            return (float)(deg - 360.0 * Math.Floor(deg / 360.0));
        }

        /// <summary>
        /// 时针角度（度，0° = 12 点方向，顺时针为正）。
        /// ★ 必须带上"分"：8:59 的时针要比 8:01 的更接近 9 点。
        /// </summary>
        public static float HourHandAngle(float hour)
        {
            float h = Wrap24(hour);
            float whole = (float)Math.Floor(h);                 // 整点部分（8.5 → 8）
            float hour12 = whole % 12f;                        // 0..11（★ 必须取整点再求余）
            float minutes = (h - whole) * 60f;                  // 分（8.5 → 30）
            // ★ 这里踩过一次坑：写成 `(h % 12f) * 30f + minutes * 0.5f` 会把"小时"算两遍
            //   （8.5 → 8.5×30 = 255，再加 30×0.5 = 270 ✗）。整点时刻看不出问题，
            //   只有半点会暴露 —— 正是自检里那条「8:30 应指 255°」抓出来的。
            return hour12 * 30f + minutes * 0.5f;              // 30°/小时 = 0.5°/分
        }

        /// <summary>
        /// 分针角度（度，0° = 12 点方向）。
        /// smoothMinute = true：连续爬（电动表）；false：每满一分钟跳一格（机械表）。
        /// </summary>
        public static float MinuteHandAngle(float hour, bool smoothMinute)
        {
            float m = Wrap24(hour) * 60f;                   // 0..1440 分钟（带小数）
            if (!smoothMinute) m = (float)Math.Floor(m);
            return Wrap360((m % 60f) * 6f);                 // 6°/分钟
        }

        // ---------------------------------------------------------------------
        //  温度 / 水银柱
        // ---------------------------------------------------------------------

        /// <summary>温度 → 0~1 的填充比例（超出量程被夹住；量程非法时返回 0，不产生 NaN）。</summary>
        public static float ColumnFraction(float tempC, float minTempC, float maxTempC)
        {
            if (float.IsNaN(tempC)) return 0f;
            float span = maxTempC - minTempC;
            if (span <= 1e-4f) return 0f;
            return Clamp01((tempC - minTempC) / span);
        }

        /// <summary>
        /// 温度 → 水银柱长度（单位跟你填的两个端点一致：填"局部缩放"就是缩放，填"米"就是米）。
        /// ★ lengthAtMin 别填 0：填 0 时最低温会让柱子**彻底消失**、看起来像坏了；
        ///   真温度计在最低刻度也留一小截（2~5 mm）。
        /// </summary>
        public static float ColumnLength(float tempC, float minTempC, float maxTempC,
                                         float lengthAtMin, float lengthAtMax)
        {
            return lengthAtMin + (lengthAtMax - lengthAtMin) * ColumnFraction(tempC, minTempC, maxTempC);
        }

        // ---------------------------------------------------------------------
        //  晶体（太阳 / 月亮）：时间 → 谁当班 + 球里那道升落弧线
        //  ★ 2026-10-06 用户拍板走「太阳 / 月亮 = 时间的另一种表示方式」这条路：
        //    球里那颗晶体**读时间**（白天太阳、夜里月亮，沿球内一小段弧线升落），
        //    而**发光颜色与粒子读天气** —— 两件事分开、各管一段。
        //    （原来那套「天气枚举 → 帧下标」已随这次简化删除，见 WeatherBallDriver.cs 文件头。）
        // ---------------------------------------------------------------------

        /// <summary>
        /// 现在当班的是不是太阳：白天 = [sunRise, moonRise)，夜里 = 其余时间。
        /// ★ 这两个时刻**跨零点**也照样对（例如 20 点出月亮、次日 7 点出太阳）。
        /// 两个值填成一样时恒返回 true（防御：宁可一直白天，也不要一整天球里都没东西）。
        /// </summary>
        public static bool IsSunUp(float hour, float sunRise, float moonRise)
        {
            float h = Wrap24(hour);
            float a = Wrap24(sunRise);
            float b = Wrap24(moonRise);
            if (Math.Abs(b - a) < 1e-4f) return true;
            return a < b ? (h >= a && h < b) : (h >= a || h < b);
        }

        /// <summary>
        /// 当班那颗晶体的「弧线进度」：这一段里从 0（升起）走到 1（落下）。
        /// 例：太阳段 = 6.5 → 18.5 时，12:00 → (12 − 6.5) / 12 = 0.458；
        ///     月亮段 = 18.5 → 次日 6.5 时，凌晨 3:00 → (3 + 24 − 18.5) / 12 = 0.708。
        /// 调用方一般拿它算：高度 = sin(π × 进度)、横向 = (进度 − 0.5) × 2 × 摆幅。
        /// ★ 跨零点要按 +24 小时算（否则凌晨那半段会算出负数）；
        ///   升落填成一样时按「一整天一段」处理（进度走满 24 小时），不会产生 NaN。
        /// </summary>
        public static float ArcFraction(float hour, float riseHour, float setHour)
        {
            float a = Wrap24(riseHour);
            float b = Wrap24(setHour);
            if (b <= a + 1e-4f) b += 24f;                  // 这一段跨过 24 点

            float h = Wrap24(hour);
            if (h < a) h += 24f;

            float len = b - a;
            if (len <= 1e-4f) return 0f;
            return Clamp01((h - a) / len);
        }

        // ---------------------------------------------------------------------
        //  小工具（免得为了 Clamp01/Lerp 去依赖 UnityEngine.Mathf）
        // ---------------------------------------------------------------------

        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        /// <summary>
        /// 三角波：把时间折成 0 → 1 → 0 的**来回**（走完一个来回 = periodSeconds 秒）。
        /// 用途：极光的自发光色在「绿 → 青 → 紫」之间来回走。
        /// ★ 为什么不用 sin：三角波在两端是匀速的，看着像"飘过去、再飘回来"；
        ///   sin 在两端会慢下来，看着像"呼吸"，放在极光上就糊了。
        /// periodSeconds ≤ 0（或 t 是 NaN/Inf）返回 0 —— 宁可不动，也不要 NaN 传进材质。
        /// </summary>
        public static float TriangleWave(float t, float periodSeconds)
        {
            if (float.IsNaN(t) || float.IsInfinity(t)) return 0f;
            if (periodSeconds <= 1e-4f) return 0f;
            float x = (float)(t / periodSeconds - Math.Floor(t / periodSeconds));   // 折进 0..1
            return x < 0.5f ? x * 2f : (1f - x) * 2f;
        }

        /// <summary>"12 点方向不对"补正用：角度加偏移再折回 [0,360)。</summary>
        public static float AngleWithOffset(float angleDeg, float offsetDeg) => Wrap360(angleDeg + offsetDeg);
    }
}
