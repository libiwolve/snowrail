// =============================================================================
//  StatGuard.cs —— 数值下限保护（公共小工具）
//
//  ★ 目录约定（提醒所有人）：Assets/Scripts/Utils/ 是**公共小工具**的集中地。
//    任何与具体玩法无关的通用小工具（数学 / 坐标 / 字符串 / 时间 / 集合辅助…）都放这里，
//    不要散在各个子系统里再互相复制一份。
//    判据：换个游戏也照样能用 → 属于 Utils；提到"列车 / 角色 / 卡牌" → 不属于，回你自己的子系统。
//
//  用法：Health = StatGuard.Clamp(value, 0f, GameState.MaxStatValue);
//  原则：只做"夹取"这一类事情（下限 / 区间 / 至少为 1）；越界静默夹取，不抛异常。
//  本文件不依赖 UnityEngine。
// =============================================================================

namespace Snowrail.Utils
{
    /// <summary>
    /// 数值下限保护。避免各处手写 clamp 写法不一致。
    /// 越界时**静默夹取**，不抛异常——玩法数值不该因为一次减过头就崩。
    /// </summary>
    public static class StatGuard
    {
        /// <summary>小于 0 时返回 0。</summary>
        public static float NonNegative(float v) => v < 0f ? 0f : v;

        /// <summary>小于 0 时返回 0。</summary>
        public static int NonNegative(int v) => v < 0 ? 0 : v;

        /// <summary>小于 1 时返回 1（"第几天"这类从 1 开始的计数用）。</summary>
        public static int AtLeastOne(int v) => v < 1 ? 1 : v;

        /// <summary>
        /// 夹到 [min, max]。用于"有满值"的数值（角色生命/饱食/体温…）。
        /// 越界静默夹取，不抛异常；min &gt; max 时按 min 处理（防御，不报错）。
        /// </summary>
        public static float Clamp(float v, float min, float max)
        {
            if (max < min) max = min;
            if (v < min) return min;
            return v > max ? max : v;
        }

        /// <summary>夹到 [min, max]（整型版）。</summary>
        public static int Clamp(int v, int min, int max)
        {
            if (max < min) max = min;
            if (v < min) return min;
            return v > max ? max : v;
        }
    }
}
