// =============================================================================
// EventEvaluator.cs - T10 事件图的「条件求值 + 箭头挑选」（★ 纯逻辑，零 UnityEngine 依赖）
//
// 【为什么这个文件必须纯】分支选择是整个事件系统里最容易出 bug 的地方：
//   写反一个大于号，整条链的走向就全变了，而且**不报错**，只是"怎么老是这条"。
//   所以这里刻意不 import UnityEngine，可以被 dotnet 单独编译、真跑断言。
//   这是 TimeCurve.md:228-235 立下的纪律（时间曲线 / LightingProfile 就是这么做的），
//   自检脚本 Stage 0 单独编译 Core 也是同一个道理。
//
// 【不纯的部分怎么进来】所有外部世界状态都从 <see cref="EventContext"/> 参数进来，
//   这个类自己不去读 GameState、不调 Services、不碰 Time。采样由 EventSystem 负责。
//
// 【随机怎么进来】随机数由调用方用 [0,1) 的值传进来（pick 参数），
//   不用 UnityEngine.Random。这样"给定随机值 → 给定结果"是可以断言的。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>纯函数集合：条件求值、槽位校验、箭头挑选。无状态，可放心并发读。</summary>
    public static class EventEvaluator
    {
        // =====================================================================
        //  1. 条件
        // =====================================================================

        /// <summary>单个条件是否为真。</summary>
        public static bool Evaluate(EventCondition condition, in EventContext ctx)
        {
            if (condition == null) return true;   // 空条件 = 恒真，方便 Inspector 里留空行

            bool result = EvaluateRaw(condition, ctx);
            return condition.Negate ? !result : result;
        }

        private static bool EvaluateRaw(EventCondition c, in EventContext ctx)
        {
            switch (c.Kind)
            {
                case EventConditionKind.Always:
                    return true;

                case EventConditionKind.Region:
                    return ctx.Region == c.Region;

                case EventConditionKind.Terrain:
                    return ctx.Terrain == c.Terrain;

                case EventConditionKind.Weather:
                    return ctx.Weather == c.Weather;

                case EventConditionKind.HourBetween:
                    return HourInRange(ctx.HourOfDay, c.HourFrom, c.HourTo);

                case EventConditionKind.AnyCharacterInjured:
                    return ctx.AnyCharacterInjured == c.BoolValue;

                case EventConditionKind.HasCharacter:
                    return Contains(ctx.CharacterIds, c.CharacterId);

                case EventConditionKind.HasCardInHand:
                    return Contains(ctx.HandCardIds, c.CardId);

                case EventConditionKind.TrainDurabilityBelow:
                    return ctx.TrainDurability < c.NumberValue;

                case EventConditionKind.BodyTemperatureBelow:
                    return ctx.BodyTemperature < c.NumberValue;

                default:
                    // 没实现的 Kind。★ 这里刻意返回 true 而不是 false：
                    // 返回 false 会让"忘了实现的新条件"把整根箭头静默吃掉，
                    // 表现为"这条路永远走不到"，极难排查。返回 true 至少能看见它。
                    return true;
            }
        }

        /// <summary>
        /// 时刻区间判定，支持跨零点。<paramref name="from"/> &gt; <paramref name="to"/> 时
        /// 表示"从 from 到次日 to"（例如 22 → 6 表示夜里）。
        /// </summary>
        public static bool HourInRange(float hour, float from, float to)
        {
            // 24 小时回绕：把三个值都规范到 [0,24)。
            hour = Wrap24(hour); from = Wrap24(from); to = Wrap24(to);

            if (from == to) return true;                 // 全天
            if (from < to) return hour >= from && hour < to;
            return hour >= from || hour < to;            // 跨零点
        }

        /// <summary>把小时规范到 [0,24)。负数也正确（-1.5 → 22.5）。</summary>
        public static float Wrap24(float hour)
        {
            if (float.IsNaN(hour) || float.IsInfinity(hour)) return 0f;
            hour %= 24f;
            if (hour < 0f) hour += 24f;
            return hour;
        }

        private static bool Contains(string[] set, string value)
        {
            if (set == null || string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < set.Length; i++)
            {
                if (set[i] == value) return true;
            }
            return false;
        }

        // =====================================================================
        //  2. 箭头
        // =====================================================================

        /// <summary>一根箭头现在亮不亮：条件全真 + 它要的槽位满足了。</summary>
        /// <param name="edge">要判定的箭头。</param>
        /// <param name="ctx">世界状态。</param>
        /// <param name="filledSlots">哪些槽位被填了（下标 → 放进去的牌图纸 id）。可以为 null。</param>
        public static bool IsEdgeAvailable(EventEdge edge, in EventContext ctx, IReadOnlyDictionary<int, string> filledSlots)
        {
            if (edge == null) return false;

            // ① 条件
            if (edge.HasConditions)
            {
                for (int i = 0; i < edge.Conditions.Count; i++)
                {
                    if (!Evaluate(edge.Conditions[i], ctx)) return false;
                }
            }

            // ② 槽位
            if (edge.RequiredSlotIndex >= 0)
            {
                if (filledSlots == null || !filledSlots.TryGetValue(edge.RequiredSlotIndex, out string placed))
                    return false;
                // 槽位填了，但箭头还额外要求"必须是这张牌"
                if (!string.IsNullOrEmpty(edge.RequiredCardId) && placed != edge.RequiredCardId)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// 一根箭头在 UI 上"亮不亮"。★ 和 <see cref="IsEdgeAvailable"/> 不是一回事：
        ///   IsEdgeAvailable 只答"这根箭头自己能不能走"，
        ///   而兜底箭头（IsFallback）**只在其它箭头都不亮时才亮**——
        ///   "有别的路可走"的时候，兜底那根不该被点亮（否则玩家会以为随便点都行）。
        ///
        /// UI 画箭头请用这个方法；引擎挑箭头请用 <see cref="PickEdge"/>（它内部也会用到本方法）。
        /// </summary>
        public static bool IsEdgeLit(IReadOnlyList<EventEdge> edges, EventEdge edge, in EventContext ctx,
                                     IReadOnlyDictionary<int, string> filledSlots)
        {
            if (edge == null) return false;
            if (!IsEdgeAvailable(edge, ctx, filledSlots)) return false;

            // 非兜底：自己可行就是亮的。
            if (!edge.IsFallback) return true;

            // 兜底：只有当没有任何"非兜底且可行"的箭头时，它才亮。
            if (edges == null) return true;
            for (int i = 0; i < edges.Count; i++)
            {
                EventEdge other = edges[i];
                if (other == null || other.IsFallback) continue;
                if (IsEdgeAvailable(other, ctx, filledSlots)) return false;
            }
            return true;
        }

        /// <summary>
        /// 从当前节点的箭头里挑一根走出去。判定顺序（★ 顺序本身是契约，别随意调换）：
        ///   ① 筛出所有"亮着且不是兜底"的箭头；
        ///   ② 有亮的 → 按 Weight 加权随机挑一根（Weight &lt;= 0 的只在它是唯一一根时才能走）；
        ///   ③ 全没亮 → 走兜底箭头（IsFallback = true 的第一根）；
        ///   ④ 连兜底都没有 → 返回 null（链在这里停住）。
        /// </summary>
        /// <param name="edges">当前节点的箭头表。</param>
        /// <param name="ctx">世界状态。</param>
        /// <param name="filledSlots">已填的槽位。</param>
        /// <param name="random01">调用方给的 [0,1) 随机值（用同一个值判定同一个分支，便于断言）。</param>
        public static EventEdge PickEdge(IReadOnlyList<EventEdge> edges, in EventContext ctx,
                                         IReadOnlyDictionary<int, string> filledSlots, float random01)
        {
            if (edges == null || edges.Count == 0) return null;

            EventEdge fallback = null;
            float totalWeight = 0f;

            // 先求总量（要两趟：一趟算权重和，一趟按累积权重落点）。
            for (int i = 0; i < edges.Count; i++)
            {
                EventEdge e = edges[i];
                if (!IsEdgeAvailable(e, ctx, filledSlots)) continue;

                if (e.IsFallback)
                {
                    if (fallback == null) fallback = e;
                    continue;
                }

                if (e.Weight > 0f) totalWeight += e.Weight;
            }

            // ② 有权重的箭头：加权随机
            if (totalWeight > 0f)
            {
                float target = Clamp01(random01) * totalWeight;
                float acc = 0f;
                EventEdge lastPositive = null;
                for (int i = 0; i < edges.Count; i++)
                {
                    EventEdge e = edges[i];
                    if (e.IsFallback || e.Weight <= 0f) continue;
                    if (!IsEdgeAvailable(e, ctx, filledSlots)) continue;

                    lastPositive = e;
                    acc += e.Weight;
                    if (target < acc) return e;
                }
                // 浮点误差兜底：落到最后一根正权重箭头上，而不是返回 null。
                if (lastPositive != null) return lastPositive;
            }

            // ③ 有亮的但权重全是 0：退化成"第一根亮着的"（Inspector 里忘填权重时不至于卡死）
            for (int i = 0; i < edges.Count; i++)
            {
                EventEdge e = edges[i];
                if (e.IsFallback) continue;
                if (IsEdgeAvailable(e, ctx, filledSlots)) return e;
            }

            // ④ 兜底箭头
            return fallback;
        }

        // =====================================================================
        //  3. 槽位
        // =====================================================================

        /// <summary>
        /// 校验一组回应：每个槽位放的是不是合法的牌（<see cref="EventSlot.Accepts"/>）。
        /// 返回第一处不合法的原因；全合法返回 null。
        ///
        /// ★ UI 也应该用 EventSlot.Accepts 去决定高亮哪张牌，两边共用同一个判定，
        ///   避免"UI 显示能放，放进去却被拒"。
        /// </summary>
        /// <param name="slots">当前节点的槽位表。</param>
        /// <param name="placements">玩家这次放了什么。</param>
        /// <param name="lookupCard">图纸 id → 图纸。找不到返回 null（配置/调用脏了）。</param>
        public static string ValidatePlacements(IReadOnlyList<EventSlot> slots,
                                                IReadOnlyList<EventSlotPlacement> placements,
                                                System.Func<string, CardData> lookupCard)
        {
            if (slots == null || slots.Count == 0)
            {
                return placements != null && placements.Count > 0
                    ? "这张事件牌没有可回应的槽位。"
                    : null;
            }

            var seen = new HashSet<int>();

            if (placements != null)
            {
                for (int i = 0; i < placements.Count; i++)
                {
                    EventSlotPlacement p = placements[i];

                    if (p.SlotIndex < 0 || p.SlotIndex >= slots.Count)
                        return $"槽位下标 {p.SlotIndex} 越界（本节点共 {slots.Count} 个槽位）。";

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
            // ★ 注意：placements 里的 SlotIndex 是"位置"，而这里是按列表位置 i 去找的。
            //   两者只有在 slots[i].Index == i 时才一致 —— EventCatalog.Validate() 会检查这一点，
            //   但这里是引擎热路径，不能假设导入时一定校验过。所以按 Index 反查，而不是直接用 i。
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
        /// ★ 大多数情况下两者相等（EventCatalog.Validate 会强制这一点），
        ///   但引擎不该依赖"配置一定干净"——配错时宁可按位置判断错，也不要静默放过必填槽位。
        /// </summary>
        private static int PositionOfSlot(IReadOnlyList<EventSlot> slots, int slotIndex)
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

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v)) return 0f;
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
