// =============================================================================
// LinearHandLayout.cs —— 一列直线布局（设计 §三 / §四 / §7.3）
//
// 位置是"标记"的连续函数（rel = i - Scroll）：
//   0 ≤ rel ≤ N-1   → 显示区：x = rel × pitch
//   rel < 0         → 左堆叠：x = -peek × min(-rel, 2)
//   rel > N-1       → 右堆叠：x = (N-1) × pitch + peek × min(rel-(N-1), 2)
//
// ★ 为什么这样写：三条分支在边界上取值相同（rel=0 与 rel=N-1 都连续），
//   所以卷动跨整数点不会闪（设计 §7.3 的要求）。整数 Scroll 时正好落在
//   设计 §4.3 的坐标上：-peek / -2×peek / (N-1)p / (N-1)p+peek / +2×peek。
//
// ★ 纯 C#：不引用 UnityEngine，可脱离引擎断言。
// =============================================================================
using System;

namespace Snowrail.Cards
{
    /// <summary>直线布局：显示区等距排开，左右堆叠区只露两条边。</summary>
    public sealed class LinearHandLayout : IHandLayoutStrategy
    {
        /// <summary>
        /// 显示区层级基数（越大越靠前）。
        /// ★ 必须保持小数值：CardStageRenderer.Place 用 z = -order × 0.002，相机在 z=-1，
        ///   order 超过约 490 就会被推到相机后面（手牌整体消失）。
        /// </summary>
        public const int DisplayDepthBase = 150;

        /// <summary>堆叠区层级基数（0~100，永远低于显示区；靠近显示区的那张值最大）。</summary>
        public const int StackDepthBase = 100;

        public HandSlot[] Arrange(HandLayoutInput input)
        {
            int total = Math.Max(0, input.Total);
            int visible = Math.Max(1, input.VisibleCount);
            float pitch = input.Pitch > 0f ? input.Pitch : 1f;
            float peek = input.StackPeek > 0f ? input.StackPeek : 0f;

            var slots = new HandSlot[total];

            // 手牌少于显示区时整排居中（设计 §三）
            float centerOffset = total < visible ? (visible - total) * pitch * 0.5f : 0f;

            int first = (int)Math.Floor(input.Scroll);
            if (first < 0) first = 0;
            if (first > total - visible) first = Math.Max(0, total - visible);

            for (int i = 0; i < total; i++)
            {
                float rel = i - input.Scroll;

                float x;
                int depth;
                bool stacked;
                int layer;

                if (rel >= 0f && rel <= visible - 1)
                {
                    // 显示区：连续左移
                    x = rel * pitch;
                    depth = DisplayDepthBase + Math.Min(i, 299);   // 右压左；上限防相机后裁
                    stacked = false;
                    layer = 0;
                }
                else if (rel < 0f)
                {
                    // 左堆叠区：越往外越深，最多露 2 条边；靠近显示区的层级最高
                    float distance = Math.Min(-rel, 2f);
                    x = -peek * distance;
                    int depthDrop = Math.Min(first - 1 - i, StackDepthBase - 1);
                    depth = StackDepthBase - depthDrop;
                    stacked = true;
                    layer = (int)Math.Min(Math.Ceiling(-rel), 2.0);
                }
                else
                {
                    // 右堆叠区：从显示区右缘往外，最多露 2 条边
                    float distance = Math.Min(rel - (visible - 1), 2f);
                    x = (visible - 1) * pitch + peek * distance;
                    int depthDrop = Math.Min(i - (first + visible), StackDepthBase - 1);
                    depth = StackDepthBase - depthDrop;
                    stacked = true;
                    layer = (int)Math.Min(Math.Ceiling(rel - (visible - 1)), 2.0);
                }

                slots[i] = new HandSlot
                {
                    Index = i,
                    X = x + centerOffset,
                    Rotation = 0f,
                    Scale = 1f,
                    Depth = depth,
                    Stacked = stacked,
                    StackLayer = layer,
                };
            }

            return slots;
        }
    }
}
