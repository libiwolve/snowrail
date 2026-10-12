// =============================================================================
// EventSystem.cs - T10 事件系统
//
// 事件牌是独立于手牌的系统数据：事件牌由本系统管理，奖励牌才通过
// IHandCardSystem 进入公共手牌。CardData 只读，运行时状态保存在本类中。
// =============================================================================
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>
    /// 事件牌池、停车动作牌、事件链和奖励选择的运行时服务。
    /// 事件牌资产由策划在 Inspector 中配置，本类不扫描或硬编码资产路径。
    /// </summary>
    [DefaultExecutionOrder(-9000)]
    [DisallowMultipleComponent]
    public sealed class EventSystem : MonoBehaviour, IEventSystem
    {
        public static EventSystem Instance { get; private set; }

        [Header("Event card configuration")]
        [Tooltip("Kind = Event 的节点事件牌；空 AllowedRegions / AllowedTerrains 表示不限。")]
        [SerializeField] private List<CardData> _eventCards = new List<CardData>();

        [Tooltip("停车后提供给玩家的动作牌，只接受 Kind = Action。")]
        [SerializeField] private List<CardData> _stopActionCards = new List<CardData>();

        [Tooltip("事件链回应时插入临时手牌的 Action 牌；每次回应后回收，再为下一张事件重新插入。")]
        [SerializeField] private List<CardData> _responseActionCards = new List<CardData>();

        [Tooltip("事件回应完成后提供的奖励牌，最多展示前三张有效且不重复的牌。")]
        [SerializeField] private List<CardData> _rewardCards = new List<CardData>();

        // 由 GameManager 注册后保存，用来读取当前世界位置并完成注销。
        private GameManager _manager;

        // 当前链的事件顺序由配置牌组和当前节点牌池决定。
        private readonly List<CardData> _chainCards = new List<CardData>();
        private readonly List<CardData> _offeredRewards = new List<CardData>();
        private ReadOnlyCollection<CardData> _offeredRewardsView;
        private CardData _currentEvent;
        private string _chainId;
        private int _chainIndex;
        private bool _inChain;
        private bool _autoSpawned;
        private static bool _autoBootInProgress;

        public string SystemName => "Events";
        public event Action<string> ChainStarted;
        public event Action<string> ChainFinished;

        /// <summary>当前正在处理的事件牌；进入奖励选择后为空。</summary>
        public CardData CurrentEvent => _currentEvent;

        /// <summary>当前可选择的奖励牌只读视图。</summary>
        public IReadOnlyList<CardData> OfferedRewards => _offeredRewardsView;

        /// <summary>是否存在正在进行的事件链。</summary>
        public bool InChain => _inChain;

        // 与 HandCardSystem 保持一致：无场景组件时自动创建运行时服务。
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("[EventSystem]");
            _autoBootInProgress = true;
            try
            {
                go.AddComponent<EventSystem>();
            }
            finally
            {
                _autoBootInProgress = false;
            }
        }

        private void Awake()
        {
            _autoSpawned = _autoBootInProgress;

            // 三种情况：无实例时直接接管；自动空壳遇到有配置实例时迁移并接管；
            // 其他重复实例保留先到先得规则并销毁自身。
            if (Instance != null && Instance != this)
            {
                if (Instance._autoSpawned && HasConfiguration())
                {
                    TransferRuntimeStateFrom(Instance);
                    Destroy(Instance.gameObject);
                    Instance = this;
                    if (Application.isPlaying) DontDestroyOnLoad(gameObject);
                    _offeredRewardsView = new ReadOnlyCollection<CardData>(_offeredRewards);
                    TryRegister();
                    return;
                }

                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            _offeredRewardsView = new ReadOnlyCollection<CardData>(_offeredRewards);
            TryRegister();
        }

        private void TransferRuntimeStateFrom(EventSystem source)
        {
            if (source == null) return;

            _chainCards.AddRange(source._chainCards);
            _offeredRewards.AddRange(source._offeredRewards);
            _currentEvent = source._currentEvent;
            _chainId = source._chainId;
            _chainIndex = source._chainIndex;
            _inChain = source._inChain;
        }

        private void Start() => TryRegister();

        private void OnDestroy()
        {
            // 场景销毁或重复实例被清理时，避免 Services 保留失效引用。
            if (_manager != null) _manager.UnregisterSystem(this);
            if (_manager != null && ReferenceEquals(Services.Events, this))
                Services.Unregister<IEventSystem>();
            if (Instance == this) Instance = null;
        }

        private void TryRegister()
        {
            var manager = GameManager.Instance;
            if (manager == null) return;
            if (_manager == manager && ReferenceEquals(Services.Events, this)) return;
            manager.RegisterSystem(this);
        }

        public void OnRegister(GameManager manager)
        {
            if (manager == null) return;
            _manager = manager;
            Services.Register<IEventSystem>(this);
            Debug.Log("[Events] Event system registered.");
        }

        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            // 事件链状态属于全局运行时状态，场景切换时保持不变。
        }

        /// <summary>
        /// 按区域和地形筛选节点事件牌。配置数组为空时，该条件不参与筛选。
        /// </summary>
        public IReadOnlyList<CardData> GetEventPool(RegionType region, TerrainType terrain)
        {
            var pool = new List<CardData>();
            for (int i = 0; i < _eventCards.Count; i++)
            {
                var card = _eventCards[i];
                if (IsEventCard(card) && Allows(card.AllowedRegions, region) &&
                    Allows(card.AllowedTerrains, terrain))
                {
                    pool.Add(card);
                }
            }

            return new ReadOnlyCollection<CardData>(pool);
        }

        /// <summary>
        /// 返回停车后可选的动作牌。动作牌不进入事件牌池，也不被当作事件处理。
        /// </summary>
        public IReadOnlyList<CardData> RequestStopActions(HexCoord hex)
        {
            var actions = new List<CardData>();
            for (int i = 0; i < _stopActionCards.Count; i++)
            {
                var card = _stopActionCards[i];
                if (card != null && card.IsValid && card.Kind == CardKind.Action)
                    actions.Add(card);
            }

            Debug.Log($"[Events] Stop actions requested at {hex}: {actions.Count}.");
            return new ReadOnlyCollection<CardData>(actions);
        }

        public CardData RollTravelEvent()
        {
            // TODO: 触发机制待定，群内讨论后再实现。
            Debug.LogWarning("[Events] 触发机制待定，尚未实现。");
            return null;
        }

        private bool HasConfiguration()
        {
            if (_eventCards == null) return false;
            for (int i = 0; i < _eventCards.Count; i++)
                if (IsEventCard(_eventCards[i])) return true;
            return false;
        }

        /// <summary>
        /// 开始节点事件链。若已有事件链，拒绝重复开启；trigger 为空时按当前世界位置取牌。
        /// </summary>
        public string StartChain(string nodeId, CardData trigger = null)
        {
            if (_inChain)
            {
                Debug.LogWarning("[Events] StartChain rejected: an event chain is already active.");
                return null;
            }

            _chainCards.Clear();
            _offeredRewards.Clear();
            _chainIndex = 0;

            if (IsEventCard(trigger))
            {
                _chainCards.Add(trigger);
                AddMatchingChainCards(trigger);
            }
            else
            {
                AddDefaultChainCards();
            }

            if (_chainCards.Count == 0)
            {
                Debug.LogWarning($"[Events] StartChain rejected at node '{nodeId}': no event card is available.");
                return null;
            }

            _chainId = $"{nodeId}_{Guid.NewGuid():N}";
            _currentEvent = _chainCards[0];
            _inChain = true;

            Debug.Log($"[Events] Chain started: {_chainId}, event '{_currentEvent.Id}'.");
            ChainStarted?.Invoke(_chainId);
            PrepareResponseActions();
            Services.UI?.ShowEventCard(_currentEvent);
            return _chainId;
        }

        /// <summary>
        /// 接收玩家放入回应槽位的牌，并推进到下一张事件或奖励选择阶段。
        /// </summary>
        public void Respond(IReadOnlyList<string> playedCardIds)
        {
            if (!_inChain)
            {
                Debug.LogWarning("[Events] Respond ignored: no active event chain.");
                return;
            }

            int playedCount = playedCardIds == null ? 0 : playedCardIds.Count;
            Debug.Log($"[Events] Response received for '{_currentEvent?.Id}': {playedCount} card(s).");
            ResolvePlayedCards(playedCardIds);

            _chainIndex++;
            if (_chainIndex < _chainCards.Count)
            {
                _currentEvent = _chainCards[_chainIndex];
                PrepareResponseActions();
                Services.UI?.ShowEventCard(_currentEvent);
                Debug.Log($"[Events] Next event: '{_currentEvent.Id}'.");
                return;
            }

            Services.Hand?.RecycleTemporary();
            _currentEvent = null;
            PrepareRewards();
            Debug.Log($"[Events] Event responses complete. Rewards offered: {_offeredRewards.Count}.");
        }

        /// <summary>
        /// 从当前三选一奖励中领取一张，并交给手牌系统生成 CardInstance。
        /// </summary>
        public void ClaimReward(string cardDataId, string toCharacterId = null)
        {
            if (!_inChain || _offeredRewards.Count == 0)
            {
                Debug.LogWarning("[Events] ClaimReward ignored: rewards are not available.");
                return;
            }

            CardData reward = null;
            for (int i = 0; i < _offeredRewards.Count; i++)
            {
                if (_offeredRewards[i] != null && _offeredRewards[i].Id == cardDataId)
                {
                    reward = _offeredRewards[i];
                    break;
                }
            }

            if (reward == null)
            {
                Debug.LogWarning($"[Events] Reward '{cardDataId}' is not offered.");
                return;
            }

            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogWarning("[Events] Reward claim deferred: hand system is unavailable.");
                return;
            }

            var instance = hand.Add(reward, CardZone.Hand, toCharacterId);
            if (instance == null)
            {
                Debug.LogWarning($"[Events] Reward '{cardDataId}' could not be added to the hand.");
                return;
            }

            _offeredRewards.Clear();
            Debug.Log($"[Events] Reward claimed: '{cardDataId}'.");
        }

        /// <summary>
        /// 清理事件链、回收临时行动牌，并通知 UI 显示结算。
        /// </summary>
        public void FinishChain()
        {
            if (!_inChain)
            {
                Debug.LogWarning("[Events] FinishChain ignored: no active event chain.");
                return;
            }

            var finishedChainId = _chainId;
            Services.Hand?.RecycleTemporary();
            _chainCards.Clear();
            _offeredRewards.Clear();
            _currentEvent = null;
            _chainId = null;
            _chainIndex = 0;
            _inChain = false;

            Services.UI?.ShowSettlement(finishedChainId);
            ChainFinished?.Invoke(finishedChainId);
            Debug.Log($"[Events] Chain finished: {finishedChainId}.");
        }

        private void AddDefaultChainCards()
        {
            // 优先使用地图系统按当前位置给出的牌池；地图未上线时退回配置牌组，便于原型测试。
            var manager = _manager != null ? _manager : GameManager.Instance;
            var world = manager != null && manager.State != null ? manager.State.World : null;
            if (world != null && Services.Map != null)
            {
                var pool = GetEventPool(world.CurrentRegion, Services.Map.GetTerrain(world.CurrentHex));
                for (int i = 0; i < pool.Count; i++) _chainCards.Add(pool[i]);
            }

            if (_chainCards.Count == 0)
            {
                for (int i = 0; i < _eventCards.Count; i++)
                    if (IsEventCard(_eventCards[i])) _chainCards.Add(_eventCards[i]);
            }
        }

        private void AddMatchingChainCards(CardData trigger)
        {
            // trigger 已作为第一张牌加入，后续只追加同一位置牌池里的其他事件牌。
            var manager = _manager != null ? _manager : GameManager.Instance;
            var world = manager != null && manager.State != null ? manager.State.World : null;
            if (world == null || Services.Map == null) return;

            var pool = GetEventPool(world.CurrentRegion, Services.Map.GetTerrain(world.CurrentHex));
            for (int i = 0; i < pool.Count; i++)
                if (pool[i] != trigger) _chainCards.Add(pool[i]);
        }

        private void PrepareResponseActions()
        {
            var hand = Services.Hand;
            if (hand == null) return;

            hand.RecycleTemporary();
            if (_responseActionCards != null && _responseActionCards.Count > 0)
                hand.AddTemporary(_responseActionCards);
        }

        private void ResolvePlayedCards(IReadOnlyList<string> playedCardIds)
        {
            if (playedCardIds == null || playedCardIds.Count == 0) return;

            var hand = Services.Hand;
            if (hand == null)
            {
                Debug.LogWarning("[Events] Response cards could not be resolved: hand system is unavailable.");
                return;
            }

            for (int i = 0; i < playedCardIds.Count; i++)
            {
                var cardId = playedCardIds[i];
                if (string.IsNullOrEmpty(cardId)) continue;
                if (hand.FindInHand(cardId) == null)
                {
                    Debug.LogWarning($"[Events] Response card '{cardId}' is not in the hand.");
                    continue;
                }

                if (!hand.TryPlay(cardId))
                    Debug.LogWarning($"[Events] Response card '{cardId}' was rejected by the hand system.");
            }
        }

        private void PrepareRewards()
        {
            // 奖励数量由 Inspector 配置控制，系统最多提供三张且不重复引用同一张图纸。
            for (int i = 0; i < _rewardCards.Count && _offeredRewards.Count < 3; i++)
            {
                var card = _rewardCards[i];
                if (card != null && card.IsValid && !_offeredRewards.Contains(card))
                    _offeredRewards.Add(card);
            }
        }

        private static bool IsEventCard(CardData card)
        {
            return card != null && card.IsValid && card.Kind == CardKind.Event;
        }

        private static bool Allows<T>(T[] allowedValues, T value) where T : struct
        {
            if (allowedValues == null || allowedValues.Length == 0) return true;
            for (int i = 0; i < allowedValues.Length; i++)
                if (EqualityComparer<T>.Default.Equals(allowedValues[i], value)) return true;
            return false;
        }
    }
}