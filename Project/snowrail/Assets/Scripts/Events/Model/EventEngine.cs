// =============================================================================
// EventEngine.cs - T10 事件图的推进引擎（纯逻辑，无 Unity 生命周期）
//
// 【为什么和 EventSystem 分开】EventSystem 是"注册表 + 单例 + Unity 时间驱动"，
//   而"从一张牌走到下一张牌、回应怎么算、槽位怎么校验"是纯规则。
//   分出来之后：引擎可以在 dotnet 里被断言（工具/T10/），EventSystem 只管调度。
//
// 【本类不做的事（故意的）】
//   · 不碰 Services.Hand / Services.UI（跨系统调用留在 EventSystem 里，边界清楚）
//   · 不读 Time / Random（时间与随机数由调用方传进来 → 可重现、可断言）
//   · 不持有事件列表（列表归 EventSystem）
//
// 【和用户裁定的对应】
//   Q4-A  每个槽位恰好 1 张牌 → EventSlot 一槽一位，ValidatePlacements 拒同槽两张
//   Q5-A  每个节点只回应一次 → EventRuntime.ResponseLocked，回应后箭头才亮
//   Q7    处理中不计时 → EventRuntime.Advance 只在 Published 累 IdleSeconds
//   Q8    没放满按"空回应"结算 → ResponseLocked 允许空 placements，走兜底箭头
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>回应一次的结果。</summary>
    public enum RespondOutcome
    {
        /// <summary>回应被接受，当前节点锁定。</summary>
        Accepted = 0,

        /// <summary>牌放得不合法（槽位越界 / 类型不符 / 同槽两张）；事件状态不变。</summary>
        Rejected = 1,

        /// <summary>这个节点已经回应过了（Q5-A 只允许一次）。</summary>
        AlreadyResponded = 2,

        /// <summary>事件当前阶段不接受回应（不在 Responding / Published）。</summary>
        WrongPhase = 3,

        /// <summary>当前节点在图里找不到（图被改坏了）。</summary>
        NodeMissing = 4,
    }

    /// <summary>从当前节点往前走一步的结果。</summary>
    public enum AdvanceOutcome
    {
        /// <summary>走到了下一个节点。</summary>
        Moved = 0,

        /// <summary>没有任何箭头可走 → 链在这里结束（该进奖励阶段）。</summary>
        ChainEnded = 1,

        /// <summary>还没回应，不能往前走（必须先回应一次，或显式"空回应"）。</summary>
        NotRespondedYet = 2,

        /// <summary>找不到当前节点（图被改坏了）。</summary>
        NodeMissing = 3,

        /// <summary>走出了环（超过最大步数，防止图配错时死循环）。</summary>
        TooDeep = 4,
    }

    /// <summary>
    /// 事件图推进器。无状态（除了一份只读的目录引用），所有可变状态都在传进来的
    /// <see cref="EventRuntime"/> 上——这样同一个引擎能安全地驱动多条事件。
    /// </summary>
    public sealed class EventEngine
    {
        /// <summary>一条链最多走多少步。防止策划配出自环时无限走下去。</summary>
        public const int MaxPathLength = 64;

        private readonly EventCatalog _catalog;

        public EventEngine(EventCatalog catalog)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        /// <summary>目录。EventSystem 需要它做入口解析。</summary>
        public EventCatalog Catalog => _catalog;

        // ------------------------------------------------------------------
        //  起步
        // ------------------------------------------------------------------

        /// <summary>
        /// 让一条事件落到它的入口节点上。发布时调一次。
        /// 入口节点缺失时返回 false（调用方应把这条事件丢掉，而不是留一张空壳）。
        /// </summary>
        public bool Start(EventRuntime runtime, float hourOfDay)
        {
            if (runtime == null) return false;

            EventNode entry = _catalog.Find(runtime.EntryNodeId);
            if (entry == null || !entry.IsValid)
            {
                UnityEngine.Debug.LogWarning(
                    $"[Events] 事件 {runtime.InstanceId} 的入口节点 '{runtime.EntryNodeId}' 在目录里找不到，已丢弃。");
                return false;
            }

            runtime.Path.Clear();
            runtime.Path.Push(entry.Id, entry.Card, hourOfDay);
            runtime.UnlockResponseForNewNode();
            return true;
        }

        // ------------------------------------------------------------------
        //  回应
        // ------------------------------------------------------------------

        /// <summary>
        /// 接收一次回应。★ Q8-A：placements 允许为空（"空回应"），
        /// 前提是所有必填槽位都标了 Optional —— 否则 ValidatePlacements 会拒。
        /// </summary>
        /// <param name="runtime">目标事件。</param>
        /// <param name="placements">玩家放了什么。</param>
        /// <param name="lookupCard">图纸 id → 图纸；找不到返回 null。</param>
        /// <param name="reason">被拒时的原因（给 UI 显示）。</param>
        public RespondOutcome Respond(EventRuntime runtime,
                                      IReadOnlyList<EventSlotPlacement> placements,
                                      Func<string, CardData> lookupCard,
                                      out string reason)
        {
            reason = null;
            if (runtime == null) { reason = "事件不存在。"; return RespondOutcome.Rejected; }

            if (runtime.Status != EventStatus.Responding && runtime.Status != EventStatus.Published)
            {
                reason = "这条事件当前不接受回应。";
                return RespondOutcome.WrongPhase;
            }

            if (runtime.ResponseLocked)
            {
                reason = "这个节点已经回应过了（每个节点只能回应一次）。";
                return RespondOutcome.AlreadyResponded;
            }

            EventNode node = _catalog.Find(runtime.CurrentNodeId);
            if (node == null)
            {
                reason = "当前节点在图里找不到。";
                return RespondOutcome.NodeMissing;
            }

            // 校验归校验器（UI 早就该用同一个判定去决定高亮谁）
            string bad = EventEvaluator.ValidatePlacements(node.Slots, placements, lookupCard);
            if (bad != null)
            {
                reason = bad;
                return RespondOutcome.Rejected;
            }

            runtime.BeginResponding();
            runtime.LockResponse(placements);
            return RespondOutcome.Accepted;
        }

        // ------------------------------------------------------------------
        //  往前走
        // ------------------------------------------------------------------

        /// <summary>
        /// 从当前节点往前走一步。★ 走之前必须先回应过（含空回应）——
        /// 否则"看到条件不满足就跳过回应"会变成默认操作，Q5 就名存实亡了。
        /// </summary>
        /// <param name="runtime">目标事件。</param>
        /// <param name="ctx">世界状态（条件求值用）。</param>
        /// <param name="random01">[0,1) 随机值（加权挑箭头用）。</param>
        /// <param name="hourOfDay">当前时刻，写进新的一步。</param>
        /// <param name="chosenEdge">实际走的那根箭头（没走成时为 null）。</param>
        /// <param name="resolvedCards">Placements 里每个图纸 id 解析出来的图纸（顺序对齐）。</param>
        /// <param name="lookupCard">图纸 id → 图纸。★ 必须传：箭头条件判的是图纸 id，
        /// 不传的话 Placements 解析不出图纸，FilledSlots 只能退化用 id 本身比对，条件多半判不中。</param>
        public AdvanceOutcome Advance(EventRuntime runtime, in EventContext ctx, float random01,
                                      float hourOfDay, out EventEdge chosenEdge,
                                      out CardData[] resolvedCards,
                                      Func<string, CardData> lookupCard = null)
        {
            chosenEdge = null;
            resolvedCards = null;
            if (runtime == null) return AdvanceOutcome.NodeMissing;

            if (runtime.Path.Count >= MaxPathLength) return AdvanceOutcome.TooDeep;

            if (!runtime.ResponseLocked) return AdvanceOutcome.NotRespondedYet;

            EventNode node = _catalog.Find(runtime.CurrentNodeId);
            if (node == null) return AdvanceOutcome.NodeMissing;

            // 把 Placement 里的图纸 id 解析成图纸：既用于槽位条件判定，也回填给调用方记日志
            resolvedCards = ResolvePlacements(runtime, lookupCard);
            Dictionary<int, string> filled = runtime.FilledSlots(resolvedCards);

            EventEdge edge = EventEvaluator.PickEdge(node.Edges, ctx, filled, random01);
            if (edge == null) return AdvanceOutcome.ChainEnded;

            EventNode next = _catalog.Find(edge.ToNodeId);
            if (next == null || !next.IsValid)
            {
                UnityEngine.Debug.LogWarning(
                    $"[Events] 事件 {runtime.InstanceId} 的箭头指向 '{edge.ToNodeId}'，但那个节点不存在，链在此结束。");
                return AdvanceOutcome.ChainEnded;
            }

            // 把走的这根箭头记在**起点那一步**上（Describe() 就是这么读的）
            runtime.Path.Current.TakenEdgeLabel = edge.Label;

            // ★ 把这次回应也抄进"起点那一步"：History 是给 UI / 复盘看的只读快照，
            //   而 UnlockResponseForNewNode() 会清掉 runtime.Placements ——
            //   不抄的话过了这一步就再也读不到"玩家出了哪张牌"了。
            SnapshotPlacements(runtime);

            runtime.Path.Push(next.Id, next.Card, hourOfDay);
            runtime.UnlockResponseForNewNode();
            chosenEdge = edge;
            return AdvanceOutcome.Moved;
        }

        /// <summary>
        /// 把当前节点的回应抄进 <see cref="EventPath.Current"/>（那一步的 <see cref="EventStep.Placements"/>）。
        /// ★ 只在往前走出新节点之前调：走出去了 <c>runtime.Placements</c> 就被清空了。
        /// </summary>
        private static void SnapshotPlacements(EventRuntime runtime)
        {
            EventStep step = runtime.Path.Current;
            if (step == null) return;
            if (step.Placements == null) step.Placements = new List<EventSlotPlacement>();

            step.Placements.Clear();
            for (int i = 0; i < runtime.Placements.Count; i++) step.Placements.Add(runtime.Placements[i]);

            step.WasSkipped = step.Placements.Count == 0;
        }

        // ------------------------------------------------------------------
        //  判定
        // ------------------------------------------------------------------

        /// <summary>当前节点是否已经是链尾（没有任何箭头可走）。用于决定何时发奖励。</summary>
        public bool IsAtChainEnd(EventRuntime runtime, in EventContext ctx, CardData[] resolvedCards)
        {
            if (runtime == null) return true;
            EventNode node = _catalog.Find(runtime.CurrentNodeId);
            if (node == null) return true;
            Dictionary<int, string> filled = runtime.FilledSlots(resolvedCards);
            return EventEvaluator.PickEdge(node.Edges, ctx, filled, 0.5f) == null;
        }

        /// <summary>把当前节点的回应解析成图纸数组（顺序与 Placements 对齐，找不到的位置为 null）。</summary>
        public CardData[] ResolvePlacements(EventRuntime runtime, Func<string, CardData> lookupCard = null)
        {
            if (runtime == null) return Array.Empty<CardData>();
            var result = new CardData[runtime.Placements.Count];
            for (int i = 0; i < runtime.Placements.Count; i++)
            {
                EventSlotPlacement p = runtime.Placements[i];
                result[i] = lookupCard != null ? lookupCard(p.CardDataId) : null;
            }
            return result;
        }

        /// <summary>
        /// 把当前节点算成一份给 UI 的快照。★ 这是 T10→T6 的唯一出口：
        /// UI 不碰 EventNode / EventEdge，只读这份冻好的数据（Q1-A）。
        /// </summary>
        public EventGraphView BuildView(EventRuntime runtime, in EventContext ctx,
                                        Func<string, CardData> lookupCard)
        {
            if (runtime == null) return null;

            EventNode node = _catalog.Find(runtime.CurrentNodeId);
            CardData[] resolved = ResolvePlacements(runtime, lookupCard);

            var view = new EventGraphView
            {
                NodeId = runtime.CurrentNodeId,
                Card = node != null ? node.Card : (runtime.Path.Current != null ? runtime.Path.Current.Card : null),
                NodeLabel = node != null ? node.DisplayName : null,
                ResponseLocked = runtime.ResponseLocked,
                // ★ 默认按"链尾"处理：节点查找失败（图被改坏）时 UI 该显示收尾，而不是一片空白。
                //   正常节点在下面 if (node != null) 里会被重新算一遍。
                IsChainEnd = true,
            };

            var slotViews = new List<EventSlotView>();
            var edgeViews = new List<EventEdgeView>();

            if (node != null)
            {
                Dictionary<int, string> filled = runtime.FilledSlots(resolved);

                // 槽位
                for (int i = 0; i < node.Slots.Count; i++)
                {
                    EventSlot slot = node.Slots[i];
                    var sv = new EventSlotView
                    {
                        Index = slot.Index,
                        Label = slot.Label,
                        Optional = slot.Optional,
                        Requirement = EventEvaluator.DescribeSlot(slot),
                    };
                    for (int j = 0; j < runtime.Placements.Count; j++)
                    {
                        EventSlotPlacement p = runtime.Placements[j];
                        if (p.SlotIndex != slot.Index) continue;
                        sv.FilledCardDataId = p.CardDataId;
                        sv.FilledCard = resolved[j];
                        break;
                    }
                    slotViews.Add(sv);
                }

                // 箭头：回应锁定后才算"亮"，并且用已填槽位参与判定（Q5-A）
                for (int i = 0; i < node.Edges.Count; i++)
                {
                    EventEdge edge = node.Edges[i];
                    EventNode to = _catalog.Find(edge.ToNodeId);
                    var ev = new EventEdgeView
                    {
                        Index = i,
                        Label = edge.Label,
                        ToNodeId = edge.ToNodeId,
                        ToCard = to != null ? to.Card : null,
                        IsFallback = edge.IsFallback,
                    };

                    if (!runtime.ResponseLocked)
                    {
                        ev.Available = false;
                        ev.BlockedReason = "先回应这个事件。";
                    }
                    else if (EventEvaluator.IsEdgeLit(node.Edges, edge, ctx, filled))
                    {
                        ev.Available = true;
                    }
                    else if (edge.IsFallback && EventEvaluator.IsEdgeAvailable(edge, ctx, filled))
                    {
                        // 兜底箭头自己可行，只是"还有别的路亮着"，所以没被点亮。
                        // ★ 这种要跟"条件不满足"区分开，否则玩家看不出兜底为什么灰着。
                        ev.Available = false;
                        ev.BlockedReason = "还有别的发展可走。";
                    }
                    else
                    {
                        ev.Available = false;
                        ev.BlockedReason = "条件不满足。";
                    }
                    edgeViews.Add(ev);
                }

                view.SlotsSatisfied = AllRequiredSlotsFilled(node, runtime);

                // 链尾判定：没有出边 ⇒ 一定是链尾；回应已锁定 ⇒ 用条件判（和发奖励的判据一致）。
                // ★ 未回应时不按条件判：槽位还没填，什么箭头都不亮，按条件判会把"有路"误判成"链尾"。
                view.IsChainEnd = node.Edges == null || node.Edges.Count == 0
                                  || (runtime.ResponseLocked && IsAtChainEnd(runtime, ctx, resolved));
            }

            view.Slots = slotViews;
            view.Edges = edgeViews;
            view.History = runtime.Path.Steps;
            return view;
        }

        /// <summary>当前节点的必填槽位是不是都填了。</summary>
        public static bool AllRequiredSlotsFilled(EventNode node, EventRuntime runtime)
        {
            if (node == null || node.Slots == null) return true;
            for (int i = 0; i < node.Slots.Count; i++)
            {
                EventSlot slot = node.Slots[i];
                if (slot.Optional) continue;
                bool found = false;
                for (int j = 0; j < runtime.Placements.Count; j++)
                {
                    EventSlotPlacement p = runtime.Placements[j];
                    if (p.SlotIndex == slot.Index) { found = true; break; }
                }
                if (!found) return false;
            }
            return true;
        }
    }
}
