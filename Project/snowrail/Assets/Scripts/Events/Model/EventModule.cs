// =============================================================================
// EventModule.cs - 三类模块的公共基类 + 三个子类（纯 POCO，零 Unity 依赖）
//
// 【为什么把旧的 EventNode 拆成三类】
//   旧 EventNode 一个类同时承担「打牌 + 槽位 + 奖励 + 出边」四件事，
//   导致"奖励什么时候发""槽位什么时候有效"全靠 if-else 猜。
//   拆开之后：一次只做一件事，什么时候等玩家由模块类型决定。
//
//     事件节点 EventNode      打出一张牌        → 等玩家点「继续」
//     回应需求 ResponseDemand  给出槽位          → 等玩家放牌
//     结算节点 Settlement      发奖 / 给惩罚     → 等玩家选牌
//
// 【跳转是所有模块共有的，不写进某个模块的名字里】
//   三者都用基类的 Exits（出口集合），不是"结算和跳转"。
//
// 【★ 命名空间是过渡状态】
//   旧模型仍有 Snowrail.Events.EventNode（.asset 时代的那套），
//   新模型放在 Snowrail.Events.Model 里，避免同名冲突。
//   接线完成、旧文件删除后，这里会并回 Snowrail.Events。
// =============================================================================
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>模块类型。JSON 里的 <c>"kind"</c> 就映射到它。</summary>
    public enum ModuleKind
    {
        /// <summary>事件节点：打出一张牌。</summary>
        Node = 0,

        /// <summary>回应需求：给出槽位，玩家必须回应。</summary>
        Demand = 1,

        /// <summary>结算节点：发奖 / 给惩罚。</summary>
        Settlement = 2,
    }

    /// <summary>
    /// 模块公共部分：id、出口集合、三段效果、自己的寄存器声明。
    /// ★ 绝不在这里存运行期状态（同一个剧情可以同时跑出多条事件）。
    /// </summary>
    public abstract class EventModule
    {
        /// <summary>剧情内唯一的 id（如 <c>NOD-bush-find</c>）。出口（<see cref="ModuleExit.ToModuleId"/>）靠它找人。</summary>
        public string Id;

        /// <summary>编辑器 / 日志里的名字，例如「野猪」。留空则显示 <c>#id</c>。</summary>
        public string Label;

        /// <summary>出口集合。空表 = 剧情在这一站结束。</summary>
        public List<ModuleExit> Exits = new List<ModuleExit>();

        /// <summary>进入本模块时执行（有序、后者覆盖前者）。</summary>
        public List<EventEffect> OnEnter = new List<EventEffect>();

        /// <summary>玩家完成本模块的动作之后执行（有序）。</summary>
        public List<EventEffect> OnResolve = new List<EventEffect>();

        /// <summary>
        /// 本模块自己的寄存器**声明与初值**。
        /// ★ 运行期不会写这里 —— 进模块时复制一份到 EventRuntime.ModuleVars。
        /// </summary>
        public VarSet Vars = new VarSet();

        public abstract ModuleKind Kind { get; }

        public bool IsValid => !string.IsNullOrEmpty(Id);

        /// <summary>没有出口 ⇒ 剧情末端（正常终止 T1）。</summary>
        public bool IsTerminal => Exits == null || Exits.Count == 0;

        public bool HasExits => !IsTerminal;

        public string DisplayName =>
            !string.IsNullOrEmpty(Label) ? Label : Id;
    }

    /// <summary>事件节点：打出**一张**牌，然后等玩家点「继续」。最薄的模块。</summary>
    public sealed class EventNode : EventModule
    {
        /// <summary>
        /// 出示的卡牌 id。★ 只是标识符：不占手牌、不进弃牌堆，载入时经 CardCatalog 解析成 CardData。
        /// 可空 = 纯文字节点（留给以后做旁白）。
        /// </summary>
        public string Card;

        /// <summary>可选的阅读停顿；旧剧情缺省仍自动推进。</summary>
        public bool WaitForContinue;

        /// <summary>可选角色对白。使用现有字幕通道，即使尚未录音也能打断旧对话。</summary>
        public string Dialogue;

        /// <summary>可选配音编号，来自 AudioCueCatalog；留空使用卡牌自身的 Voice。</summary>
        public string VoiceCue;

        public override ModuleKind Kind => ModuleKind.Node;

        public bool HasCard => !string.IsNullOrEmpty(Card);
    }

    /// <summary>回应需求：给出槽位，玩家必须回应（可以空回应）。</summary>
    public sealed class ResponseDemand : EventModule
    {
        public string ResponseCondition;
        public string ResponseFailure;
        /// <summary>
        /// 槽位表。★ 沿用旧模型：<c>EventSlot.Index</c> 必须等于它在表里的位置，
        /// 因为 <c>EventSlotPlacement.SlotIndex</c> 按 Index 回填。
        /// </summary>
        public List<Snowrail.Events.EventSlot> Slots = new List<Snowrail.Events.EventSlot>();

        /// <summary>
        /// 进本模块时插给玩家的**临时行动牌**（卡牌 id）。
        /// ★ 唯一来源：不写就是没有（不再有全局池兜底）；离开模块自动收回。
        /// </summary>
        public List<string> TempCards = new List<string>();

        /// <summary>进入回应时按当前剧情状态提供的动作；已完成的动作可以不再发放。</summary>
        public List<TemporaryCardRule> TempCardRules = new List<TemporaryCardRule>();

        /// <summary>展示或借用后归还的物品牌。缺省仍沿用原来的出牌行为。</summary>
        public List<string> ReturnCards = new List<string>();

        public override ModuleKind Kind => ModuleKind.Demand;

        public bool HasSlots => Slots != null && Slots.Count > 0;
    }

    public sealed class TemporaryCardRule
    {
        public string Card;
        public string Condition;
    }

    /// <summary>结算节点：把候选牌摊开，玩家按 MinPick / MaxPick 选。</summary>
    public sealed class Settlement : EventModule
    {
        /// <summary>可选：跨事件实例的一次性奖励身份。成功收到整组牌后才记录。</summary>
        public string RewardClaimId;
        /// <summary>一栏或多栏（例如"至多 2 张奖励 + 恰好 1 张惩罚"）。</summary>
        public List<SettlementOffer> Offers = new List<SettlementOffer>();

        public override ModuleKind Kind => ModuleKind.Settlement;

        public bool HasOffers => Offers != null && Offers.Count > 0;
    }
}
