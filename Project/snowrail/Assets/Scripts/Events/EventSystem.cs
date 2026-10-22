// =============================================================================
// EventSystem.cs - T10 事件系统（纯逻辑，**不含任何 UI**）
//
// 【一句话】维护"可以同时存在多条"的事件列表；每条事件是一张**事件图**上的一次行走：
//           出示事件牌 → 玩家往槽位里放牌回应 → 沿箭头走到下一张 → …… → 奖励三选一 → 结算。
//           甲·行驶突发事件（RollTravelEvent）已实现第 3 层「roll 到之后怎么展示」；
//           第 1 层「什么时候 roll」与第 2 层「牌池怎么随列车 / 人物状态变化」仍待定。
//
// ── 本类只做"注册表 + 调度"，规则不在这里 ──────────────────────────────
//   从一张牌走到下一张牌、回应怎么算、槽位怎么校验 → Model/EventEngine.cs
//   一条事件的运行时状态                          → Model/EventRuntime.cs
//   节点与箭头怎么配                              → Model/EventCatalog.cs / EventNode / EventEdge
//   给 UI 的槽位 + 箭头快照                       → Model/EventGraphView.cs
//   本类负责：单例、Services 注册、真实的 Time、随机数、世界状态打包，
//             以及所有跨系统调用（Services.Hand / Services.UI）。
//   ★ 这条分界的意义：引擎是纯函数，能在 dotnet 里被断言（工具/T10/EventGraphSelfTest）。
//
// ── 谁调我 ───────────────────────────────────────────────────────────────
//   列车（T2）：停车后  RequestStopActions(hex)   ← 乙·返回「下车 / 休息」**动作牌**，不开链
//   探险（T4）：走到节点 StartChain(nodeId)       ← 丙·按"区域 + 地形"取池开链
//   突发事件（甲）：RollTravelEvent()             ← 已实现：抽牌 → TravelEventPresenter；触发时机待定
//   UI（T6）： Services.Get<IEventRegistry>() 读 ActiveEvents / GetView / 订阅 Changed，
//              玩家操作后调 Focus / Respond(id,…) / ClaimReward(id,…) / Finish(id) / Abandon(id)
//   调试：Play 模式下顶部菜单 Snowrail → 事件系统调试（见 Events/Editor/EventSystemDebugMenu.cs）
//
// ── 我调谁 ───────────────────────────────────────────────────────────────
//   Services.Hand：AddTemporary / RecycleTemporary / IsInHand / TryPlayInstance / Add
//   Services.UI  ：ShowSettlement（T6 实现；为空时静默跳过）
//   GameManager.Instance.State.World + Services.Map：只读，用来打包事件条件要的上下文
//
// ── 状态机（每条事件各自一份）────────────────────────────────────────────
//     Published ──Focus──► Responding ──回应后没箭头可走──► RewardsOffered ──领奖/结算──► Resolved
//         ▲                    │
//         └──── Park ──────────┘（焦点被别的事件抢走时"停靠"回 Published）
//   Resolved 的条目在 ResolvedLingerSeconds 之后自动移出列表。
//   ★ Responding → RewardsOffered 不再是"第几张走完了"，而是**引擎判定这个节点
//     没有任何箭头可走**（Advance 返回 ChainEnded）。同一张牌后面接什么，由
//     回应结果 + 世界条件决定，发布时并不知道。
//
// ── 三条不变式（改代码时别破坏）──────────────────────────────────────────
//   ① 同一时刻**最多一条 Responding**。原因：手牌的临时行动区是全局唯一的
//      （Services.Hand.AddTemporary / RecycleTemporary），两条同时"回应中"会互相抢牌。
//      Focus 到另一条时，原焦点自动 Park 回 Published 并 RecycleTemporary 收回临时牌。
//   ② 可以同时有多条 Published（排队等玩家处理），也可以同时有多条 RewardsOffered（领奖不抢资源）。
//   ③ 时间只来自真实时间：**任何一次公开 API 调用都会先补上真实经过的时间**，
//      所以超时清理既不依赖 UI，也不依赖每帧被调用。
//      ★ 只有 Published 阶段计无操作时间（玩家一开始处理就停表，用户裁定 Q7）。
//
// ── ★★★ 可调数值都在下面这几行，想改就改这里 ★★★ ─────────────────────────
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Events
{
    /// <summary>
    /// 事件系统：多事件列表 + 事件图推进（同时实现 Core 的 <see cref="IEventSystem"/> 与事件列表接口 <see cref="IEventRegistry"/>）。
    /// ★ 2026-10-20：从纯 C# 类改成 <see cref="MonoBehaviour"/>，由 <see cref="GameManager"/> 在 Awake 里
    ///   <c>AddComponent</c> + <c>RegisterSystem</c>（和 SceneFlowManager / UIManager 同一套）；
    ///   原来的 <c>Events/EventSystemGameBoot.cs</c>（boot / shutdown 静态回调）已删除。
    /// ★ 生命周期：<see cref="Awake"/> 读 Resources 里的全局默认牌库；<see cref="OnDestroy"/> 收尾。
    ///   测试想换一份小牌库，直接调 <see cref="Configure"/>，不用碰 Resources。
    /// </summary>
    public sealed class EventSystem : MonoBehaviour, IEventSystem, IEventRegistry
    {
        // ─────────────────────────────────────────────────────────────────────
        //  ★ 可调数值
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 一条事件"发布后多久没人接取"就自动清理（秒）。&lt;= 0 表示永不超时。
        /// ★ 想改超时就改这一行。★ 已经 Focus（开始处理）的事件不再计时（用户裁定 Q7）。
        /// ★ 30 是**测试值**，随时可能改。
        /// </summary>
        public const float DefaultTimeToLiveSeconds = 30f;

        /// <summary>结算（Resolved）之后还在列表里停留多久（秒），给 UI／玩家看一眼的时间。★ 想改就改这一行。</summary>
        public const float ResolvedLingerSeconds = 1f;

        /// <summary>同时存在的事件上限（不含已结算的；0 = 不限）。</summary>
        public const int DefaultMaxConcurrentEvents = 5;

        /// <summary>一次结算最多给几张奖励（Tasks.md 要求"三选一"）。</summary>
        public const int MaxRewardChoices = 3;

        private const string NotReadyWarning = "[Events] 事件系统未初始化：全局默认牌库（Assets/Resources/EventData/EventDeck.asset）没加载成功。";

        /// <summary>自动合成节点 id 的前缀。带这个前缀的节点不是策划配的，是运行时兜底造的。</summary>
        private const string AutoNodePrefix = "auto:";

        private static readonly List<CardData> EmptyCards = new List<CardData>();

        // ─────────────────────────────────────────────────────────────────────
        //  单例
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>当前实例；未初始化时为 null。</summary>
        public static EventSystem Instance { get; private set; }

        /// <summary>当前使用的牌库（未初始化时为 null）。</summary>
        public static EventDeckConfig Deck => Instance != null ? Instance._deck : null;

        /// <summary>当前使用的事件目录（没配时为 null；此时系统跑的是自动合成的单牌图）。</summary>
        public static EventCatalog Catalog => Instance != null ? Instance._catalog : null;

        // ─────────────────────────────────────────────────────────────────────
        //  生命周期（2026-10-20：由 GameManager 在 Awake 里 AddComponent 挂到 [GameManager] 上）
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// ★ Unity 在 <c>AddComponent</c> 时会**同步**调这个 —— 所以 <c>Services.Get&lt;IEventRegistry&gt;()</c>
        ///   在 <c>GameManager.Awake</c> 返回时就已经可用，早于任何场景的 <c>Start()</c>。
        /// ★ 牌库读不到只打警告，不崩（各方法会打警告返回空，界面上什么都不发生）。
        ///
        /// ★★ 单例只应该有一份，**这件事由 Unity 场景纪律保证**：
        ///    不要在场景里手挂 <c>EventSystem</c> 组件 —— 它只由 <c>GameManager</c>（组合根）创建。
        ///    下面的守卫只是最后一道网，不是允许重复的理由：
        ///    真出现第二份时它不会报错，而是**静默接管** Services 注册
        ///    （<c>Services.Register</c> 就是 <c>Dictionary</c> 覆盖），
        ///    症状会变成“事件牌堆突然空了”，极难查。
        /// </summary>
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Events] 已存在 EventSystem 实例，本份移除。" +
                                 "它只由 GameManager 组合根创建 —— 在场景里手挂组件是违反场景纪律的。", this);
                Destroy(this);
                return;
            }

            Instance = this;
            Configure(Resources.Load<EventDeckConfig>(DefaultDeckResourcePath),
                      Resources.Load<EventCatalog>(DefaultCatalogResourcePath));
        }

        /// <summary>
        /// 退出 Play / <c>[GameManager]</c> 被销毁时清干净：摘单例、收回临时行动牌、摘 Services 注册。
        /// （原来是 static <c>Reset()</c>，由 GameManager 的 shutdown 回调调；现在随组件销毁自动执行。）
        /// </summary>
        private void OnDestroy()
        {
            if (Instance != this) return;

            Instance = null;                  // 先摘单例，避免清理过程中有人拿到半死的实例
            AbandonAll("OnDestroy");
            Services.Unregister<IEventSystem>();
            Services.Unregister<IEventRegistry>();
        }

        /// <summary>
        /// 绑定牌库 + 事件目录并注册到 Services。**幂等**（同一组引用重复调用不重建）。
        /// deck 为空会打警告并保持原状。
        /// ★ 保持 public：测试可以拿一份只含 2 张牌的假牌库把它换掉，不用碰 Resources。
        /// </summary>
        /// <param name="deck">牌库（必须）。</param>
        /// <param name="catalog">
        /// 事件图总表（可选）。为空时系统会自动合成一份"每个事件牌一个入口节点、
        /// 后面没有箭头"的兜底图 —— 也就是**一张牌一个事件**的老行为，保证没配图的工程也能跑。
        /// 一旦拖入真的 EventCatalog，分支就会按图走。
        /// </param>
        public void Configure(EventDeckConfig deck, EventCatalog catalog = null)
        {
            if (deck == null)
            {
                Debug.LogWarning($"[Events] 未找到全局默认牌库（Assets/Resources/{DefaultDeckResourcePath}.asset），事件系统未初始化。");
                return;
            }

            if (_deck == deck && _catalog == catalog) return;   // 幂等

            _deck = deck;
            _catalog = catalog;
            _clock = Time.realtimeSinceStartup;

            // 没配目录 → 临时造一份兜底图，好让"引擎只有一条代码路径"这件事成立
            // （而不是在 EventSystem 里再留一套 if-else 的老逻辑）。
            EventCatalog graph = catalog != null ? catalog : BuildAutoCatalog(deck);
            _engine = new EventEngine(graph);
            BuildCardIndex();

            Services.Register<IEventSystem>(this);      // Core 的旧接口：停车请求 / 探险开链
            Services.Register<IEventRegistry>(this);    // Events 自己的接口：UI 用

            Debug.Log($"[Events] 事件系统已初始化：事件牌 {deck.EventCards.Count}、停车动作牌 {deck.StopActionCards.Count}、" +
                      $"回应牌 {deck.ResponseActionCards.Count}、奖励牌 {deck.RewardCards.Count}；" +
                      (catalog != null
                          ? $"事件图 {catalog.name}（节点 {catalog.Nodes.Count}，入口 {catalog.Entries.Count}）。"
                          : "★ 没有配 EventCatalog，已启用兜底图（每个事件牌各一个入口节点、没有分支）。"));
        }

        // ─────────────────────────────────────────────────────────────────────
        //  全局引导（不依赖任何场景挂载）
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>全局默认牌库在 Resources 里的路径（不带扩展名）。资产实际位置：Assets/Resources/EventData/EventDeck.asset</summary>
        public const string DefaultDeckResourcePath = "EventData/EventDeck";

        /// <summary>全局默认事件图在 Resources 里的路径（不带扩展名）。资产位置：Assets/Resources/EventData/EventCatalog.asset</summary>
        public const string DefaultCatalogResourcePath = "EventData/EventCatalog";

        // ─────────────────────────────────────────────────────────────────────
        //  内部状态
        // ─────────────────────────────────────────────────────────────────────

        private readonly List<EventRuntime> _instances = new List<EventRuntime>();
        private readonly Dictionary<string, EventRuntime> _byId = new Dictionary<string, EventRuntime>();
        private readonly List<IEventSnapshot> _snapshotCache = new List<IEventSnapshot>();
        private readonly Dictionary<string, CardData> _cardIndex = new Dictionary<string, CardData>();

        private EventEngine _engine;
        private EventDeckConfig _deck;
        private EventCatalog _catalog;
        private string _focusedId;
        private int _idSeed;
        private int _maxConcurrentEvents = DefaultMaxConcurrentEvents;
        private float _clock;      // 上次同步时间用的 Time.realtimeSinceStartup
        private bool _syncing;     // 防止 SyncClock 重入

        // ─────────────────────────────────────────────────────────────────────
        //  IEventRegistry：读
        // ─────────────────────────────────────────────────────────────────────

        /// <inheritdoc />
        public IReadOnlyList<IEventSnapshot> ActiveEvents
        {
            get
            {
                SyncClock();
                _snapshotCache.Clear();
                for (int i = 0; i < _instances.Count; i++) _snapshotCache.Add(new EventSnapshotView(_instances[i]));
                return _snapshotCache;
            }
        }

        /// <inheritdoc />
        public IEventSnapshot Focused
        {
            get
            {
                SyncClock();
                var runtime = Get(_focusedId);
                return runtime != null ? new EventSnapshotView(runtime) : null;
            }
        }

        /// <inheritdoc />
        public int MaxConcurrentEvents
        {
            get => _maxConcurrentEvents;
            set => _maxConcurrentEvents = Mathf.Max(0, value);
        }

        /// <inheritdoc />
        public event Action Changed;

        /// <summary>
        /// 把某条事件**当前所在节点**算成一份给 UI 的图快照（槽位 + 箭头 + 历史）。
        /// ★ 这是 T10 交给 T6 的全部东西：T10 出数据，画箭头是 T6 的事（用户裁定 Q1-A）。
        /// 找不到事件时返回 null。
        /// </summary>
        public EventGraphView GetView(string instanceId)
        {
            SyncClock();
            var runtime = Get(instanceId);
            if (runtime == null) return null;
            return _engine.BuildView(runtime, BuildContext(), LookupCard);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  IEventRegistry：写（按实例 id 操作）
        // ─────────────────────────────────────────────────────────────────────

        /// <inheritdoc />
        public string Publish(CardData blueprint, string sourceNodeId = null, float timeToLive = DefaultTimeToLiveSeconds)
        {
            SyncClock();
            if (!EnsureReady()) return null;

            int pending = CountPending();
            if (_maxConcurrentEvents > 0 && pending >= _maxConcurrentEvents)
            {
                Debug.LogWarning($"[Events] 发布被拒绝：同时存在的事件已达上限 {_maxConcurrentEvents} 条（当前 {pending} 条）。");
                return null;
            }

            bool explicitTrigger = IsEventCard(blueprint);
            CardData firstCard = explicitTrigger ? blueprint : PickEventCard();
            if (firstCard == null)
            {
                Debug.LogWarning("[Events] 发布被拒绝：牌库里没有可用的 Kind = Event 牌。");
                return null;
            }

            EventNode entry = ResolveEntryNode(firstCard);
            if (entry == null)
            {
                Debug.LogWarning($"[Events] 发布被拒绝：事件牌『{Name(firstCard)}』({firstCard.Id}) 在事件目录里" +
                                 "没有对应的入口节点（IsEntry = true、Card 指向这张牌）。" +
                                 "要么给它配一个节点，要么把它从牌库的事件牌池里去掉。");
                return null;
            }

            float hour = CurrentHourOfDay();
            var runtime = new EventRuntime(NewInstanceId(), entry.Id, firstCard, sourceNodeId, hour, timeToLive);
            if (!_engine.Start(runtime, hour))
            {
                // 引擎内部已经打过警告了（说的是哪个节点找不到）
                return null;
            }

            _instances.Add(runtime);
            _byId[runtime.InstanceId] = runtime;

            Debug.Log($"[Events] 发布事件 {runtime.InstanceId}『{runtime.DisplayTitle}』：" +
                      $"入口 {DescribeNode(entry)}，" +
                      $"来源 {(string.IsNullOrEmpty(sourceNodeId) ? "-" : sourceNodeId)}，" +
                      (timeToLive > 0f
                          ? $"{timeToLive:0.#}s 内没人接取就自动清理（一旦开始处理即停表）"
                          : "不过期") + "。");

            ChainStarted?.Invoke(runtime.InstanceId);
            MarkChanged();
            return runtime.InstanceId;
        }

        /// <inheritdoc />
        public bool Focus(string instanceId)
        {
            SyncClock();
            var target = Get(instanceId);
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

        /// <inheritdoc />
        public bool Respond(string instanceId, IReadOnlyList<CardInstance> playedCards)
        {
            SyncClock();
            var runtime = Get(instanceId);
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

            // ① 把"玩家拖进来的实物牌"翻译成"哪个槽位放了哪张图纸"（Q4-A：一个槽位恰好一张）
            var placements = new List<EventSlotPlacement>();
            if (!TryAssignSlots(runtime, playedCards, placements, out string assignError))
            {
                Debug.LogWarning($"[Events] 回应被拒绝（{instanceId}）：{assignError}　—— 状态没变，可以重摆。");
                return false;
            }

            // ② 交给引擎校验并锁定（Q5-A：每个节点只回应一次）
            RespondOutcome outcome = _engine.Respond(runtime, placements, LookupCard, out string reason);
            if (outcome != RespondOutcome.Accepted)
            {
                Debug.LogWarning($"[Events] 回应被拒绝（{instanceId}）：{reason}（{outcome}）");
                return false;
            }

            // ③ 引擎接受了才真出牌。顺序反过来的话，校验没过时玩家的牌已经被横置掉了。
            PlayResponseCards(playedCards);

            // ④ 沿箭头往前走一步。★ 这一步才知道"后面接的是哪张牌"
            EventContext context = BuildContext();
            AdvanceOutcome advance = _engine.Advance(runtime, context, UnityEngine.Random.value, CurrentHourOfDay(),
                                                     out EventEdge edge, out CardData[] resolved, LookupCard);

            switch (advance)
            {
                case AdvanceOutcome.Moved:
                    PrepareResponseActions(runtime);
                    Debug.Log($"[Events] 事件 {instanceId} 回应后走到下一张" +
                              $"（{(string.IsNullOrEmpty(edge.Label) ? "无条件" : $"「{edge.Label}」")}）" +
                              $"：『{Name(runtime.Path.Current.Card)}』。");
                    break;

                case AdvanceOutcome.ChainEnded:
                    Services.Hand?.RecycleTemporary();
                    OfferRewards(runtime);
                    break;

                case AdvanceOutcome.TooDeep:
                    Debug.LogWarning($"[Events] 事件 {instanceId} 走过了 {EventEngine.MaxPathLength} 步，判定为图上配了环，强制收尾。");
                    Services.Hand?.RecycleTemporary();
                    OfferRewards(runtime);
                    break;

                default:
                    // NotRespondedYet / NodeMissing：图被改坏了，留在原地等排查
                    Debug.LogWarning($"[Events] 事件 {instanceId} 没能往前走（{advance}），先停在当前节点。");
                    break;
            }

            MarkChanged();
            return true;
        }

        /// <inheritdoc />
        public bool ClaimReward(string instanceId, string cardDataId, string toCharacterId = null)
        {
            SyncClock();
            var runtime = Get(instanceId);
            if (runtime == null)
            {
                Debug.LogWarning($"[Events] ClaimReward 被忽略：找不到事件 {instanceId}。");
                return false;
            }

            if (runtime.Status != EventStatus.RewardsOffered)
            {
                Debug.LogWarning($"[Events] ClaimReward 被忽略：事件 {instanceId} 当前是 {runtime.Status}，没有可领的奖励。");
                return false;
            }

            CardData reward = FindReward(runtime, cardDataId);
            if (reward == null)
            {
                Debug.LogWarning($"[Events] ClaimReward 被忽略：奖励 '{cardDataId}' 不在这次的可选奖励里。");
                return false;
            }

            var hand = Services.Hand;
            if (hand == null)
            {
                // 手牌系统还没实现（原型阶段常见）。★ 不改状态，等手牌可用后玩家还能再领。
                Debug.LogWarning("[Events] 领奖暂缓：手牌系统不可用（Services.Hand 为空）。");
                return false;
            }

            var added = hand.Add(reward, CardZone.Hand, toCharacterId);
            if (added == null)
            {
                Debug.LogWarning($"[Events] 奖励『{Name(reward)}』放入手牌失败（手牌系统拒绝，详见手牌系统日志）。");
                return false;
            }

            runtime.TakeReward(reward);
            Debug.Log($"[Events] 领取奖励『{Name(reward)}』{(string.IsNullOrEmpty(toCharacterId) ? string.Empty : $" → {toCharacterId}")}。");

            Resolve(runtime, "已领奖");
            MarkChanged();
            return true;
        }

        /// <inheritdoc />
        public bool Finish(string instanceId)
        {
            SyncClock();
            var runtime = Get(instanceId);
            if (runtime == null)
            {
                Debug.LogWarning($"[Events] Finish 被忽略：找不到事件 {instanceId}。");
                return false;
            }

            if (runtime.Status == EventStatus.Resolved) return true;

            Services.Hand?.RecycleTemporary();
            Resolve(runtime, "手动结算");
            MarkChanged();
            return true;
        }

        /// <inheritdoc />
        public bool Abandon(string instanceId)
        {
            SyncClock();
            var runtime = Get(instanceId);
            if (runtime == null)
            {
                Debug.LogWarning($"[Events] Abandon 被忽略：找不到事件 {instanceId}。");
                return false;
            }

            if (runtime.Status == EventStatus.Responding) Services.Hand?.RecycleTemporary();
            if (_focusedId == runtime.InstanceId) _focusedId = null;

            Remove(runtime);
            Debug.LogWarning($"[Events] 事件 {instanceId} 已丢弃（未结算）。");
            MarkChanged();
            return true;
        }

        /// <inheritdoc />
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

        // ─────────────────────────────────────────────────────────────────────
        //  IEventSystem（Core 的接口，签名固定）：给列车 / 探险 / UI 用
        // ─────────────────────────────────────────────────────────────────────

        /// <inheritdoc />
        public string SystemName => "Events";

        /// <summary>注册到 GameManager 时无需额外工作（牌库由 Bootstrap 显式传入）。</summary>
        public void OnRegister(GameManager manager) { }

        /// <summary>事件跨场景存活，场景切换不做任何处理。</summary>
        public void OnSceneChanged(GameSceneId from, GameSceneId to) { }

        /// <summary>是否有事件正在回应中（期间通常要屏蔽移动与其他输入）。</summary>
        public bool InChain
        {
            get
            {
                SyncClock();
                return ActiveInstance != null || FirstRewardInstance() != null;
            }
        }

        /// <summary>当前正在回应的事件牌（给 UI / 探险读）。</summary>
        public CardData CurrentEvent
        {
            get
            {
                SyncClock();
                var runtime = ActiveInstance;
                EventStep step = runtime != null ? runtime.Path.Current : null;
                return step != null ? step.Card : null;
            }
        }

        /// <summary>当前待选的奖励牌（三选一）。空 = 还没到选奖励的时候。</summary>
        public IReadOnlyList<CardData> OfferedRewards
        {
            get
            {
                SyncClock();
                var runtime = ActiveInstance ?? FirstRewardInstance();
                return runtime != null ? runtime.PendingRewards : EmptyCards;
            }
        }

        /// <summary>开链（发布）与结算结束的通知。参数是事件实例 id。</summary>
        public event Action<string> ChainStarted;
        public event Action<string> ChainFinished;

        /// <summary>按"区域 + 地形"取出可用的事件牌池（策划书 4.1 / 图2）。空数组字段 = 不过滤。</summary>
        public IReadOnlyList<CardData> GetEventPool(RegionType region, TerrainType terrain)
        {
            SyncClock();
            if (!EnsureReady()) return EmptyCards;

            var result = new List<CardData>();
            var cards = _deck.EventCards;
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (!IsEventCard(card)) continue;
                if (!Allows(card.AllowedRegions, region)) continue;
                if (!Allows(card.AllowedTerrains, terrain)) continue;
                result.Add(card);
            }

            return result;
        }

        /// <summary>乙·停车动作牌：返回「下车 / 休息」这类**动作牌**（不是事件牌）。</summary>
        public IReadOnlyList<CardData> RequestStopActions(HexCoord hex)
        {
            SyncClock();
            if (!EnsureReady()) return EmptyCards;

            var result = new List<CardData>();
            var cards = _deck.StopActionCards;
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null || !card.IsValid || card.Kind != CardKind.Action) continue;
                result.Add(card);
            }

            Debug.Log($"[Events] 停车动作牌请求（{hex}）：{result.Count} 张。");
            return result;
        }

        /// <summary>
        /// 甲·行驶突发事件 roll 到牌之后的**展示通道**：谁想弹这张牌（比如事件牌滑入弹窗
        /// Snowrail.UI.EventCardSlideInView）就在自己的 OnEnable 里登记进来。
        ///
        /// ★ 这里刻意只留一个挂钩，而不是让事件系统自己去 new 一个 UI：
        ///   事件系统不认识任何 UI —— IUISystem 至今没有实现类（见 Docs/Architecture.md）。
        /// ★ 没人登记时 RollTravelEvent 只 roll 不弹，并打一条日志说明。
        /// </summary>
        public static System.Action<CardData> TravelEventPresenter;

        /// <summary>
        /// 甲·行驶突发事件：从当前事件池抽一张事件牌，交给展示通道弹出来。
        ///
        /// ★ 本轮只补上了策划书三层里的**第 3 层「roll 到之后怎么处理」**：
        ///   - 第 1 层「什么时候 roll」：**仍然待定** —— 谁调用本方法由调用方决定，这里不发明触发规则。
        ///   - 第 2 层「池子怎么随列车 / 人物状态变化」：**仍然待定** —— 现在走的还是既有的
        ///     「当前区域 + 地形」池（GetCurrentEventPool），没有按状态增删。
        ///   详见 IEventSystem.RollTravelEvent 的注释。
        /// </summary>
        public CardData RollTravelEvent()
        {
            SyncClock();
            if (!EnsureReady()) return null;

            CardData card = PickEventCard();
            if (card == null)
            {
                Debug.LogWarning("[Events] 行驶突发事件：牌库里没有可用的事件牌"
                                 + "（没有 Kind = Event 的牌，或事件图里一张入口节点都没配）。");
                return null;
            }

            if (TravelEventPresenter != null)
            {
                TravelEventPresenter(card);
            }
            else
            {
                Debug.Log($"[Events] 行驶突发事件 roll 到「{Name(card)}」({card.Id})，"
                          + "但没有任何展示通道登记（EventSystem.TravelEventPresenter 为空），只 roll 不弹。");
            }

            return card;
        }

        /// <summary>
        /// 丙·探险节点开链：发布一条事件并（在没有别的链回应时）立刻成为焦点。
        /// 已经有链在回应时，新事件会**排队**（多事件并存），由玩家用 <see cref="Focus"/> 切换。
        /// </summary>
        public string StartChain(string nodeId, CardData trigger = null)
        {
            SyncClock();

            var id = Publish(trigger, nodeId);   // Publish 内部会再 SyncClock / EnsureReady，重入已被 _syncing 挡住
            if (id == null) return null;

            var active = ActiveInstance;
            if (active == null)
            {
                Activate(Get(id));
            }
            else
            {
                Debug.Log($"[Events] 事件 {id} 已排队（当前回应中的是 {active.InstanceId}），处理完后用 Focus 切过去。");
            }

            return id;
        }

        /// <summary>按钮式回应：对"当前正在回应"的那条事件提交回应牌（多事件场景请用带实例 id 的重载）。</summary>
        public void Respond(IReadOnlyList<CardInstance> playedCards)
        {
            SyncClock();

            var runtime = ActiveInstance;
            if (runtime == null)
            {
                Debug.LogWarning("[Events] Respond 被忽略：当前没有正在回应的事件。");
                return;
            }

            Respond(runtime.InstanceId, playedCards);
        }

        /// <summary>按钮式领奖：领"当前可以领奖"的那条事件（多事件场景请用带实例 id 的重载）。</summary>
        public void ClaimReward(string cardDataId, string toCharacterId = null)
        {
            SyncClock();

            var runtime = FirstRewardInstance();
            if (runtime == null)
            {
                Debug.LogWarning("[Events] ClaimReward 被忽略：当前没有可领奖的事件。");
                return;
            }

            ClaimReward(runtime.InstanceId, cardDataId, toCharacterId);
        }

        /// <summary>按钮式结算：结算"当前正在回应 / 聚焦"的那条事件。</summary>
        public void FinishChain()
        {
            SyncClock();

            var runtime = ActiveInstance ?? Get(_focusedId);
            if (runtime == null)
            {
                Debug.LogWarning("[Events] FinishChain 被忽略：当前没有事件链。");
                return;
            }

            Finish(runtime.InstanceId);
        }

        /// <summary>调试用：把当前事件列表状态打成多行文本（Bootstrap 的 Console 菜单用）。</summary>
        public string Describe()
        {
            SyncClock();

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[Events] {(Instance != null ? "已初始化" : "未初始化")}｜事件 {_instances.Count} 条，上限 {_maxConcurrentEvents}");
            if (_deck != null)
            {
                sb.AppendLine($"  牌库 {_deck.name}：事件 {_deck.EventCards.Count} / 动作 {_deck.StopActionCards.Count} / " +
                              $"回应 {_deck.ResponseActionCards.Count} / 奖励 {_deck.RewardCards.Count}");
            }

            sb.AppendLine(_catalog != null
                ? $"  事件图 {_catalog.name}：节点 {_catalog.Nodes.Count}，入口 {_catalog.Entries.Count}"
                : "  事件图：★ 未配置，正在用自动合成的兜底图（每个事件牌一个入口节点、没有分支）");

            sb.AppendLine($"  焦点 {(string.IsNullOrEmpty(_focusedId) ? "(无)" : _focusedId)}｜正在回应 {(ActiveInstance != null ? ActiveInstance.InstanceId : "(无)")}");

            for (int i = 0; i < _instances.Count; i++)
            {
                var runtime = _instances[i];
                string ttl = runtime.TimeToLive > 0f
                    ? (runtime.Status == EventStatus.Published
                        ? $"{runtime.RemainingSeconds:0.#}s 内没人接取就清理"
                        : "已开始处理（停表）")
                    : "不过期";
                sb.AppendLine($"  - {runtime.Describe()}｜{ttl}｜已存在 {runtime.AgeSeconds:0.#}s");
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────────────────────────────
        //  内部：状态推进
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>把焦点切到某条事件；原来正在回应的那条会 Park 回 Published。</summary>
        private void Activate(EventRuntime target)
        {
            if (target == null) return;

            if (_focusedId != null && _focusedId != target.InstanceId)
            {
                var previous = Get(_focusedId);
                if (previous != null && previous.Status == EventStatus.Responding) Park(previous);
            }

            _focusedId = target.InstanceId;
            target.Touch();

            if (target.Status == EventStatus.Published && target.BeginResponding())
            {
                PrepareResponseActions(target);
                EventStep step = target.Path.Current;
                Debug.Log($"[Events] 事件 {target.InstanceId} 进入回应：『{Name(step != null ? step.Card : null)}』" +
                          $"（{DescribeNode(_engine.Catalog.Find(target.CurrentNodeId))}）。");
            }

            MarkChanged();
        }

        /// <summary>
        /// 停靠：让出焦点，回到待处理，并收回它的临时行动牌。
        /// ★ 不是回溯：已经回应过的节点不会因此解锁（用户已裁定不做反悔功能）。
        /// </summary>
        private void Park(EventRuntime runtime)
        {
            if (!runtime.ParkToPublished()) return;

            Services.Hand?.RecycleTemporary();
            Debug.Log($"[Events] 事件 {runtime.InstanceId} 停靠回待处理（焦点让给别人，临时行动牌已收回）。");
        }

        /// <summary>走到链尾：给出奖励候选，进入 RewardsOffered。</summary>
        private void OfferRewards(EventRuntime runtime)
        {
            runtime.AddRewards(CollectPathRewards(runtime));
            if (runtime.PendingRewards.Count == 0) runtime.AddRewards(FallbackRewards());

            runtime.EnterRewardsOffered();
            Debug.Log($"[Events] 事件 {runtime.InstanceId} 已走到链尾（{runtime.Path.Count} 步），奖励 {runtime.PendingRewards.Count} 选 1。");
        }

        /// <summary>收尾：进入 Resolved（之后由 PurgeExpired 在宽限期结束时移出列表）。</summary>
        private void Resolve(EventRuntime runtime, string reason)
        {
            if (runtime.Status == EventStatus.Resolved) return;

            runtime.ClearRewards();
            runtime.MarkResolved();
            if (_focusedId == runtime.InstanceId) _focusedId = null;

            Services.UI?.ShowSettlement(runtime.InstanceId);
            Debug.Log($"[Events] 事件 {runtime.InstanceId} 已结算（{reason}）。");
            ChainFinished?.Invoke(runtime.InstanceId);
        }

        /// <summary>
        /// 把玩家放进"回应槽位"的**实物牌**分配成槽位放置（Q4-A：一个槽位恰好一张）。
        /// 分配规则：每张牌放进"第一个还没被占、而且接受它的"槽位（按节点里槽位的顺序）。
        /// ★ 任何一张放不下就整体拒绝：半个回应落盘比不落盘更难查，而且玩家的牌确实还没动。
        /// </summary>
        private bool TryAssignSlots(EventRuntime runtime, IReadOnlyList<CardInstance> playedCards,
                                    List<EventSlotPlacement> placements, out string error)
        {
            error = null;
            placements.Clear();

            // 空回应是合法的（Q8-A）：没放满就按空回应结算，走兜底箭头。
            if (playedCards == null || playedCards.Count == 0) return true;

            EventNode node = _engine.Catalog.Find(runtime.CurrentNodeId);
            if (node == null)
            {
                error = "当前节点在事件目录里找不到（图被改坏了）。";
                return false;
            }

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

                CardData data = instance.Data;
                EventSlot slot = null;

                for (int s = 0; s < node.Slots.Count; s++)
                {
                    EventSlot candidate = node.Slots[s];
                    if (candidate == null || used.Contains(candidate.Index)) continue;
                    if (!candidate.Accepts(data)) continue;

                    slot = candidate;
                    break;
                }

                if (slot == null)
                {
                    error = node.Slots.Count == 0
                        ? $"『{Name(data)}』放不进去：这个事件不需要回应，直接空着继续即可。"
                        : $"『{Name(data)}』没有可用的槽位（槽位已占满，或没有槽位接受这种牌）。";
                    placements.Clear();
                    return false;
                }

                used.Add(slot.Index);
                placements.Add(new EventSlotPlacement { SlotIndex = slot.Index, CardDataId = data.Id });
            }

            return true;
        }

        /// <summary>把玩家放进"回应槽位"的牌真正打出去（事件系统内部出牌）。</summary>
        private static void PlayResponseCards(IReadOnlyList<CardInstance> playedCards)
        {
            if (playedCards == null || playedCards.Count == 0) return;

            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogWarning("[Events] 收到回应牌，但手牌系统不可用（Services.Hand 为空），本次不实际出牌。");
                return;
            }

            for (int i = 0; i < playedCards.Count; i++)
            {
                var card = playedCards[i];
                if (card == null) continue;

                // ★ 必须认"实物"：CardInstance 没有自己的 id（CardInstance.Id 返回的就是 Data.Id），
                //   退化成图纸 id 之后，"同图纸有多张"时要么一张都找不到、要么打错玩家没拖的那张。
                if (!hand.IsInHand(card))
                {
                    Debug.LogWarning($"[Events] 回应牌『{Name(card.Data)}』不在手牌或临时区里，跳过。");
                    continue;
                }

                if (!hand.TryPlayInstance(card))
                {
                    Debug.LogWarning($"[Events] 回应牌『{Name(card.Data)}』被手牌系统拒绝，跳过。");
                }
            }
        }

        /// <summary>
        /// 给当前事件插入临时行动牌（链结束时会 RecycleTemporary 收回）。
        /// ★ 节点没有槽位 = 这张牌不需要回应，就别往全局唯一的临时区里塞东西了。
        /// </summary>
        private void PrepareResponseActions(EventRuntime runtime)
        {
            var hand = Services.Hand;
            if (hand == null || _deck == null) return;   // 手牌系统还没实现时静默跳过

            hand.RecycleTemporary();

            EventNode node = _engine.Catalog.Find(runtime.CurrentNodeId);
            if (node == null || node.Slots == null || node.Slots.Count == 0) return;

            hand.AddTemporary(_deck.ResponseActionCards);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  内部：世界状态 → 事件条件上下文
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 把当前世界状态打包成条件求值要的上下文。
        /// ★ 取不到的数据一律给"条件不可能成立"的值（而不是 struct 的默认 0）：
        ///   0 会让 TrainDurabilityBelow / BodyTemperatureBelow 这类"小于某值"的条件
        ///   在数据缺失时**全部成立**，那比不成立危险得多（会静默走错分支）。
        /// </summary>
        private EventContext BuildContext()
        {
            var context = new EventContext
            {
                // float.MaxValue = "取不到数据"：任何 "x < 阈值" 都判不成立
                TrainDurability = float.MaxValue,
                BodyTemperature = float.MaxValue,
                AnyCharacterInjured = false,
                CharacterIds = Array.Empty<string>(),
                HandCardIds = CollectHandCardIds(),
            };

            var manager = GameManager.Instance;
            var state = manager != null ? manager.State : null;

            if (state != null)
            {
                if (state.World != null)
                {
                    context.Region = state.World.CurrentRegion;
                    context.Weather = state.World.Weather;
                    context.HourOfDay = state.World.HourOfDay;
                }

                if (state.Train != null) context.TrainDurability = state.Train.Durability;

                context.CharacterIds = CollectCharacterIds(state);
                context.AnyCharacterInjured = AnyCharacterInjured(state);

                context.BodyTemperature = LowestBodyTemperature(state, out bool hasLivingCharacter);
                if (!hasLivingCharacter) context.BodyTemperature = float.MaxValue;
            }

            context.Terrain = CurrentTerrain(state);
            return context;
        }

        /// <summary>当前所在格的地形；没有地图系统时返回 <see cref="TerrainType.Snowfield"/>（= struct 默认值）。</summary>
        private static TerrainType CurrentTerrain(GameState state)
        {
            var map = Services.Map;
            if (state == null || state.World == null || map == null) return TerrainType.Snowfield;
            return map.GetTerrain(state.World.CurrentHex);
        }

        private static string[] CollectCharacterIds(GameState state)
        {
            var all = state != null && state.Characters != null ? state.Characters.All : null;
            if (all == null || all.Count == 0) return Array.Empty<string>();

            var ids = new string[all.Count];
            all.Keys.CopyTo(ids, 0);
            return ids;
        }

        /// <summary>
        /// 有没有角色受伤。
        /// ★ 目前**恒为 false**：CharacterState 只有非负夹取、没有"满血值"（MaxHealth），
        ///   拿一个自己编的阈值去判"受伤"等于替策划发明规则。等 Core 补上血量上限再实现。
        /// </summary>
        private static bool AnyCharacterInjured(GameState state) => false;

        /// <summary>存活角色里最低的体温（最危险的那个人）。一个活人都没有时 hasAny 为 false。</summary>
        private static float LowestBodyTemperature(GameState state, out bool hasAny)
        {
            hasAny = false;
            var all = state != null && state.Characters != null ? state.Characters.All : null;
            if (all == null) return 0f;

            float lowest = float.MaxValue;
            foreach (var pair in all)
            {
                CharacterState character = pair.Value;
                if (character == null || !character.IsAlive) continue;

                hasAny = true;
                if (character.BodyTemperature < lowest) lowest = character.BodyTemperature;
            }

            return lowest;
        }

        private static string[] CollectHandCardIds()
        {
            var hand = Services.Hand?.Hand;
            if (hand == null || hand.Count == 0) return Array.Empty<string>();

            var ids = new List<string>();
            for (int i = 0; i < hand.Count; i++)
            {
                CardInstance instance = hand[i];
                if (instance == null || instance.Data == null) continue;
                if (!ids.Contains(instance.Data.Id)) ids.Add(instance.Data.Id);
            }

            return ids.ToArray();
        }

        /// <summary>当前时刻（0~24）。取不到就用 0。</summary>
        private static float CurrentHourOfDay()
        {
            var manager = GameManager.Instance;
            var world = manager != null && manager.State != null ? manager.State.World : null;
            return world != null ? world.HourOfDay : 0f;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  内部：时间与清理
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 按真实时间补帧：推进每条事件的计时，并清理超时 / 宽限期已过的条目。
        /// 任何公开 API 调用都会先走一遍，所以**不需要外部每帧驱动**。
        /// </summary>
        private void SyncClock()
        {
            float now = Time.realtimeSinceStartup;
            float delta = now - _clock;
            _clock = now;

            if (delta <= 0f || _syncing || _instances.Count == 0) return;

            _syncing = true;
            try
            {
                for (int i = 0; i < _instances.Count; i++) _instances[i].Advance(delta);
                PurgeExpired();
            }
            finally
            {
                _syncing = false;
            }
        }

        private void PurgeExpired()
        {
            bool removedAny = false;

            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                var runtime = _instances[i];

                if (runtime.Status == EventStatus.Resolved)
                {
                    if (runtime.ResolvedSeconds < ResolvedLingerSeconds) continue;
                    Remove(runtime);
                    removedAny = true;
                    continue;
                }

                // ★ IsExpired 只在 Published 阶段成立：玩家一开始处理就停表（用户裁定 Q7）
                if (!runtime.IsExpired) continue;

                if (runtime.Status == EventStatus.Responding) Services.Hand?.RecycleTemporary();
                if (_focusedId == runtime.InstanceId) _focusedId = null;

                Remove(runtime);
                removedAny = true;
                Debug.LogWarning($"[Events] 事件 {runtime.InstanceId} 发布后 {runtime.TimeToLive:0.#}s 无人接取，已自动清理。");
            }

            if (removedAny) MarkChanged();
        }

        private void Remove(EventRuntime runtime)
        {
            _instances.Remove(runtime);
            if (runtime != null) _byId.Remove(runtime.InstanceId);
        }

        private void AbandonAll(string reason)
        {
            Services.Hand?.RecycleTemporary();
            _instances.Clear();
            _byId.Clear();
            _snapshotCache.Clear();
            _cardIndex.Clear();
            _focusedId = null;
            Changed = null;
            ChainStarted = null;
            ChainFinished = null;
            Debug.Log($"[Events] 事件列表已清空（{reason}）。");
        }

        private void MarkChanged()
        {
            try
            {
                Changed?.Invoke();
            }
            catch (Exception e)
            {
                // 一个订阅者出错不该把事件系统带崩
                Debug.LogError($"[Events] Changed 订阅者抛异常：{e}");
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  内部：查表 / 组图 / 小工具
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>当前正在回应中的那条（最多一条）。</summary>
        private EventRuntime ActiveInstance
        {
            get
            {
                var focused = Get(_focusedId);
                if (focused != null && focused.Status == EventStatus.Responding) return focused;

                for (int i = 0; i < _instances.Count; i++)
                {
                    if (_instances[i].Status == EventStatus.Responding) return _instances[i];
                }

                return null;
            }
        }

        /// <summary>优先取焦点（若它已在领奖阶段），否则取第一条在领奖阶段的。</summary>
        private EventRuntime FirstRewardInstance()
        {
            var focused = Get(_focusedId);
            if (focused != null && focused.Status == EventStatus.RewardsOffered) return focused;

            for (int i = 0; i < _instances.Count; i++)
            {
                if (_instances[i].Status == EventStatus.RewardsOffered) return _instances[i];
            }

            return null;
        }

        private EventRuntime Get(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            return _byId.TryGetValue(instanceId, out var runtime) ? runtime : null;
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

        private string NewInstanceId()
        {
            _idSeed++;
            return $"ev{_idSeed:D3}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        }

        /// <summary>找到这张事件牌对应的入口节点；没有返回 null（调用方负责拒绝发布）。</summary>
        private EventNode ResolveEntryNode(CardData card)
        {
            if (card == null) return null;

            var entries = _engine.Catalog.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                EventNode node = entries[i];
                if (node != null && node.IsValid && node.Card == card) return node;
            }

            return null;
        }

        /// <summary>
        /// 没配事件目录时的兜底图：牌库里每张事件牌各造一个入口节点，
        /// **没有箭头**（走到这里就结束），并配一个"什么牌都能放、也可以空着"的槽位。
        /// 效果等于老版本的"一张牌一个事件"，但走的是同一套引擎代码。
        /// </summary>
        private static EventCatalog BuildAutoCatalog(EventDeckConfig deck)
        {
            var catalog = ScriptableObject.CreateInstance<EventCatalog>();
            catalog.name = "EventCatalog（自动生成：本工程没有配节点图）";

            var cards = deck.EventCards;
            for (int i = 0; i < cards.Count; i++)
            {
                CardData card = cards[i];
                if (!IsEventCard(card) || string.IsNullOrEmpty(card.Id)) continue;

                catalog.AddNode(new EventNode
                {
                    Id = AutoNodePrefix + card.Id,
                    Label = card.DisplayName,
                    Card = card,
                    IsEntry = true,
                    Edges = new List<EventEdge>(),
                    Slots = new List<EventSlot>
                    {
                        new EventSlot
                        {
                            Index = 0,
                            Label = "放一张牌回应（也可以空着继续）",
                            Optional = true,
                            AcceptsCardIds = new List<string>(),
                            AcceptsKinds = new List<CardKind>(),
                        },
                    },
                    Rewards = new List<CardData>(),
                    WaitForPlayer = true,
                });
            }

            return catalog;
        }

        /// <summary>当前所在位置的事件牌池；没有地图/世界数据时返回空池（由调用方兜底）。</summary>
        private IReadOnlyList<CardData> GetCurrentEventPool()
        {
            var manager = GameManager.Instance;
            var world = manager != null && manager.State != null ? manager.State.World : null;
            var map = Services.Map;
            if (world == null || map == null) return EmptyCards;

            return GetEventPool(world.CurrentRegion, map.GetTerrain(world.CurrentHex));
        }

        /// <summary>抽一张事件牌当链首：优先"当前区域 + 地形"的池，其次整库事件牌。</summary>
        private CardData PickEventCard()
        {
            // ★ 只挑"在事件目录里有入口节点"的牌：否则发布必然失败（宁可换一张，也别让玩家
            //   看到一条发布不出来的随机事件）。兜底图覆盖了牌库全部事件牌，所以老工程照样跑。
            CardData fromPool = PickWithEntry(GetCurrentEventPool());
            if (fromPool != null) return fromPool;

            CardData fromDeck = PickWithEntry(_deck.EventCards);
            if (fromDeck != null) return fromDeck;

            // 目录被配漏了：退回"有没有入口节点都拿"，让 Publish 打出那条说清楚问题的警告。
            var pool = GetCurrentEventPool();
            for (int i = 0; i < pool.Count; i++)
            {
                if (IsEventCard(pool[i])) return pool[i];
            }

            var cards = _deck.EventCards;
            for (int i = 0; i < cards.Count; i++)
            {
                if (IsEventCard(cards[i])) return cards[i];
            }

            return null;
        }

        private CardData PickWithEntry(IReadOnlyList<CardData> pool)
        {
            if (pool == null) return null;

            for (int i = 0; i < pool.Count; i++)
            {
                CardData card = pool[i];
                if (!IsEventCard(card)) continue;
                if (ResolveEntryNode(card) != null) return card;
            }

            return null;
        }

        /// <summary>这条链一路走过来的节点挂的奖励（去重，最多 <see cref="MaxRewardChoices"/> 张）。</summary>
        private List<CardData> CollectPathRewards(EventRuntime runtime)
        {
            var result = new List<CardData>();
            var steps = runtime.Path.Steps;

            for (int i = 0; i < steps.Count && result.Count < MaxRewardChoices; i++)
            {
                EventNode node = _engine.Catalog.Find(steps[i].NodeId);
                if (node == null || node.Rewards == null) continue;

                for (int j = 0; j < node.Rewards.Count && result.Count < MaxRewardChoices; j++)
                {
                    CardData card = node.Rewards[j];
                    if (card == null || !card.IsValid) continue;
                    if (result.Contains(card)) continue;

                    result.Add(card);
                }
            }

            return result;
        }

        /// <summary>图上一个节点都没挂奖励时的兜底：牌库的奖励池。</summary>
        private List<CardData> FallbackRewards()
        {
            var result = new List<CardData>();
            var cards = _deck.RewardCards;

            for (int i = 0; i < cards.Count && result.Count < MaxRewardChoices; i++)
            {
                CardData card = cards[i];
                if (card == null || !card.IsValid) continue;
                if (result.Contains(card)) continue;

                result.Add(card);
            }

            return result;
        }

        private static CardData FindReward(EventRuntime runtime, string cardDataId)
        {
            var rewards = runtime.PendingRewards;
            for (int i = 0; i < rewards.Count; i++)
            {
                if (rewards[i] != null && rewards[i].Id == cardDataId) return rewards[i];
            }

            return null;
        }

        /// <summary>建图纸索引（引擎只认图纸 id，槽位与箭头条件都要靠它翻回 CardData）。</summary>
        private void BuildCardIndex()
        {
            _cardIndex.Clear();
            AddToCardIndex(_deck.EventCards);
            AddToCardIndex(_deck.StopActionCards);
            AddToCardIndex(_deck.ResponseActionCards);
            AddToCardIndex(_deck.RewardCards);

            var nodes = _engine.Catalog.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                EventNode node = nodes[i];
                if (node == null) continue;

                AddToCardIndex(node.Card);
                AddToCardIndex(node.Rewards);
            }
        }

        private void AddToCardIndex(CardData card)
        {
            if (card == null || string.IsNullOrEmpty(card.Id)) return;
            _cardIndex[card.Id] = card;      // 同 id 后出现的覆盖先出现的：牌库是权威
        }

        private void AddToCardIndex(IReadOnlyList<CardData> cards)
        {
            if (cards == null) return;
            for (int i = 0; i < cards.Count; i++) AddToCardIndex(cards[i]);
        }

        /// <summary>图纸 id → 图纸。找不到返回 null（配置/调用脏了，引擎会按"条件不成立"处理）。</summary>
        public CardData LookupCard(string cardDataId)
        {
            if (string.IsNullOrEmpty(cardDataId)) return null;
            if (_cardIndex == null) return null;
            return _cardIndex.TryGetValue(cardDataId, out var card) ? card : null;
        }

        /// <summary>空数组（或 null）= 不过滤；否则要求 value 在 allowedValues 里。</summary>
        private static bool Allows<T>(T[] allowedValues, T value) where T : struct
        {
            if (allowedValues == null || allowedValues.Length == 0) return true;

            for (int i = 0; i < allowedValues.Length; i++)
            {
                if (EqualityComparer<T>.Default.Equals(allowedValues[i], value)) return true;
            }

            return false;
        }

        private static bool IsEventCard(CardData card)
        {
            return card != null && card.IsValid && card.Kind == CardKind.Event;
        }

        private static string Name(CardData card)
        {
            if (card == null) return "?";
            return string.IsNullOrEmpty(card.DisplayName) ? card.Id : card.DisplayName;
        }

        /// <summary>节点在日志里的人话名字。</summary>
        private static string DescribeNode(EventNode node)
        {
            if (node == null) return "(节点丢失)";

            bool auto = !string.IsNullOrEmpty(node.Id) && node.Id.StartsWith(AutoNodePrefix, StringComparison.Ordinal);
            return $"{(auto ? "兜底节点" : "节点")} «{node.DisplayName}»({node.Id})";
        }

        private bool EnsureReady()
        {
            if (Instance != null && _deck != null && _engine != null) return true;

            Debug.LogWarning(NotReadyWarning);
            return false;
        }
    }
}
