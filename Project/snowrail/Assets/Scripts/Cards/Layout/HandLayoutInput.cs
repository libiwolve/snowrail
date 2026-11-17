// =============================================================================
// HandLayoutInput.cs —— 布局策略的输入（纯数据）
//
// 由 HandCardHud / HandLayoutController 从「配置 + 窗口状态」组装后传给 Arrange()。
// ★ 不引用 UnityEngine：布局数学要能脱离引擎断言。
// =============================================================================
namespace Snowrail.Cards
{
    /// <summary>一次布局计算需要的全部输入。</summary>
    public struct HandLayoutInput
    {
        /// <summary>手牌总张数（含临时牌；排序不归它管）。</summary>
        public int Total;

        /// <summary>显示区能完整显示的数量（至少 1）。</summary>
        public int VisibleCount;

        /// <summary>卷动标记（单位：格，浮点）。整数 = 稳定状态。</summary>
        public float Scroll;

        /// <summary>槽距 = 卡宽 + gap（px）。</summary>
        public float Pitch;

        /// <summary>露边宽度（px）。</summary>
        public float StackPeek;
    }
}
