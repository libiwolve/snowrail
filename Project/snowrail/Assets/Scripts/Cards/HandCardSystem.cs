// =============================================================================
// HandCardSystem.cs - T5 手牌数据系统
//
// CharacterState.Cards 是唯一数据源。本类只负责 CardInstance 的分区移动和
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
    public sealed partial class HandCardSystem : MonoBehaviour, IHandCardSystem
    {
        public static HandCardSystem Instance { get; private set; }

        private readonly HashSet<CardInstance> reservedReturns = new HashSet<CardInstance>();
        public int Capacity(string owner) => GetState()?.Characters.Get(owner)?.HandCapacity ?? 8;
        public bool CanReceive(string owner, int count, out string reason)
        {
            var hand = GetHandList(owner);
            int reserved = 0;
            foreach(var card in reservedReturns) if(card.OwnerCharacterId == owner && card.Zone == CardZone.Pickable) reserved++;
            bool ok = hand != null && hand.Count + reserved + count <= Capacity(owner);
            reason = ok ? null : "手牌已满，先把物品放进包里、装备，或留在住所。";
            return ok;
        }
        private GameManager _manager;
        private ICardPlayResolver _playResolver;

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
        public event Action<List<CardInstance>> CardsChanged;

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
            EnsureZones(manager.State != null ? manager.State.ControlledCharacter : null);
            Services.Register<IHandCardSystem>(this);
        }

        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            // 手牌状态保存在 GameManager.State，跨场景保留；表现层自行刷新。
        }

        public List<CardInstance> GetHandList(string characterId)
        {
            var zones = GetZones(characterId);
            return zones != null ? zones.Hand : null;
        }

        public IReadOnlyList<CardInstance> GetHandWithTemporary(string characterId)
        {
            var zones = GetZones(characterId);
            if (zones == null) return Array.Empty<CardInstance>();

            var result = new List<CardInstance>();
            AppendNonNull(result, zones.Hand);
            AppendNonNull(result, zones.Temporary);
            return result;
        }

        public List<CardInstance> GetBackpackList(string characterId)
        {
            var zones = GetZones(characterId);
            return zones != null ? zones.Backpack : null;
        }

        public List<CardInstance> GetTemporaryList(string characterId)
        {
            var zones = GetZones(characterId);
            return zones != null ? zones.Temporary : null;
        }

        public CardInstance Create(CardData data, List<CardInstance> to, CardZone zone)
        {
            ClearFailure();
            if (to == null) return Fail<CardInstance>("创建失败：目标列表为空。");

            CharacterState character = FindCharacterForList(to);
            if (character == null) return Fail<CardInstance>("创建失败：目标列表不属于任何角色。");

            CharacterCards zones = EnsureZones(character);
            if (GetList(zones, zone) != to)
                return Fail<CardInstance>($"创建失败：目标列表与分区 {zone} 不一致。");

            if (!CanAdd(data, zone, zones, out string reason))
                return Fail<CardInstance>(reason);

            CardInstance instance = CardInstance.From(data, zone, character.Id);
            to.Add(instance);
            NotifyListChanged(to);
            NotifyChanged(zone);
            if (zone == CardZone.Hand || zone == CardZone.Temporary)
                CardSfx.PlayCollect(data);
            return instance;
        }

        public bool Move(CardInstance card, List<CardInstance> from,
                         List<CardInstance> to, CardZone toZone)
        {
            ClearFailure();
            if (card == null) return Fail("移动失败：牌实例为空。");
            if (to == null) return Fail("移动失败：目标列表为空。");
            if (from != null && ReferenceEquals(from, to)) return true;

            bool facilityTarget = toZone == CardZone.Storage ||
                                  toZone == CardZone.Workbench ||
                                  toZone == CardZone.Stove;
            CharacterState character = null;
            if (!facilityTarget)
            {
                character = FindCharacterForList(to);
                if (character == null) return Fail("移动失败：目标列表不属于任何角色。");

                CharacterCards targetZones = EnsureZones(character);
                if (GetList(targetZones, toZone) != to)
                    return Fail($"移动失败：目标列表与分区 {toZone} 不一致。");
            }

            if (to.Contains(card)) return Fail("移动失败：目标列表已有这张牌。");
            if (toZone == CardZone.Hand && !CanReceive(character.Id, reservedReturns.Contains(card) ? 0 : 1, out string capacityReason))
                return Fail(capacityReason);
            CharacterState sourceCharacter = from != null ? FindCharacterForList(from) : null;
            CardZone fromZone = card.Zone;
            if (from != null && !from.Remove(card))
                return Fail("移动失败：牌不在源列表中。");

            if (to.Contains(card)) return Fail("移动失败：目标列表已有这张牌。");

            reservedReturns.Remove(card);
            card.Zone = toZone;
            card.OwnerCharacterId = facilityTarget ? null : character.Id;
            to.Add(card);

            if (sourceCharacter != null && sourceCharacter.Equipped != null &&
                sourceCharacter.Cards != null && from == sourceCharacter.Cards.Backpack)
                sourceCharacter.Equipped.Remove(card);

            if (!facilityTarget && character != null && character.Equipped != null)
            {
                CharacterCards zones = EnsureZones(character);
                if (to == zones.Backpack)
                {
                    if (!character.Equipped.Contains(card)) character.Equipped.Add(card);
                }
                else if (from == zones.Backpack)
                {
                    character.Equipped.Remove(card);
                }
            }

            if (from != null) NotifyListChanged(from);
            NotifyListChanged(to);
            NotifyChanged(fromZone, toZone);
            if (toZone == CardZone.Hand || toZone == CardZone.Temporary)
                CardSfx.PlayCollect(card.Data);
            return true;
        }

        public bool MoveToTable(CardInstance card, CardZone zone)
        {
            ClearFailure();
            if (card == null) return Fail("移到牌桌失败：牌实例为空。");
            if (zone != CardZone.Pickable && zone != CardZone.Table)
                return Fail("移到牌桌失败：目标必须是 Pickable 或 Table。");

            string characterId = ResolveCharacterId(card.OwnerCharacterId);
            CardZones zones = GetZones(characterId);
            CardZone fromZone = card.Zone;
            if (zones != null)
            {
                List<CardInstance> source = GetList(zones, fromZone);
                if (source != null) source.Remove(card);
            }

            if (zone == CardZone.Pickable && fromZone == CardZone.Hand) reservedReturns.Add(card);
            if (zone == CardZone.Table) reservedReturns.Remove(card);
            card.Zone = zone;
            NotifyChanged(fromZone, zone);
            return true;
        }

        public bool Equip(CardInstance card, string characterId)
        {
            return MoveToBackpack(card, characterId);
        }

        public bool Discard(CardInstance card, List<CardInstance> from)
        {
            ClearFailure();
            if (card == null) return Fail("丢弃失败：牌实例为空。");
            if (from == null) return Fail("丢弃失败：源列表为空。");
            if (card.Contents != null && card.Contents.Cards.Count > 0)
                return Fail("请先取出包内物品，再丢弃空包。");

            CharacterState character = FindCharacterForList(from);
            if (character != null && character.Cards != null &&
                (from == character.Cards.Backpack || from == character.Cards.DiscardPile))
                return Fail("丢弃失败：背包/弃牌堆中的牌不能直接丢弃。");

            if (!from.Remove(card))
                return Fail("丢弃失败：牌不在指定列表中。");

            CardZone oldZone = card.Zone;
            card.Zone = CardZone.DiscardPile;
            card.OwnerCharacterId = null;
            NotifyListChanged(from);
            NotifyChanged(oldZone);
            return true;
        }

        /// <summary>
        /// 按**图纸 id** 打出第一张可用的牌（Hand 在前、Temporary 在后）。
        /// ⚠️ 同一图纸有多张时打哪一张不由调用方决定 —— 想知道"玩家拖的是哪一张"请用
        /// <see cref="TryPlayInstance(string, CardInstance)"/>。跨系统（事件回应、UI 拖拽）一律用实例重载。
        /// </summary>
        public bool TryPlay(string characterId, string cardId)
        {
            ClearFailure();
            if (string.IsNullOrEmpty(cardId)) return Fail("出牌失败：cardId 为空。");

            var zones = GetZones(characterId);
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
                    if (TryPlayInstance(characterId, instance)) return true;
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
        /// 配套的 <see cref="TryPlay(string, string)"/> 是按图纸 id 找第一张可用的，跨系统新代码不要用。
        /// </summary>
        public bool TryPlayInstance(string characterId, CardInstance instance)
        {
            ClearFailure();
            var zones = GetZones(characterId);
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
        public bool IsInHand(string characterId, CardInstance instance)
        {
            if (instance == null) return false;
            var zones = GetZones(characterId);
            if (zones == null) return false;

            return IsHandLike(zones, instance) || instance.Zone == CardZone.Pickable;
        }

        // Recipes describe the ingredients; this system alone changes inventory instances.
        public CardRecipeTable.Recipe FindHandUse(string characterId, CardInstance tool, CardInstance target)
        {
            var cards = GetHandList(characterId);
            if (cards == null || tool == target || tool == null || target == null || !tool.Data || !target.Data ||
                !cards.Contains(tool) || !cards.Contains(target) || tool.Zone != CardZone.Hand || target.Zone != CardZone.Hand ||
                tool.OwnerCharacterId != characterId || target.OwnerCharacterId != characterId ||
                !CanInteract(tool, out _) || !CanInteract(target, out _) || tool.StackCount != 1 || target.StackCount != 1) return null;
            return HandCraftingSettings.Current?.Find(tool.Data, target.Data);
        }

        public bool TryUseOnHand(string characterId, CardInstance tool, CardInstance target)
        {
            var recipe = FindHandUse(characterId, tool, target);
            if (recipe == null) return false;
            ClearFailure();
            var first = tool.Data == recipe.First ? tool : target;
            var second = first == tool ? target : tool;
            var result = recipe.ConsumeSecond ? second : first;
            var hand = GetHandList(characterId);
            var sound = tool.Data;
            // Reuse one consumed instance as the output, keeping its position in the hand.
            if (recipe.ConsumeFirst && recipe.ConsumeSecond)
            {
                hand.Remove(first);
                first.Zone = CardZone.DiscardPile;
                first.OwnerCharacterId = null;
            }
            result.Data = recipe.Result;
            NotifyListChanged(hand);
            NotifyChanged(CardZone.Hand);
            CardSfx.PlayDrop(sound);
            CardSfx.PlayCollect(result.Data);
            return true;
        }

        public bool TryConsumeFromHand(string owner, string cardId, int count)
        {
            var hand = GetHandList(owner);
            if (hand == null || count <= 0) return false;
            var candidates = new List<CardInstance>();
            int available = 0;
            foreach (var card in hand)
                if (card != null && card.Id == cardId && card.Zone == CardZone.Hand && CanInteract(card, out _))
                { candidates.Add(card); available += card.StackCount; }
            if (available < count) return false;
            foreach (var card in candidates)
            {
                int used = Math.Min(count, card.StackCount);
                card.StackCount -= used; count -= used;
                if (card.StackCount == 0) { hand.Remove(card); card.Zone = CardZone.DiscardPile; card.OwnerCharacterId = null; }
                if (count == 0) break;
            }
            NotifyListChanged(hand); NotifyChanged(CardZone.Hand);
            return true;
        }

        public bool MoveInHand(string characterId, CardInstance card, int insertIndex)
        {
            ClearFailure();

            var zones = GetZones(characterId);
            if (zones == null || zones.Hand == null) return Fail("排序失败：GameState 尚未初始化。");
            if (card == null) return Fail("排序失败：牌实例为空。");

            int from = zones.Hand.IndexOf(card);
            if (from < 0) return Fail("排序失败：这张牌不在普通手牌里（临时牌不参与排序）。");

            if (HandOrder.Move(zones.Hand, from, insertIndex))
            {
                NotifyListChanged(zones.Hand);
                NotifyChanged(CardZone.Hand);
            }
            return true;
        }

        /// <summary>装备实现：从角色手牌移入背包，并同步 Equipped。</summary>
        private bool MoveToBackpack(CardInstance instance, string characterId)
        {
            ClearFailure();
            var state = GetState();
            if (state == null) return Fail("装备失败：GameState 尚未初始化。");
            if (instance == null) return Fail("装备失败：牌实例为空。");

            if (string.IsNullOrEmpty(characterId)) characterId = state.ControlledCharacterId;
            var character = state.Characters != null ? state.Characters.Get(characterId) : null;
            if (character == null) return Fail("装备失败：找不到目标角色。");

            var zones = EnsureZones(character);
            if (zones == null) return Fail("装备失败：角色卡牌分区不可用。");
            if (!CanInteract(instance, out var interactionFailure)) return Fail(interactionFailure);
            if (zones.Hand == null || !zones.Hand.Contains(instance))
                return Fail("装备失败：只有普通手牌可以装备，临时牌不能直接装备。");
            if (instance.Data == null || instance.Data.Kind != CardKind.Equipment)
                return Fail("装备失败：只有 Equipment 牌可以装备。");

            // 容量按目标角色自己的 Backpack 计算；0 表示没有容量。
            int ownerCount = CountBackpackForOwner(zones.Backpack, character.Id);
            if (character.BackpackCapacity <= 0 || ownerCount >= character.BackpackCapacity)
                return Fail($"装备失败：角色 {character.DisplayName} 的背包容量不足。");

            if (!zones.Hand.Remove(instance)) return Fail("装备失败：手牌实例已被移除。");
            instance.Zone = CardZone.Backpack;
            instance.OwnerCharacterId = character.Id;
            zones.Backpack.Add(instance);
            if (character.Equipped == null) character.Equipped = new List<CardInstance>();
            if (!character.Equipped.Contains(instance)) character.Equipped.Add(instance);

            NotifyListChanged(zones.Backpack);
            NotifyChanged(CardZone.Hand, CardZone.Backpack);
            GameEvents.RaiseCharacterChanged(character);
            return true;
        }

        public void AddTemporary(string characterId, IReadOnlyList<CardData> datas)
        {
            ClearFailure();
            if (datas == null || datas.Count == 0) return;
            string ownerId = ResolveCharacterId(characterId);
            var zones = GetZones(ownerId);
            if (zones == null) { Fail("添加临时牌失败：GameState 尚未初始化。"); return; }

            bool changed = false;
            for (int i = 0; i < datas.Count; i++)
            {
                var data = datas[i];
                if (data == null || !data.IsValid || data.Kind != CardKind.Action) continue;
                zones.Temporary.Add(CardInstance.From(data, CardZone.Temporary, ownerId));
                CardSfx.PlayCollect(data);
                changed = true;
            }
            if (changed)
            {
                NotifyListChanged(zones.Temporary);
                NotifyChanged(CardZone.Temporary);
            }
        }

        /// <summary>
        /// 事件结束时收回全部临时行动牌。
        /// 当前设计：直接删除，不进入 DiscardPile。
        /// </summary>
        public void RecycleTemporary(string characterId)
        {
            ClearFailure();
            var zones = GetZones(characterId);
            if (zones == null || zones.Temporary == null || zones.Temporary.Count == 0) return;

            for (int i = 0; i < zones.Temporary.Count; i++)
            {
                var instance = zones.Temporary[i];
                if (instance == null) continue;
                instance.Zone = CardZone.DiscardPile;
                instance.OwnerCharacterId = null;
            }
            zones.Temporary.Clear();
            NotifyListChanged(zones.Temporary);
            NotifyChanged(CardZone.Temporary);
        }

        /// <summary>按手牌顺序返回第一张同 id 实例；Temporary 紧随普通 Hand。</summary>
        public CardInstance FindInHand(string characterId, string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            var zones = GetZones(characterId);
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

            var data = instance.Data;
            string owner = instance.OwnerCharacterId;
            if (data.HydrationOnUse > 0 || data.SatietyOnUse > 0)
            {
                if (state == null || !state.Characters.All.TryGetValue(owner ?? "", out var character))
                    return Fail("使用失败：角色不存在。");
                var hand = GetHandList(owner);
                if (instance.Zone != CardZone.Hand || hand == null || !hand.Contains(instance))
                    return Fail("使用失败：请使用手中的食物或水。");
                if ((data.HydrationOnUse <= 0 || character.Hydration >= GameState.MaxStatValue) &&
                    (data.SatietyOnUse <= 0 || character.Satiety >= GameState.MaxStatValue))
                    return Fail("现在不需要补充，先留着。");
                if (instance.StackCount > 1) { instance.StackCount--; NotifyListChanged(hand); NotifyChanged(CardZone.Hand); }
                else if (!Discard(instance, hand)) return false;
                character.Hydration += data.HydrationOnUse;
                character.Satiety += data.SatietyOnUse;
                GameEvents.RaiseCharacterChanged(character);
                GameEvents.RaiseCardUsed(owner, data);
            }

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

        private bool CanAdd(CardData data, CardZone zone, CardZones zones, out string reason)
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
            if (zone == CardZone.Hand)
            {
                var owner = FindCharacterForList(zones.Hand);
                if (owner == null || !CanReceive(owner.Id, 1, out reason)) return false;
            }
            if (GetList(zones, zone) == null) { reason = $"不支持的卡牌分区：{zone}。"; return false; }
            return true;
        }

        /// <summary>实例级判断：这张实物是不是待在"手牌或临时行动区"这两个地方。按引用比对，不看图纸 id。</summary>
        private static bool IsHandLike(CardZones zones, CardInstance instance)
        {
            return zones != null && instance != null &&
                   ((zones.Hand != null && zones.Hand.Contains(instance)) ||
                    (zones.Temporary != null && zones.Temporary.Contains(instance)));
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

        private CardZones GetZones(string characterId)
        {
            var state = GetState();
            if (state == null) return null;

            string resolved = ResolveCharacterId(characterId);
            var character = state.Characters != null ? state.Characters.Get(resolved) : null;
            if (character != null) return EnsureZones(character);

            // 没有角色就没有可归属的卡牌分区；正常 GameState 一定有默认角色。
            return null;
        }

        private string ResolveCharacterId(string requested)
        {
            var state = GetState();
            if (state == null) return null;
            if (state.Characters != null && !string.IsNullOrEmpty(requested) &&
                state.Characters.Get(requested) != null)
                return requested;
            return state.ControlledCharacterId;
        }

        private CharacterState FindCharacterForList(List<CardInstance> list)
        {
            if (list == null) return null;
            var state = GetState();
            if (state == null || state.Characters == null || state.Characters.All == null) return null;

            foreach (var pair in state.Characters.All)
            {
                CharacterState character = pair.Value;
                if (character == null || character.Cards == null) continue;
                CharacterCards cards = character.Cards;
                if (ReferenceEquals(cards.Hand, list) ||
                    ReferenceEquals(cards.DrawPile, list) ||
                    ReferenceEquals(cards.DiscardPile, list) ||
                    ReferenceEquals(cards.Backpack, list) ||
                    ReferenceEquals(cards.Temporary, list))
                    return character;
            }
            return null;
        }

        private void NotifyListChanged(List<CardInstance> list)
        {
            CardsChanged?.Invoke(list);
        }

        private static CharacterCards EnsureZones(CharacterState character)
        {
            if (character == null) return null;
            if (character.Cards == null) character.Cards = new CharacterCards();
            var zones = character.Cards;
            if (zones.Hand == null) zones.Hand = new List<CardInstance>();
            if (zones.DrawPile == null) zones.DrawPile = new List<CardInstance>();
            if (zones.DiscardPile == null) zones.DiscardPile = new List<CardInstance>();
            if (zones.Backpack == null) zones.Backpack = new List<CardInstance>();
            if (zones.Temporary == null) zones.Temporary = new List<CardInstance>();
            return zones;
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
