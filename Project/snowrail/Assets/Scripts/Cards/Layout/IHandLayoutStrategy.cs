// =============================================================================
// IHandLayoutStrategy.cs —— 布局策略接口
//
// 直线 / 扇形只差一个实现：HUD 只消费 HandSlot[]，不关心是直线还是弧线。
// 新增布局：实现本接口 + 在配置里换 style，不改 HUD、拖拽、卷动与折叠。
// =============================================================================
namespace Snowrail.Cards
{
    public interface IHandLayoutStrategy
    {
        /// <summary>
        /// 按手牌顺序返回每张牌的槽位。数组长度 = <see cref="HandLayoutInput.Total"/>，
        /// 下标 = 手牌下标（不在显示区的牌也要返回，标 Stacked = true）。
        /// </summary>
        HandSlot[] Arrange(HandLayoutInput input);
    }
}
