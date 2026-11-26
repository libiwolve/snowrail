// =============================================================================
// StoryExpressionContext.cs —— 条件表达式读数据的那一侧
//
// 【路径清单】（只认这些，写错了就是 None ⇒ 条件恒不成立，不会静默放过）
//   story.xxx     全局剧情状态（story.varsInt / varsStr，跨模块常驻）
//   module.xxx    本模块寄存器（每次进模块按初值重建）
//   slot{n}       第 n 个槽位放进去的牌 id；空槽 = 空字符串
//   slotCount     本模块的槽位总数
//   pickedCount   本模块玩家放进去的牌数（回应里挑了几张）
//   g.xxx         世界快照（区域/地形/时刻/手牌…，由外部注入，见 Global 委托）
//   char.xxx      角色数值（health / satiety / hydration / bodyTemperature / spirit，同样走 Global）
//
// 【为什么不直接摸 WorldState / 角色】Model 层要能脱离 Core 单测；世界与角色数据一律走
//   Global 委托进来，没接入的 key 返回 None（⇒ 条件不成立），也不会抛。
//   ★ 委托收到的是**完整路径**（"g.region" / "char.satiety"），由 EventSystem.GlobalFact 按前缀分流。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>把一条 <see cref="StoryRuntime"/> 翻译成表达式路径。</summary>
    public sealed class StoryExpressionContext : IExpressionContext
    {
        private readonly StoryRuntime _runtime;
        private readonly IReadOnlyList<EventSlotPlacement> _placements;

        /// <summary>取值回调：传 <c>g.</c> 之后的 key（region / terrain / hour / hand …）。</summary>
        private readonly Func<string, ExprValue> _global;

        private const string StoryPrefix = "story.";
        private const string ModulePrefix = "module.";

        public StoryExpressionContext(StoryRuntime runtime, Func<string, ExprValue> global = null, IReadOnlyList<EventSlotPlacement> placements = null)
        {
            _runtime = runtime;
            _global = global;
            _placements = placements;
        }

        public bool TryGet(string path, out ExprValue value)
        {
            value = ExprValue.None;
            if (string.IsNullOrEmpty(path) || _runtime == null) return false;

            int dot = path.IndexOf('.');

            // g.xxx（世界快照）/ char.xxx（角色数值）—— 都交给外部，传**完整路径**
            if (path.StartsWith("g.", StringComparison.Ordinal)
                || EventStateTargets.IsStateKey(path))
            {
                if (_global == null) return false;
                value = _global(path);
                return value.Kind != ExprKind.None;
            }

            // story.xxx / module.xxx
            if (dot > 0)
            {
                string head = path.Substring(0, dot);
                string key = path.Substring(dot + 1);

                VarSet vars = head == "story" ? _runtime.StoryVars
                            : head == "module" ? _runtime.ModuleVars
                            : null;
                if (vars == null) return false;

                if (vars.TryGetInt(key, out int iv)) { value = ExprValue.FromInt(iv); return true; }
                if (vars.TryGetStr(key, out string sv)) { value = ExprValue.FromStr(sv); return true; }
                return false;   // 没声明过的变量 = 未接入
            }

            // slot{n} / slotCount / pickedCount
            if (path.StartsWith("slot", StringComparison.Ordinal))
            {
                if (path == "slotCount")
                {
                    value = ExprValue.FromInt(SlotCount());
                    return true;
                }

                if (int.TryParse(path.Substring(4), out int index))
                {
                    value = ExprValue.FromStr(FilledOf(index));
                    return true;
                }
                return false;
            }

            if (path == "pickedCount")
            {
                // 设计 §5.3：本模块玩家选择数 —— Demand 数放进去的牌，Settlement 数选中的牌
                bool isSettlement = _runtime.CurrentModule is Settlement;
                int count = isSettlement
                    ? (_runtime.Picks != null ? _runtime.Picks.Count : 0)
                    : ((_placements ?? _runtime.Placements)?.Count ?? 0);
                value = ExprValue.FromInt(count);
                return true;
            }

            return false;
        }

        private int SlotCount()
        {
            var demand = _runtime.CurrentModule as ResponseDemand;
            return demand != null && demand.Slots != null ? demand.Slots.Count : 0;
        }

        private string FilledOf(int index)
        {
            IReadOnlyList<EventSlotPlacement> placements = _placements ?? _runtime.Placements;
            if (placements == null) return string.Empty;

            for (int i = 0; i < placements.Count; i++)
            {
                var placement = placements[i];
                if (placement.SlotIndex == index) return placement.CardDataId ?? string.Empty;
            }
            return string.Empty;
        }
    }
}
