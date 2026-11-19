// =============================================================================
// StoryRuntime.cs - 一条运行中事件的全部可变状态 + 走过的路
//
// 【三个概念别混】
//   内容 EventStory   只读共享（同一份剧情可以同时跑出多条事件）
//   实例 StoryRuntime 可变（本文件）
//   位置 当前位置     = Path.Current（**不要**另开一个 CurrentModuleId 字段）
//
// 【为什么位置放 Path 里】Path 顺手带了每步的牌、走的哪条出口、**当时的寄存器快照**，
//   回退（P3）必须靠它；另开一个 int 字段就会出现"字段和 Path 不一致"的 bug。
//
// 【和旧 EventRuntime 的区别】旧的是 string 节点 id + CardData 蓝图牌；
//   新的是 int 模块 id + 一份只读剧情引用 + 两级 Vars。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Events
{
    /// <summary>走过的一步：停在哪个模块、放了什么、走的是哪条出口。</summary>
    public sealed class StoryStep
    {
        /// <summary>停在哪个模块（<see cref="EventModule.Id"/>）。</summary>
public string ModuleId;

        /// <summary>模块类型（回退/重绘时不用再查剧情）。</summary>
        public ModuleKind Kind;

        /// <summary>这一步出示的牌（事件节点才有；UI 画走过的牌用，存 id 不存引用）。</summary>
        public string CardId;

        /// <summary>进入这一步时的游戏时刻。</summary>
        public float HourOfDay;

        /// <summary>这一步玩家放了什么牌（空表 = 空回应 / 事件节点点继续）。</summary>
        public List<Snowrail.Events.EventSlotPlacement> Placements =
            new List<Snowrail.Events.EventSlotPlacement>();

        /// <summary>离开这一步时走的哪条出口的名字（链尾为 null）。</summary>
        public string TakenExitLabel;

        /// <summary>
        /// 离开这一步时模块寄存器的快照。
        /// ★ 回退（P3）要"回到某模块并恢复当时的寄存器"，不能重算 ——
        ///   重进模块时 GameState 已经变了，重算结果不一样。
        /// </summary>
        public VarSet Registers;
    }

    /// <summary>一条事件实例。★ 绝不回写 <see cref="Story"/>（那份是共享模板）。</summary>
    public sealed class StoryRuntime
    {
        public readonly string InstanceId;
        public readonly string StoryId;
        public readonly EventStory Story;
        public readonly string SourceNodeId;

        // ── 沙盘地点绑定（只读；探险事件保持空）────────────────────────
        public bool HasEventPlace;
        public string EventWorldId;
        public string EventPlaceId;
        public string EventSourceKind;
        public string EventSourceKey;
        public string EventKnowledge;
        public float EventPlaceX;
        public float EventPlaceY;
        public float EventPlaceZ;

        // ── 生命周期（旧的 EventRuntime 也带着这几项）────────────────────
        //  Published  = 排队等玩家处理（★ 只有这一阶段累计无操作时间）
        //  Responding = 正在处理（全局唯一，占用手牌临时区）
        //  Resolved   = 已结算，宽限期后被清出列表
        public Snowrail.Events.EventStatus Status = Snowrail.Events.EventStatus.Published;

        /// <summary>无操作计时（秒）。只在 Published 阶段累加。</summary>
        public float IdleSeconds;

        /// <summary>从发布到现在经过的真实秒数（只用于显示）。</summary>
        public float AgeSeconds;

        /// <summary>已结算后停留的秒数（宽限期用）。</summary>
        public float ResolvedSeconds;

        /// <summary>存活时长（&lt;= 0 表示不过期）。</summary>
        public readonly float TimeToLive;

        /// <summary>还剩多少秒被清理；不过期返回 -1。</summary>
        public float RemainingSeconds => TimeToLive > 0f ? Math.Max(0f, TimeToLive - IdleSeconds) : -1f;

        /// <summary>该不该被清理：还在排队且无操作超时。</summary>
        public bool IsExpired =>
            Status == Snowrail.Events.EventStatus.Published && TimeToLive > 0f && IdleSeconds >= TimeToLive;

        /// <summary>补时间（只改计时，不做任何清理）。</summary>
        public void Advance(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;

            AgeSeconds += deltaSeconds;

            if (Status == Snowrail.Events.EventStatus.Published) IdleSeconds += deltaSeconds;
            else if (Status == Snowrail.Events.EventStatus.Resolved) ResolvedSeconds += deltaSeconds;
        }

        /// <summary>玩家碰了一下（聚焦 / 操作），无操作计时归零。</summary>
        public void Touch()
        {
            IdleSeconds = 0f;
        }

        /// <summary>剧情级状态：从 <c>Story.Vars</c> 复制一份，整条事件存活。</summary>
        public readonly VarSet StoryVars = new VarSet();

        /// <summary>当前模块的寄存器：进模块时按声明重建，离开即废。</summary>
        public readonly VarSet ModuleVars = new VarSet();

        private readonly List<StoryStep> _steps = new List<StoryStep>();

        /// <summary>走过的路。最后一步 = 当前位置。</summary>
        public IReadOnlyList<StoryStep> Steps => _steps;

        public int StepCount => _steps.Count;

        /// <summary>当前位置（没开始为 null）。</summary>
        public StoryStep Current => _steps.Count > 0 ? _steps[_steps.Count - 1] : null;

        /// <summary>当前模块 id；没开始返回 null。</summary>
        public string CurrentModuleId => Current != null ? Current.ModuleId : null;

        /// <summary>当前模块；找不到返回 null。</summary>
        public EventModule CurrentModule => Current != null ? Story.FindModule(CurrentModuleId) : null;

        /// <summary>本模块是否已经完成过一次玩家动作（回应 / 继续 / 选择）。</summary>
        public bool ResponseLocked { get; private set; }

        /// <summary>本次玩家动作放了什么（完成时记录，用于出口判定与快照）。</summary>
        public readonly List<Snowrail.Events.EventSlotPlacement> Placements =
            new List<Snowrail.Events.EventSlotPlacement>();

        /// <summary>
        /// 结算模块选中的卡牌 id（卡牌 id 全局唯一，所以不记栅号）。
        /// ★ 与 <see cref="Placements"/> 并列：一个装“放进槽位的牌”，一个装“结算选中的牌”。
        /// </summary>
        public readonly List<string> Picks = new List<string>();

        /// <summary>已经走过的模块数（含当前）。</summary>
        public int VisitedCount => _steps.Count;

        public StoryRuntime(string instanceId, EventStory story, string sourceNodeId, float timeToLive = 0f)
        {
            if (string.IsNullOrEmpty(instanceId)) throw new ArgumentException("事件实例 id 不能为空。", nameof(instanceId));
            if (story == null) throw new ArgumentNullException(nameof(story));

            InstanceId = instanceId;
            Story = story;
            StoryId = story.StoryId;
            SourceNodeId = sourceNodeId;
            TimeToLive = timeToLive;
            StoryVars.LoadFrom(story.Vars);
        }

        /// <summary>发布时写入沙盘地点；只读，不随模块推进变化。</summary>
        public void SetEventPlace(string worldId, string placeId, string sourceKind,
                                  string sourceKey, string knowledge, float x, float y, float z)
        {
            HasEventPlace = true;
            EventWorldId = worldId;
            EventPlaceId = placeId;
            EventSourceKind = sourceKind;
            EventSourceKey = sourceKey;
            EventKnowledge = knowledge;
            EventPlaceX = x;
            EventPlaceY = y;
            EventPlaceZ = z;
        }

        // ── 移动位置（只给 StoryEngine 调）──────────────────────────────

        /// <summary>进入一个模块：重建寄存器、清回应锁、推进一步。返回 false = 模块不存在。</summary>
        public bool EnterModule(string moduleId, float hourOfDay)
        {
            EventModule module = Story.FindModule(moduleId);
            if (module == null) return false;

            ModuleVars.LoadFrom(module.Vars);          // 寄存器按声明初值重建
            ResponseLocked = false;
            Placements.Clear();
            Picks.Clear();

            var node = module as EventNode;
            _steps.Add(new StoryStep
            {
                ModuleId = moduleId,
                Kind = module.Kind,
                CardId = node != null ? node.Card : null,
                HourOfDay = hourOfDay,
            });
            return true;
        }

        /// <summary>锁定本模块的玩家动作（空表 = 空回应 / 点继续）。</summary>
        public void LockResponse(IReadOnlyList<Snowrail.Events.EventSlotPlacement> placements)
        {
            Placements.Clear();
            if (placements != null)
            {
                for (int i = 0; i < placements.Count; i++) Placements.Add(placements[i]);
            }
            ResponseLocked = true;
        }

        /// <summary>
        /// 把当前这一步收拾干净：记下走的哪条出口、抄一份 placements 和寄存器快照。
        /// ★ **必须在推进到下一模块之前调** —— EnterModule 会清空 Placements。
        /// </summary>
        public void CloseCurrentStep(string takenExitLabel)
        {
            StoryStep step = Current;
            if (step == null) return;

            step.TakenExitLabel = takenExitLabel;

            step.Placements.Clear();
            for (int i = 0; i < Placements.Count; i++) step.Placements.Add(Placements[i]);

            step.Registers = ModuleVars.Clone();
        }

        /// <summary>清空整条路（丢弃事件时用）。</summary>
        public void ClearPath()
        {
            _steps.Clear();
            ResponseLocked = false;
            Placements.Clear();
            Picks.Clear();
            ModuleVars.Clear();
        }

        /// <summary>给日志用的一行摘要：<c>1 →(正面应对) 2 → 4</c>。</summary>
        public string Describe()
        {
            if (_steps.Count == 0) return "(还没开始)";

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _steps.Count; i++)
            {
                if (i > 0) sb.Append(" → ");
                sb.Append(_steps[i].ModuleId);

                if (i < _steps.Count - 1 && !string.IsNullOrEmpty(_steps[i].TakenExitLabel))
                    sb.Append('(').Append(_steps[i].TakenExitLabel).Append(')');
            }
            return sb.ToString();
        }
    }
}
