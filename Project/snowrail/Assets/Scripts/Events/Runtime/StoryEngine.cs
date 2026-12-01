// =============================================================================
// StoryEngine.cs - 新模型的推进引擎（纯逻辑，无 Unity 生命周期、不碰 Services）
//
// 【职责】只做几件事：
//   · 让一条事件落到入口模块
//   · 收下一次玩家动作（放牌 / 点继续）
//   · 求出口 → 加权随机选一条 → 真的走过去
//   · 出一份给 UI 的只读快照
//
// 【不做什么】
//   · 不碰 Services.Hand / Services.UI（跨系统调用留在 EventSystem）
//   · 不读 Time / Random（随机值由调用方传进来 → 可重现、可断言）
//   · 不持有事件列表、不记 TTL / 焦点（那些是 EventSystem 的事）
//
// 【为什么不直接用 Unity / Core】本层要能脱离引擎单测，所以外部能力一律靠委托注入：
//   · ConditionEvaluator —— 条件求值（EventSystem 接 EventExpression）
//   · StateApplier / StateCommitted —— char.* 效果写进 GameState，并在数组跑完后通知 UI
//     （前者每条效果调一次；后者每个数组一次，由实现方负责发 GameEvents）
//   · Warn —— 诊断输出（EventSystem 注入 Debug.LogWarning）
//   为 null 时的行为：条件出口一律"不可走"；char.* 效果报警后跳过；Warn 为空就静默。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>收下玩家动作的结果。</summary>
    public enum StoryRespondResult
    {
        Accepted = 0,

        /// <summary>牌放得不合法（槽位越界 / 类型不符 / 同槽两张）。状态不变。</summary>
        Rejected = 1,

        /// <summary>本模块已经完成过一次玩家动作（每个模块只算一次）。</summary>
        AlreadyResponded = 2,

        /// <summary>当前模块不接受这种动作（例如结算模块要用 Settle）。</summary>
        WrongModule = 3,

        /// <summary>当前模块在剧情里找不到（配错了）。</summary>
        ModuleMissing = 4,
    }

    /// <summary>往前走一步的结果。</summary>
    public enum StoryAdvanceResult
    {
        /// <summary>走到了下一个模块。</summary>
        Moved = 0,

        /// <summary>没有可走的出口 ⇒ 剧情在这一站结束（正常 / 配错都走这里）。</summary>
        Finished = 1,

        /// <summary>本模块还没完成玩家动作，不能往下走。</summary>
        NotReady = 2,

        /// <summary>当前模块找不到（配错了）。</summary>
        ModuleMissing = 3,

        /// <summary>步数超过 maxSteps（图里有环）。</summary>
        TooDeep = 4,
    }

    /// <summary>剧情推进器。无状态，所有可变状态都在 <see cref="StoryRuntime"/> 上。</summary>
    public sealed class StoryEngine
    {
        /// <summary>没设 story.varsInt.maxSteps 时的兜底上限。</summary>
        public const int DefaultMaxSteps = 64;

        /// <summary>
        /// 条件求值器：输入一段表达式，返回真假。
        /// ★ 由 EventSystem 接 EventExpression；为 null 时"带条件的出口"一律判不可走。
        /// </summary>
        public Func<string, StoryRuntime, bool> ConditionEvaluator;

        /// <summary>
        /// 把一条 <c>char.*</c> 效果写进 GameState。返回 true = 已处理（做完了该做的事）。
        /// ★ 由 EventSystem 实现；本层不引用 Core / UnityEngine。
        /// 返回 false 或未注入 ⇒ 引擎按"目标不认识"报警并跳过。
        /// </summary>
        public Func<EventEffect, StoryRuntime, bool> StateApplier;

        /// <summary>
        /// 一个效果数组跑完（且至少有一条 <c>char.*</c> 效果生效）时调一次。
        /// ★ 用来通知 UI（GameEvents.CharacterChanged），避免"10 条效果重画 10 次"。
        /// 与 <see cref="StateApplier"/> 分开放，就是为了让"一次动作一次刷新"由引擎保证。
        /// </summary>
        public Action StateCommitted;

        /// <summary>
        /// 请求播放音效：参数是（剧情, 剧情音效表 index）。由表现层接 EventSfx.Play。
        /// ★ 本层保持纯 C#，不直接依赖 Unity AudioSource。
        /// </summary>
        public Action<EventStory, int> SfxRequested;

        /// <summary>
        /// 诊断输出（拼错的 key、没声明的变量…）。由 EventSystem 注入 Debug.LogWarning。
        /// ★ 不直接调 Debug：本层保持纯 C#，能脱离引擎单测。
        /// </summary>
        public Action<string> Warn;

        /// <summary>内容错误（例如无可用出口）；由 EventSystem 注入 Debug.LogError。</summary>
        public Action<string> Error;

        /// <summary>提交一批游戏分钟；由 EventSystem 注入 GameManager.AdvanceMinutes。</summary>
        public Func<int, bool> TimeCommit;

        /// <summary>读这条事件允许走多少步（剧情自己定，缺省兜底）。</summary>
        public static int MaxStepsOf(StoryRuntime runtime)
        {
            if (runtime == null) return DefaultMaxSteps;

            if (runtime.StoryVars.TryGetInt("maxSteps", out int maxSteps) && maxSteps > 0)
                return maxSteps;

            return DefaultMaxSteps;
        }

        // =====================================================================
        //  起步
        // =====================================================================

        /// <summary>让这条事件落到剧情的入口模块上。入口无效返回 false。</summary>
        public bool Start(StoryRuntime runtime, float hourOfDay, out string error)
        {
            error = null;
            if (runtime == null) { error = "事件是空的。"; return false; }

            EventModule entry = runtime.Story.Entry;
            if (entry == null)
            {
                error = $"剧情「{runtime.Story.DisplayNameOrId}」的入口模块 {runtime.Story.EntryModuleId} 不存在。";
                return false;
            }

            if (!runtime.EnterModule(entry.Id, hourOfDay))
            {
                error = $"进入入口模块 {entry.Id} 失败。";
                return false;
            }

            ApplyEffects(entry.OnEnter, runtime);
            return true;
        }

        // =====================================================================
        //  玩家动作
        // =====================================================================

        /// <summary>
        /// 收下本模块的玩家动作。
        /// · 事件节点：只接受空表（= 点「继续」）
        /// · 回应需求：按槽位白名单校验
        /// · 结算节点：这里不收（P2 的 <c>Settle</c> 负责）
        /// </summary>
        public StoryRespondResult Respond(StoryRuntime runtime,
                                          IReadOnlyList<Snowrail.Events.EventSlotPlacement> placements,
                                          Func<string, CardData> lookupCard,
                                          out string reason)
        {
            reason = null;
            if (runtime == null) { reason = "事件不存在。"; return StoryRespondResult.ModuleMissing; }

            EventModule module = runtime.CurrentModule;
            if (module == null) { reason = "当前模块在剧情里找不到。"; return StoryRespondResult.ModuleMissing; }

            if (runtime.ResponseLocked)
            {
                reason = "本模块已经完成过了（每个模块只算一次）。";
                return StoryRespondResult.AlreadyResponded;
            }

            switch (module.Kind)
            {
                case ModuleKind.Node:
                    if (placements != null && placements.Count > 0)
                    {
                        reason = "这个模块不需要放牌，直接点继续即可。";
                        return StoryRespondResult.Rejected;
                    }
                    runtime.LockResponse(null);
                    ApplyEffects(module.OnResolve, runtime);     // 设计 §3.4：玩家动作完成
                    return StoryRespondResult.Accepted;

                case ModuleKind.Demand:
                    var demand = (ResponseDemand)module;
                    string bad = EventSlots.ValidatePlacements(demand.Slots, placements, lookupCard);
                    if (bad != null) { reason = bad; return StoryRespondResult.Rejected; }

                    runtime.LockResponse(placements);
                    ApplyEffects(module.OnResolve, runtime);     // 设计 §3.4：玩家动作完成
                    return StoryRespondResult.Accepted;

                case ModuleKind.Settlement:
                    // 结算的“选牌”走 Settle；这里只处理“空放 = 不要，继续”
                    if (placements != null && placements.Count > 0)
                    {
                        reason = "结算模块的选牌请走 Settle（不是回应槽位）。";
                        return StoryRespondResult.Rejected;
                    }
                    return Settle(runtime, System.Array.Empty<string>(), out reason);

                default:
                    reason = "未知模块类型。";
                    return StoryRespondResult.WrongModule;
            }
        }

        // =====================================================================
        //  结算选牌（Settlement）
        // =====================================================================

        /// <summary>
        /// 收下结算模块的选牌。
        /// · 卡牌 id **全局唯一**（CardCatalog 保证）⇒ 按 id 就能反查到它属于哪一栏，不需要栏号
        /// · 逐栏校验「选中数 ∈ [MinPick, MaxPick]」；有一张不在任何栏的 `Cards[]` 里就整单拒绝
        /// · 通过后写进 <see cref="StoryRuntime.Picks"/> 并锁定本模块（= 完成一次玩家动作）
        /// · **发牌不在这里做**（引擎不认识手牌），由 EventSystem 按 Picks 造牌
        /// </summary>
        public StoryRespondResult Settle(StoryRuntime runtime, IReadOnlyList<string> cardIds, out string reason)
        {
            reason = null;
            if (runtime == null) { reason = "事件不存在。"; return StoryRespondResult.ModuleMissing; }

            var settlement = runtime.CurrentModule as Settlement;
            if (settlement == null) { reason = "当前模块不是结算模块。"; return StoryRespondResult.WrongModule; }

            if (runtime.ResponseLocked)
            {
                reason = "本模块已经完成过了。";
                return StoryRespondResult.AlreadyResponded;
            }

            int count = cardIds != null ? cardIds.Count : 0;
            var perOffer = new int[settlement.Offers != null ? settlement.Offers.Count : 0];

            // id → 本次选了几张。★ 候选里允许同一个 id 写多遍（“给两张柴”），
            //   所以不能见到重名就拒，只能比“候选里到底有几张”。
            var pickedCount = new Dictionary<string, int>(StringComparer.Ordinal);

            for (int i = 0; i < count; i++)
            {
                string id = cardIds[i];
                if (string.IsNullOrEmpty(id)) { reason = "选中的牌里有一个空的 id。"; return StoryRespondResult.Rejected; }

                if (!TryFindOffer(settlement, id, out int offerIndex))
                {
                    reason = $"{id} 不在本结算的任何一栏候选里。";
                    return StoryRespondResult.Rejected;
                }

                pickedCount.TryGetValue(id, out int already);
                pickedCount[id] = already + 1;
                perOffer[offerIndex]++;
            }

            foreach (KeyValuePair<string, int> pair in pickedCount)
            {
                int available = CountCandidates(settlement, pair.Key);
                if (pair.Value > available)
                {
                    reason = $"「{pair.Key}」候选里只有 {available} 张，最多只能选这么多。";
                    return StoryRespondResult.Rejected;
                }
            }

            for (int o = 0; o < perOffer.Length; o++)
            {
                SettlementOffer offer = settlement.Offers[o];
                if (offer == null) continue;
                if (!offer.AcceptsPickCount(perOffer[o]))
                {
                    reason = $"第 {o} 栏要求 {offer.MinPick}~{offer.MaxPick} 张，实际选了 {perOffer[o]} 张。";
                    return StoryRespondResult.Rejected;
                }
            }

            runtime.Picks.Clear();
            for (int i = 0; i < count; i++) runtime.Picks.Add(cardIds[i]);

            runtime.LockResponse(null);   // 结算没有槽位，placements 恒空
            ApplyEffects(settlement.OnResolve, runtime);   // 设计 §3.4：玩家动作完成
            return StoryRespondResult.Accepted;
        }

        /// <summary>这张牌属于第几栏（不在任何一栏返回 false）。</summary>
        private static bool TryFindOffer(Settlement settlement, string cardId, out int offerIndex)
        {
            offerIndex = -1;
            if (settlement.Offers == null) return false;

            for (int i = 0; i < settlement.Offers.Count; i++)
            {
                SettlementOffer offer = settlement.Offers[i];
                if (offer != null && offer.Contains(cardId)) { offerIndex = i; return true; }
            }
            return false;
        }

        /// <summary>候选表里这个 id 一共出现几次（= 最多能选几张）。</summary>
        private static int CountCandidates(Settlement settlement, string cardId)
        {
            if (settlement.Offers == null || string.IsNullOrEmpty(cardId)) return 0;

            int total = 0;
            for (int i = 0; i < settlement.Offers.Count; i++)
            {
                SettlementOffer offer = settlement.Offers[i];
                if (offer == null || offer.Cards == null) continue;

                for (int c = 0; c < offer.Cards.Length; c++)
                {
                    if (string.Equals(offer.Cards[c], cardId, StringComparison.Ordinal)) total++;
                }
            }
            return total;
        }

        // =====================================================================
        //  往前走
        // =====================================================================

        /// <summary>
        /// 从当前模块走出去。
        /// ★ 必须先完成一次玩家动作（含事件节点的"继续"），
        ///   否则"看到条件不满足就跳过"会变成默认操作。
        /// </summary>
        public StoryAdvanceResult Advance(StoryRuntime runtime, float random01, float hourOfDay,
                                          out ModuleExit taken, out string info)
        {
            taken = null;
            info = null;

            if (runtime == null) { info = "事件不存在。"; return StoryAdvanceResult.ModuleMissing; }
            if (runtime.Current == null) { info = "还没进入任何模块。"; return StoryAdvanceResult.ModuleMissing; }

            if (runtime.StepCount >= MaxStepsOf(runtime))
            {
                info = $"已走过 {runtime.StepCount} 步，达到 maxSteps 上限，强制结束。";
                return StoryAdvanceResult.TooDeep;
            }

            EventModule module = runtime.CurrentModule;
            if (module == null) { info = "当前模块在剧情里找不到。"; return StoryAdvanceResult.ModuleMissing; }

            if (!runtime.ResponseLocked)
            {
                info = "本模块还没完成玩家动作。";
                return StoryAdvanceResult.NotReady;
            }

            ModuleExit exit = Pick(module.Exits, random01, runtime, out info);
            if (exit == null)
            {
                string reason = string.IsNullOrEmpty(info) ? "没有可用出口。" : info;
                Error?.Invoke($"[Events][ERROR] 事件 {runtime.InstanceId} 在模块 {runtime.CurrentModuleId} 无可用出口，强制结束：{reason}");
                info = $"无可用出口，强制结束：{reason}";
                return StoryAdvanceResult.Finished;
            }

            // ★ 顺序不能动：先把当前这一步收盘（记出口标签 + 抄 placements + 寄存器快照），
            //   再进下一个模块 —— EnterModule 会清空 Placements 和 ModuleVars。
            runtime.CloseCurrentStep(exit.Label);

            // 出口效果在“离开旧模块、还没进新模块”这一刻结算：
            //   story.* 跨模块常驻；module.* 写的是**刚离开的那个模块**的寄存器。
            ApplyEffects(exit.OnTake, runtime);

            // ★ END-end 是显式结束，不是模块；不能走 EnterModule。
            if (exit.ToModuleId == ModuleExit.EndModuleId)
            {
                taken = exit;
                info = string.IsNullOrEmpty(exit.Label) ? "到达 END-end。" : $"「{exit.Label}」到达 END-end。";
                return StoryAdvanceResult.Finished;
            }

            // 旧数据防御：to 为空也视为结束，但这是内容错误。
            if (string.IsNullOrEmpty(exit.ToModuleId))
            {
                Error?.Invoke($"[Events][ERROR] 事件 {runtime.InstanceId} 的出口 to 为空，强制结束。");
                taken = exit;
                info = "出口 to 为空，强制结束。";
                return StoryAdvanceResult.Finished;
            }

            if (!runtime.EnterModule(exit.ToModuleId, hourOfDay))
            {
                info = $"出口指向的模块 {exit.ToModuleId} 不存在，剧情在此结束。";
                return StoryAdvanceResult.Finished;
            }
            ApplyEffects(runtime.CurrentModule.OnEnter, runtime);

            taken = exit;
            return StoryAdvanceResult.Moved;
        }

        /// <summary>
        /// 从出口集合里挑一条。<paramref name="failureReason"/> 在返回 null 时说明原因。
        /// 顺序：① 筛出可走的 ② 正权重加权随机 ③ 没有可用/正权重 = null。
        /// 先选普通出口；普通出口全不可用时才选 fallback 出口。不做“权重全 0 取第一条”。
        /// </summary>
        public ModuleExit Pick(List<ModuleExit> exits, float random01, StoryRuntime runtime, out string failureReason)
        {
            failureReason = null;
            if (exits == null || exits.Count == 0)
            {
                failureReason = "本模块没有出口（内容错误）。";
                return null;
            }

            float normalWeight = 0f;
            float fallbackWeight = 0f;
            bool anyNormal = false;
            bool anyFallback = false;

            for (int i = 0; i < exits.Count; i++)
            {
                ModuleExit exit = exits[i];
                if (exit == null || !IsAvailable(exit, runtime)) continue;

                if (exit.Fallback)
                {
                    anyFallback = true;
                    if (exit.Weight > 0f) fallbackWeight += exit.Weight;
                }
                else
                {
                    anyNormal = true;
                    if (exit.Weight > 0f) normalWeight += exit.Weight;
                }
            }

            if (normalWeight > 0f)
                return PickWeighted(exits, false, normalWeight, random01, runtime);

            if (fallbackWeight > 0f)
                return PickWeighted(exits, true, fallbackWeight, random01, runtime);

            failureReason = anyNormal || anyFallback
                ? "可用出口的权重全 <= 0。"
                : "所有出口的条件都不成立。";
            return null;
        }

        private ModuleExit PickWeighted(List<ModuleExit> exits, bool fallback, float totalWeight,
                                        float random01, StoryRuntime runtime)
        {
            float target = Clamp01(random01) * totalWeight;
            float acc = 0f;
            for (int i = 0; i < exits.Count; i++)
            {
                ModuleExit exit = exits[i];
                if (exit == null || exit.Weight <= 0f) continue;
                if (exit.Fallback != fallback) continue;
                if (!IsAvailable(exit, runtime)) continue;

                acc += exit.Weight;
                if (target < acc) return exit;
            }
            return null;
        }

        /// <summary>这条出口现在能不能走。</summary>
        private bool IsAvailable(ModuleExit exit, StoryRuntime runtime)
        {
            if (exit == null) return false;
            if (!exit.HasCondition) return true;
            if (ConditionEvaluator == null) return false;   // 条件求值未接入
            return ConditionEvaluator(exit.Condition, runtime);
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        // =====================================================================
        //  效果（唯一允许写状态的地方）
        // =====================================================================

        /// <summary>
        /// 按数组顺序执行效果，<b>后者覆盖前者</b>（JSON 里的先后就是语义）。
        /// · <c>story.xxx</c> / <c>module.xxx</c>：写事件自己的变量表（Validator 已保证声明过）
        /// · <c>char.xxx</c>：交给 <see cref="StateApplier"/>（白名单在 EventStateTargets）
        /// · <c>applyTime</c>：只记录 buffer 路径，数组末尾读最终值并提交一次
        /// · 认不出的目标 / 没声明的变量：报警，**不再静默跳过**
        /// · 带条件的效果：条件不成立就跳过
        /// </summary>
        private void ApplyEffects(List<EventEffect> effects, StoryRuntime runtime)
        {
            if (effects == null || effects.Count == 0 || runtime == null) return;

            bool stateApplied = false;
            string timeBuffer = null;

            for (int i = 0; i < effects.Count; i++)
            {
                EventEffect effect = effects[i];
                if (effect == null) continue;

                if (effect.HasCondition
                    && (ConditionEvaluator == null || !ConditionEvaluator(effect.Condition, runtime)))
                {
                    continue;
                }

                // 音效是 effect 的一种，走现有顺序/条件；不写状态、不推进时间。
                if (effect.HasSfx)
                {
                    SfxRequested?.Invoke(runtime.Story, effect.SfxIndex);
                    continue;
                }

                // ★ applyTime 没有 Key，必须在 Key 判空之前处理。
                if (effect.HasApplyTime)
                {
                    if (timeBuffer != null)
                    {
                        Warn?.Invoke($"[Events] 同一效果数组只能有一条 applyTime，忽略 {effect.ApplyTime}");
                        continue;
                    }
                    timeBuffer = effect.ApplyTime;
                    continue;
                }

                if (string.IsNullOrEmpty(effect.Key)) continue;

                int dot = effect.Key.IndexOf('.');
                if (dot <= 0)
                {
                    Warn?.Invoke($"[Events] 效果目标没有前缀：{effect.Key}");
                    continue;
                }

                string scope = effect.Key.Substring(0, dot);
                string name = effect.Key.Substring(dot + 1);

                VarSet table = scope == "story" ? runtime.StoryVars
                             : scope == "module" ? runtime.ModuleVars
                             : null;

                if (table != null)
                {
                    if (!table.Contains(name))
                    {
                        // 载入期 Validator 已经拦过；走到这里说明是运行期绕过了校验。
                        Warn?.Invoke($"[Events] 变量没声明：{effect.Key}");
                        continue;
                    }

                    bool add = string.Equals(effect.Op, "add", StringComparison.OrdinalIgnoreCase);
                    if (table.Int.ContainsKey(name))
                    {
                        if (!TryParseInt(effect.Value, out int iv))
                        {
                            Warn?.Invoke($"[Events] {effect.Key} 的 value 不是整数：{effect.Value}");
                            continue;
                        }

                        if (add)
                        {
                            table.TryGetInt(name, out int current);
                            table.SetInt(name, current + iv);
                        }
                        else
                        {
                            table.SetInt(name, iv);
                        }
                    }
                    else
                    {
                        if (add)
                        {
                            Warn?.Invoke($"[Events] 字符串变量不能 add：{effect.Key}");
                            continue;
                        }
                        table.SetStr(name, effect.Value ?? string.Empty);
                    }
                }
                else if (StateApplier != null && StateApplier(effect, runtime))
                {
                    stateApplied = true;
                }
                else
                {
                    Warn?.Invoke($"[Events] 效果目标不认识：{effect.Key}");
                }
            }

            // ★ 时间：整个数组算完只提交一次，不逐条推进。
            if (!string.IsNullOrEmpty(timeBuffer))
            {
                if (!TryReadIntBuffer(runtime, timeBuffer, out int minutes))
                {
                    Warn?.Invoke($"[Events] applyTime 读不到 int buffer：{timeBuffer}");
                }
                else if (minutes < 0)
                {
                    Warn?.Invoke($"[Events] applyTime 得到负数（{minutes}），已跳过：{timeBuffer}");
                }
                else if (minutes > 0)
                {
                    if (TimeCommit == null || !TimeCommit(minutes))
                        Warn?.Invoke($"[Events] 时间系统未接入，{minutes} 分钟被丢弃（{timeBuffer}）");
                }
            }

            // ★ 一个数组跑完只通知一次：10 条效果不该让 HUD 重画 10 次。
            if (stateApplied) StateCommitted?.Invoke();
        }

        private static bool TryReadIntBuffer(StoryRuntime runtime, string path, out int value)
        {
            value = 0;
            if (runtime == null || string.IsNullOrEmpty(path)) return false;

            int dot = path.IndexOf('.');
            if (dot <= 0) return false;

            string scope = path.Substring(0, dot);
            string name = path.Substring(dot + 1);
            VarSet table = scope == "story" ? runtime.StoryVars
                         : scope == "module" ? runtime.ModuleVars
                         : null;
            return table != null && table.TryGetInt(name, out value);
        }

        private static bool TryParseInt(string raw, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(raw)) return false;
            if (string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)) { value = 1; return true; }
            if (string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase)) { value = 0; return true; }
            return int.TryParse(raw, out value);
        }

        // =====================================================================
        //  给 UI 的快照
        // =====================================================================

        /// <summary>把当前模块算成一份只读快照。UI 只读这个。</summary>
        public StoryGraphView BuildView(StoryRuntime runtime, Func<string, CardData> lookupCard)
        {
            if (runtime == null) return null;

            EventModule module = runtime.CurrentModule;

            var view = new StoryGraphView
            {
                ModuleId = runtime.CurrentModuleId,
                Kind = module != null ? module.Kind : ModuleKind.Node,
                ModuleLabel = module != null ? module.DisplayName : null,
                ResponseLocked = runtime.ResponseLocked,
                IsTerminal = module == null || !module.HasExits,
                History = runtime.Steps,
                StepCount = runtime.StepCount,
                HasEventPlace = runtime.HasEventPlace,
                EventWorldId = runtime.EventWorldId,
                EventPlaceId = runtime.EventPlaceId,
                EventSourceKind = runtime.EventSourceKind,
                EventSourceKey = runtime.EventSourceKey,
                EventKnowledge = runtime.EventKnowledge,
                EventPlaceX = runtime.EventPlaceX,
                EventPlaceY = runtime.EventPlaceY,
                EventPlaceZ = runtime.EventPlaceZ,
            };

            if (module == null) return view;

            if (module is EventNode node)
            {
                view.CardId = node.Card;
                view.Dialogue = node.Dialogue;
                view.VoiceCue = node.VoiceCue;
            }
            else if (module is ResponseDemand demand)
            {
                view.Slots = BuildSlots(demand, runtime);
                view.ReturnCards = demand.ReturnCards.ToArray();
            }
            else if (module is Settlement settlement)
            {
                view.Offers = BuildOffers(settlement);
            }

            view.Exits = BuildExits(module, runtime);
            return view;
        }

        private IReadOnlyList<StorySlotView> BuildSlots(ResponseDemand demand, StoryRuntime runtime)
        {
            var list = new List<StorySlotView>(demand.Slots.Count);
            for (int i = 0; i < demand.Slots.Count; i++)
            {
                EventSlot slot = demand.Slots[i];
                if (slot == null) continue;

                var sv = new StorySlotView
                {
                    Index = slot.Index,
                    Label = slot.Label,
                    Optional = slot.Optional,
                    Requirement = EventSlots.DescribeSlot(slot),
                    AcceptsCardIds = slot.AcceptsCardIds != null
                        ? new List<string>(slot.AcceptsCardIds).ToArray() : null,
                    AcceptsKinds = slot.AcceptsKinds != null
                        ? new List<CardKind>(slot.AcceptsKinds).ToArray() : null,
                };

                for (int k = 0; k < runtime.Placements.Count; k++)
                {
                    if (runtime.Placements[k].SlotIndex != slot.Index) continue;
                    sv.FilledCardDataId = runtime.Placements[k].CardDataId;
                    break;
                }

                list.Add(sv);
            }
            return list;
        }

        private static IReadOnlyList<StoryOfferView> BuildOffers(Settlement settlement)
        {
            var list = new List<StoryOfferView>(settlement.Offers.Count);
            for (int i = 0; i < settlement.Offers.Count; i++)
            {
                SettlementOffer offer = settlement.Offers[i];
                if (offer == null) continue;

                list.Add(new StoryOfferView
                {
                    Kind = offer.Kind,
                    CardIds = offer.Cards,
                    MinPick = offer.MinPick,
                    MaxPick = offer.MaxPick,
                    AllOrNone = offer.AllOrNone,
                });
            }
            return list;
        }

        private IReadOnlyList<StoryExitView> BuildExits(EventModule module, StoryRuntime runtime)
        {
            var list = new List<StoryExitView>(module.Exits != null ? module.Exits.Count : 0);
            if (module.Exits == null) return list;

            for (int i = 0; i < module.Exits.Count; i++)
            {
                ModuleExit exit = module.Exits[i];
                if (exit == null) continue;

                var ev = new StoryExitView
                {
                    ToModuleId = exit.ToModuleId,
                    Label = exit.Label,
                    Weight = exit.Weight,
                    IsFallback = exit.Fallback,
                };

                // 目标模块的牌（只有事件节点才有）——UI 画"下一张牌"预览用
                EventModule target = runtime.Story != null ? runtime.Story.FindModule(exit.ToModuleId) : null;
                var targetNode = target as EventNode;
                if (targetNode != null && !string.IsNullOrEmpty(targetNode.Card))
                {
                    ev.ToCardId = targetNode.Card;
                }

                if (exit.Fallback)
                {
                    ev.Available = false;
                    ev.BlockedReason = "兜底出口（没有普通出口时自动使用）。";
                }
                else if (!runtime.ResponseLocked)
                {
                    ev.Available = false;
                    ev.BlockedReason = "先完成本模块。";
                }
                else if (!IsAvailable(exit, runtime))
                {
                    ev.Available = false;
                    ev.BlockedReason = exit.HasCondition && ConditionEvaluator == null
                        ? "条件求值未接入。"
                        : "条件不成立。";
                }
                else
                {
                    ev.Available = true;
                }

                list.Add(ev);
            }
            return list;
        }

        /// <summary>本模块的必填槽位是不是都填了。</summary>
        public static bool AllRequiredSlotsFilled(ResponseDemand demand, StoryRuntime runtime)
        {
            if (demand == null || demand.Slots == null) return true;

            for (int i = 0; i < demand.Slots.Count; i++)
            {
                EventSlot slot = demand.Slots[i];
                if (slot == null || slot.Optional) continue;

                bool found = false;
                for (int k = 0; k < runtime.Placements.Count; k++)
                {
                    if (runtime.Placements[k].SlotIndex == slot.Index) { found = true; break; }
                }
                if (!found) return false;
            }
            return true;
        }
    }
}
