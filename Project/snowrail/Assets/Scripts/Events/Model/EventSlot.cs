// =============================================================================
// EventSlot.cs - T10 事件图上"回应槽位"的定义（纯数据）
//
// 【是什么】事件牌旁边那个可以拖牌进去的框。一个节点可以有 0 个、1 个或多个槽位。
//
// ★ 这个文件是"任意手牌都能回应"和"只有特定手牌能回应"这两条需求的**唯一实现**：
//     · 槽位表为空      → 不需要回应，节点单纯展示（随机事件常常这样）
//     · 槽位不限定卡牌  → 随便什么手牌都能放（AcceptsNothing = false 且三个白名单都空）
//     · 槽位限定了卡牌  → 只能放指定的牌 / 指定种类（"打出特定事件牌后可以打出特定手牌"）
//   三种情况走同一条代码路径，没有 if-else 分支。刻意如此。
//
// 【为什么要 Index】箭头（EventEdge）通过 RequiredSlotIndex 指向槽位：
//   "这个槽位填上了，我才亮起"。用下标而不是引用，是因为 Unity 不能可靠地
//   序列化"指向同一份数据里另一个元素"的引用，下标最稳。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>
    /// 一个回应槽位：要求玩家把某张（某类）手牌放进来。
    /// </summary>
    [System.Serializable]
    public sealed class EventSlot
    {
        /// <summary>槽位在节点内的序号，从 0 开始。EventEdge.RequiredSlotIndex 指向它。</summary>
        public int Index;

        /// <summary>UI 上显示的提示文字，例如"用医疗用品回应"。</summary>
        public string Label;

        /// <summary>这个槽位是不是可以空着（不填也能往下走）。</summary>
        public bool Optional = true;

        /// <summary>
        /// 白名单：只接受这些图纸 id 的牌。为空 = 不按 id 限制。
        /// ★ 这里存的是 **CardData.Id（图纸 id）**，不是 CardInstance.Id（实物 id）——
        ///   因为槽位是策划配的"要求什么牌"，而不是"要求哪一张具体的牌"。
        /// </summary>
        public List<string> AcceptsCardIds = new List<string>();

        /// <summary>白名单：只接受这些种类的牌。为空 = 不按种类限制。</summary>
        public List<CardKind> AcceptsKinds = new List<CardKind>();

        /// <summary>
        /// 是否要求放进来的牌"横置"。留给以后需要"消耗掉一张牌"的槽位用。
        /// 现在没有效果，只是数据位。
        /// </summary>
        public bool ConsumeCard;

        /// <summary>
        /// 这个槽位有没有限定"只能放什么"。
        /// 三个白名单全空 = 限定为空 = 任意手牌都能放（你的需求④）。
        /// </summary>
        public bool HasRestriction =>
            (AcceptsCardIds != null && AcceptsCardIds.Count > 0) ||
            (AcceptsKinds != null && AcceptsKinds.Count > 0);

        /// <summary>
        /// 这张牌能不能放进这个槽位。纯函数，无副作用，给 UI 高亮和引擎校验共用。
        /// ★ 必须是同一份判定：UI 用它决定"高亮哪张牌"，引擎用它决定"接不接受"。
        ///   两边各写一份必然漂移（"UI 显示能放，结果放进去被拒"）。
        /// </summary>
        public bool Accepts(CardData card)
        {
            if (card == null) return false;

            // 没限定 = 任意手牌都行。
            if (!HasRestriction) return true;

            for (int i = 0; i < AcceptsCardIds.Count; i++)
            {
                if (AcceptsCardIds[i] == card.Id) return true;
            }

            for (int i = 0; i < AcceptsKinds.Count; i++)
            {
                if (AcceptsKinds[i] == card.Kind) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// 一次回应操作的完整记录：哪个槽位、放了哪张牌。
    /// 由 UI 传给 <see cref="IEventRegistry.Respond"/>，引擎按它解锁箭头。
    /// </summary>
    [System.Serializable]
    public struct EventSlotPlacement
    {
        /// <summary>放到哪个槽位（下标）。</summary>
        public int SlotIndex;

        /// <summary>
        /// 放进去的那张牌的**图纸** id。
        /// </summary>
        /// <remarks>
        /// ⚠️ 存的是**图纸**，不是"实物 id"——<c>CardInstance</c> 根本没有自己的 id
        /// （<c>GameState.cs</c> 里 <c>CardInstance.Id</c> 返回的就是 <c>Data.Id</c>），
        /// 早先把这里写成 <c>CardInstanceId</c> 等于在编码一个不存在的东西。
        ///
        /// 引擎确实只需要图纸：槽位限制（<see cref="EventSlot.Accepts"/>）判的是图纸，
        /// 箭头条件要的也是图纸 id。"玩家到底拖了哪一张实物"由持有 <c>CardInstance</c> 引用的
        /// <c>EventSystem</c> 自己记（UI 传进来的本来就是对象），
        /// 所以模型层不必也不该存运行时引用——存了这份结构就不能进存档了。
        /// </remarks>
        public string CardDataId;
    }
}
