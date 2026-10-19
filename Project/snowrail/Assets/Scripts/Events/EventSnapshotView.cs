// =============================================================================
// EventSnapshotView.cs - 一条事件的「只读快照」（给人看的那一面）
//
// 【它是什么】把内部的 EventRuntime（可变状态）翻成 UI 要读的那几个字段。
//   EventRuntime 才是唯一的状态持有者；本类**不持有任何自己的状态**，
//   每次 ActiveEvents / Focused / 读的时候现建一个，用完就扔。
//   IEventSnapshot 的文档也是这么要求的（"不要跨帧缓存，状态由系统持有"）。
//
// 【为什么要有这一层，而不是让 EventRuntime 直接实现 IEventSnapshot】
//   EventRuntime 住在 Model/ 里，那一层的规矩是"零 Unity 依赖、能在 dotnet 里
//   被断言"（工具/T10/EventGraphSelfTest）。IEventSnapshot 用的是旧的
//   EventInstance 口径（下面 StepIndex/StepCount 那两条），属于"对外展示"，
//   不该反向污染模型层。多一个 60 行的翻译类，换模型层保持干净，划算。
//
// 【为什么这个文件以前叫 EventInstance.cs】老版本这里是一个 111 行的
//   internal sealed class EventInstance，既当状态又当快照。现在状态搬去了
//   EventRuntime，这一份只剩下"翻译"，类名跟着改成了 EventSnapshotView。
//
// ★ StepIndex / StepCount 的口径变了（重要）：
//   老版本在发布瞬间就把整条链拼死成一个 List<CardData>，所以 StepCount 是
//   "这条链一共几张"。节点图里**根本不存在**这个总数——走哪根箭头由回应结果
//   决定——所以这里改成：StepIndex = 当前走到第几步（从 0 起），
//   StepCount = 目前为止已经走过几步（= StepIndex + 1）。
//   想画"后面还有几条路"请读 EventGraphView（槽位 + 箭头），不要读这两个数。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>把 <see cref="EventRuntime"/> 翻成 UI 只读字段的翻译层。无状态、可随时重建。</summary>
    internal sealed class EventSnapshotView : IEventSnapshot
    {
        private readonly EventRuntime _runtime;

        internal EventSnapshotView(EventRuntime runtime)
        {
            _runtime = runtime;
        }

        /// <summary>被翻译的那条事件（EventSystem 内部自己用，不暴露给 UI）。</summary>
        internal EventRuntime Runtime => _runtime;

        /// <inheritdoc />
        public string InstanceId => _runtime.InstanceId;

        /// <inheritdoc />
        public CardData Blueprint => _runtime.BlueprintCard;

        /// <inheritdoc />
        public EventStatus Status => _runtime.Status;

        /// <inheritdoc />
        public CardData CurrentCard
        {
            get
            {
                // 进了奖励阶段 / 已结算就没有"当前事件牌"了（老 EventInstance 也是这个口径）。
                if (_runtime.Status == EventStatus.RewardsOffered || _runtime.Status == EventStatus.Resolved)
                    return null;

                EventStep current = _runtime.Path.Current;
                return current != null ? current.Card : _runtime.BlueprintCard;
            }
        }

        /// <inheritdoc />
        /// <remarks>★ 口径见文件头：这是"走到第几步"，不是"第几张 / 一共几张"。</remarks>
        public int StepIndex => _runtime.Path.Count > 0 ? _runtime.Path.Count - 1 : 0;

        /// <inheritdoc />
        /// <remarks>★ 口径见文件头：节点图没有"一共几张"，这里给的是已经走过的步数。</remarks>
        public int StepCount => _runtime.Path.Count;

        /// <inheritdoc />
        public string SourceNodeId => _runtime.SourceNodeId;

        /// <inheritdoc />
        public IReadOnlyList<CardData> OfferedRewards => _runtime.PendingRewards;

        /// <inheritdoc />
        public float AgeSeconds => _runtime.AgeSeconds;

        /// <inheritdoc />
        public float TimeToLive => _runtime.TimeToLive;

        /// <inheritdoc />
        public float RemainingSeconds => _runtime.RemainingSeconds;
    }
}
