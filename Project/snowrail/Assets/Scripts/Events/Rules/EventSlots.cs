// =============================================================================
// EventSlots.cs —— 槽位相关的纯函数（校验 / 描述）
//
// 【从哪来】原来在旧 EventEvaluator 里（那个类同时管条件求值、箭头挑选、槽位校验）。
//   条件求值已被 EventExpression 取代，箭头挑选随旧图模型下线，
//   只剩这两个方法还在用 —— 就搬到槽位数据旁边（C3）。
//
// 【为什么和 EventSlot 分文件】EventSlot.cs 是纯数据；这里带判定逻辑，
//   而且 UI 也要用同一份（避免"UI 显示能放，放进去却被拒"）。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;   // CardData / CardKind

namespace Snowrail.Events
{
    public static class EventSlots
    {
        /// <summary>
        /// 校验一组回应：每个槽位放的是不是合法的牌（<see cref="EventSlot.Accepts"/>）。
        /// 返回第一处不合法的原因；全合法返回 null。
        ///
        /// ★ UI 也应该用 <see cref="EventSlot.Accepts"/> 去决定高亮哪张牌，两边共用同一个判定。
        /// </summary>
        /// <param name="slots">当前模块的槽位表。</param>
        /// <param name="placements">玩家这次放了什么。</param>
        /// <param name="lookupCard">图纸 id → 图纸。找不到返回 null（配置/调用脏了）。</param>
        public static string ValidatePlacements(IReadOnlyList<EventSlot> slots,
                                                IReadOnlyList<Snowrail.Events.EventSlotPlacement> placements,
                                                Func<string, CardData> lookupCard)
        {
            if (slots == null || slots.Count == 0)
            {
                return placements != null && placements.Count > 0
                    ? "这个模块没有可回应的槽位。"
                    : null;
            }

            var seen = new HashSet<int>();

            if (placements != null)
            {
                for (int i = 0; i < placements.Count; i++)
                {
                    Snowrail.Events.EventSlotPlacement p = placements[i];

                    if (p.SlotIndex < 0 || p.SlotIndex >= slots.Count)
                        return $"槽位下标 {p.SlotIndex} 越界（本模块共 {slots.Count} 个槽位）。";

                    if (!seen.Add(p.SlotIndex))
                        return $"槽位 {p.SlotIndex} 被放了不止一张牌（每个槽位只能放一张）。";

                    EventSlot slot = slots[p.SlotIndex];
                    CardData card = lookupCard != null ? lookupCard(p.CardDataId) : null;

                    if (card == null)
                        return $"槽位 {p.SlotIndex} 里的牌找不到（图纸 id «{p.CardDataId}»）。";

                    if (!slot.Accepts(card))
                        return $"«{card.DisplayName}» 不能放进槽位 {p.SlotIndex}（{DescribeSlot(slot)}）。";
                }
            }

            // 非可选槽位必须填上
            // ★ placements 里的 SlotIndex 是"声明的位置"，而这里按列表位置反查 ——
            //   配错时宁可报错，也不要静默放过必填槽位。
            for (int i = 0; i < slots.Count; i++)
            {
                EventSlot slot = slots[i];
                if (slot == null || slot.Optional) continue;
                if (!seen.Contains(PositionOfSlot(slots, slot.Index)))
                    return $"槽位 {slot.Index}（{DescribeSlot(slot)}）是必须回应的。";
            }

            return null;
        }

        /// <summary>
        /// 槽位声明下标 → 它在列表里的位置。找不到返回 -1。
        /// </summary>
        public static int PositionOfSlot(IReadOnlyList<EventSlot> slots, int slotIndex)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && slots[i].Index == slotIndex) return i;
            }
            return -1;
        }

        /// <summary>把槽位要求的牌说成人话，给报错和 UI 提示用。</summary>
        public static string DescribeSlot(EventSlot slot)
        {
            if (slot == null) return "(空槽位)";
            if (!string.IsNullOrEmpty(slot.Label)) return slot.Label;
            if (!slot.HasRestriction) return "任意手牌";

            var parts = new List<string>();
            if (slot.AcceptsKinds != null)
            {
                for (int i = 0; i < slot.AcceptsKinds.Count; i++) parts.Add(KindName(slot.AcceptsKinds[i]));
            }
            if (slot.AcceptsCardIds != null)
            {
                for (int i = 0; i < slot.AcceptsCardIds.Count; i++) parts.Add(slot.AcceptsCardIds[i]);
            }
            return parts.Count > 0 ? string.Join(" / ", parts) : "任意手牌";
        }

        private static string KindName(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.Item: return "物品牌";
                case CardKind.Action: return "行动牌";
                case CardKind.Combat: return "战斗牌";
                case CardKind.Equipment: return "装备牌";
                case CardKind.Event: return "事件牌";
                case CardKind.Character: return "人物牌";
                case CardKind.Location: return "地点牌";
                case CardKind.Effect: return "效果牌";
                default: return kind.ToString();
            }
        }
    }
}
