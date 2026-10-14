// =============================================================================
// EventCatalog.cs - T10 事件图的总表（ScriptableObject）
//
// 【是什么】所有剧情节点（EventNode）装在一个资产里，箭头靠 id 互相指。
//
// 【为什么装在一个资产里而不是每个节点一个文件】
//   箭头是按 id 找人的（EventEdge.ToNodeId）。节点分散在几十个 .asset 里时，
//   改一个 id、删一个文件，别处的箭头就静默悬空了 —— 而且要到运行时走到那一步
//   才会发现。装在一个资产里，"这个 id 到底存不存在"是可以在编辑器里一次查完的。
//
// 【校验】Validate() 会把整张图查一遍：悬空箭头、重复 id、一个节点的箭头
//   指向自己（自环）、入口节点为 0 个、槽位下标越界……全部只**报告**不抛异常，
//   因为策划配到一半就要能保存（配完才校验得动）。
//   配套菜单：Snowrail → 事件系统调试 里的「打印当前节点的槽位与箭头」。
//
// 【运行时怎么用】EventSystem 通过 Find(id) / Entries 拿节点；本类不持有运行时状态。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Events
{
    /// <summary>一张事件图：全部剧情节点 + 按 id 的索引。</summary>
    [CreateAssetMenu(fileName = "EventCatalog", menuName = "Snowrail/Event Catalog", order = 11)]
    public sealed class EventCatalog : ScriptableObject
    {
        [Header("节点")]
        [Tooltip("全部剧情节点。箭头（EventEdge.ToNodeId）按 Id 指向这里的节点。")]
        [SerializeField] private List<EventNode> _nodes = new List<EventNode>();

        // 索引是惰性建的：策划改完资产（OnValidate）就丢掉重建。
        [System.NonSerialized] private Dictionary<string, EventNode> _byId;
        [System.NonSerialized] private List<EventNode> _entries;

        /// <summary>全部节点（含入口与非入口）。</summary>
        public IReadOnlyList<EventNode> Nodes => _nodes;

        /// <summary>
        /// 往目录里加一个节点（加完丢索引，下次访问重建）。
        /// ★ 只给"运行时兜底目录"用：牌库里没有对应节点图时，EventSystem 会临时合成
        ///   一条"只有一张牌、走到头就结束"的图，好让没有配图的工程也能跑起来。
        ///   策划要加节点请直接在 EventCatalog 资产里配，不要走这个方法。
        /// </summary>
        public void AddNode(EventNode node)
        {
            if (node == null) return;

            _nodes.Add(node);
            _byId = null;        // 丢索引，下次 Find/Entries 重建
            _entries = null;
        }

        /// <summary>按 id 取节点。找不到返回 null —— ★ 不在这里兜底成"第一个节点"。</summary>
        public EventNode Find(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return null;
            EnsureIndex();
            return _byId.TryGetValue(nodeId, out var node) ? node : null;
        }

        /// <summary>
        /// 可以作为链起点的节点（<see cref="EventNode.IsEntry"/> = true）。
        /// 丙（探险节点）与甲（行驶突发）开链时从这里挑。
        /// </summary>
        public IReadOnlyList<EventNode> Entries
        {
            get
            {
                EnsureIndex();
                return _entries;
            }
        }

        private void EnsureIndex()
        {
            if (_byId != null) return;

            _byId = new Dictionary<string, EventNode>();
            _entries = new List<EventNode>();

            for (int i = 0; i < _nodes.Count; i++)
            {
                EventNode node = _nodes[i];
                if (node == null || string.IsNullOrEmpty(node.Id)) continue;

                // 重复 id：先出现的赢，并让 Validate() 去报错（运行时静默容忍，别崩）。
                if (!_byId.ContainsKey(node.Id)) _byId.Add(node.Id, node);

                if (node.IsEntry) _entries.Add(node);
            }
        }

        private void OnValidate()
        {
            // 编辑器里改了字段就丢索引，下次访问重建。
            _byId = null;
            _entries = null;
        }

        // =====================================================================
        //  校验
        // =====================================================================

        /// <summary>
        /// 把整张图查一遍，返回所有问题（人话）。没有问题时返回空表。
        /// 只报告，不抛异常、不改数据 —— 策划配到一半也要能存盘。
        /// </summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            var seenIds = new HashSet<string>();

            for (int i = 0; i < _nodes.Count; i++)
            {
                EventNode node = _nodes[i];
                string where = node == null || string.IsNullOrEmpty(node.Id)
                    ? $"第 {i} 个节点"
                    : $"节点 «{node.Id}»";

                if (node == null)
                {
                    problems.Add($"第 {i} 个节点是空引用。");
                    continue;
                }

                if (string.IsNullOrEmpty(node.Id))
                {
                    problems.Add($"第 {i} 个节点没有 Id。");
                }
                else if (!seenIds.Add(node.Id))
                {
                    problems.Add($"{where}：Id 重复（箭头会指向先出现的那个，容易出怪事）。");
                }

                if (node.Card == null)
                    problems.Add($"{where}：没有配事件牌（Card）。");

                ValidateSlots(node, where, problems);
                ValidateEdges(node, where, problems);
            }

            if (_entries == null || _entries.Count == 0)
            {
                // 索引可能还没建（Validate 在 OnValidate 之后被调），这里现数一遍。
                bool anyEntry = false;
                for (int i = 0; i < _nodes.Count; i++)
                {
                    if (_nodes[i] != null && _nodes[i].IsEntry) { anyEntry = true; break; }
                }
                if (!anyEntry) problems.Add("整张图没有入口节点（没有任何节点勾了 IsEntry），StartChain 无从开始。");
            }

            return problems;
        }

        private static void ValidateSlots(EventNode node, string where, List<string> problems)
        {
            if (node.Slots == null) return;
            for (int i = 0; i < node.Slots.Count; i++)
            {
                EventSlot slot = node.Slots[i];
                if (slot == null)
                {
                    problems.Add($"{where}：第 {i} 个槽位是空引用。");
                    continue;
                }
                if (slot.Index != i)
                {
                    problems.Add($"{where}：第 {i} 个槽位的 Index 是 {slot.Index}，应该等于它在表里的位置（箭头按下标找槽位）。");
                }
                if (slot.AcceptsCardIds != null && slot.AcceptsCardIds.Count > 0
                    && slot.AcceptsKinds != null && slot.AcceptsKinds.Count > 0)
                {
                    problems.Add($"{where} 槽位 {i}：同时按「图纸 id」和「种类」限制。两者是**或**关系，"
                                 + "同时填等于放宽而不是收紧，确认是不是你想要的。");
                }
            }
        }

        private static void ValidateEdges(EventNode node, string where, List<string> problems)
        {
            if (node.Edges == null) return;
            for (int i = 0; i < node.Edges.Count; i++)
            {
                EventEdge edge = node.Edges[i];
                if (edge == null)
                {
                    problems.Add($"{where}：第 {i} 根箭头是空引用。");
                    continue;
                }

                if (string.IsNullOrEmpty(edge.ToNodeId))
                {
                    problems.Add($"{where}：第 {i} 根箭头没有填目标节点。");
                }
                else if (edge.ToNodeId == node.Id)
                {
                    problems.Add($"{where}：第 {i} 根箭头指向自己（自环），链会原地打转。");
                }

                if (edge.RequiredSlotIndex >= 0)
                {
                    int slotCount = node.Slots != null ? node.Slots.Count : 0;
                    if (edge.RequiredSlotIndex >= slotCount)
                    {
                        problems.Add($"{where}：第 {i} 根箭头要求槽位 {edge.RequiredSlotIndex}，"
                                     + $"但本节点只有 {slotCount} 个槽位。");
                    }
                }

                if (!string.IsNullOrEmpty(edge.RequiredCardId) && edge.RequiredSlotIndex < 0)
                {
                    problems.Add($"{where}：第 {i} 根箭头填了「必须放这张牌」，但没指定槽位（RequiredSlotIndex = -1），"
                                 + "这个限制不会生效。");
                }
            }
        }

        // =====================================================================
        //  编辑期辅助
        // =====================================================================

        /// <summary>
        /// 从某个入口节点出发，能不能走到 <paramref name="targetId"/>。
        /// 给"这条链通不通"的编辑器检查用（防御配错造成的死路）。
        /// </summary>
        public bool CanReach(string fromId, string targetId, int maxDepth = 64)
        {
            if (string.IsNullOrEmpty(fromId) || string.IsNullOrEmpty(targetId)) return false;
            if (fromId == targetId) return true;

            var visited = new HashSet<string>();
            var queue = new Queue<string>();
            queue.Enqueue(fromId);

            int guard = 0;
            while (queue.Count > 0 && guard++ < maxDepth * 64)
            {
                string current = queue.Dequeue();
                if (!visited.Add(current)) continue;

                EventNode node = Find(current);
                if (node == null || node.Edges == null) continue;

                for (int i = 0; i < node.Edges.Count; i++)
                {
                    EventEdge e = node.Edges[i];
                    if (e == null || string.IsNullOrEmpty(e.ToNodeId)) continue;
                    if (e.ToNodeId == targetId) return true;
                    queue.Enqueue(e.ToNodeId);
                }
            }

            return false;
        }
    }
}
