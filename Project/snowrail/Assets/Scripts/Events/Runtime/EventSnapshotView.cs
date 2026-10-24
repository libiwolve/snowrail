// =============================================================================
// EventSnapshotView.cs - IEventSnapshot 的实现（包一条 StoryRuntime）
//
// 【为什么不直接暴露 StoryRuntime】IEventSnapshot 是给 UI 的**只读**契约：
//   UI 不该拿到 Placements / VarSet / Story 这些能改的东西。
//   这一层只把"界面要画的那几个值"摊出来。
//
// 【Blueprint / CurrentCard 的语义变了】
//   旧模型：Blueprint = 发布时那张事件牌，CurrentCard = 当前节点那张牌。
//   新模型：**牌不再是事件身份**，所以
//     Blueprint  = 入口模块出示的牌（给事件列表画缩略图）
//     CurrentCard = 当前模块出示的牌（非事件节点时为 null）
//   两个都由 EventSystem 传进来（它才有 CardCatalog）。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;
using Snowrail.Events.Model;

namespace Snowrail.Events
{
    /// <summary>一条事件的只读快照。★ 不要跨帧缓存（每次访问 ActiveEvents 都会重建）。</summary>
    public sealed class EventSnapshotView : IEventSnapshot
    {
        private readonly StoryRuntime _runtime;
        private readonly CardData _blueprint;
        private readonly CardData _currentCard;

        public EventSnapshotView(StoryRuntime runtime, CardData blueprint, CardData currentCard)
        {
            _runtime = runtime;
            _blueprint = blueprint;
            _currentCard = currentCard;
        }

        public string InstanceId => _runtime != null ? _runtime.InstanceId : null;

        public CardData Blueprint => _blueprint;

        public EventStatus Status => _runtime != null ? _runtime.Status : EventStatus.Resolved;

        public CardData CurrentCard => _currentCard;

        /// <summary>当前走到第几步（从 0 起）。一步没走时为 -1。</summary>
        public int StepIndex => _runtime != null ? _runtime.StepCount - 1 : -1;

        public int StepCount => _runtime != null ? _runtime.StepCount : 0;

        /// <summary>来源节点 id（探险节点 / 停车点等，可为空）。★ 只记录，不参与逻辑。</summary>
        public string SourceNodeId => _runtime != null ? _runtime.SourceNodeId : null;

        /// <summary>★ P0 未接：奖励就地结算排在 P2，这里恒为空表。</summary>
        public IReadOnlyList<CardData> OfferedRewards => Array.Empty<CardData>();

        public float AgeSeconds => _runtime != null ? _runtime.AgeSeconds : 0f;

        public float TimeToLive => _runtime != null ? _runtime.TimeToLive : 0f;

        public float RemainingSeconds => _runtime != null ? _runtime.RemainingSeconds : -1f;
    }
}
