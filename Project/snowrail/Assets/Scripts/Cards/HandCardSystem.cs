// =============================================================================
// HandCardSystem.cs - T5 手牌数据系统
//
// GameState.Cards 是唯一数据源。本类只负责 CardInstance 的分区移动和
// 运行时交互判定；CardData 是 ScriptableObject 图纸，绝不在运行时修改。
// Core/ 下的全局变量、接口和事件契约保持不变。
// =============================================================================
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Cards
{
    /// <summary>
    /// 运行时手牌服务。Hand 是 Hand + Temporary 的只读快照，
    /// 这样事件链插入的行动牌可以像普通手牌一样被 UI 拖出。
    /// </summary>
    [DefaultExecutionOrder(-9000)]
    [DisallowMultipleComponent]
    public sealed class HandCardSystem : MonoBehaviour, IHandCardSystem
    {
        public static HandCardSystem Instance { get; private set; }

        private GameManager _manager;
        private ICardPlayResolver _playResolver;
        private readonly List<CardInstance> _mergedHand = new List<CardInstance>();
        private ReadOnlyCollection<CardInstance> _mergedHandView;
        private readonly IReadOnlyList<CardInstance> _emptyHand =
            new ReadOnlyCollection<CardInstance>(new List<CardInstance>());

        /// <summary>最后一次失败原因；成功操作会清空它。</summary>
        public string LastFailure { get; private set; } = string.Empty;

        /// <summary>
        /// 可选的出牌解析器。null 表示原型阶段不要求额外效果，所有基础合法牌都可打出。
        /// 解析器只负责判定/应用自身效果，不能直接修改 CardZones 的分区。
        /// </summary>
        public ICardPlayResolver PlayResolver
        {
            get => _playResolver;
            set => _playResolver = value;
        }

        public string SystemName => "Cards";
        public event Action OnHandChanged;

        /// <summary>
        /// Hand 与 Temporary 的合并只读快照。每次访问刷新同一个内部缓冲区，
        /// 不把 GameState 的 List 暴露给调用方，也不为每张牌额外复制实例。
        /// </summary>
        public IReadOnlyList<CardInstance> Hand
        {
            get
            {
                var zones = GetZones();
                if (zones == null) return _emptyHand;

                _mergedHand.Clear();
                AppendNonNull(_mergedHand, zones.Hand);
                AppendNonNull(_mergedHand, zones.Temporary);
                if (_mergedHandView == null)
                    _mergedHandView = new ReadOnlyCollection<CardInstance>(_mergedHand);
                return _mergedHandView;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("[HandCardSystem]");
            go.AddComponent<HandCardSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            _mergedHandView = new ReadOnlyCollection<CardInstance>(_mergedHand);
            TryRegister();
        }

        private void Start() => TryRegister();

        private void OnDestroy()
        {
            if (_manager != null) _manager.UnregisterSystem(this);
            if (_manager != null && ReferenceEquals(Services.Hand, this))
                Services.Unregister<IHandCardSystem>();
            if (Instance == this) Instance = null;
        }

        private void TryRegister()
        {
            var manager = GameManager.Instance;
            if (manager == null) return;
            if (_manager == manager && ReferenceEquals(Services.Hand, this)) return;
            manager.RegisterSystem(this);
        }

        public void OnRegister(GameManager manager)
        {
            if (manager == null) return;
            _manager = manager;
            EnsureZones(manager.State);
            Services.Register<IHandCardSystem>(this);
        }

        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            // 手牌状态保存在 GameManager.State，跨场景保留；表现层自行刷新。
        }

        public CardInstance Add(CardData data, CardZone zone = CardZone.Hand, string ownerId = null)
        {
            ClearFailure();
            if (!CanAdd(data, zone, out var reason)) return Fail<CardInstance>(reason);

            var zones = GetZones();
            var list = GetList(zones, zone);
            if (list == null) return Fail<CardInstance>("目标卡牌分区不可用。");

            var instance = CardInstance.From(data, zone, ownerId);
            list.Add(instance);
            NotifyChanged(zone);
            return instance;
        }

        /// <summary>
        /// 按**图纸 id** 打出第一张可用的牌（Hand 在前、Temporary 在后）。
        /// ⚠️ 同一图纸有多张时打哪一张不由调用方决定 —— 想知道"玩家拖的是哪一张"请用
        /// <see cref="TryPlayInstance(CardInstance)"/>。跨系统（事件回应、UI 拖拽）一律用实例重载。
        /// </summary>
        public bool TryPlay(string cardId)
        {
            ClearFailure();
            if (string.IsNullOrEmpty(cardId)) return Fail("出牌失败：cardId 为空。");

            var zones = GetZones();
            if (zones == null) return Fail("出牌失败：GameState 尚未初始化。");

            bool found = false;
            string firstFailure = null;
            // 明确约定：Hand 在前、Temporary 在后；同 id 取第一张“可用”的牌。
            foreach (var list in EnumerateHandLists(zones))
            {
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var instance = list[i];
                    if (instance == null || instance.Id != cardId) continue;
                    found = true;
                    if (TryPlayInstance(instance)) return true;
                    if (string.IsNullOrEmpty(firstFailure)) firstFailure = LastFailure;
                }
            }

            return Fail(firstFailure ?? (found
                ? "出牌失败：没有可用的同 id 手牌（可能状态无效）。"
                : $"出牌失败：手牌中找不到 '{cardId}'。"));
        }

        /// <summary>
        /// 打出**指定的那一张**实物牌（跨系统入口，已进 <see cref="IHandCardSystem"/>）。
        /// UI 拖拽和事件回应都走这里：重复图纸 id 不会打错牌。
        /// 配套的 <see cref="TryPlay(string)"/> 是按图纸 id 找第一张可用的，跨系统新代码不要用。
        /// </summary>
        public bool TryPlayInstance(CardInstance instance)
        {
            ClearFailure();
            var zones = GetZones();
            if (zones == null) return Fail("出牌失败：GameState 尚未初始化。");
            if (instance == null) return Fail("出牌失败：牌实例为空。");
            if (!IsHandLike(zones, instance)) return Fail("出牌失败：这张牌不在手牌或临时区。");
            return TryPlayAvailable(instance);
        }

        /// <summary>
        /// 这张实物现在是否还在玩家手上：`Hand` / `Temporary` / `Pickable`。
        /// 跨系统（事件回应、UI）在替玩家动牌前先问一句，避免拿已经打出去/收回去的牌做判断。
        /// ★ 比 <see cref="IsHandLike"/> 多算一个 `Pickable`：回应牌拖进槽位时已经离开手牌，
        ///   但玩家还没按确认，它依旧“在玩家手上”。
        /// </summary>
        public bool IsInHand(CardInstance instance)
        {
            if (instance == null) return false;
            var zones = GetZones();
            if (zones == null) return false;

            return IsHandLike(zones, instance) || instance.Zone == CardZone.Pickable;
        }

        /// <summary>
        /// 在普通手牌（GameState.Cards.Hand）内调整顺序（HUD 拖拽排序用）。
        /// insertIndex 取 [0, Count]：0 = 最前，Count = 最后。
        /// ★ 只动 Hand，不动 Temporary（临时行动牌固定排在后面）；没动也算成功。
        /// </summary>
        public bool MoveInHand(CardInstance card, int insertIndex)
        {
            ClearFailure();

            var zones = GetZones();
            if (zones == null || zones.Hand == null) return Fail("排序失败：GameState 尚未初始化。");
            if (card == null) return Fail("排序失败：牌实例为空。");

            int from = zones.Hand.IndexOf(card);
            if (from < 0) return Fail("排序失败：这张牌不在普通手牌里（临时牌不参与排序）。");

            if (HandOrder.Move(zones.Hand, from, insertIndex)) NotifyChanged(CardZone.Hand);
            return true;
        }

        /// <summary>
        /// ★ 把一张已存在的实物挪到另一个分区。全工程**唯一**改 <see cref="CardInstance.Zone"/> 的入口。
        /// · 旧分区移除 → 改 Zone → （目标是玩家侧分区才）加入新列表 → 发通知
        /// · 目标是 `Pickable` / `Table` 时**只改字段**：牌桌上的牌由事件系统的桶持有
        /// </summary>
        public bool MoveToZone(CardInstance instance, CardZone zone)
        {
            ClearFailure();

            var state = GetState();
            var zones = state != null ? EnsureZones(state) : null;
            if (zones == null) return Fail("挪牌失败：GameState 尚未初始化。");
            if (instance == null) return Fail("挪牌失败：牌实例为空。");

            bool isTableZone = zone == CardZone.Pickable || zone == CardZone.Table;
            var target = GetList(zones, zone);

            if (target == null && !isTableZone)
                return Fail($"挪牌失败：不支持的分区 {zone}。");

            if (instance.Zone == zone) return true;

            if (target != null && !CanAdd(instance.Data, zone, out string reason))
                return Fail("挪牌失败：" + reason);

            // 从旧分区摘出。牌桌上的牌不在任何列表里，所以找不到也算正常。
            CardZone from = instance.Zone;
            var source = GetList(zones, from);
            if (source != null && !source.Remove(instance))
                return Fail("挪牌失败：牌不在它声明的分区里。");

            instance.Zone = zone;
            if (target != null) target.Add(instance);

            NotifyChanged(from, zone);
            return true;
        }

        /// <summary>
        /// 按图纸 id 丢弃一张牌。
        /// 当前实现仍移入 DiscardPile（旧逻辑）；按当前设计，弃牌应直接删除 CardInstance，
        /// DiscardPile 仅保留字段兼容，不再接收新弃牌。
        /// </summary>
        public void Discard(string cardId)
        {
            ClearFailure();
            if (string.IsNullOrEmpty(cardId))
            {
                Fail("丢弃失败：cardId 为空。");
                return;
            }

            var zones = GetZones();
            if (zones == null)
            {
                Fail("丢弃失败：GameState 尚未初始化。");
                return;
            }

            var instance = FindInZone(cardId, CardZone.Hand)
                           ?? FindInZone(cardId, CardZone.Temporary)
                           ?? FindInZone(cardId, CardZone.DrawPile);
            if (instance == null)
            {
                Fail($"丢弃失败：找不到 '{cardId}'。");
                return;
            }
            DiscardInstance(instance);
        }

        /// <summary>
        /// 丢弃指定实物。
        /// 当前实现仍移入 DiscardPile（旧逻辑）；按当前设计，弃牌 = 从原分区移除并删除实例，
        /// 不进入 DiscardPile。DiscardPile 暂时保留只为兼容旧数据。
        /// </summary>
        public bool DiscardInstance(CardInstance instance)
        {
            ClearFailure();
            var zones = GetZones();
            if (zones == null) return Fail("丢弃失败：GameState 尚未初始化。");
            if (instance == null) return Fail("丢弃失败：牌实例为空。");
            if (!CanInteract(instance, out var interactionFailure)) return Fail(interactionFailure);

            if (!TryGetDiscardSource(zones, instance, out var sourceZone))
                return Fail("丢弃失败：只能丢弃手牌、临时牌或抽牌堆中的实例。");

            var source = GetList(zones, sourceZone);
            if (source == null || !source.Remove(instance))
                return Fail("丢弃失败：牌实例不在其声明分区中。");

            instance.Zone = CardZone.DiscardPile;
            zones.DiscardPile.Add(instance);
            NotifyChanged(sourceZone, CardZone.DiscardPile);
            return true;
        }

        public bool MoveToBackpack(string cardId, string characterId)
        {
            ClearFailure();
            if (string.IsNullOrEmpty(cardId)) return Fail("装备失败：cardId 为空。");
            return MoveToBackpack(FindInHand(cardId), characterId);
        }

        /// <summary>UI 拖拽时使用实例重载。</summary>
        public bool MoveToBackpack(CardInstance instance, string characterId)
        {
            ClearFailure();
            var state = GetState();
            var zones = state != null ? EnsureZones(state) : null;
            if (zones == null) return Fail("装备失败：GameState 尚未初始化。");
            if (instance == null) return Fail("装备失败：牌实例为空。");
            if (!CanInteract(instance, out var interactionFailure)) return Fail(interactionFailure);
            if (zones.Hand == null || !zones.Hand.Contains(instance))
                return Fail("装备失败：只有普通手牌可以装备，临时牌不能直接装备。");
            if (instance.Data == null || instance.Data.Kind != CardKind.Equipment)
                return Fail("装备失败：只有 Equipment 牌可以装备。");

            if (string.IsNullOrEmpty(characterId)) characterId = state.ControlledCharacterId;
            var character = state.Characters != null ? state.Characters.Get(characterId) : null;
            if (character == null) return Fail("装备失败：找不到目标角色。");

            // 容量按目标 owner 在公共 Backpack 中已有的牌数计算；0 表示没有容量。
            int ownerCount = CountBackpackForOwner(zones.Backpack, character.Id);
            if (character.BackpackCapacity <= 0 || ownerCount >= character.BackpackCapacity)
                return Fail($"装备失败：角色 {character.DisplayName} 的背包容量不足。");

            if (!zones.Hand.Remove(instance)) return Fail("装备失败：手牌实例已被移除。");
            instance.Zone = CardZone.Backpack;
            instance.OwnerCharacterId = character.Id;
            zones.Backpack.Add(instance);
            if (character.Equipped == null) character.Equipped = new List<CardInstance>();
            if (!character.Equipped.Contains(instance)) character.Equipped.Add(instance);

            NotifyChanged(CardZone.Hand, CardZone.Backpack);
            GameEvents.RaiseCharacterChanged(character);
            return true;
        }

        public void AddTemporary(IReadOnlyList<CardData> datas)
        {
            ClearFailure();
            if (datas == null || datas.Count == 0) return;
            var zones = GetZones();
            if (zones == null) { Fail("添加临时牌失败：GameState 尚未初始化。"); return; }

            bool changed = false;
            for (int i = 0; i < datas.Count; i++)
            {
                var data = datas[i];
                if (data == null || !data.IsValid || data.Kind != CardKind.Action) continue;
                zones.Temporary.Add(CardInstance.From(data, CardZone.Temporary, null));
                changed = true;
            }
            if (changed) NotifyChanged(CardZone.Temporary);
        }

        /// <summary>
        /// 事件结束时收回全部临时行动牌。
        /// 当前实现仍移入 DiscardPile（旧逻辑）；按当前设计应直接删除，不再进入弃牌堆。
        /// </summary>
        public void RecycleTemporary()
        {
            ClearFailure();
            var zones = GetZones();
            if (zones == null || zones.Temporary == null || zones.Temporary.Count == 0) return;

            for (int i = 0; i < zones.Temporary.Count; i++)
            {
                var instance = zones.Temporary[i];
                if (instance == null) continue;
                instance.Zone = CardZone.DiscardPile;
                zones.DiscardPile.Add(instance);
            }
            zones.Temporary.Clear();
            NotifyChanged(CardZone.Temporary, CardZone.DiscardPile);
        }

        /// <summary>按手牌顺序返回第一张同 id 实例；Temporary 紧随普通 Hand。</summary>
        public CardInstance FindInHand(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            var zones = GetZones();
            if (zones == null) return null;
            foreach (var list in EnumerateHandLists(zones))
            {
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var instance = list[i];
                    if (instance != null && instance.Id == cardId) return instance;
                }
            }
            return null;
        }

        private bool TryPlayAvailable(CardInstance instance)
        {
            if (!CanInteract(instance, out var interactionFailure)) return Fail(interactionFailure);
            if (instance.Data == null || instance.Data.Kind == CardKind.Event)
                return Fail("出牌失败：Event 牌由事件系统处理。");

            var state = GetState();
            if (_playResolver != null && !_playResolver.TryResolvePlay(instance, state, out var resolverFailure))
                return Fail(string.IsNullOrEmpty(resolverFailure) ? "出牌失败：解析器拒绝了这张牌。" : resolverFailure);

            return true;
        }

        private bool CanInteract(CardInstance instance, out string failure)
        {
            failure = null;
            if (instance == null) { failure = "操作失败：牌实例为空。"; return false; }
            if (instance.IsFaceDown) { failure = "操作失败：反扣的牌不能交互。"; return false; }
            if (instance.StackCount <= 0) { failure = "操作失败：牌的堆叠数量为 0。"; return false; }

            var director = Services.Director;
            if (director != null && director.IsTransitioning)
            {
                failure = "操作失败：场景转场进行中。";
                return false;
            }
            return true;
        }

        private bool CanAdd(CardData data, CardZone zone, out string reason)
        {
            reason = null;
            if (data == null || !data.IsValid) { reason = "Add 失败：CardData 为空或 Id 未填写。"; return false; }
            if (data.Kind == CardKind.Event && (zone == CardZone.Hand || zone == CardZone.Temporary))
            {
                reason = "Event 牌不进入手牌或临时行动区。";
                return false;
            }
            if (zone == CardZone.Temporary && data.Kind != CardKind.Action)
            {
                reason = "临时区只接受 Action 牌。";
                return false;
            }
            if (GetList(GetZones(), zone) == null) { reason = $"不支持的卡牌分区：{zone}。"; return false; }
            return true;
        }

        private CardInstance FindInZone(string cardId, CardZone zone)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            var list = GetList(GetZones(), zone);
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Id == cardId) return list[i];
            return null;
        }

        /// <summary>实例级判断：这张实物是不是待在"手牌或临时行动区"这两个地方。按引用比对，不看图纸 id。</summary>
        private static bool IsHandLike(CardZones zones, CardInstance instance)
        {
            return zones != null && instance != null &&
                   ((zones.Hand != null && zones.Hand.Contains(instance)) ||
                    (zones.Temporary != null && zones.Temporary.Contains(instance)));
        }

        private static bool TryGetDiscardSource(CardZones zones, CardInstance instance, out CardZone sourceZone)
        {
            if (zones.Hand != null && zones.Hand.Contains(instance)) { sourceZone = CardZone.Hand; return true; }
            if (zones.Temporary != null && zones.Temporary.Contains(instance)) { sourceZone = CardZone.Temporary; return true; }
            if (zones.DrawPile != null && zones.DrawPile.Contains(instance)) { sourceZone = CardZone.DrawPile; return true; }
            sourceZone = CardZone.DiscardPile;
            return false;
        }

        private static int CountBackpackForOwner(List<CardInstance> backpack, string ownerId)
        {
            if (backpack == null || string.IsNullOrEmpty(ownerId)) return 0;
            int count = 0;
            for (int i = 0; i < backpack.Count; i++)
                if (backpack[i] != null && backpack[i].OwnerCharacterId == ownerId) count++;
            return count;
        }

        private GameState GetState()
        {
            if (_manager != null && _manager.State != null) return _manager.State;
            return GameManager.Instance != null ? GameManager.Instance.State : null;
        }

        private CardZones GetZones()
        {
            var state = GetState();
            return state != null ? EnsureZones(state) : null;
        }

        private static CardZones EnsureZones(GameState state)
        {
            if (state == null) return null;
            if (state.Cards == null) state.Cards = new CardZones();
            if (state.Cards.Hand == null) state.Cards.Hand = new List<CardInstance>();
            if (state.Cards.DrawPile == null) state.Cards.DrawPile = new List<CardInstance>();
            if (state.Cards.DiscardPile == null) state.Cards.DiscardPile = new List<CardInstance>();
            if (state.Cards.Backpack == null) state.Cards.Backpack = new List<CardInstance>();
            if (state.Cards.Temporary == null) state.Cards.Temporary = new List<CardInstance>();
            return state.Cards;
        }

        private static List<CardInstance> GetList(CardZones zones, CardZone zone)
        {
            if (zones == null) return null;
            switch (zone)
            {
                case CardZone.Hand: return zones.Hand;
                case CardZone.DrawPile: return zones.DrawPile;
                case CardZone.DiscardPile: return zones.DiscardPile;
                case CardZone.Backpack: return zones.Backpack;
                case CardZone.Temporary: return zones.Temporary;
                default: return null;
            }
        }

        private static IEnumerable<List<CardInstance>> EnumerateHandLists(CardZones zones)
        {
            yield return zones != null ? zones.Hand : null;
            yield return zones != null ? zones.Temporary : null;
        }

        private static void AppendNonNull(List<CardInstance> destination, List<CardInstance> source)
        {
            if (source == null) return;
            for (int i = 0; i < source.Count; i++)
                if (source[i] != null) destination.Add(source[i]);
        }

        private void NotifyChanged(params CardZone[] zones)
        {
            if (zones != null)
            {
                var seen = new HashSet<CardZone>();
                for (int i = 0; i < zones.Length; i++)
                    if (seen.Add(zones[i])) GameEvents.RaiseCardsChanged(zones[i]);
            }
            OnHandChanged?.Invoke();
        }

        private void ClearFailure() => LastFailure = string.Empty;

        private bool Fail(string reason)
        {
            LastFailure = reason ?? "操作失败。";
            return false;
        }

        private T Fail<T>(string reason) where T : class
        {
            LastFailure = reason ?? "操作失败。";
            return null;
        }
    }
}
