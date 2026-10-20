// =============================================================================
// EventGraphView.cs - T10 给 UI 的「只读图视图」（★ 纯数据，没有逻辑）
//
// 【为什么单独抽出来】T10 只负责逻辑，画箭头归 T6（用户拍板 Q1-A）。
//   但 T6 要画箭头，必须能拿到"现在这张牌后面有哪几根箭头、每根亮不亮、
//   每个槽位要什么牌"——这些都是事件系统内部才知道的事。
//   所以 T10 的职责边界是：**把图画成一份纯数据交出去，自己不画。**
//
// 【为什么不做成接口方法返回一堆参数】T6 每帧/每次 Changed 都要重画，
//   如果每次现算，等于每帧把条件求值跑一遍。这里的做法是：
//   EventSystem 在状态变化时算一次，把结果冻成这个结构，UI 拿到的就是快照。
//
// 【谁是消费者】T6 的 IUISystem 实现、以及（在 T6 就位之前）T10 自己的
//   OnGUI 调试面板 / Console 日志。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>一根箭头在 UI 上的样子。</summary>
    public struct EventEdgeView
    {
        /// <summary>箭头的下标（在当前节点的 Edges 里的位置）。UI 回传时用它。</summary>
        public int Index;

        /// <summary>箭头上的文字（可能为空）。</summary>
        public string Label;

        /// <summary>指向的节点 id。</summary>
        public string ToNodeId;

        /// <summary>指向节点出示的事件牌（UI 要画下一张牌的缩略图时用）。</summary>
        public CardData ToCard;

        /// <summary>这根箭头现在亮不亮（条件满足 + 槽位已填）。</summary>
        public bool Available;

        /// <summary>不亮的原因（人话，给 UI 做 tooltip）；亮着时为 null。</summary>
        public string BlockedReason;

        /// <summary>是不是兜底箭头（其它都没亮时才走）。</summary>
        public bool IsFallback;
    }

    /// <summary>一个回应槽位在 UI 上的样子。</summary>
    public struct EventSlotView
    {
        /// <summary>槽位下标。UI 把牌拖进来时回传这个值（<see cref="EventSlotPlacement.SlotIndex"/>）。</summary>
        public int Index;

        /// <summary>槽位提示文字。</summary>
        public string Label;

        /// <summary>可以空着吗。</summary>
        public bool Optional;

        /// <summary>要求的牌说成人话（"任意手牌" / "物品牌" / "card_bandage"）。</summary>
        public string Requirement;

        /// <summary>已经放进这个槽位的牌（图纸 id）；没放时为 null。</summary>
        public string FilledCardDataId;

        /// <summary>已经放进这个槽位的牌（图纸，UI 画缩略图用）。</summary>
        public CardData FilledCard;
    }

    /// <summary>
    /// 一张事件牌在 UI 上的完整样子：它自己、它的槽位、它的出边。
    /// ★ 这是 T10 与 T6 之间的全部契约。
    /// </summary>
    public sealed class EventGraphView
    {
        /// <summary>当前节点的 id。</summary>
        public string NodeId;

        /// <summary>当前节点出示的事件牌。</summary>
        public CardData Card;

        /// <summary>节点标题（策划在节点上写的 Label，可能为空）。</summary>
        public string NodeLabel;

        /// <summary>这张牌旁边的回应槽位（按 Index 排序）。空表 = 不需要回应。</summary>
        public IReadOnlyList<EventSlotView> Slots = System.Array.Empty<EventSlotView>();

        /// <summary>从这张牌指出去的箭头。空表 = 链尾（回应完就发奖励收尾）。</summary>
        public IReadOnlyList<EventEdgeView> Edges = System.Array.Empty<EventEdgeView>();

        /// <summary>槽位是不是都满足了（满足 = 箭头该亮了）。</summary>
        public bool SlotsSatisfied;

        /// <summary>玩家的回应是不是已经被锁定（每个节点只能回应一次）。</summary>
        public bool ResponseLocked;

        /// <summary>
        /// 当前节点是不是**链尾**（再往下就没了，该收尾发奖励）。
        /// ★ UI 不要再自己拿 <c>Edges.Count == 0</c> 判 —— 那个不考虑条件，
        ///   而引擎真正判链尾用的是 <see cref="EventEngine.IsAtChainEnd"/>（会考虑条件）。
        /// 规则：没有出边 ⇒ 一定是链尾；回应已锁定 ⇒ 用条件判（与引擎一致）。
        /// 未回应时不能按条件判（槽位还没填，什么箭头都不亮），所以只看有没有出边。
        /// </summary>
        public bool IsChainEnd;

        /// <summary>要走过的那根箭头由哪个槽位解锁；-1 = 不需要槽位。供 UI 画"从槽位到箭头的连线"。</summary>
        public int PendingEdgeSlotIndex = -1;

        /// <summary>已经走过的那条路（只读快照），UI 画"走过的线"用。</summary>
        public IReadOnlyList<EventStep> History = System.Array.Empty<EventStep>();
    }
}
