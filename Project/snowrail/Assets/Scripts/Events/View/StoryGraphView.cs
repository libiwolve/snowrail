// =============================================================================
// StoryGraphView.cs - 给 UI 的只读快照（纯数据，没有逻辑）
//
// 【为什么单独一层】UI 不碰 EventStory / EventModule / ModuleExit，只读这份冻好的数据。
//   这样换引擎、换存档格式、加表达式，都不会牵动 UI。
//
// 【和旧 EventGraphView 的关系】旧的是"节点 + 箭头"，新的是"模块 + 出口 + 结算栏"。
//   两套暂时并存：旧的给现在的牌桌用，新的等 P0-6/P0-7 接线后取代它。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>一条出口在 UI 上的样子。</summary>
    public struct StoryExitView
    {
        public string ToModuleId;
        public string Label;

        /// <summary>指向模块出示的牌 id（只有事件节点才有；UI 自己 LookupCard 找资源）。</summary>
        public string ToCardId;

        /// <summary>相对权重（不是百分比）。</summary>
        public float Weight;

        /// <summary>现在能不能走（本模块尚未完成 / 条件不成立时为 false）。</summary>
        public bool Available;

        /// <summary>兜底出口：只在没有普通出口时引擎内部使用，UI 不应把它当成玩家选项。</summary>
        public bool IsFallback;

        /// <summary>走不了的原因（人话，可直接当 tooltip）。能走时为 null。</summary>
        public string BlockedReason;
    }

    /// <summary>一个槽位在 UI 上的样子。</summary>
    public struct StorySlotView
    {
        public int Index;
        public string Label;
        public bool Optional;

        /// <summary>要求说成人话（"任意手牌" / "物品牌" / "card_bandage"）。</summary>
        public string Requirement;

        /// <summary>已经放进来的牌（图纸 id）；没放为 null。</summary>
        public string FilledCardDataId;

        public string[] AcceptsCardIds;
        public CardKind[] AcceptsKinds;

        public bool Accepts(CardData card)
        {
            if (card == null) return false;
            bool hasIds = AcceptsCardIds != null && AcceptsCardIds.Length > 0;
            bool hasKinds = AcceptsKinds != null && AcceptsKinds.Length > 0;
            if (!hasIds && !hasKinds) return true;
            if (hasIds)
            {
                for (int i = 0; i < AcceptsCardIds.Length; i++)
                    if (AcceptsCardIds[i] == card.Id) return true;
            }
            if (hasKinds)
            {
                for (int i = 0; i < AcceptsKinds.Length; i++)
                    if (AcceptsKinds[i] == card.Kind) return true;
            }
            return false;
        }
    }

    /// <summary>结算节点里的一栏。</summary>
    public struct StoryOfferView
    {
        public SettlementKind Kind;
        public string[] CardIds;
        public int MinPick;
        public int MaxPick;
        public bool AllOrNone;
    }

    /// <summary>一条事件当前这一帧的全部 UI 数据。</summary>
    public sealed class StoryGraphView
    {
        public string ModuleId;
        public ModuleKind Kind;

        /// <summary>模块标题（策划写的 Label，可能为空）。</summary>
        public string ModuleLabel;

        /// <summary>事件节点出示的卡牌 id（其它模块为 null）。UI 自己 LookupCard 找贴图/模型。</summary>
        public string CardId;
        public string Dialogue;
        public string VoiceCue;

        // 沙盘地点绑定（探险事件为空）。
        public bool HasEventPlace;
        public string EventWorldId;
        public string EventPlaceId;
        public string EventSourceKind;
        public string EventSourceKey;
        public string EventKnowledge;
        public float EventPlaceX;
        public float EventPlaceY;
        public float EventPlaceZ;

        public IReadOnlyList<StorySlotView> Slots = Array.Empty<StorySlotView>();
        public IReadOnlyList<StoryExitView> Exits = Array.Empty<StoryExitView>();
        public IReadOnlyList<StoryOfferView> Offers = Array.Empty<StoryOfferView>();
        public IReadOnlyList<string> ReturnCards = Array.Empty<string>();

        /// <summary>本模块是不是已经完成过一次玩家动作。</summary>
        public bool ResponseLocked;

        /// <summary>本模块没有出口（剧情末端）。</summary>
        public bool IsTerminal;

        /// <summary>走过的路（只读，给牌桌画"走过的线"）。</summary>
        public IReadOnlyList<StoryStep> History = Array.Empty<StoryStep>();

        public int StepCount;
    }
}
