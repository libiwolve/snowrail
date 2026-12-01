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
using System.Linq;
using Snowrail.Core;
using Snowrail.Exploration;
using Snowrail.Map.Regions;
using Snowrail.Audio;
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
        public const string ExplorationStoryFolder = "EventData/Exploration";
        public const string SandboxStoryFolder = "EventData/Sandbox";
        public const string TutorialStoryFolder = "EventData/Tutorial";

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
        private AtlasEventRules _sandboxRules;
        private EventContentLoader _contentLoader;
        private StoryEngine _engine;

        private readonly List<StoryRuntime> _instances = new List<StoryRuntime>();
        private readonly Dictionary<string, StoryRuntime> _byId = new Dictionary<string, StoryRuntime>();
        private readonly List<IEventSnapshot> _snapshotCache = new List<IEventSnapshot>();

        private string _focusedId;
        private int _idSeed;
        private int _maxConcurrentEvents = DefaultMaxConcurrentEvents;
        private float _clock;
        private bool _syncing;

        /// <summary>同一张地图内已经摇出来过的事件 id：再次摇取时排除，避免同一事件重复出现。</summary>
        private readonly HashSet<string> _drawnStoryIds = new HashSet<string>();
        private bool _drawnExhaustedLogged;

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

            var loader = new EventContentLoader();
            if (!loader.Load())
            {
                InitializationError = string.Join("\n", loader.Report.Errors);
                for (int i = 0; i < loader.Report.Errors.Count; i++)
                    Debug.LogError("[Events] " + loader.Report.Errors[i]);
                Debug.LogError("[Events] 事件内容载入失败，事件系统未初始化。");
                return;
            }

            Configure(loader);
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
        /// 生产入口：使用 EventContentLoader 一次载入的全部事件资源。
        /// 旧的 Configure(deck,cards) 保留给编辑器和自检。
        /// </summary>
        public void Configure(EventContentLoader loader)
        {
            if (loader == null || !loader.IsLoaded)
            {
                Debug.LogWarning("[Events] EventContentLoader 未成功载入，事件系统未初始化。");
                return;
            }

            if (ReferenceEquals(_contentLoader, loader) && _engine != null) return;   // 幂等

            _contentLoader = loader;
            EventSfx.SetCatalog(loader.Audio);
            ConfigureCore(loader.Deck, loader.Cards, loader.Stories, loader.Rules);

            for (int i = 0; i < loader.Report.Warnings.Count; i++)
                Debug.LogWarning("[Events][载入提示] " + loader.Report.Warnings[i]);
            for (int i = 0; i < loader.Report.Errors.Count; i++)
                Debug.LogError("[Events][载入错误] " + loader.Report.Errors[i]);
            Debug.Log(loader.Report.Summary());
        }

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

            var resolved = cards != null ? cards : Resources.Load<CardCatalog>(DefaultCardCatalogPath);
            ConfigureCore(deck, resolved, StoryLibrary.LoadAll(resolved), null);
        }

        private void ConfigureCore(EventDeckConfig deck, CardCatalog cards, StoryLibrary library,
                                   AtlasEventRules sandboxRules)
        {
            InitializationError = null;
            _deck = deck;
            _cards = cards;
            _library = library != null ? library : StoryLibrary.LoadAll(cards);
            _sandboxRules = sandboxRules;
            _clock = Time.realtimeSinceStartup;
            _engine = new StoryEngine();
            _engine.ConditionEvaluator = EvaluateCondition;   // 出口条件：文本表达式
            _engine.Warn = message => Debug.LogWarning(message);
            _engine.Error = message => Debug.LogError(message);
            _engine.StateApplier = ApplyToGameState;          // char.* 效果 → GameState
            _engine.StateCommitted = NotifyCharacterChanged;  // 一个数组写完 → 通知 UI
            _engine.SfxRequested = EventSfx.Play;             // effect.sfxIndex → 事件音效
            _engine.TimeCommit = minutes =>
            {
                var manager = GameManager.Instance;
                if (manager == null) return false;
                manager.AdvanceMinutes(minutes);
                return true;
            };
            _warnedNoCharacter = false;
            _deathPending = false;

            if (_cards == null)
            {
                Debug.LogError($"[Events] 找不到卡牌索引（Assets/Resources/{DefaultCardCatalogPath}.asset）。" +
                               "剧情里的卡牌 id 无法解析 —— 先创建它并跑一次「Snowrail / 重建卡牌索引」。");
            }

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
        public string InitializationError { get; private set; }

        /// <summary>沙盘地点规则；由 EventContentLoader 统一载入。</summary>
        public AtlasEventRules Rules => _sandboxRules;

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

        public AudioClip LookupVoice(string cueId)
        {
            return string.IsNullOrWhiteSpace(cueId) ? null : _contentLoader?.Audio?.Find(cueId);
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
            return PublishInternal(storyId, sourceNodeId, timeToLive, null, null);
        }

        /// <summary>Map discovery is an exact known place, not a weighted roll. Keeps the normal story/UI pipeline.</summary>
        public string PublishKnownPlace(string worldId, AtlasEventEvidence place, float timeToLive = 0)
        {
            if (place == null || string.IsNullOrEmpty(worldId) || string.IsNullOrEmpty(place.placeId) ||
                !place.placeId.StartsWith(worldId + "/", StringComparison.Ordinal) || place.requiresRevisedStory ||
                (place.knowledge != "RevealedArea" && place.knowledge != "ConfirmedPlace" && place.knowledge != "KnownRoute")) return null;
            var story = _library?.FindStory(place.storyId);
            if (story == null || story.Source != EventStorySource.Sandbox) return null;
            return PublishInternal(place.storyId, "sandbox-discovery:" + place.placeId, timeToLive, place, worldId);
        }

        private string PublishInternal(string storyId, string sourceNodeId, float timeToLive,
                                       AtlasEventEvidence eventPlace, string eventWorldId)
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
            if (eventPlace != null)
            {
                runtime.SetEventPlace(
                    eventWorldId,
                    eventPlace.placeId,
                    eventPlace.sourceKind,
                    eventPlace.sourceKey,
                    eventPlace.knowledge,
                    eventPlace.position.x,
                    eventPlace.position.y,
                    eventPlace.position.z);
            }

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

            AutoAdvanceNodes(runtime);

            EnsureTable(runtime);
            ChainStarted?.Invoke(runtime.InstanceId);
            MarkChanged();
            return runtime.InstanceId;
        }

        /// <summary>
        /// ★ 无地图上下文的通用摇取：仅使用未声明 geography 的旧剧情，按区域 / 时段 / 天气权重抽取（**不抢焦点**）。
        /// 有地图事实的节点应走对应地图入口，其他系统要随机旧剧情可调它。
        /// 摇不到（库空 / 全 0 权重 / 并发满 / 取不到世界状态）返回 null，原因进日志。
        /// </summary>
        public string RollEvent(string sourceNodeId = null)
        {
            SyncClock();
            if (!EnsureReady()) return null;
            if (!CanRollAnother()) return null;

            EventWorldSnapshot snapshot = CaptureSnapshot(out bool stateReady);
            if (!stateReady) return null;

            return RollStories(sourceNodeId, snapshot, StoriesForUnmappedRoll());
        }

        /// <summary>
        /// 沙盘抽取：候选资格由 AtlasEventRules 和剧情地图类型共同决定，再按权重发布到地点。
        /// </summary>
        public string RollEvent(string sourceNodeId, RegionAtlasJourney journey, int radius)
        {
            SyncClock();
            if (!EnsureReady()) return null;
            if (!CanRollAnother()) return null;

            if (journey == null || journey.world == null || journey.cars == null ||
                journey.cars.Length == 0 || journey.cars[0] == null)
            {
                Debug.LogWarning("[Events] 沙盘摇取被拒绝：journey/世界/头车不可用。");
                return null;
            }

            if (radius < 0 || radius > 32)
            {
                Debug.LogWarning($"[Events] 沙盘摇取被拒绝：radius={radius} 超出 0–32。");
                return null;
            }

            EventWorldSnapshot snapshot = CaptureSnapshot(out bool stateReady);
            if (!stateReady) return null;

            AtlasEventRules rules = _sandboxRules;
            if (rules == null)
            {
                Debug.LogError("[Events] 沙盘摇取被拒绝：EventContentLoader 没有提供 AtlasEventRules。");
                return null;
            }

            var sandboxStories = StoriesFor(true);
            var loadedIds = new HashSet<string>();
            for (int i = 0; i < sandboxStories.Count; i++)
                loadedIds.Add(sandboxStories[i].StoryId);

            AtlasEventCandidateSnapshot mapSnapshot;
            string error;
            try
            {
                if (!AtlasEventCandidates.TryRead(
                        journey,
                        radius,
                        rules,
                        new HashSet<string>(),
                        loadedIds,
                        out mapSnapshot,
                        out error))
                {
                    Debug.LogWarning($"[Events] 沙盘摇取被拒绝：地图候选查询失败 —— {error}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Events] 沙盘摇取被拒绝：地图候选查询异常 —— {ex.Message}");
                return null;
            }

            var eligibleIds = new HashSet<string>();
            var statuses = new List<string>();
            for (int i = 0; i < mapSnapshot.decisions.Length; i++)
            {
                AtlasEventDecision decision = mapSnapshot.decisions[i];
                if (decision == null) continue;
                if (decision.status == "GeographyEligible") eligibleIds.Add(decision.storyId);
                else statuses.Add($"{decision.storyId}={decision.status}");
            }

            var eligibleStories = new List<EventStory>();
            for (int i = 0; i < sandboxStories.Count; i++)
            {
                EventStory story = sandboxStories[i];
                if (story == null || !eligibleIds.Contains(story.StoryId)) continue;
                if (story.Geography != null && !story.Geography.AllowsMapType("Sandbox")) continue;
                eligibleStories.Add(story);
            }

            if (eligibleStories.Count == 0)
            {
                Debug.LogWarning($"[Events] 沙盘摇取被拒绝：没有 GeographyEligible 故事。{string.Join(", ", statuses)}");
                return null;
            }

            var evidenceByStory = new Dictionary<string, AtlasEventEvidence>();
            for (int i = 0; i < mapSnapshot.decisions.Length; i++)
            {
                AtlasEventDecision decision = mapSnapshot.decisions[i];
                if (decision == null || decision.status != "GeographyEligible") continue;
                if (decision.evidence == null || decision.evidence.Length == 0) continue;
                evidenceByStory[decision.storyId] = decision.evidence[0];
            }

            return RollStories(sourceNodeId, snapshot, eligibleStories,
                story => evidenceByStory.TryGetValue(story.StoryId, out AtlasEventEvidence place) ? place : null,
                mapSnapshot.worldId);
        }

        /// <summary>探险节点抽取：按剧情声明的地图、地形和地标约束筛选，再沿用原权重。</summary>
        public string StartExpeditionNodeEvent(string sourceNodeId, ExpeditionMapPlan plan)
        {
            SyncClock();
            if (!EnsureReady() || plan == null || plan.Nodes == null) return null;
            if (!CanRollAnother()) return null;

            int nodeIndex = -1;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                if (!string.Equals(plan.Nodes[i].Id, sourceNodeId, StringComparison.Ordinal)) continue;
                nodeIndex = i;
                break;
            }
            if (nodeIndex < 0)
            {
                Debug.LogWarning($"[Events] 探险节点抽取被拒绝：找不到节点 {sourceNodeId}。");
                return null;
            }

            if (plan.NodeEventStoryIds == null || nodeIndex >= plan.NodeEventStoryIds.Length ||
                string.IsNullOrEmpty(plan.NodeEventStoryIds[nodeIndex]))
            {
                Debug.LogError($"[Events] 探险地图节点 {sourceNodeId} 没有生成阶段分配的剧情，拒绝发布。");
                return null;
            }

            EventStory assigned = _library.FindStory(plan.NodeEventStoryIds[nodeIndex]);
            if (assigned == null)
            {
                Debug.LogError($"[Events] 探险节点 {sourceNodeId} 的预分配剧情不存在于 StoryLibrary。");
                return null;
            }
            if (!TryMatchExpeditionNode(assigned, plan, nodeIndex,
                    out AtlasEventEvidence assignedEvidence, out string reason))
            {
                Debug.LogError($"[Events] 探险节点 {sourceNodeId} 的预分配剧情无法匹配当前地图：{reason}。");
                return null;
            }

            string published = PublishInternal(assigned.StoryId, sourceNodeId,
                DefaultTimeToLiveSeconds, assignedEvidence, "expedition-" + plan.Seed);
            if (string.IsNullOrEmpty(published)) return null;
            _drawnStoryIds.Add(assigned.StoryId);

            StoryRuntime active = ActiveInstance;
            if (active == null) Activate(Get(published));
            else Debug.Log($"[Events] 探险节点事件 {published} 已排队（当前处理中的是 {active.InstanceId}）。");
            return published;
        }

        private static bool TryMatchExpeditionNode(EventStory story, ExpeditionMapPlan plan, int nodeIndex,
                                                    out AtlasEventEvidence evidence, out string reason)
        {
            evidence = null;
            reason = "NoGeographyRule";
            if (story == null || story.Geography == null || nodeIndex < 0 || nodeIndex >= plan.Nodes.Count)
                return false;

            ExpeditionBiome biome = plan.NodeTheme != null && nodeIndex < plan.NodeTheme.Length
                ? plan.NodeTheme[nodeIndex]
                : plan.NodeBiomes != null && nodeIndex < plan.NodeBiomes.Length
                    ? plan.NodeBiomes[nodeIndex]
                    : ExpeditionBiome.Unknown;
            if (biome == ExpeditionBiome.Unknown || biome == ExpeditionBiome.Water)
            {
                reason = "UnsupportedNodeBiome";
                return false;
            }

            ExpeditionNodeSpec node = plan.Nodes[nodeIndex];
            int poi = plan.NodePoi != null && nodeIndex < plan.NodePoi.Length ? plan.NodePoi[nodeIndex] : -1;
            string poiKind = ExpeditionPoiKinds.NameOf(poi);
            ExpeditionFeatureKind feature = plan.FeatureAt(node.X, node.Z);
            var nearbyProps = new List<string>();
            ExpeditionPropSpec closestRequiredProp = default;
            bool foundRequiredProp = false;
            float propRadiusSquared = story.Geography.RequiredPropRadius * story.Geography.RequiredPropRadius;
            float closestPropDistance = float.PositiveInfinity;
            if (plan.Props != null && story.Geography.RequiredPropKinds != null)
            {
                for (int i = 0; i < plan.Props.Count; i++)
                {
                    ExpeditionPropSpec prop = plan.Props[i];
                    float dx = prop.X - node.X;
                    float dz = prop.Z - node.Z;
                    float distance = dx * dx + dz * dz;
                    if (distance > propRadiusSquared) continue;
                    string propKind = prop.Kind.ToString();
                    if (!nearbyProps.Contains(propKind)) nearbyProps.Add(propKind);
                    if (!story.Geography.RequiredPropKinds.Any(required =>
                            string.Equals(required, propKind, StringComparison.OrdinalIgnoreCase)) ||
                        distance >= closestPropDistance) continue;
                    closestPropDistance = distance;
                    closestRequiredProp = prop;
                    foundRequiredProp = true;
                }
            }

            string[] nearbyPropKinds = nearbyProps.ToArray();
            if (!story.Geography.Matches("Expedition", biome.ToString(), poiKind, feature.ToString(),
                    nearbyPropKinds, plan.ContextDriven, out reason))
                return false;

            string nodeId = string.IsNullOrEmpty(node.Id) ? "N" + (nodeIndex + 1).ToString("D2") : node.Id;
            Vector3 position = new Vector3(node.X, plan.HeightAt(node.X, node.Z), node.Z);
            string sourceKey = poiKind + ":" + biome + ":" + feature;
            string placeId = "node/" + nodeId;
            if (foundRequiredProp && story.Geography.RequiredPropKinds.Length > 0)
            {
                position = new Vector3(closestRequiredProp.X, plan.HeightAt(closestRequiredProp.X, closestRequiredProp.Z), closestRequiredProp.Z);
                sourceKey += ":" + closestRequiredProp.Kind;
                placeId += "/prop/" + closestRequiredProp.Kind;
            }

            evidence = new AtlasEventEvidence
            {
                storyId = story.StoryId,
                placeId = placeId,
                sourceKind = "expedition-node",
                sourceKey = sourceKey,
                knowledge = "RevealedArea",
                position = position,
                loadedStory = true,
            };
            reason = null;
            return true;
        }

        /// <summary>生成阶段分配真实剧情和允许的地标。失败会让本次地图尝试重掷。</summary>
        public bool AssignExpeditionNodeEvents(ExpeditionMapPlan plan)
        {
            SyncClock();
            if (!EnsureReady() || plan == null || plan.Nodes == null) return false;
            EventWorldSnapshot snapshot = CaptureSnapshot(out bool stateReady);
            if (!stateReady) return false;
            int count = plan.Nodes.Count;
            plan.NodeEventStoryIds = new string[count];
            plan.NodeEventNames = new string[count];
            plan.NodeEventCandidateStoryIds = new string[count][];
            plan.NodeEventAssignmentVariant = 0;
            plan.NodePoi = new byte[count];
            IReadOnlyList<EventStory> stories = StoriesFor(false);
            var candidatesByNode = new List<EventStory>[count];
            for (int nodeIndex = 0; nodeIndex < count; nodeIndex++)
            {
                var candidates = candidatesByNode[nodeIndex] = new List<EventStory>();
                if (plan.FreeWalking && plan.Nodes[nodeIndex].IsStart) continue;
                ExpeditionBiome biome = NodeBiome(plan, nodeIndex);
                if (biome == ExpeditionBiome.Unknown || biome == ExpeditionBiome.Water) return false;
                for (int i = 0; i < stories.Count; i++)
                {
                    EventStory story = stories[i];
                    if (!CanAssignStoryToNode(story, biome, plan.ContextDriven, snapshot)) continue;
                    candidates.Add(story);
                }
                if (candidates.Count == 0) return false;
                candidates.Sort((left, right) =>
                {
                    double leftPriority = WeightedAssignmentPriority(plan.Seed, nodeIndex, left, snapshot);
                    double rightPriority = WeightedAssignmentPriority(plan.Seed, nodeIndex, right, snapshot);
                    int compare = leftPriority.CompareTo(rightPriority);
                    return compare != 0 ? compare : string.CompareOrdinal(left.StoryId, right.StoryId);
                });
                var ids = new string[candidates.Count];
                for (int i = 0; i < candidates.Count; i++) ids[i] = candidates[i].StoryId;
                plan.NodeEventCandidateStoryIds[nodeIndex] = ids;
            }

            return ApplyExpeditionEventAssignment(plan, candidatesByNode, 0);
        }

        /// <summary>后置地标/道具校验失败时，推进到下一个不重复的候选剧情组合。</summary>
        public bool AdvanceExpeditionNodeEventAssignment(ExpeditionMapPlan plan)
        {
            if (!EnsureReady() || plan == null || plan.Nodes == null ||
                plan.NodeEventCandidateStoryIds == null ||
                plan.NodeEventCandidateStoryIds.Length != plan.Nodes.Count)
                return false;

            int nextVariant = plan.NodeEventAssignmentVariant + 1;
            if (nextVariant >= 128) return false;
            var candidatesByNode = new List<EventStory>[plan.Nodes.Count];
            for (int i = 0; i < candidatesByNode.Length; i++)
            {
                candidatesByNode[i] = new List<EventStory>();
                if (plan.FreeWalking && plan.Nodes[i].IsStart) continue;
                string[] ids = plan.NodeEventCandidateStoryIds[i];
                if (ids == null) return false;
                for (int j = 0; j < ids.Length; j++)
                {
                    EventStory story = _library.FindStory(ids[j]);
                    if (story != null) candidatesByNode[i].Add(story);
                }
                if (candidatesByNode[i].Count == 0) return false;
                EventWorldSnapshot snapshot = CaptureSnapshot(out bool ready);
                if (!ready) return false;
                int nodeIndex = i;
                candidatesByNode[i].Sort((left, right) =>
                {
                    double leftPriority = WeightedAssignmentPriority(plan.Seed, nodeIndex, left, snapshot);
                    double rightPriority = WeightedAssignmentPriority(plan.Seed, nodeIndex, right, snapshot);
                    int compare = leftPriority.CompareTo(rightPriority);
                    return compare != 0 ? compare : string.CompareOrdinal(left.StoryId, right.StoryId);
                });
            }
            return ApplyExpeditionEventAssignment(plan, candidatesByNode, nextVariant);
        }

        private static bool ApplyExpeditionEventAssignment(ExpeditionMapPlan plan,
            List<EventStory>[] candidatesByNode, int variant)
        {
            var nodeOrder = new List<int>(candidatesByNode.Length);
            for (int i = 0; i < candidatesByNode.Length; i++)
                if (!(plan.FreeWalking && plan.Nodes[i].IsStart)) nodeOrder.Add(i);
            nodeOrder.Sort((a, b) =>
            {
                int byOptions = candidatesByNode[a].Count.CompareTo(candidatesByNode[b].Count);
                return byOptions != 0 ? byOptions : a.CompareTo(b);
            });
            var selectedByNode = new EventStory[candidatesByNode.Length];
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int orderIndex = 0; orderIndex < nodeOrder.Count; orderIndex++)
            {
                int nodeIndex = nodeOrder[orderIndex];
                List<EventStory> candidates = candidatesByNode[nodeIndex];
                if (candidates == null || candidates.Count == 0) return false;

                int start = variant % candidates.Count;
                EventStory selected = null;
                for (int offset = 0; offset < candidates.Count; offset++)
                {
                    EventStory candidate = candidates[(start + offset) % candidates.Count];
                    if (used.Contains(candidate.StoryId)) continue;
                    selected = candidate;
                    break;
                }
                if (selected == null) selected = candidates[start];
                selectedByNode[nodeIndex] = selected;
                used.Add(selected.StoryId);
            }

            for (int nodeIndex = 0; nodeIndex < candidatesByNode.Length; nodeIndex++)
            {
                if (plan.FreeWalking && plan.Nodes[nodeIndex].IsStart)
                { plan.NodeEventNames[nodeIndex] = "列车停靠处"; continue; }
                EventStory selected = selectedByNode[nodeIndex];
                string[] kinds = selected.Geography.AllowedLandmarkKinds;
                var validKinds = new List<int>();
                for (int k = 0; k < kinds.Length; k++)
                    if (ExpeditionPoiKinds.TryKindOf(kinds[k], out int poiKind)) validKinds.Add(poiKind);
                if (validKinds.Count == 0) return false;

                int poi = validKinds[0];
                plan.NodePoi[nodeIndex] = (byte)poi;
                plan.NodeEventStoryIds[nodeIndex] = selected.StoryId;
                plan.NodeEventNames[nodeIndex] = selected.DisplayNameOrId;
            }
            plan.NodeEventAssignmentVariant = variant;
            return true;
        }

        /// <summary>在地形特征、道具都生成后验证必需现场事实。</summary>
        public bool ValidateExpeditionNodeEvents(ExpeditionMapPlan plan)
        {
            if (plan == null || plan.NodeEventStoryIds == null || plan.NodeEventStoryIds.Length != plan.Nodes.Count)
                return false;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                if (plan.FreeWalking && plan.Nodes[i].IsStart) continue;
                EventStory story = _library.FindStory(plan.NodeEventStoryIds[i]);
                if (!TryMatchExpeditionNode(story, plan, i, out _, out _)) return false;
            }
            return true;
        }

        private static ExpeditionBiome NodeBiome(ExpeditionMapPlan plan, int nodeIndex)
        {
            return plan.NodeTheme != null && nodeIndex < plan.NodeTheme.Length
                ? plan.NodeTheme[nodeIndex]
                : plan.NodeBiomes != null && nodeIndex < plan.NodeBiomes.Length
                    ? plan.NodeBiomes[nodeIndex]
                    : ExpeditionBiome.Unknown;
        }

        private static bool CanAssignStoryToNode(EventStory story, ExpeditionBiome biome, bool contextDriven,
            EventWorldSnapshot snapshot)
        {
            if (story == null || story.Geography == null ||
                !story.Geography.AllowsMapType("Expedition") ||
                story.Geography.AllowedLandmarkKinds == null || story.Geography.AllowedLandmarkKinds.Length == 0)
                return false;
            if (story.Geography.RequiresContext && !contextDriven) return false;
            if (!(EventWeightCalculator.Calc(story.RollingWeight, snapshot) > 0f)) return false;
            if (story.Geography.AllowedBiomes == null || story.Geography.AllowedBiomes.Length == 0 ||
                !story.Geography.AllowedBiomes.Contains(biome.ToString(), StringComparer.OrdinalIgnoreCase))
                return false;
            for (int i = 0; i < story.Geography.AllowedLandmarkKinds.Length; i++)
                if (ExpeditionPoiKinds.TryKindOf(story.Geography.AllowedLandmarkKinds[i], out _)) return true;
            return false;
        }

        private static double WeightedAssignmentPriority(int seed, int nodeIndex,
                                                         EventStory story, EventWorldSnapshot snapshot)
        {
            float weight = EventWeightCalculator.Calc(story.RollingWeight, snapshot);
            if (!(weight > 0f)) return double.PositiveInfinity;
            unchecked
            {
                uint hash = 2166136261u ^ (uint)seed ^ (uint)(nodeIndex + 1) * 0x9E3779B9u;
                for (int i = 0; i < story.StoryId.Length; i++)
                {
                    hash ^= story.StoryId[i];
                    hash *= 16777619u;
                }
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                double sample = ((hash & 0xFFFFFFu) + 1d) / 16777217d;
                return -Math.Log(sample) / weight;
            }
        }

        /// <summary>从候选里剔除本图已经摇过的事件；纯函数，便于自检。</summary>
        public static List<EventStory> ExcludeDrawn(IReadOnlyList<EventStory> stories, ICollection<string> drawn)
        {
            var remaining = new List<EventStory>(stories != null ? stories.Count : 0);
            if (stories == null) return remaining;
            for (int i = 0; i < stories.Count; i++)
            {
                EventStory candidate = stories[i];
                if (candidate == null || string.IsNullOrEmpty(candidate.StoryId)) continue;
                if (drawn != null && drawn.Contains(candidate.StoryId)) continue;
                remaining.Add(candidate);
            }
            return remaining;
        }

        private bool CanRollAnother()
        {
            int pending = CountPending();
            if (_maxConcurrentEvents > 0 && pending >= _maxConcurrentEvents)
            {
                Debug.LogWarning($"[Events] 摇取被拒绝：同时存在的事件已达上限 {_maxConcurrentEvents} 条（当前 {pending} 条）。");
                return false;
            }
            return true;
        }

        private IReadOnlyList<EventStory> StoriesFor(bool sandbox)
        {
            EventStorySource specific = sandbox
                ? EventStorySource.Sandbox
                : EventStorySource.Exploration;
            var result = new List<EventStory>();
            for (int i = 0; i < _library.Stories.Count; i++)
            {
                EventStory story = _library.Stories[i];
                if (story != null && (story.Source == EventStorySource.Common || story.Source == specific))
                    result.Add(story);
            }
            return result;
        }

        private IReadOnlyList<EventStory> StoriesForUnmappedRoll()
        {
            IReadOnlyList<EventStory> stories = StoriesFor(false);
            var result = new List<EventStory>(stories.Count);
            for (int i = 0; i < stories.Count; i++)
                if (stories[i] != null && stories[i].Geography == null)
                    result.Add(stories[i]);
            return result;
        }

        private string RollStories(string sourceNodeId, EventWorldSnapshot snapshot,
                                   IReadOnlyList<EventStory> stories,
                                   Func<EventStory, AtlasEventEvidence> placeSelector = null,
                                   string eventWorldId = null)
        {
            // 同一张地图里已经摇出来的事件不再进池；抽完就明确报"已抽完"，不悄悄重复。
            IReadOnlyList<EventStory> pool = stories;
            if (stories != null && _drawnStoryIds.Count > 0)
            {
                List<EventStory> remaining = ExcludeDrawn(stories, _drawnStoryIds);
                if (remaining.Count == 0)
                {
                    if (!_drawnExhaustedLogged)
                    {
                        _drawnExhaustedLogged = true;
                        Debug.Log($"[Events] 本图可摇事件已抽完（{_drawnStoryIds.Count} 条），不再重复抽取。");
                    }
                    return null;
                }
                pool = remaining;
            }

            EventRollResult roll = EventRoller.Roll(pool, snapshot, () => UnityEngine.Random.value);

            if (!roll.HasHit)
            {
                Debug.LogWarning($"[Events] 摇取失败：{snapshot} → {roll.Reason}（排除：{roll.DescribeExcluded()}）");
                return null;
            }

            AtlasEventEvidence place = placeSelector != null ? placeSelector(roll.Story) : null;
            if (placeSelector != null && place == null)
            {
                Debug.LogWarning($"[Events] 摇取失败：选中「{roll.Story.StoryId}」但没有可绑定的地点 evidence。");
                return null;
            }

            Debug.Log($"[Events] 摇取：{snapshot} → 候选 {roll.IncludedCount}/{roll.Candidates.Count}，" +
                      $"总权重 {roll.TotalWeight:0.##}，选中「{roll.Story.DisplayNameOrId}」" +
                      $"（w={HitWeight(roll):0.##} = {EventWeightCalculator.Describe(roll.Story.RollingWeight, snapshot)}）");

            string published = PublishInternal(roll.Story.StoryId, sourceNodeId, DefaultTimeToLiveSeconds, place, eventWorldId);
            if (!string.IsNullOrEmpty(published)) _drawnStoryIds.Add(roll.Story.StoryId);
            return published;
        }

        /// <summary>只算不发：给调试菜单 / 事件预览用。</summary>
        public EventRollResult PreviewRoll()
        {
            SyncClock();

            var failed = new EventRollResult();
            if (!EnsureReady()) { failed.Reason = "事件系统还没准备好。"; return failed; }

            EventWorldSnapshot snapshot = CaptureSnapshot(out bool stateReady);
            if (!stateReady) { failed.Reason = "取不到世界状态（GameState 缺失）。"; return failed; }

            return EventRoller.Roll(StoriesForUnmappedRoll(), snapshot, () => UnityEngine.Random.value);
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
        public string RoomBackdrop(string instanceId) => Get(instanceId)?.Story?.RoomBackdrop;

        public bool SkipsRewardSummary(string instanceId) => Get(instanceId)?.Story?.SkipRewardSummary == true;

        public string LastResponseFailure { get; private set; }

        public bool Respond(string instanceId, string characterId, IReadOnlyList<CardInstance> playedCards)
        {
            LastResponseFailure = null;
            string previous = _respondingCharacterId;
            _respondingCharacterId = ResolveRespondCharacter(characterId);
            try
            {
                return RespondInternal(instanceId, playedCards);
            }
            finally
            {
                _respondingCharacterId = previous;
            }
        }

        private bool RespondInternal(string instanceId, IReadOnlyList<CardInstance> playedCards)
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

            if (module is ResponseDemand guarded && !string.IsNullOrEmpty(guarded.ResponseCondition))
            {
                EventExpression.TryParse(guarded.ResponseCondition, out var condition, out string conditionError);
                if (condition == null || !condition.Evaluate(new StoryExpressionContext(runtime, GlobalFact, placements)))
                {
                    LastResponseFailure = guarded.ResponseFailure ?? conditionError ?? "当前不能这样使用这张牌。";
                    Debug.LogWarning(LastResponseFailure);
                    return false;
                }
            }

            StoryRespondResult outcome = _engine.Respond(runtime, placements, LookupCard, out string why);
            if (outcome != StoryRespondResult.Accepted)
            {
                Debug.LogWarning($"[Events] 回应被拒绝（{instanceId}）：{why}（{outcome}）");
                return false;
            }

            // 引擎接受了才真出牌（顺序反过来的话，校验没过时玩家的牌已经被动了）
            if (playedCards != null && playedCards.Count > 0)
                PlayResponseCards(playedCards, CurrentRespondCharacterId(), module as ResponseDemand);

            StoryAdvanceResult advance = _engine.Advance(runtime, UnityEngine.Random.value, CurrentHourOfDay(),
                                                         out ModuleExit taken, out string info);

            switch (advance)
            {
                case StoryAdvanceResult.Moved:
                    SyncTemporaryActions();
                    Debug.Log($"[Events] 事件 {instanceId} 走到模块 {runtime.CurrentModuleId}" +
                              $"（{(string.IsNullOrEmpty(taken?.Label) ? "无条件" : $"「{taken.Label}」")}）" +
                              $"：{runtime.Describe()}");
                    // 落到 Node 就继续自动走（Node 不需要玩家操作）
                    AutoAdvanceNodes(runtime);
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

            EnsureTable(runtime);
            MarkChanged();
            return true;
        }

        /// <summary>
        /// 结算模块选牌（A2 / A3）：校验 → 记 Picks → **真的发牌进手牌** → 继续走该模块的出口。
        /// ★ 发牌是奖励和惩罚共用的唯一入口（惩罚 = 给坏牌，占手牌位）。
        /// </summary>
        public bool Settle(string instanceId, IReadOnlyList<string> cardIds, out string reason)
        {
            return SettleInternal(instanceId, cardIds, null, out reason);
        }

        private bool SettleInternal(string instanceId, IReadOnlyList<string> cardIds,
                                    string characterId, out string reason)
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

            if (Snowrail.Cards.HandCardSystem.Instance &&
                !Snowrail.Cards.HandCardSystem.Instance.CanReceiveRewards(ResolveRewardCharacter(characterId),
                    cardIds?.Select(LookupCard).ToArray(), out reason)) return false;
            runtime.Touch();
            var claimId = (runtime.CurrentModule as Settlement)?.RewardClaimId;
            EventRewardClaim claim = null;
            if (!string.IsNullOrEmpty(claimId) && cardIds != null && cardIds.Count > 0 &&
                !EventRewardClaim.TryPrepare(claimId, cardIds, GetTableCards(instanceId),
                    ResolveRewardCharacter(characterId), out claim, out reason)) return false;

            StoryRespondResult outcome = _engine.Settle(runtime, cardIds, out reason);
            if (outcome != StoryRespondResult.Accepted)
            {
                Debug.LogWarning($"[Events] 结算被拒绝（{instanceId}）：{reason}（{outcome}）　—— 状态没变，可以重选。");
                return false;
            }

            GrantCards(runtime, cardIds, characterId);
            claim?.Commit();

            // ★ 没被选走的候选留在桌上。必须在 Advance 之前：一推进 CurrentModule 就换人，
            //   读不到 Settlement.Offers；而 EnsureTable 紧接着会用 Offers.Clear()。
            KeepLeftovers(runtime);

            // A3：结算完继续走出口；只有没有出口才收尾
            StoryAdvanceResult advance = _engine.Advance(runtime, UnityEngine.Random.value, CurrentHourOfDay(),
                                                         out ModuleExit taken, out string info);
            switch (advance)
            {
                case StoryAdvanceResult.Moved:
                    SyncTemporaryActions();
                    Debug.Log($"[Events] 结算完成（{instanceId}），走到模块 {runtime.CurrentModuleId}" +
                              $"（{(string.IsNullOrEmpty(taken?.Label) ? "无条件" : $"「{taken.Label}」")}）：{runtime.Describe()}");
                    // 结算后的模块也可能是 Node ⇒ 继续自动走
                    AutoAdvanceNodes(runtime);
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

            EnsureTable(runtime);
            MarkChanged();
            return true;
        }

        /// <summary>
        /// 结算完：**没被选走的候选留在桌上**（`Zone → Table`），按步存进 <see cref="TableCards.Settled"/>。
        /// ★ 靠“Zone 还是不是 Pickable”分出没选的 —— <see cref="GrantCards"/> 已经把选中的挪成 `Hand` 了。
        /// </summary>
        private void KeepLeftovers(StoryRuntime runtime)
        {
            if (runtime == null) return;

            TableCards table = GetTableCards(runtime.InstanceId);
            if (table == null || table.Offers.Count == 0) return;

            int stepIndex = runtime.Steps != null ? runtime.Steps.Count - 1 : -1;
            if (stepIndex < 0) return;

            var settlement = runtime.CurrentModule as Settlement;
            List<TableCards.OfferRecord> kept = null;

            for (int i = 0; i < table.Offers.Count; i++)
            {
                CardInstance card = table.Offers[i];
                if (card == null || card.Zone != CardZone.Pickable) continue;

                int source = i < table.OfferSources.Count ? table.OfferSources[i] : 0;
                SettlementKind kind = SettlementKind.Reward;
                if (settlement != null && settlement.Offers != null &&
                    source >= 0 && source < settlement.Offers.Count && settlement.Offers[source] != null)
                {
                    kind = settlement.Offers[source].Kind;
                }

                // 牌桌上的牌不在角色列表里，直接标记为 Table 记录。
                card.Zone = CardZone.Table;

                if (kept == null) kept = new List<TableCards.OfferRecord>();
                kept.Add(new TableCards.OfferRecord { Kind = kind, OfferIndex = source, Card = card });

                // ★ 顺手从候选里摘掉（null 占位，保住下标对齐）。
                //   万一 Advance 没走成、模块没换，EnsureTable 会提前 return **不清** Offers，
                //   不摘的话这几张会又被当候选画一遍。
                table.Offers[i] = null;
            }

            if (kept != null) table.Settled[stepIndex] = kept;
        }

        /// <summary>
        /// 把选中的牌收进手牌。
        /// ★ 优先把**桌面上那张实物**挪进 `Hand`（同图纸两张也能分清、带上它自己的运行时状态）；
        ///   桌面上找不到（比如 Debug 菜单直接给 id）才退回按图纸造一张。
        /// </summary>
        private void GrantCards(StoryRuntime runtime, IReadOnlyList<string> cardIds, string characterId)
        {
            if (cardIds == null || cardIds.Count == 0) return;

            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogError("[Events] 结算要发牌，但手牌系统没注册 —— 这些牌丢了。");
                return;
            }

            string targetCharacterId = ResolveRewardCharacter(characterId);
            var targetHand = hand.GetHandList(targetCharacterId);
            if (targetHand == null)
            {
                Debug.LogError("[Events] 结算要发牌，但目标角色没有手牌列表 —— 这些牌丢了。");
                return;
            }

            TableCards table = runtime != null ? GetTableCards(runtime.InstanceId) : null;

            // Replace first so a full hand can receive an upgrade before any additional rewards.
            var orderedIds = cardIds.OrderByDescending(id => Snowrail.Cards.HandCardSystem.Instance &&
                Snowrail.Cards.HandCardSystem.Instance.FindRewardReplacement(LookupCard(id), targetCharacterId) != null).ToArray();
            for (int i = 0; i < orderedIds.Length; i++)
            {
                string id = orderedIds[i];

                CardInstance onTable = FindPickable(table, id);
                if (onTable != null)
                {
                    onTable.OwnerCharacterId = targetCharacterId;
                    bool received = Snowrail.Cards.HandCardSystem.Instance
                        ? Snowrail.Cards.HandCardSystem.Instance.ReceiveReward(onTable, targetCharacterId)
                        : hand.Move(onTable, null, targetHand, CardZone.Hand);
                    if (!received)
                        Debug.LogWarning($"[Events] 结算的《{id}》收不进手牌，先留在牌桌上。");
                    continue;
                }

                CardData data = LookupCard(id);
                if (data == null)
                {
                    Debug.LogError($"[Events] 结算要发的卡 {id} 在 CardCatalog 里找不到（检查卡牌索引）。");
                    continue;
                }
                hand.Create(data, targetHand, CardZone.Hand);
            }
        }

        private static string ResolveRewardCharacter(string requested)
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null) return null;
            if (!string.IsNullOrEmpty(requested) &&
                manager.State.Characters != null &&
                manager.State.Characters.Get(requested) != null)
                return requested;
            return manager.State.ControlledCharacterId;
        }

        /// <summary>
        /// 桌面候选里找一张同图纸、**还没被拿过**的实物（`Zone == Pickable`）。
        /// ★ 已拿走的会变成 `Hand`，所以重复 id 也不会取到同一张。
        /// </summary>
        private static CardInstance FindPickable(TableCards table, string cardDataId)
        {
            if (table == null || string.IsNullOrEmpty(cardDataId)) return null;

            for (int i = 0; i < table.Offers.Count; i++)
            {
                CardInstance card = table.Offers[i];
                if (card != null && card.Zone == CardZone.Pickable && card.Id == cardDataId) return card;
            }
            return null;
        }

        /// <summary>兼容旧入口：领单栏的一张（= <see cref="Settle"/> 的单张转发）。</summary>
        public bool ClaimReward(string instanceId, string cardDataId, string toCharacterId = null)
        {
            if (string.IsNullOrEmpty(cardDataId))
            {
                Debug.LogWarning("[Events] ClaimReward 被忽略：没给卡牌 id。");
                return false;
            }

            // 先看桌上有没有这张候选（有就走实物，保证拿到的就是摆着的那张）
            CardInstance onTable = FindPickable(GetTableCards(instanceId), cardDataId);
            if (onTable == null)
            {
                Debug.LogWarning($"[Events] ClaimReward 被忽略：桌面上没有可领的《{cardDataId}》。");
                return false;
            }

            return SettleInternal(instanceId, new[] { onTable.Data != null ? onTable.Data.Id : cardDataId }, toCharacterId, out string reason);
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

        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            // 进入一张新地图（探险图 / 沙盘）时清空记录；同一张地图内不再重复摇同一事件。
            if (to == GameSceneId.Exploration || to == GameSceneId.MainMap)
                ResetDrawnStoryHistory("进入 " + to);
        }

        /// <summary>清空"本图已摇过的事件"记录：换图或主动重开时调用。</summary>
        public void ResetDrawnStoryHistory(string reason = null)
        {
            if (_drawnStoryIds.Count == 0)
            {
                _drawnExhaustedLogged = false;
                return;
            }
            Debug.Log($"[Events] 清空已摇事件记录（{_drawnStoryIds.Count} 条）" +
                      (string.IsNullOrEmpty(reason) ? "。" : "：" + reason + "。"));
            _drawnStoryIds.Clear();
            _drawnExhaustedLogged = false;
        }

        /// <summary>当前地图已经摇过的事件数（调试/验收用）。</summary>
        public int DrawnStoryCount => _drawnStoryIds.Count;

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

        /// <summary>按钮式回应：指定回应角色，空 = 当前操控角色。</summary>
        public void RespondAs(string characterId, IReadOnlyList<CardInstance> playedCards)
        {
            SyncClock();

            StoryRuntime runtime = ActiveInstance;
            if (runtime == null)
            {
                Debug.LogWarning("[Events] Respond 被忽略：当前没有正在回应的事件。");
                return;
            }

            Respond(runtime.InstanceId, characterId, playedCards);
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

        /// <summary>
        /// Node 模块只是"看到了什么"，不需要玩家操作 ⇒ 自动锁定并往前走，
        /// 一直走到需要玩家的模块（Demand / Settlement）或剧情结束。
        /// ★ 每一轮都重新问 <see cref="StoryRuntime.CurrentModule"/>，所以 Node 连着 Node 也会一路走完。
        /// </summary>
        private void AutoAdvanceNodes(StoryRuntime runtime)
        {
            // 防御：剧情只有几十个模块，64 步足够；真的绕成环也会在 Advance 的 maxSteps 里先被拦下
            for (int guard = 0; guard < 64; guard++)
            {
                if (runtime == null || runtime.Status != EventStatus.Responding) return;

                EventModule module = runtime.CurrentModule;
                if (module == null || module.Kind != ModuleKind.Node) return;
                if (module is EventNode node && node.WaitForContinue) return;

                StoryRespondResult outcome = _engine.Respond(runtime, null, LookupCard, out string why);
                if (outcome != StoryRespondResult.Accepted)
                {
                    Debug.LogWarning($"[Events] 自动推进节点失败（{runtime.InstanceId}）：{why}（{outcome}）");
                    return;
                }

                StoryAdvanceResult advance = _engine.Advance(runtime, UnityEngine.Random.value, CurrentHourOfDay(),
                                                             out ModuleExit taken, out string info);
                switch (advance)
                {
                    case StoryAdvanceResult.Moved:
                        SyncTemporaryActions();
                        Debug.Log($"[Events] 事件 {runtime.InstanceId} 自动走过节点 → {runtime.CurrentModuleId}" +
                                  $"（{(string.IsNullOrEmpty(taken?.Label) ? "无条件" : $"「{taken.Label}」")}）");
                        EnsureTable(runtime);
                        continue;

                    case StoryAdvanceResult.Finished:
                        Resolve(runtime, info ?? "剧情结束");
                        return;

                    case StoryAdvanceResult.TooDeep:
                        Debug.LogWarning($"[Events] 事件 {runtime.InstanceId} 步数超限，强制收尾：{info}");
                        Resolve(runtime, "步数超限");
                        return;

                    default:
                        Debug.LogWarning($"[Events] 事件 {runtime.InstanceId} 自动推进中断（{advance}）：{info}");
                        return;
                }
            }

            Debug.LogWarning($"[Events] 事件 {runtime.InstanceId} 连续自动推进超过 64 步，停下来了（剧情可能绕成环）。");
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

            ReleasePickable(runtime.InstanceId);
            SyncTemporaryActions();
            Debug.Log($"[Events] 事件 {runtime.InstanceId} 停靠回待处理（焦点让给别人，临时行动牌已收回）。");
        }

        private void Resolve(StoryRuntime runtime, string reason)
        {
            if (runtime == null || runtime.Status == EventStatus.Resolved) return;

            runtime.Status = EventStatus.Resolved;
            runtime.ResolvedSeconds = 0f;
            if (_focusedId == runtime.InstanceId) _focusedId = null;

            // ★ 只收槽位：牌桌上的历史要留着（UI 会"事件结束后不清空牌桌"）
            ReleasePickable(runtime.InstanceId);
            SyncTemporaryActions();
            Services.UI?.ShowSettlement(runtime.InstanceId);

            Debug.Log($"[Events] 事件 {runtime.InstanceId} 已结束（{reason}）。路径：{runtime.Describe()}");
            ChainFinished?.Invoke(runtime.InstanceId);
        }

        private void Remove(StoryRuntime runtime)
        {
            if (runtime == null) return;

            ReleaseTable(runtime);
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
            _tableCards.Clear();
            _focusedId = null;
        }

        // =====================================================================
        //  内部：牌桌（桌上每张牌都是一个 CardInstance，Zone = Pickable / Table）
        //  设计见 Assets/Scripts/UI/Plan/2026-11-06-牌桌卡牌实例化.md
        // =====================================================================

        /// <summary>槽位里那张牌 + 它从哪个分区拖出来的（取回时回原分区）。</summary>
        public struct SlotEntry
        {
            public CardInstance Card;
            public CardZone Origin;
        }

        /// <summary>
        /// 一条事件的牌桌。三类牌分开存 —— 渲染时定位方式完全不同，
        /// 一个扁平 List 定不了位（见设计文档 A3）。
        /// </summary>
        public sealed class TableCards
        {
            /// <summary>history 下标 → 那一步的节点牌。
            /// ★ 用下标而不是 List：demand / settlement 步骤不产生节点牌，按顺序取一定错位。</summary>
            public readonly Dictionary<int, CardInstance> Nodes = new Dictionary<int, CardInstance>();

            /// <summary>槽位号 → 未确认的回应牌。只装**当前模块**的。</summary>
            public readonly Dictionary<int, SlotEntry> Slots = new Dictionary<int, SlotEntry>();

            /// <summary>当前结算模块的候选牌，先栏后张（= SettlementOffer.Cards 展平）。
            /// ★ 找不到图纸的候选也要占一个 null 位，否则下标错位。</summary>
            public readonly List<CardInstance> Offers = new List<CardInstance>();

            /// <summary>与 <see cref="Offers"/> 下标对齐：那张候选来自第几栏（= Settlement.Offers 的下标）。</summary>
            public readonly List<int> OfferSources = new List<int>();

            /// <summary>结算后留在桌上的一张候选（没被玩家选走的）。</summary>
            public struct OfferRecord
            {
                /// <summary>来自奖励栏还是惩罚栏 —— 决定画在箭头上方还是下方。</summary>
                public SettlementKind Kind;

                /// <summary>来自第几栏（同栏的两张之间不画栏间隔）。</summary>
                public int OfferIndex;

                /// <summary>那张牌的实物（`Zone` 已经是 `Table`）。</summary>
                public CardInstance Card;
            }

            /// <summary>history 下标 → 这一步结算完留在桌上的候选。
            /// ★ 和 <see cref="Nodes"/> 一个道理：按步存，不给 List 下标。</summary>
            public readonly Dictionary<int, List<OfferRecord>> Settled =
                new Dictionary<int, List<OfferRecord>>();

            /// <summary>上次建桶时的模块 id。变了才重造 Slots / Offers。</summary>
            public string ModuleId;
        }

        private readonly Dictionary<string, TableCards> _tableCards = new Dictionary<string, TableCards>();

        /// <summary>读牌桌（没建过返回 null）。</summary>
        public TableCards GetTableCards(string instanceId)
        {
            if (string.IsNullOrEmpty(instanceId)) return null;
            return _tableCards.TryGetValue(instanceId, out TableCards table) ? table : null;
        }

        private TableCards TableOf(string instanceId, bool create)
        {
            TableCards table = GetTableCards(instanceId);
            if (table != null || !create) return table;

            table = new TableCards();
            _tableCards[instanceId] = table;
            return table;
        }

        /// <summary>
        /// 幂等 + 自愈：① 扫 history 补节点牌；② 当前模块变了就重置 Slots / 重造 Offers。
        /// ★ 在所有会改变状态的地方、<see cref="MarkChanged"/> 之前调一次，
        ///   不依赖"进入模块"这个时机（AutoAdvanceNodes 一次可能跳好几个 node）。
        /// </summary>
        private void EnsureTable(StoryRuntime runtime)
        {
            if (runtime == null || runtime.Status == EventStatus.Resolved) return;

            TableCards table = TableOf(runtime.InstanceId, true);
            if (table == null) return;

            // ① 补节点牌（第 i 步 → Nodes[i]）
            IReadOnlyList<StoryStep> history = runtime.Steps;
            if (history != null)
            {
                for (int i = 0; i < history.Count; i++)
                {
                    if (table.Nodes.ContainsKey(i)) continue;
                    if (history[i] == null || string.IsNullOrEmpty(history[i].CardId)) continue;

                    CardData data = LookupCard(history[i].CardId);
                    if (data == null)
                    {
                        Debug.LogError($"[Events] 节点牌 {history[i].CardId}（第 {i} 步）在 CardCatalog 里找不到。");
                        continue;
                    }
                    table.Nodes[i] = CardInstance.From(data, CardZone.Table, null);
                }
            }

            // ② 模块变了 → 槽位作废、候选重造
            string moduleId = runtime.CurrentModuleId;
            if (string.Equals(table.ModuleId, moduleId)) return;

            ReturnSlots(table);
            table.Offers.Clear();
            table.OfferSources.Clear();
            table.ModuleId = moduleId;

            if (runtime.CurrentModule is Settlement settlement) BuildOffers(table, settlement);
        }

        /// <summary>按 offer 顺序造候选。★ 找不到图纸也占一个 null 位，保证下标与 Cards[] 对齐。</summary>
        private void BuildOffers(TableCards table, Settlement settlement)
        {
            if (settlement == null || settlement.Offers == null) return;

            for (int o = 0; o < settlement.Offers.Count; o++)
            {
                SettlementOffer offer = settlement.Offers[o];
                if (offer == null || offer.Cards == null) continue;

                for (int c = 0; c < offer.Cards.Length; c++)
                {
                    table.OfferSources.Add(o);        // ★ 与 Offers 下标对齐：这张来自第几栏
                    CardData data = LookupCard(offer.Cards[c]);
                    if (data == null)
                    {
                        Debug.LogError($"[Events] 结算候选 {offer.Cards[c]} 在 CardCatalog 里找不到。");
                        table.Offers.Add(null);
                        continue;
                    }
                    table.Offers.Add(CardInstance.From(data, CardZone.Pickable, null));
                }
            }
        }

        /// <summary>把槽位里的牌放回它们各自的原分区（`Pickable → Origin`）。</summary>
        private void ReturnSlots(TableCards table)
        {
            if (table == null || table.Slots.Count == 0) return;

            var hand = Services.Hand;
            foreach (KeyValuePair<int, SlotEntry> pair in table.Slots)
            {
                CardInstance card = pair.Value.Card;
                if (card == null) continue;

                CardZone origin = pair.Value.Origin;
                if (hand == null)
                {
                    card.Zone = origin;
                    continue;
                }

                var target = origin == CardZone.Hand
                    ? hand.GetHandList(card.OwnerCharacterId)
                    : origin == CardZone.Temporary
                        ? hand.GetTemporaryList(card.OwnerCharacterId)
                        : origin == CardZone.Backpack
                            ? hand.GetBackpackList(card.OwnerCharacterId)
                            : null;

                if (target != null) hand.Move(card, null, target, origin);
                else card.Zone = origin;
            }
            table.Slots.Clear();
        }

        /// <summary>
        /// 收摊：只把槽位里没确认的牌放回原分区，**不动** `Nodes` / `Offers`。
        /// 关窗、停靠、换事件时调；结算候选跟模块同生命周期，不在这里丢。
        /// </summary>
        public void ReleasePickable(string instanceId)
        {
            ReturnSlots(GetTableCards(instanceId));
        }

        /// <summary>
        /// 整桌摘出注册表：槽位里的牌回原分区。
        /// ★ **不清 `Nodes` / `Settled`** —— 事件结束后窗口还开着，玩家还要接着读这条链；
        ///   UI 手里那份引用要能继续画出节点牌和结算留下的牌。
        ///   这里只把注册表里的条目摘掉，没人再引用它时自然被 GC。
        /// </summary>
        private void ReleaseTable(StoryRuntime runtime)
        {
            if (runtime == null) return;

            TableCards table = GetTableCards(runtime.InstanceId);
            if (table == null) return;

            ReturnSlots(table);
            _tableCards.Remove(runtime.InstanceId);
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
            => TryAssignSlots(demand, playedCards, LookupCard, placements, out error);

        /// <summary>静态版本：槽位分配 + 统一校验，便于自检（不依赖运行中的事件系统）。</summary>
        public static bool TryAssignSlots(ResponseDemand demand, IReadOnlyList<CardInstance> playedCards,
                                            Func<string, CardData> lookupCard,
                                            List<Snowrail.Events.EventSlotPlacement> placements, out string error)
        {
            error = null;
            placements.Clear();

            if (demand == null || demand.Slots == null || demand.Slots.Count == 0)
            {
                if (playedCards == null || playedCards.Count == 0) return true;
                error = "这个模块没有可回应的槽位。";
                return false;
            }

            if (playedCards == null || playedCards.Count == 0)
            {
                // 空回应只在"没有必填槽位"时合法；具体漏了哪个槽位交给统一校验报。
                // ★ 之前这里只要存在必填槽位就无条件拒绝，导致"放了牌也报还没放牌"。
                error = EventSlots.ValidatePlacements(demand.Slots, placements, lookupCard);
                return error == null;
            }

            var used = new HashSet<int>();

            for (int i = 0; playedCards != null && i < playedCards.Count; i++)
            {
                CardInstance instance = playedCards[i];
                if (instance == null || instance.Data == null)
                {
                    error = $"第 {i + 1} 张回应牌是空的。";
                    placements.Clear();
                    return false;
                }

                if (instance.Data.Container) { error = "容器不能作为事件回应，请先打开取出物品。"; return false; }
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

            // 分配完再统一校验：必填槽位是否填满、牌是否被槽位接受。
            // 与 UI / 引擎共用 EventSlots.ValidatePlacements，避免三套规则打架。
            error = EventSlots.ValidatePlacements(demand.Slots, placements, lookupCard);
            if (error == null) return true;

            placements.Clear();
            return false;
        }

        /// <summary>真的把玩家的牌打出去。</summary>
        private void PlayResponseCards(IReadOnlyList<CardInstance> playedCards, string characterId, ResponseDemand demand)
        {
            var hand = Services.Hand;
            if (hand == null || playedCards == null) return;

            for (int i = 0; i < playedCards.Count; i++)
            {
                if (playedCards[i] == null) continue;
                if (demand != null && demand.ReturnCards.Contains(playedCards[i].Id))
                {
                    // Return the original instance, including its stack/state; never award a duplicate tool.
                    hand.Move(playedCards[i], null, hand.GetHandList(characterId), CardZone.Hand);
                    continue;
                }
                // 回应槽已把实物交给牌桌；送给NPC不等于角色自己吃/喝。
                // 普通出牌区的恢复效果只由玩家主动使用触发。
                var data = playedCards[i].Data;
                if (data != null && (data.SatietyOnUse > 0 || data.HydrationOnUse > 0))
                {
                    hand.MoveToTable(playedCards[i], CardZone.Table);
                    continue;
                }
                hand.TryPlayInstance(characterId, playedCards[i]);
            }
        }

        /// <summary>当前已插进手牌的那一批临时牌（拼接后的 id 串；空串 = 没插）。</summary>
        private string _temporarySetKey = string.Empty;

        /// <summary>本次回应指定的角色；空 = 当前操控角色。只在一段 Respond 调用期间有效。</summary>
        private string _respondingCharacterId;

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

            var ids = new List<string>();
            if (demand != null)
            {
                foreach (string id in demand.TempCards)
                    if (!ids.Contains(id)) ids.Add(id);
                foreach (TemporaryCardRule rule in demand.TempCardRules)
                    if (rule != null && EvaluateCondition(rule.Condition, runtime) && !ids.Contains(rule.Card))
                        ids.Add(rule.Card);
            }
            string key = ids != null && ids.Count > 0 ? string.Join(",", ids) : string.Empty;

            if (string.Equals(key, _temporarySetKey, System.StringComparison.Ordinal)) return;

            // 先把上一批收回（换了模块 / 结束 / 让出焦点都走这条）
            string characterId = CurrentRespondCharacterId();
            hand.RecycleTemporary(characterId);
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

            if (cards.Count > 0) hand.AddTemporary(characterId, cards);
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
        /// <c>g.xxx</c> 世界快照 / <c>char.xxx</c> 角色数值。认不出的 key 返回 None ⇒ 条件不成立。
        /// ★ 收到的是**完整路径**（StoryExpressionContext 不再剥前缀），这里按前缀分流。
        /// ★ 现在接入的是 g.region / g.terrain / g.hour / g.hand 与 char.* 的五个字段；
        ///   party、injured、trainHp 等 GameState 里没现成字段的，等对应系统就位再添。
        /// </summary>
        private ExprValue GlobalFact(string key)
        {
            if (string.IsNullOrEmpty(key)) return ExprValue.None;

            if (key.StartsWith("g.", StringComparison.Ordinal))
            {
                if (key.StartsWith("g.progress.", StringComparison.Ordinal))
                    return ExprValue.FromInt(EventInventoryEffects.HasMilestone(key.Substring(11)) ? 1 : 0);
                if (key.StartsWith("g.claimed.", StringComparison.Ordinal))
                    return ExprValue.FromInt(EventRewardClaim.IsClaimed(key.Substring(10)) ? 1 : 0);
                switch (key.Substring(2))
                {
                    case "region": return ExprValue.FromStr(CurrentRegion().ToString());
                    case "terrain": return ExprValue.FromStr(CurrentTerrain().ToString());
                    case "hour": return ExprValue.FromInt(Mathf.FloorToInt(CurrentHourOfDay()));
                    case "hand": return ExprValue.FromList(HandCardIds());
                    case "boardingReady": return ExprValue.FromInt(
                        Services.Exploration is ExplorationSystem exploration && exploration.BoardingLocationReady ? 1 : 0);
                    default: return ExprValue.None;
                }
            }

            if (EventStateTargets.IsStateKey(key))
            {
                if (!EventStateTargets.TryResolve(key, out EventStatField field)) return ExprValue.None;

                CharacterState character = CurrentControlledCharacter();
                if (character == null) return ExprValue.None;

                // ★ 事件侧整数语义：读侧 FloorToInt（29.9 → 29，跌破阈值立即成立）。
                return ExprValue.FromInt(Mathf.FloorToInt(ReadStat(character, field)));
            }

            return ExprValue.None;
        }

        // =====================================================================
        //  效果 → GameState（char.*）
        // =====================================================================

        /// <summary>没有操控角色的警告只打一次（别每条效果刷一行）。</summary>
        private bool _warnedNoCharacter;

        /// <summary>本数组里是否有角色"刚死"（写完后统一补发 CharacterDied）。</summary>
        private bool _deathPending;

        /// <summary>
        /// 把一条 <c>char.*</c> 效果写进玩家当前操控的角色。
        /// 返回 true = 已经处理（写成功，或"认得出是 char.* 但内容不合法，已报警"）。
        /// ★ 越界由 CharacterState 的属性夹取，这里不自己 clamp；日志打夹取后的值。
        /// </summary>
        private bool ApplyToGameState(EventEffect effect, StoryRuntime runtime)
        {
            if (EventStatusEffects.Apply(effect, CurrentRespondCharacterId())) return true;
            if (EventInventoryEffects.Apply(effect, CurrentRespondCharacterId())) return true;
            if (effect == null || !EventStateTargets.IsStateKey(effect.Key)) return false;

            if (!EventStateTargets.TryResolve(effect.Key, out EventStatField field))
            {
                Debug.LogWarning($"[Events] {effect.Key} 跳过：字段不认识（可用：{EventStateTargets.DescribeFields()}）。");
                return true;   // 已经报警，别让引擎再报一次"目标不认识"
            }

            if (!EventStateTargets.TryParseOp(effect.Op, out EventStatOp op))
            {
                Debug.LogWarning($"[Events] {effect.Key} 跳过：op 不认识（{effect.Op}）。");
                return true;
            }

            if (!EventStateTargets.TryParseInteger(effect.Value, out int amount))
            {
                Debug.LogWarning($"[Events] {effect.Key} 跳过：value 不是整数（{effect.Value}）。");
                return true;
            }

            CharacterState character = CurrentControlledCharacter();
            if (character == null)
            {
                if (!_warnedNoCharacter)
                {
                    _warnedNoCharacter = true;
                    Debug.LogWarning("[Events] char.* 效果跳过：当前没有操控角色（ControlledCharacter 为空）。");
                }
                return true;
            }

            bool wasAlive = character.IsAlive;

            float value = op == EventStatOp.Add
                ? ReadStat(character, field) + amount
                : amount;

            WriteStat(character, field, value);

            // ★ 打夹取之后的值：内容写着 150、实际记 100 时要看得出来
            float applied = ReadStat(character, field);
            Debug.Log($"[Events] {effect.Key} {EventStateTargets.DescribeOp(op)} {amount} → " +
                      applied.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));

            if (wasAlive && !character.IsAlive) _deathPending = true;
            return true;
        }

        /// <summary>
        /// 一个效果数组写完后调一次：通知 UI 重画，并在"刚死"时补发 CharacterDied。
        /// ★ 复用已有的 GameEvents.CharacterChanged —— 剖面 HUD 就在订阅它，不新增事件。
        /// ★ CharacterDied 目前没有订阅者：先把信号发出来，切人/结算后续再接。
        /// </summary>
        private void NotifyCharacterChanged()
        {
            CharacterState character = CurrentControlledCharacter();
            if (character == null) return;

            GameEvents.RaiseCharacterChanged(character);

            if (_deathPending)
            {
                _deathPending = false;
                GameEvents.RaiseCharacterDied(character);
            }
        }

        private CharacterState CurrentControlledCharacter()
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null) return null;

            string id = !string.IsNullOrEmpty(_respondingCharacterId)
                ? _respondingCharacterId
                : manager.State.ControlledCharacterId;
            CharacterState character = manager.State.Characters != null
                ? manager.State.Characters.Get(id)
                : null;
            return character ?? manager.State.ControlledCharacter;
        }

        private static string ResolveRespondCharacter(string requested)
        {
            var manager = GameManager.Instance;
            if (manager == null || manager.State == null) return null;
            if (!string.IsNullOrEmpty(requested) &&
                manager.State.Characters != null &&
                manager.State.Characters.Get(requested) != null)
                return requested;
            return manager.State.ControlledCharacterId;
        }

        private string CurrentRespondCharacterId()
        {
            CharacterState character = CurrentControlledCharacter();
            return character != null ? character.Id : null;
        }

        private static float ReadStat(CharacterState character, EventStatField field)
        {
            if (character == null) return 0f;

            switch (field)
            {
                case EventStatField.Health: return character.Health;
                case EventStatField.Satiety: return character.Satiety;
                case EventStatField.Hydration: return character.Hydration;
                case EventStatField.BodyTemperature: return character.BodyTemperature;
                case EventStatField.Spirit: return character.Spirit;
                default: return 0f;
            }
        }

        private static void WriteStat(CharacterState character, EventStatField field, float value)
        {
            if (character == null) return;

            switch (field)
            {
                case EventStatField.Health: character.Health = value; break;
                case EventStatField.Satiety: character.Satiety = value; break;
                case EventStatField.Hydration: character.Hydration = value; break;
                case EventStatField.BodyTemperature: character.BodyTemperature = value; break;
                case EventStatField.Spirit: character.Spirit = value; break;
            }
        }

        private IReadOnlyList<string> HandCardIds()
        {
            var hand = Services.Hand;
            CharacterState character = CurrentControlledCharacter();
            var cards = hand != null ? hand.GetHandList(character != null ? character.Id : null) : null;
            if (cards == null) return System.Array.Empty<string>();

            var list = new List<string>(cards.Count);
            for (int i = 0; i < cards.Count; i++)
            {
                CardInstance card = cards[i];
                if (card != null && card.Data != null && !string.IsNullOrEmpty(card.Data.Id)) list.Add(card.Data.Id);
            }
            return list;
        }
    }
}
