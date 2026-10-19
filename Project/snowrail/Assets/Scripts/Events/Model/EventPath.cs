// =============================================================================
// EventPath.cs - T10 "走过的那条路"的运行时记录（纯数据）
//
// 【是什么】一条事件链开起来之后，玩家实际走了哪些节点、每一步放了什么牌、
//   走的哪根箭头。EventSystem 把它挂在 EventInstance 上。
//
// 【为什么必须有】现有实现里链是"发布时拼死的 List<CardData>"，
//   所以它只需要 Index 一个数字。改成图之后，"走到哪"取决于玩家一路上
//   怎么回应，必须把走过的路记下来，否则：
//     · UI 画不出"已经走过的那条线"；
//     · 出了怪事没法复盘（日志只写得出一串 id，不知道当时为什么拐弯）。
//
// 【为什么这里也要保持无 UnityEngine 依赖】路径推进是纯逻辑
//   （谁指向谁、下一步能不能走），应该能被 dotnet 单独编译并断言。
//   卡片引用是 CardData（ScriptableObject）—— Core 里 CardData 本身就带
//   UnityEngine 依赖，所以本文件也不得不引用它；但**推进逻辑本身**不碰引擎 API。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>走过的第一步：到了哪个节点、放了什么牌、走了哪根箭头。</summary>
    [System.Serializable]
    public sealed class EventStep
    {
        /// <summary>这一步停在哪个节点（<see cref="EventNode.Id"/>）。</summary>
        public string NodeId;

        /// <summary>这个节点出示的事件牌（快照，节点被改掉也还能复盘）。</summary>
        public CardData Card;

        /// <summary>这一步玩家往各个槽位放了什么。空表 = 没回应（纯展示节点 / 空回应）。</summary>
        public List<EventSlotPlacement> Placements = new List<EventSlotPlacement>();

        /// <summary>离开这一步时走的哪根箭头（<see cref="EventEdge.Label"/> 或目标 id）。链尾为 null。</summary>
        public string TakenEdgeLabel;

        /// <summary>这一步是不是"空回应"（槽位一个都没填就往下走了）。</summary>
        public bool WasSkipped;

        /// <summary>进入这一步时的游戏时刻（复盘用；时间只由 GameManager 写，这里只是抄一份）。</summary>
        public float HourOfDay;
    }

    /// <summary>
    /// 一条链走过的那条路。★ 这是"这条事件现在在哪"的唯一真相来源。
    /// </summary>
    public sealed class EventPath
    {
        private readonly List<EventStep> _steps = new List<EventStep>();

        /// <summary>已经走过的每一步。<c>Steps[Count-1]</c> 是当前停的那个节点。</summary>
        public IReadOnlyList<EventStep> Steps => _steps;

        /// <summary>走到了第几步（= 已走步数）。0 = 还在起点之前。</summary>
        public int Count => _steps.Count;

        /// <summary>当前停在哪个节点。还没开始走时为 null。</summary>
        public EventStep Current => _steps.Count > 0 ? _steps[_steps.Count - 1] : null;

        /// <summary>踏上一步。</summary>
        public EventStep Push(string nodeId, CardData card, float hourOfDay)
        {
            var step = new EventStep
            {
                NodeId = nodeId,
                Card = card,
                HourOfDay = hourOfDay
            };
            _steps.Add(step);
            return step;
        }

        /// <summary>清空整条路（丢弃事件时用）。</summary>
        public void Clear()
        {
            _steps.Clear();
        }

        /// <summary>这条路去过哪些节点（校验/日志用）。</summary>
        public List<string> NodeIds()
        {
            var ids = new List<string>(_steps.Count);
            for (int i = 0; i < _steps.Count; i++) ids.Add(_steps[i].NodeId);
            return ids;
        }

        /// <summary>给日志用的一行摘要：如 <c>伤口恶化 →(用绷带) 感染</c>。</summary>
        public string Describe()
        {
            if (_steps.Count == 0) return "(还没开始)";

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _steps.Count; i++)
            {
                if (i > 0) sb.Append(" → ");
                sb.Append(_steps[i].NodeId);

                if (i < _steps.Count - 1 && !string.IsNullOrEmpty(_steps[i].TakenEdgeLabel))
                {
                    sb.Append('(').Append(_steps[i].TakenEdgeLabel).Append(')');
                }
            }
            return sb.ToString();
        }
    }
}
