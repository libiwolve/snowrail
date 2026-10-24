// =============================================================================
// EventDeckConfig.cs - T10 事件系统的牌池配置资产
//
// 为什么单独抽成 ScriptableObject：原先 4 个牌池是挂在场景里的 EventSystem
// 组件上的，改造后 EventSystem 变成普通类（没有 Inspector），配置就必须有个
// 资产来承载。资产可以在多个场景之间复用，也便于策划单独维护。
//
// 用法：Project 面板右键 → Create → Snowrail/Event Deck，
//       生成的 .asset 放到 Assets/Resources/EventData/EventDeck.asset —— 那是全局默认牌库的位置，
//       进 Play 时由 GameManager 挂上的 EventSystem 自动加载，不需要往任何场景里挂东西。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>
    /// 事件系统全部牌池的静态配置（事件牌 / 停车动作牌 / 回应动作牌 / 奖励牌）。
    /// 只读容器：运行时不要修改这些列表。
    /// </summary>
    [CreateAssetMenu(fileName = "EventDeck", menuName = "Snowrail/Event Deck", order = 10)]
    public sealed class EventDeckConfig : ScriptableObject
    {
        [Header("Event pool")]
        [Tooltip("Kind = Event 的节点事件牌；空 AllowedRegions / AllowedTerrains 表示不限。")]
        [SerializeField] private List<CardData> _eventCards = new List<CardData>();

        [Tooltip("停车后提供给玩家的动作牌，只接受 Kind = Action。")]
        [SerializeField] private List<CardData> _stopActionCards = new List<CardData>();

        [Tooltip("事件链回应时插入临时手牌的 Action 牌；每次回应后回收，再为下一张事件重新插入。")]
        [SerializeField] private List<CardData> _responseActionCards = new List<CardData>();

        [Tooltip("事件回应完成后提供的奖励牌，最多展示前三张有效且不重复的牌。")]
        [SerializeField] private List<CardData> _rewardCards = new List<CardData>();

        // 空列表常量，避免属性在字段为 null 时返回 null 给调用方。
        private static readonly List<CardData> Empty = new List<CardData>();

        /// <summary>节点事件牌池（Kind = Event）。</summary>
        public IReadOnlyList<CardData> EventCards => _eventCards ?? Empty;

        /// <summary>停车动作牌池（Kind = Action）。</summary>
        public IReadOnlyList<CardData> StopActionCards => _stopActionCards ?? Empty;

        /// <summary>事件链回应用的临时动作牌池。</summary>
        public IReadOnlyList<CardData> ResponseActionCards => _responseActionCards ?? Empty;

        /// <summary>事件链奖励牌池。</summary>
        public IReadOnlyList<CardData> RewardCards => _rewardCards ?? Empty;
    }
}
