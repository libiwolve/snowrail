// =============================================================================
// HandSlot.cs —— 一张手牌"该摆在哪"的布局结果（纯数据）
//
// 谁产出：IHandLayoutStrategy（LinearHandLayout / 将来的 FanHandLayout）
// 谁消费：HandCardHud / HandLayoutController（写 RectTransform、给 3D 卡层级）
// ★ 只描述位置，不碰场景对象，也不改手牌顺序。
// =============================================================================
namespace Snowrail.Cards
{
    /// <summary>一张手牌的槽位。数组下标 = 手牌顺序下标。</summary>
    public struct HandSlot
    {
        /// <summary>这张牌在手牌列表里的下标。</summary>
        public int Index;

        /// <summary>相对显示区左缘的横向偏移（px）。以显示区最左槽位的左边界为原点。</summary>
        public float X;

        /// <summary>朝向（度）。直线布局恒为 0；扇形会用到。</summary>
        public float Rotation;

        /// <summary>缩放。直线布局恒为 1；扇形会用到。</summary>
        public float Scale;

        /// <summary>层级：**越大越靠前**（对应 CardStageRenderer.Place 的 order 语义）。</summary>
        public int Depth;

        /// <summary>true = 在堆叠区（被边缘牌压住、不接收射线）。</summary>
        public bool Stacked;

        /// <summary>离显示区的层数：0 = 显示区，1/2 = 露边层，更深的也是 2（位置相同）。</summary>
        public int StackLayer;
    }
}
