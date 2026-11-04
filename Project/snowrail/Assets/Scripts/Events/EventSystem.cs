// =============================================================================
// EventSystem.cs - 事件系统（多事件列表 + 剧情推进）
//
// 【数据来源】Resources/EventData/*.json → StoryLibrary（不再有 EventCatalog / .asset 剧情图）
// 【模型】三类模块（事件节点 / 回应需求 / 结算节点）+ 出口集合 + 剧情/模块两级 Vars
// 【引擎】StoryEngine（纯逻辑）；本类只负责"注册表 + 单例 + 时间 + 手牌/UI 交互"
//
// ── 状态机（每条事件各自一份）────────────────────────────────────────────
//     Published ──Focus──► Responding ──推进到剧情末/无路可走──► Resolved
//         ▲                    │
//         └──── Park ──────────┘（焦点被别的事件抢走时"停靠"回 Published）
//   Resolved 的条目在 ResolvedLingerSeconds 之后自动移出列表。
//
// ── 三条不变式（改代码时别破坏）──────────────────────────────────────────
//   ① 同一时刻**最多一条 Responding**：手牌临时区是全局唯一的，两条同时"回应中"会互相抢牌。
//     Focus 到另一条时，原焦点自动 Park 回 Published 并收回临时牌。
//   ② 可以同时有多条 Published（排队等玩家处理）。
//   ③ 时间只来自真实时间：**任何一次公开 API 调用都会先补上真实经过的时间**，
//     所以超时清理既不依赖 UI，也不依赖每帧被调用。
//     ★ 只有 Published 阶段计无操作时间（玩家一开始处理就停表）。
//
// ── 每个模块完成都需要一次玩家动作 ──────────────────────────────────────
//   事件节点 = 点「继续」（= 空回应）；回应需求 = 放牌；结算节点 = P2 才真选。
//   这条规则保证 Path 的一步 = 玩家看到的一步，牌桌不会跳帧。
//
// ── ★★★ 可调数值都在下面这几行 ★★★ ──────────────────────────────────
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;

// ★ 过渡期别名：Snowrail.Events 里还有一个旧的 EventNode（.asset 时代），
//   直接用 EventNode 会解析到旧的。接线完成后旧文件删除，这个别名也一并删掉。


namespace Snowrail.Events
{
    /// <summary>
    /// 事件系统：多事件列表 + 剧情推进。
    /// 同时实现 Core 的 <see cref="IEventSystem"/>（给列车/探险）与 <see cref="IEventRegistry"/>（给 UI）。
    /// </summary>
    public sealed class EventSystem : MonoBehaviour, IEventSystem, IEventRegistry
    {
        /// <summary>默认存活时长：Published 阶段无操作多少秒后被清理（测试值，随时可改）。</summary>
        public const float DefaultTimeToLiveSeconds = 30f;

        /// <summary>已结算的事件在列表里再停留多久。</summary>
        public const float ResolvedLingerSeconds = 1f;

        /// <summary>同时存在的事件上限（0 = 不限）。</summary>
        public const int DefaultMaxConcurrentEvents = 5;

        /// <summary>全局默认牌库（4 个牌池）在 Resources 里的路径。</summary>
        public const string DefaultDeckResourcePath = "EventData/EventDeck";

        /// <summary>剧情 JSON 所在的 Resources 目录。</summary>
        public const string DefaultStoryFolder = StoryLibrary.DefaultResourceFolder;

        /// <summary>卡牌索引在 Resources 里的路径。</summary>
        public const string DefaultCardCatalogPath = CardCatalog.DefaultResourcePath;

        // ------------------------------------------------------------------
        //  单例
        // ------------------------------------------------------------------

        public static EventSystem Instance { get; private set; }

        /// <summary>
        /// 甲·行驶突发事件的展示通道：谁想弹这张牌就在 OnEnable 里登记进来。
        /// ★ 事件系统不认识任何 UI，没人登记时就只 roll 不弹并打日志。
        /// </summary>
        public static Action<CardData> TravelEventPresenter;

        // ------------------------------------------------------------------
        //  内部状态
        // ------------------------------------------------------------------

        private EventDeckConfig _deck;
        private CardCatalog _cards;
        private StoryLibrary _library;
        private StoryEngine _engine;

        private readonly List<StoryRuntime> _instances = new List<StoryRuntime>();
        private readonly Dictionary<string, StoryRuntime> _byId = new Dictionary<string, StoryRuntime>();
        private readonly List<IEventSnapshot> _snapshotCache = new List<IEventSnapshot>();

        private string _focusedId;
        private int _idSeed;
        private int _maxConcurrentEvents = DefaultMaxConcurrentEvents;
        private float _clock;
        private bool _syncing;

        /// <summary>开链 / 结束的通知，参数是事件实例 id。</summary>
        public event Action<string> ChainStarted;
        public event Action<string> ChainFinished;

        // =====================================================================
        //  Unity 生命周期
        // =====================================================================

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Events] 场景里已经有一份 EventSystem，重复的那份已销毁。单例只应该有一份，**这件事由场景纪律保证**。", this);
                Destroy(this);
                return;
            }

            Instance = this;

            var deck = Resources.Load<EventDeckConfig>(DefaultDeckResourcePath);
            var cards = Resources.Load<CardCatalog>(DefaultCardCatalogPath);
            Configure(deck, cards);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;   // ★ 不是当前单例就别清别人的注册

            AbandonAll("OnDestroy");
            Services.Unregister<IEventSystem>();
            Services.Unregister<IEventRegistry>();
            Instance = null;
        }

        // =====================================================================
        //  初始化
        // =====================================================================

        /// <summary>
        /// 初始化。★ 保持 public：测试可以拿假牌库 / 假索引把它换掉，不碰 Resources。
        /// </summary>
        /// <param name="deck">牌库（4 个牌池）。必须。</param>
        /// <param name="cards">卡牌索引。为空时从 Resources 加载；再为空就只报警告。</param>
        public void Configure(EventDeckConfig deck, CardCatalog cards = null)
        {
            if (deck == null)
            {
                Debug.LogWarning($"[Events] 未找到牌库（Assets/Resources/{DefaultDeckResourcePath}.asset），事件系统未初始化。");
                return;
            }

            if (_deck == deck && _cards == cards && _engine != null) return;   // 幂等

            _deck = deck;
            _cards = cards != null ? cards : Resources.Load<CardCatalog>(DefaultCardCatalogPath);
            _clock = Time.realtimeSinceStartup;
            _engine = new StoryEngine();
            _engine.ConditionEvaluator = EvaluateCondition;   // 出口条件：文本表达式（P1）

            if (_cards == null)
            {
                Debug.LogError($"[Events] 找不到卡牌索引（Assets/Resources/{DefaultCardCatalogPath}.asset）。" +
                               "剧情里的卡牌 id 无法解析 —— 先创建它并跑一次「Snowrail / 重建卡牌索引」。");
            }

            // 载入全部剧情（校验有错的会整份丢弃，问题都记在 library.Errors 里）
            _library = StoryLibrary.LoadFromResources(DefaultStoryFolder, _cards);

            for (int i = 0; i < _library.Warnings.Count; i++)
                Debug.LogWarning("[Events][剧情提示] " + _library.Warnings[i]);

            for (int i = 0; i < _library.Errors.Count; i++)
                Debug.LogError("[Events][剧情错误] " + _library.Errors[i]);

            Services.Register<IEventSystem>(this);
            Services.Register<IEventRegistry>(this);

            Debug.Log($"[Events] 已初始化：剧情 {_library.Count} 份、卡牌索引 {(_cards != null ? _cards.Count : 0)} 张；" +
                      $"牌库 事件 {deck.EventCards.Count} / 停车 {deck.StopActionCards.Count} / " +
                      $"奖励 {deck.RewardCards.Count}。" +
                      (_library.Errors.Count > 0 ? $"★ 有 {_library.Errors.Count} 条剧情错误（见上面的 LogError）。" : ""));
        }

        /// <summary>剧情库（只读，给调试/UI 用）。</summary>
        public StoryLibrary Library => _library;

        /// <summary>全局牌库（调试菜单 / 测试用）。</summary>
        public static EventDeckConfig Deck => Instance != null ? Instance._deck : null;

        /// <summary>一条给人看的摘要（调试菜单用）。</summary>
        public string Describe()
        {
            if (_library == null) return "[Events] 未初始化（没有剧情库）。";

            var sb = new System.Text.StringBuilder();
            sb.Append($"[Events] 剧情 {_library.Count} 份（错误 {_library.Errors.Count} 条）；" +
                      $"事件 {_instances.Count} 条；焦点 = {(string.IsNullOrEmpty(_focusedId) ? "-" : _focusedId)}");

            for (int i = 0; i < _instances.Count; i++)
            {
                StoryRuntime rt = _instances[i];
                sb.Append($"\n    {rt.InstanceId}  {rt.Status}  《{rt.Story.DisplayNameOrId}》" +
                          $"  步数={rt.StepCount}  当前位置={rt.CurrentModuleId}  来源={rt.SourceNodeId ?? "-"}" +
                          $"  剩余={(rt.RemainingSeconds < 0f ? "不过期" : rt.RemainingSeconds.ToString("0.#") + "s")}" +
                          $"\n      路径：{rt.Describe()}");
            }

            return sb.ToString();
        }

        private bool EnsureReady()
        {
            if (_engine != null && _deck != null) return true;
            Debug.LogWarning("[Events] 事件系统还没初始化（没有牌库）。");
            return false;
        }

        // =====================================================================
        //  时钟与清理
        // =====================================================================

        /// <summary>把所有事件补到"现在"。★ 有重入保护：Changed 订阅者回调里再调 API 不会递归。</summary>
        private void SyncClock()
        {
            if (_syncing) return;
            _syncing = true;
            try
            {
                float now = Time.realtimeSinceStartup;
                float delta = now - _clock;
                _clock = now;

                if (delta > 0f)
                {
                    for (int i = 0; i < _instances.Count; i++) _instances[i].Advance(delta);
                }

                PurgeExpired();
            }
            finally
            {
                _syncing = false;
            }
        }

        private void PurgeExpired()
        {
            bool changed = false;

            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                StoryRuntime runtime = _instances[i];

                if (runtime.Status == EventStatus.Resolved)
                {
                    if (runtime.ResolvedSeconds < ResolvedLingerSeconds) continue;
                    Remove(runtime);
                    changed = true;
                    continue;
                }

                if (!runtime.IsExpired) continue;

                Debug.Log($"[Events] 事件 {runtime.InstanceId} 无人接取，已自动清理。");
                if (_focusedId == runtime.InstanceId) _focusedId = null;
                Remove(runtime);
                changed = true;
            }

            if (changed) MarkChanged();
        }

        private void MarkChanged()
        {
            Changed?.Invoke();
        }

        /// <summary>列表变化通知。UI 订阅它重画。</summary>
        public event Action Changed;

        private float CurrentHourOfDay()
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null) return 12f;

            float hour = manager.State.World.HourOfDay;
            return float.IsNaN(hour) || float.IsInfinity(hour) ? 12f : hour;
        }

        private string NewInstanceId()
        {
            _idSeed++;
            return $"ev{_idSeed:D3}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        }

        // =====================================================================
        //  IEventRegistry：读
        // =====================================================================

        public IReadOnlyList<IEventSnapshot> ActiveEvents
        {
            get
            {
                SyncClock();

                _snapshotCache.Clear();
                for (int i = 0; i < _instances.Count; i++)
                    _snapshotCache.Add(new EventSnapshotView(_instances[i], EntryCardOf(_instances[i]), CurrentCardOf(_instances[i])));
                return _snapshotCache;
            }
        }

        public IEventSnapshot Focused
        {
            get
            {
                SyncClock();
                StoryRuntime runtime = Get(_focusedId);
                return runtime != null
                    ? new EventSnapshotView(runtime, EntryCardOf(runtime), CurrentCardOf(runtime))
                    : null;
            }
        }

        public int MaxConcurrentEvents
        {
            get => _maxConcurrentEvents;
            set => _maxConcurrentEvents = Mathf.Max(0, value);
        }

        /// <summary>
        /// 当前模块的只读快照。
        /// ★ 内部算的是新模型 <see cref="StoryGraphView"/>，直接交给牌桌 UI。
        /// </summary>
        public StoryGraphView GetView(string instanceId)
        {
            SyncClock();

            StoryRuntime runtime = Get(instanceId);
            if (runtime == null) return null;

            return _engine.BuildView(runtime, LookupCard);
        }

        /// <summary>卡牌 id → 图纸。找不到返回 null。</summary>
        public CardData LookupCard(string cardDataId)
        {
            return _cards != null ? _cards.Find(cardDataId) : null;
        }

        // =====================================================================
        //  IEventRegistry：写
        // =====================================================================

        /// <summary>
        /// 发布一条事件（不抢焦点，排队）。
        /// </summary>
        /// <param name="storyId">剧情 id。为空时按当前区域/地形自动挑一份（没有就拒绝）。</param>
        /// <param name="sourceNodeId">来源节点 id（只记录，不参与逻辑）。</param>
        /// <param name="timeToLive">无操作存活秒数；&lt;= 0 表示不过期。</param>
        public string Publish(string storyId, string sourceNodeId = null, float timeToLive = DefaultTimeToLiveSeconds)
        {
            SyncClock();
            if (!EnsureReady()) return null;

            int pending = CountPending();
            if (_maxConcurrentEvents > 0 && pending >= _maxConcurrentEvents)
            {
                Debug.LogWarning($"[Events] 发布被拒绝：同时存在的事件已达上限 {_maxConcurrentEvents} 条（当前 {pending} 条）。");
                return null;
            }

            if (string.IsNullOrEmpty(storyId))
            {
                Debug.LogWarning("[Events] 发布被拒绝：storyId 为空。要随机摇一条请调 RollEvent()。");
                return null;
            }

            EventStory story = _library.FindStory(storyId);
            if (story == null)
            {
                Debug.LogWarning($"[Events] 发布被拒绝：找不到剧情「{storyId}」。已有：{DescribeStoryIds()}");
                return null;
            }

            var runtime = new StoryRuntime(NewInstanceId(), story, sourceNodeId, timeToLive);
            if (!_engine.Start(runtime, CurrentHourOfDay(), out string error))
            {
                Debug.LogWarning($"[Events] 发布被拒绝：{error}");
                return null;
            }

            _instances.Add(runtime);
            _byId[runtime.InstanceId] = runtime;

            Debug.Log($"[Events] 发布事件 {runtime.InstanceId}《{story.DisplayNameOrId}》" +
                      $"：入口模块 {runtime.CurrentModuleId}，来源 {(string.IsNullOrEmpty(sourceNodeId) ? "-" : sourceNodeId)}，" +
                      (timeToLive > 0f ? $"{timeToLive:0.#}s 内没人接取就自动清理" : "不过期") + "。");

            ChainStarted?.Invoke(runtime.InstanceId);
            MarkChanged();
            return runtime.InstanceId;
        }

        /// <summary>
        /// ★ 摇事件：遍历全部剧情，按 权重 = d × 区域 × 时段 × 天气 抽一份并发布（**不抢焦点**）。
        /// 这是唯一公开的"摇"入口：其他系统要随机事件都调它。
        /// 摇不到（库空 / 全 0 权重 / 并发满 / 取不到世界状态）返回 null，原因进日志。
        /// </summary>
        public string RollEvent(string sourceNodeId = null)
        {
            SyncClock();
            if (!EnsureReady()) return null;

            int pending = CountPending();
            if (_maxConcurrentEvents > 0 && pending >= _maxConcurrentEvents)
            {
                Debug.LogWarning($"[Events] 摇取被拒绝：同时存在的事件已达上限 {_maxConcurrentEvents} 条（当前 {pending} 条）。");
                return null;
            }

            EventWorldSnapshot snapshot = CaptureSnapshot(out bool stateReady);
            if (!stateReady) return null;

            EventRollResult roll = EventRoller.Roll(_library.Stories, snapshot, () => UnityEngine.Random.value);

            if (!roll.HasHit)
            {
                Debug.LogWarning($"[Events] 摇取失败：{snapshot} → {roll.Reason}（排除：{roll.DescribeExcluded()}）");
                return null;
            }

            Debug.Log($"[Events] 摇取：{snapshot} → 候选 {roll.IncludedCount}/{roll.Candidates.Count}，" +
                      $"总权重 {roll.TotalWeight:0.##}，选中「{roll.Story.DisplayNameOrId}」" +
                      $"（w={HitWeight(roll):0.##} = {EventWeightCalculator.Describe(roll.Story.RollingWeight, snapshot)}）");

            return Publish(roll.Story.StoryId, sourceNodeId);
        }

        /// <summary>只算不发：给调试菜单 / 事件预览用。</summary>
        public EventRollResult PreviewRoll()
        {
            SyncClock();

            var failed = new EventRollResult();
            if (!EnsureReady()) { failed.Reason = "事件系统还没准备好。"; return failed; }

            EventWorldSnapshot snapshot = CaptureSnapshot(out bool stateReady);
            if (!stateReady) { failed.Reason = "取不到世界状态（GameState 缺失）。"; return failed; }

            return EventRoller.Roll(_library.Stories, snapshot, () => UnityEngine.Random.value);
        }

        private static float HitWeight(EventRollResult roll)
        {
            for (int i = 0; i < roll.Candidates.Count; i++)
            {
                if (ReferenceEquals(roll.Candidates[i].Story, roll.Story)) return roll.Candidates[i].Weight;
            }
            return 0f;
        }

        /// <summary>
        /// 取一次世界快照。★ 取不到就不摇（不兜底成"默认区域 / 12 点"）：
        /// 那样日志里的"为什么抽到这个"就没法解释了。
        /// </summary>
        private EventWorldSnapshot CaptureSnapshot(out bool ready)
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.World == null)
            {
                Debug.LogWarning("[Events] 摇取被拒绝：取不到 GameState（还在启动阶段？）。");
                ready = false;
                return default;
            }

            WorldState world = manager.State.World;
            ready = true;
            return new EventWorldSnapshot(world.CurrentRegion, world.HourOfDay, world.Weather);
        }

        /// <summary>把焦点切到某条事件。原来正在回应的那条会"停靠"回 Published 并收回临时牌。</summary>
        public bool Focus(string instanceId)
        {
            SyncClock();

            StoryRuntime target = Get(instanceId);
            if (target == null)
            {
                Debug.LogWarning($"[Events] Focus 被忽略：找不到事件 {instanceId}。");
                return false;
            }

            if (target.Status == EventStatus.Resolved)
            {
                Debug.LogWarning($"[Events] Focus 被忽略：事件 {instanceId} 已结算。");
                return false;
            }

            Activate(target);
            return true;
        }

        /// <summary>
        /// 对**指定的**那条事件提交回应：playedCards 是玩家放进槽位的手牌实物。
        /// · 事件节点：必须空放（= 点继续）
        /// · 回应需求：按槽位白名单分配
        /// · 结算节点：这里只接受空放（= 不要，继续）；真要选牌走 <see cref="Settle"/>
        /// </summary>
        public bool Respond(string instanceId, IReadOnlyList<CardInstance> playedCards)
        {
            SyncClock();

            StoryRuntime runtime = Get(instanceId);
            if (runtime == null)
            {
                Debug.LogWarning($"[Events] Respond 被忽略：找不到事件 {instanceId}。");
                return false;
            }

            if (runtime.Status != EventStatus.Responding)
            {
                Debug.LogWarning($"[Events] Respond 被忽略：事件 {instanceId} 当前是 {runtime.Status}，不在回应阶段。");
                return false;
            }

            runtime.Touch();

            EventModule module = runtime.CurrentModule;
            if (module == null)
            {
                Debug.LogWarning($"[Events] Respond 被忽略：事件 {instanceId} 的当前模块在剧情里找不到。");
                return false;
            }

            var placements = new List<Snowrail.Events.EventSlotPlacement>();

            if (module.Kind == ModuleKind.Demand)
            {
                if (!TryAssignSlots((ResponseDemand)module, playedCards, placements, out string assignError))
                {
                    Debug.LogWarning($"[Events] 回应被拒绝（{instanceId}）：{assignError}　—— 状态没变，可以重摆。");
                    return false;
                }
            }
            else if (playedCards != null && playedCards.Count > 0)
            {
                Debug.LogWarning($"[Events] 回应被拒绝（{instanceId}）：这个模块不需要放牌，直接点继续即可。");
                return false;
            }

            StoryRespondResult outcome = _engine.Respond(runtime, placements, LookupCard, out string why);
            if (outcome != StoryRespondResult.Accepted)
            {
                Debug.LogWarning($"[Events] 回应被拒绝（{instanceId}）：{why}（{outcome}）");
                return false;
            }

            // 引擎接受了才真出牌（顺序反过来的话，校验没过时玩家的牌已经被横置了）
            if (playedCards != null && playedCards.Count > 0) PlayResponseCards(playedCards);

            StoryAdvanceResult advance = _engine.Advance(runtime, UnityEngine.Random.value, CurrentHourOfDay(),
                                                         out ModuleExit taken, out string info);

            switch (advance)
            {
                case StoryAdvanceResult.Moved:
                    SyncTemporaryActions();
                    Debug.Log($"[Events] 事件 {instanceId} 走到模块 {runtime.CurrentModuleId}" +
                              $"（{(string.IsNullOrEmpty(taken?.Label) ? "无条件" : $"「{taken.Label}」")}）" +
                              $"：{runtime.Describe()}");
                    break;

                case StoryAdvanceResult.Finished:
                    Resolve(runtime, info ?? "剧情结束");
                    break;

                case StoryAdvanceResult.TooDeep:
                    Debug.LogWarning($"[Events] 事件 {instanceId} 步数超限，强制收尾：{info}");
                    Resolve(runtime, "步数超限");
                    break;

                default:
                    Debug.LogWarning($"[Events] 事件 {instanceId} 没能往前走（{advance}）：{info}");
                    break;
            }

            MarkChanged();
            return true;
        }

        /// <summary>
        /// 结算模块选牌（A2 / A3）：校验 → 记 Picks → **真的发牌进手牌** → 继续走该模块的出口。
        /// ★ 发牌是奖励和惩罚共用的唯一入口（惩罚 = 给坏牌，占手牌位）。
        /// </summary>
        public bool Settle(string instanceId, IReadOnlyList<string> cardIds, out string reason)
        {
            reason = null;
            SyncClock();

            StoryRuntime runtime = Get(instanceId);
            if (runtime == null) { reason = $"找不到事件 {instanceId}。"; return false; }

            if (runtime.Status != EventStatus.Responding)
            {
                reason = $"事件 {instanceId} 当前是 {runtime.Status}，不在结算阶段。";
                return false;
            }

            runtime.Touch();

            StoryRespondResult outcome = _engine.Settle(runtime, cardIds, out reason);
            if (outcome != StoryRespondResult.Accepted)
            {
                Debug.LogWarning($"[Events] 结算被拒绝（{instanceId}）：{reason}（{outcome}）　—— 状态没变，可以重选。");
                return false;
            }

            GrantCards(cardIds);

            // A3：结算完继续走出口；只有没有出口才收尾
            StoryAdvanceResult advance = _engine.Advance(runtime, UnityEngine.Random.value, CurrentHourOfDay(),
                                                         out ModuleExit taken, out string info);
            switch (advance)
            {
                case StoryAdvanceResult.Moved:
                    SyncTemporaryActions();
                    Debug.Log($"[Events] 结算完成（{instanceId}），走到模块 {runtime.CurrentModuleId}" +
                              $"（{(string.IsNullOrEmpty(taken?.Label) ? "无条件" : $"「{taken.Label}」")}）：{runtime.Describe()}");
                    break;

                case StoryAdvanceResult.Finished:
                    Resolve(runtime, info ?? "剧情结束");
                    break;

                case StoryAdvanceResult.TooDeep:
                    Debug.LogWarning($"[Events] 事件 {instanceId} 步数超限，强制收尾：{info}");
                    Resolve(runtime, "步数超限");
                    break;

                default:
                    Debug.LogWarning($"[Events] 结算后没能往前走（{advance}）：{info}");
                    break;
            }

            MarkChanged();
            return true;
        }

        /// <summary>把选中的牌造成实物塞进手牌（找不到图纸 ⇒ 报错跳过，绝不静默）。</summary>
        private void GrantCards(IReadOnlyList<string> cardIds)
        {
            if (cardIds == null || cardIds.Count == 0) return;

            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogError("[Events] 结算要发牌，但手牌系统没注册 —— 这些牌丢了。");
                return;
            }

            for (int i = 0; i < cardIds.Count; i++)
            {
                string id = cardIds[i];
                CardData data = LookupCard(id);
                if (data == null)
                {
                    Debug.LogError($"[Events] 结算要发的卡 {id} 在 CardCatalog 里找不到（检查卡牌索引）。");
                    continue;
                }
                hand.Add(data);
            }
        }

        /// <summary>兼容旧入口：领单栏的一张（= <see cref="Settle"/> 的单张转发）。</summary>
        public bool ClaimReward(string instanceId, string cardDataId, string toCharacterId = null)
        {
            if (string.IsNullOrEmpty(cardDataId))
            {
                Debug.LogWarning("[Events] ClaimReward 被忽略：没给卡牌 id。");
                return false;
            }

            return Settle(instanceId, new[] { cardDataId }, out string reason);
        }

        /// <summary>结算某条事件（收尾）。</summary>
        public bool Finish(string instanceId)
        {
            SyncClock();

            StoryRuntime runtime = Get(instanceId);
            if (runtime == null)
            {
                Debug.LogWarning($"[Events] Finish 被忽略：找不到事件 {instanceId}。");
                return false;
            }

            if (runtime.Status == EventStatus.Resolved) return true;

            Resolve(runtime, "手动结束");
            MarkChanged();
            return true;
        }

        /// <summary>丢弃某条事件（未结算就扔掉，会收回临时牌）。</summary>
        public bool Abandon(string instanceId)
        {
            SyncClock();

            StoryRuntime runtime = Get(instanceId);
            if (runtime == null)
            {
                Debug.LogWarning($"[Events] Abandon 被忽略：找不到事件 {instanceId}。");
                return false;
            }

            if (_focusedId == runtime.InstanceId) _focusedId = null;

            Remove(runtime);
            SyncTemporaryActions();
            Debug.LogWarning($"[Events] 事件 {instanceId} 已丢弃（未结算）。");
            MarkChanged();
            return true;
        }

        /// <summary>把已结算的事件立刻清出列表。</summary>
        public int ClearResolved()
        {
            SyncClock();

            int removed = 0;
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                if (_instances[i].Status != EventStatus.Resolved) continue;
                Remove(_instances[i]);
                removed++;
            }

            if (removed > 0)
            {
                Debug.Log($"[Events] 清掉 {removed} 条已结算事件。");
                MarkChanged();
            }

            return removed;
        }

        // =====================================================================
        //  IEventSystem（Core 的接口）：给列车 / 探险 / UI 用
        // =====================================================================

        public string SystemName => "Events";

        public void OnRegister(GameManager manager) { }

        public void OnSceneChanged(GameSceneId from, GameSceneId to) { }

        /// <summary>
        /// ★ 开链：来源节点 id + 指定剧情。
        /// storyId 为空 → 走 RollEvent（按权重摇一份）；非空 → 直接发指定剧情。
        /// 探路调用只传一个参数，行为不变。
        /// </summary>
        public string StartChain(string sourceNodeId, string storyId = null)
        {
            SyncClock();
            if (!EnsureReady()) return null;

            string id = string.IsNullOrEmpty(storyId)
                ? RollEvent(sourceNodeId)
                : Publish(storyId, sourceNodeId);
            if (string.IsNullOrEmpty(id)) return null;

            StoryRuntime active = ActiveInstance;
            if (active == null) Activate(Get(id));
            else Debug.Log($"[Events] 事件 {id} 已排队（当前处理中的是 {active.InstanceId}）。");

            return id;
        }

        /// <summary>当前处理中的事件出示的牌（没有则为 null）。</summary>
        public CardData CurrentEvent
        {
            get
            {
                SyncClock();
                StoryRuntime runtime = ActiveInstance;
                return runtime != null ? CurrentCardOf(runtime) : null;
            }
        }

        /// <summary>按钮式回应：对当前焦点事件提交。</summary>
        public void Respond(IReadOnlyList<CardInstance> playedCards)
        {
            SyncClock();

            StoryRuntime runtime = ActiveInstance;
            if (runtime == null)
            {
                Debug.LogWarning("[Events] Respond 被忽略：当前没有正在回应的事件。");
                return;
            }

            Respond(runtime.InstanceId, playedCards);
        }

        /// <summary>兼容旧入口：领焦点事件结算栏里的某一张（作用于**当前焦点实例**）。</summary>
        public void ClaimReward(string cardDataId, string toCharacterId = null)
        {
            SyncClock();

            StoryRuntime runtime = Get(_focusedId);
            if (runtime == null)
            {
                Debug.LogWarning("[Events] ClaimReward 被忽略：当前没有焦点事件。");
                return;
            }

            ClaimReward(runtime.InstanceId, cardDataId, toCharacterId);
        }

        /// <summary>结束当前事件链。</summary>
        public void FinishChain()
        {
            SyncClock();

            StoryRuntime runtime = ActiveInstance;
            if (runtime == null)
            {
                Debug.LogWarning("[Events] FinishChain 被忽略：当前没有处理中的事件。");
                return;
            }

            Finish(runtime.InstanceId);
        }

        /// <summary>是否正在事件链中（期间通常要屏蔽移动）。</summary>
        public bool InChain
        {
            get
            {
                SyncClock();
                return ActiveInstance != null;
            }
        }

        /// <summary>乙·停车动作牌（不是事件牌）。</summary>
        public IReadOnlyList<CardData> RequestStopActions(HexCoord hex)
        {
            SyncClock();
            if (!EnsureReady()) return Array.Empty<CardData>();

            var result = new List<CardData>();
            IReadOnlyList<CardData> cards = _deck.StopActionCards;
            for (int i = 0; i < cards.Count; i++)
            {
                CardData card = cards[i];
                if (card == null || !card.IsValid || card.Kind != CardKind.Action) continue;
                result.Add(card);
            }

            Debug.Log($"[Events] 停车动作牌请求（{hex}）：{result.Count} 张。");
            return result;
        }

        /// <summary>
        /// 甲·行驶突发事件：**薄封装**。
        /// 摇取已统一到 <see cref="RollEvent"/>；这里保留只为兼容 EventCardSlideInView
        /// （别人写的 F9 演示件，本次不改它）。
        /// ★ 触发时机仍未定 —— 目前只有调试/沙盒会调。
        /// </summary>
        public CardData RollTravelEvent()
        {
            string id = RollEvent();
            if (string.IsNullOrEmpty(id)) return null;

            CardData card = EntryCardOf(Get(id));
            if (card == null)
            {
                Debug.LogWarning($"[Events] 行驶事件摇到了 {id}，但入口模块没有出示卡牌，不弹窗。");
                return null;
            }

            if (TravelEventPresenter != null)
            {
                TravelEventPresenter(card);
                Debug.Log($"[Events] 行驶事件摇到「{Name(card)}」，已交给展示通道。");
            }
            else
            {
                Debug.Log($"[Events] 行驶事件摇到「{Name(card)}」，" +
                          "但没有任何展示通道登记（EventSystem.TravelEventPresenter 为空），只 roll 不弹。");
            }

            return card;
        }

        // =====================================================================
        //  内部：焦点 / 列表
        // =====================================================================

        private StoryRuntime Get(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            return _byId.TryGetValue(instanceId, out StoryRuntime runtime) ? runtime : null;
        }

        /// <summary>当前正在处理（Responding）的那条。</summary>
        private StoryRuntime ActiveInstance
        {
            get
            {
                StoryRuntime focused = Get(_focusedId);
                return focused != null && focused.Status == EventStatus.Responding ? focused : null;
            }
        }

        private int CountPending()
        {
            int count = 0;
            for (int i = 0; i < _instances.Count; i++)
            {
                if (_instances[i].Status != EventStatus.Resolved) count++;
            }
            return count;
        }

        /// <summary>让某条事件成为焦点（原来那条停靠）。</summary>
        private void Activate(StoryRuntime runtime)
        {
            if (runtime == null || runtime.Status == EventStatus.Resolved) return;

            StoryRuntime previous = Get(_focusedId);
            if (previous != null && previous != runtime) Park(previous);

            _focusedId = runtime.InstanceId;
            runtime.Status = EventStatus.Responding;
            runtime.Touch();

            SyncTemporaryActions();
            MarkChanged();
        }

        /// <summary>停靠：让出焦点，回到待处理，并收回它的临时行动牌。</summary>
        private void Park(StoryRuntime runtime)
        {
            if (runtime == null || runtime.Status != EventStatus.Responding) return;

            runtime.Status = EventStatus.Published;
            runtime.Touch();   // 回到 Published，无操作计时从头算（不然一停下就被清理）

            SyncTemporaryActions();
            Debug.Log($"[Events] 事件 {runtime.InstanceId} 停靠回待处理（焦点让给别人，临时行动牌已收回）。");
        }

        private void Resolve(StoryRuntime runtime, string reason)
        {
            if (runtime == null || runtime.Status == EventStatus.Resolved) return;

            runtime.Status = EventStatus.Resolved;
            runtime.ResolvedSeconds = 0f;
            if (_focusedId == runtime.InstanceId) _focusedId = null;

            SyncTemporaryActions();
            Services.UI?.ShowSettlement(runtime.InstanceId);

            Debug.Log($"[Events] 事件 {runtime.InstanceId} 已结束（{reason}）。路径：{runtime.Describe()}");
            ChainFinished?.Invoke(runtime.InstanceId);
        }

        private void Remove(StoryRuntime runtime)
        {
            if (runtime == null) return;

            _instances.Remove(runtime);
            _byId.Remove(runtime.InstanceId);
        }

        private void AbandonAll(string reason)
        {
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                Debug.Log($"[Events] 事件 {_instances[i].InstanceId} 随事件系统一起丢弃（{reason}）。");
                _instances.RemoveAt(i);
            }

            _byId.Clear();
            _snapshotCache.Clear();
            _focusedId = null;
        }

        // =====================================================================
        //  内部：牌 / 手牌
        // =====================================================================

        /// <summary>当前区域（拿不到就返回荒野）。</summary>
        private RegionType CurrentRegion()
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null) return RegionType.Wilderness;
            return manager.State.World.CurrentRegion;
        }

        /// <summary>
        /// 当前地形。★ 现在恒返回雪原：GameState 里没有地形字段，
        /// 地形要等 Map 系统给出“脚下是哪一格”的查询。剧情的 allowedTerrains 留空就不受影响。
        /// </summary>
        private TerrainType CurrentTerrain()
        {
            return TerrainType.Snowfield;
        }

        private string DescribeStoryIds()
        {
            if (_library == null || _library.Count == 0) return "(没有任何剧情)";

            var ids = new List<string>(_library.Count);
            for (int i = 0; i < _library.Count; i++) ids.Add(_library.Stories[i].StoryId);
            return string.Join(", ", ids);
        }

        /// <summary>入口模块出示的牌（给列表缩略图用）。</summary>
        private CardData EntryCardOf(StoryRuntime runtime)
        {
            if (runtime == null) return null;
            EventModule entry = runtime.Story.Entry;
            return entry is EventNode node ? LookupCard(node.Card) : null;
        }

        /// <summary>当前模块出示的牌（非事件节点为 null）。</summary>
        private CardData CurrentCardOf(StoryRuntime runtime)
        {
            if (runtime == null) return null;
            return runtime.CurrentModule is EventNode node ? LookupCard(node.Card) : null;
        }

        private static string Name(CardData card)
        {
            if (card == null) return "(空牌)";
            return !string.IsNullOrEmpty(card.DisplayName) ? card.DisplayName : card.Id;
        }

        /// <summary>把玩家拖进来的实物牌分配成"哪个槽位放了哪张图纸"。任一放不下就整体拒绝。</summary>
        private bool TryAssignSlots(ResponseDemand demand, IReadOnlyList<CardInstance> playedCards,
                                    List<Snowrail.Events.EventSlotPlacement> placements, out string error)
        {
            error = null;
            placements.Clear();

            if (playedCards == null || playedCards.Count == 0) return true;   // 空回应合法

            var used = new HashSet<int>();

            for (int i = 0; i < playedCards.Count; i++)
            {
                CardInstance instance = playedCards[i];
                if (instance == null || instance.Data == null)
                {
                    error = $"第 {i + 1} 张回应牌是空的。";
                    placements.Clear();
                    return false;
                }

                EventSlot slot = null;
                for (int s = 0; s < demand.Slots.Count; s++)
                {
                    EventSlot candidate = demand.Slots[s];
                    if (candidate == null || used.Contains(candidate.Index)) continue;
                    if (!candidate.Accepts(instance.Data)) continue;

                    slot = candidate;
                    break;
                }

                if (slot == null)
                {
                    error = demand.Slots.Count == 0
                        ? $"『{Name(instance.Data)}』放不进去：这个模块不需要回应。"
                        : $"『{Name(instance.Data)}』没有可用的槽位（已占满，或没有槽位接受这种牌）。";
                    placements.Clear();
                    return false;
                }

                used.Add(slot.Index);
                placements.Add(new Snowrail.Events.EventSlotPlacement
                {
                    SlotIndex = slot.Index,
                    CardDataId = instance.Data.Id,
                });
            }

            return true;
        }

        /// <summary>真的把玩家的牌打出去（横置）。</summary>
        private static void PlayResponseCards(IReadOnlyList<CardInstance> playedCards)
        {
            var hand = Services.Hand;
            if (hand == null || playedCards == null) return;

            for (int i = 0; i < playedCards.Count; i++)
            {
                if (playedCards[i] == null) continue;
                hand.TryPlayInstance(playedCards[i]);
            }
        }

        /// <summary>当前已插进手牌的那一批临时牌（拼接后的 id 串；空串 = 没插）。</summary>
        private string _temporarySetKey = string.Empty;

        /// <summary>
        /// 临时行动牌只该在「焦点事件处于 ResponseDemand 且未结算」期间存在，
        /// 且**只认模块自己写的 `tempCards`**（不写就是没有，没有全局池兜底）。
        /// 所有会改变状态的地方都调它一次（幂等）：期望集合变了就先收再插。
        /// </summary>
        private void SyncTemporaryActions()
        {
            var hand = Services.Hand;
            if (hand == null) return;

            StoryRuntime runtime = Get(_focusedId);
            var demand = runtime != null && runtime.Status == EventStatus.Responding
                ? runtime.CurrentModule as ResponseDemand
                : null;

            List<string> ids = demand != null ? demand.TempCards : null;
            string key = ids != null && ids.Count > 0 ? string.Join(",", ids) : string.Empty;

            if (string.Equals(key, _temporarySetKey, System.StringComparison.Ordinal)) return;

            // 先把上一批收回（换了模块 / 结束 / 让出焦点都走这条）
            hand.RecycleTemporary();
            _temporarySetKey = key;

            if (key.Length == 0) return;

            var cards = new List<CardData>(ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                CardData card = LookupCard(ids[i]);
                if (card == null)
                {
                    Debug.LogError($"[Events] 临时牌 {ids[i]} 在 CardCatalog 里找不到（检查卡牌索引）。");
                    continue;
                }
                cards.Add(card);
            }

            if (cards.Count > 0) hand.AddTemporary(cards);
        }

        // =====================================================================
        //  条件表达式（P1）
        // =====================================================================

        /// <summary>已报过 Warning 的条件文本（同一段只吵一次）。</summary>
        private readonly HashSet<string> _reportedConditions = new HashSet<string>();

        /// <summary>
        /// 出口条件求值。<b>解析失败 ⇒ 当成“不成立”</b>（宁可走不了，也不能静默放过一段写错的条件）。
        /// 内容里的路径写错了（比如引用了没声明的变量）同样是不成立，不会报错。
        /// </summary>
        private bool EvaluateCondition(string condition, StoryRuntime runtime)
        {
            if (string.IsNullOrWhiteSpace(condition)) return true;

            EventExpression expression = EventExpressionCache.Get(condition, out string error);
            if (expression == null)
            {
                if (_reportedConditions.Add(condition))
                    Debug.LogWarning($"[Events] 条件写错了，按「不成立」处理：{condition}（{error}）");
                return false;
            }

            return expression.Evaluate(new StoryExpressionContext(runtime, GlobalFact));
        }

        /// <summary>
        /// <c>g.xxx</c> 世界快照。没接入的 key 返回 None ⇒ 条件不成立。
        /// ★ 现在接入的是 region / terrain / hour / hand；
        ///   party、injured、trainHp、bodyTemp 等 GameState 里没现成字段的，等对应系统就位再添。
        /// </summary>
        private ExprValue GlobalFact(string key)
        {
            switch (key)
            {
                case "region": return ExprValue.FromStr(CurrentRegion().ToString());
                case "terrain": return ExprValue.FromStr(CurrentTerrain().ToString());
                case "hour": return ExprValue.FromInt(Mathf.FloorToInt(CurrentHourOfDay()));
                case "hand": return ExprValue.FromList(HandCardIds());
                default: return ExprValue.None;
            }
        }

        private static IReadOnlyList<string> HandCardIds()
        {
            var hand = Services.Hand;
            if (hand == null || hand.Hand == null) return System.Array.Empty<string>();

            var list = new List<string>(hand.Hand.Count);
            for (int i = 0; i < hand.Hand.Count; i++)
            {
                CardInstance card = hand.Hand[i];
                if (card != null && card.Data != null && !string.IsNullOrEmpty(card.Data.Id)) list.Add(card.Data.Id);
            }
            return list;
        }
    }
}
