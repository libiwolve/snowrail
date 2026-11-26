using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Facilities
{
    /// <summary>运行时设施服务：提供全局设施状态和后续存取/合成/燃料操作。</summary>
    [DefaultExecutionOrder(-8000)]
    [DisallowMultipleComponent]
    public sealed class FacilitySystem : MonoBehaviour, IFacilitySystem
    {
        public static FacilitySystem Instance { get; private set; }

        private GameManager _manager;
        private StoveFuelProfile _stoveProfile;
        private bool _timeSubscribed;

        public string SystemName => "Facilities";
        public event System.Action<FacilityState> Changed;

        public WarehouseState Warehouse => GetFacilities() != null ? GetFacilities().Warehouse : null;
        public WorkbenchState Workbench => GetFacilities() != null ? GetFacilities().Workbench : null;
        public StoveState Stove => GetFacilities() != null ? GetFacilities().Stove : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("[FacilitySystem]");
            go.AddComponent<FacilitySystem>();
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
            if (_timeSubscribed) GameEvents.TimeAdvanced -= OnTimeAdvanced;
            if (_manager != null) _manager.UnregisterSystem(this);
            if (_manager != null && ReferenceEquals(Services.Facilities, this))
                Services.Unregister<IFacilitySystem>();
            if (Instance == this) Instance = null;
        }

        public void OnRegister(GameManager manager)
        {
            if (manager == null) return;
            _manager = manager;
            EnsureStates(manager.State);
            LoadStoveProfile();
            if (!_timeSubscribed)
            {
                GameEvents.TimeAdvanced += OnTimeAdvanced;
                _timeSubscribed = true;
            }
            Services.Register<IFacilitySystem>(this);
        }

        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            // 设施状态保存在 GameState，跨场景保留。
        }

        public FacilityState Find(string facilityId)
        {
            if (string.IsNullOrEmpty(facilityId)) return null;
            FacilityStateSet states = GetFacilities();
            if (states == null) return null;

            if (states.Warehouse != null && states.Warehouse.FacilityId == facilityId) return states.Warehouse;
            if (states.Workbench != null && states.Workbench.FacilityId == facilityId) return states.Workbench;
            if (states.Stove != null && states.Stove.FacilityId == facilityId) return states.Stove;
            return null;
        }

        /// <summary>给后续仓库/工作台/火炉操作用；状态变化后通知 UI。</summary>
        public void NotifyChanged(FacilityState state)
        {
            Changed?.Invoke(state);
        }

        public bool TryStore(string characterId, CardInstance card, out string reason)
        {
            reason = null;
            WarehouseState warehouse = Warehouse;
            if (warehouse == null)
            {
                reason = "仓库数据不可用。";
                return false;
            }
            if (card == null || card.Data == null)
            {
                reason = "要存入的牌为空。";
                return false;
            }
            if (card.Contents != null) { reason="请先打开值勤包，把里面的物品放入仓库。"; return false; }
            if (!IsAllowed(warehouse, card.Kind))
            {
                reason = $"仓库不接受 {card.Kind} 类型的牌。";
                return false;
            }
            if (warehouse.Capacity > 0 && warehouse.Cards.Count >= warehouse.Capacity)
            {
                reason = "仓库已满。";
                return false;
            }

            var hand = Services.Hand;
            if (hand == null)
            {
                reason = "手牌系统不可用。";
                return false;
            }

            characterId = ResolveCharacterId(characterId);
            List<CardInstance> handList = hand.GetHandList(characterId);
            List<CardInstance> backpack = hand.GetBackpackList(characterId);
            List<CardInstance> source = null;
            if (handList != null && handList.Contains(card)) source = handList;
            else if (backpack != null && backpack.Contains(card)) source = backpack;

            if (source == null)
            {
                reason = "这张牌不在当前角色的手牌或背包里。";
                return false;
            }
            if (warehouse.Cards.Contains(card))
            {
                reason = "这张牌已经在仓库里。";
                return false;
            }

            if (!hand.Move(card, source, warehouse.Cards, CardZone.Storage))
            {
                reason = string.IsNullOrEmpty(hand.LastFailure) ? "存入仓库失败。" : hand.LastFailure;
                return false;
            }

            NotifyChanged(warehouse);
            return true;
        }

        public bool TryTake(string characterId, CardInstance card, out string reason)
        {
            reason = null;
            WarehouseState warehouse = Warehouse;
            if (warehouse == null || warehouse.Cards == null)
            {
                reason = "仓库数据不可用。";
                return false;
            }
            if (card == null || !warehouse.Cards.Contains(card))
            {
                reason = "这张牌不在仓库里。";
                return false;
            }

            var hand = Services.Hand;
            if (hand == null)
            {
                reason = "手牌系统不可用。";
                return false;
            }

            characterId = ResolveCharacterId(characterId);
            List<CardInstance> handList = hand.GetHandList(characterId);
            if (handList == null)
            {
                reason = "当前角色手牌不可用。";
                return false;
            }

            if (!hand.Move(card, warehouse.Cards, handList, CardZone.Hand))
            {
                reason = string.IsNullOrEmpty(hand.LastFailure) ? "从仓库取牌失败。" : hand.LastFailure;
                return false;
            }

            NotifyChanged(warehouse);
            return true;
        }

        private static bool IsAllowed(WarehouseState warehouse, CardKind kind)
        {
            var allowed = warehouse.AllowedKinds;
            if (allowed == null || allowed.Length == 0) return false;
            for (int i = 0; i < allowed.Length; i++)
                if (allowed[i] == kind) return true;
            return false;
        }

        public bool TryAddFuel(string characterId, CardInstance card, out string reason)
        {
            reason = null;
            StoveState stove = Stove;
            if (stove == null || stove.FuelSlot == null)
            {
                reason = "火炉数据不可用。";
                return false;
            }
            if (card == null || card.Data == null)
            {
                reason = "要放入的燃料为空。";
                return false;
            }
            if (!IsFuel(card))
            {
                reason = "火炉只接受木材或煤。";
                return false;
            }
            if (stove.FuelSlot.Count > 0)
            {
                reason = "火炉槽位已经有燃料了。";
                return false;
            }

            // ★ 冷却期间也可以往槽里放燃料，只是不会被吞（等冷却结束才消耗）。

            var hand = Services.Hand;
            if (hand == null)
            {
                reason = "手牌系统不可用。";
                return false;
            }

            characterId = ResolveCharacterId(characterId);
            List<CardInstance> handList = hand.GetHandList(characterId);
            List<CardInstance> backpack = hand.GetBackpackList(characterId);
            List<CardInstance> source = null;
            if (handList != null && handList.Contains(card)) source = handList;
            else if (backpack != null && backpack.Contains(card)) source = backpack;
            if (source == null)
            {
                reason = "燃料不在当前角色的手牌或背包里。";
                return false;
            }

            if (!hand.Move(card, source, stove.FuelSlot, CardZone.Stove))
            {
                reason = string.IsNullOrEmpty(hand.LastFailure) ? "放入火炉失败。" : hand.LastFailure;
                return false;
            }

            // 没在烧、也没在冷却：有燃料就立刻点火（冷却中则先放在槽里等）。
            if (stove.RemainingFuelGameMinutes <= 0f && stove.CooldownGameMinutes <= 0f)
                StartBurn(stove);

            NotifyChanged(stove);
            return true;
        }

        public bool TryTakeFuel(string characterId, CardInstance card, out string reason)
        {
            reason = null;
            StoveState stove = Stove;
            if (stove == null || stove.FuelSlot == null || stove.FuelSlot.Count == 0)
            {
                reason = "火炉槽位没有燃料。";
                return false;
            }
            card = stove.FuelSlot[0];
            var hand = Services.Hand;
            if (hand == null)
            {
                reason = "手牌系统不可用。";
                return false;
            }

            characterId = ResolveCharacterId(characterId);
            List<CardInstance> handList = hand.GetHandList(characterId);
            if (handList == null)
            {
                reason = "当前角色手牌不可用。";
                return false;
            }
            if (!hand.Move(card, stove.FuelSlot, handList, CardZone.Hand))
            {
                reason = string.IsNullOrEmpty(hand.LastFailure) ? "取回燃料失败。" : hand.LastFailure;
                return false;
            }

            NotifyChanged(stove);
            return true;
        }

        public void TickStove(float gameMinutes)
        {
            StoveState stove = Stove;
            if (stove == null || gameMinutes <= 0f) return;

            bool changed = false;

            // 燃烧与冷却**并行**推进：进入炉子的那一刻两者同时开始。
            if (stove.RemainingFuelGameMinutes > 0f)
            {
                stove.RemainingFuelGameMinutes = Mathf.Max(0f, stove.RemainingFuelGameMinutes - gameMinutes);
                changed = true;
            }

            if (stove.CooldownGameMinutes > 0f)
            {
                stove.CooldownGameMinutes = Mathf.Max(0f, stove.CooldownGameMinutes - gameMinutes);
                changed = true;
            }

            if (stove.FuelSlot.Count > 0)
            {
                if (stove.RemainingFuelGameMinutes > 0f)
                {
                    // 火还在烧：冷却一结束就把槽里那张续进去（时长叠加）。
                    if (stove.CooldownGameMinutes <= 0f)
                    {
                        FeedNextFuel(stove);
                        changed = true;
                    }
                }
                else if (stove.CooldownGameMinutes <= 0f)
                {
                    // 火已经灭了：直接点火。
                    StartBurn(stove);
                    changed = true;
                }
            }

            if (changed) NotifyChanged(stove);
        }

        private void OnTimeAdvanced(int day, float hour)
        {
            TickStove(1f);
        }

        /// <summary>
        /// 冷却结束：把槽里排队的燃料吞进去，燃烧时长**叠加**到剩余时间上（火续着烧）。
        /// 这一步和 StartBurn 的区别：StartBurn 是"从没火到有火"，这里是"火还在，加料"。
        /// </summary>
        private void FeedNextFuel(StoveState stove)
        {
            if (stove == null || stove.FuelSlot == null || stove.FuelSlot.Count == 0) return;

            CardInstance fuel = stove.FuelSlot[0];
            stove.FuelSlot.RemoveAt(0);
            if (fuel != null) fuel.Zone = CardZone.Stove;

            float minutes = _stoveProfile != null ? _stoveProfile.GameMinutesFor(fuel) : BurnMinutes;
            stove.RemainingFuelGameMinutes += minutes;

            stove.CooldownGameMinutes = CooldownMinutes;
            stove.CooldownTotalGameMinutes = Mathf.Max(1f, CooldownMinutes);

        }

        private void StartBurn(StoveState stove)
        {
            if (stove == null || stove.FuelSlot == null || stove.FuelSlot.Count == 0) return;
            CardInstance fuel = stove.FuelSlot[0];
            stove.FuelSlot.RemoveAt(0);
            if (fuel != null) fuel.Zone = CardZone.Stove;
            // 时长按这张卡算：木材 120、煤 240（见 StoveFuelProfile）
            stove.RemainingFuelGameMinutes = _stoveProfile != null
                ? _stoveProfile.GameMinutesFor(fuel)
                : BurnMinutes;

            // ★ 这一张被吞进去的瞬间，冷却倒计时就开始跑（和燃烧并行），
            //   冷却结束前不能再塞下一张。旧逻辑是"烧完之后才开始冷却"，和预期不符。
            stove.CooldownGameMinutes = CooldownMinutes;
            stove.CooldownTotalGameMinutes = Mathf.Max(1f, CooldownMinutes);


        }

        /// <summary>木材、煤都算燃料：先看配置里的主燃料与附加燃料，再退回按 id 认。</summary>
        private bool IsFuel(CardInstance card)
        {
            if (card == null || card.Data == null) return false;

            if (_stoveProfile != null)
            {
                if (_stoveProfile.FuelCard != null && card.Data == _stoveProfile.FuelCard) return true;

                StoveFuelProfile.FuelEntry[] extra = _stoveProfile.ExtraFuels;
                if (extra != null)
                {
                    for (int i = 0; i < extra.Length; i++)
                    {
                        var entry = extra[i];
                        if (entry != null && entry.Card != null && card.Data == entry.Card) return true;
                    }
                }
            }

            return card.Id == "ITM-firewood" || card.Id == "ITM-coal";
        }

        private float BurnMinutes => _stoveProfile != null && _stoveProfile.GameMinutesPerCard > 0f
            ? _stoveProfile.GameMinutesPerCard
            : 120f;

        private float CooldownMinutes => _stoveProfile != null && _stoveProfile.CooldownGameMinutes >= 0f
            ? _stoveProfile.CooldownGameMinutes
            : 30f;

        private void LoadStoveProfile()
        {
            if (_stoveProfile != null) return;
            _stoveProfile = Resources.Load<StoveFuelProfile>("Facilities/StoveFuelProfile");
        }

        private static string ResolveCharacterId(string characterId)
        {
            if (!string.IsNullOrEmpty(characterId)) return characterId;
            var manager = GameManager.Instance;
            return manager != null && manager.State != null ? manager.State.ControlledCharacterId : null;
        }

        private void TryRegister()
        {
            var manager = GameManager.Instance;
            if (manager == null) return;
            if (_manager == manager && ReferenceEquals(Services.Facilities, this)) return;
            manager.RegisterSystem(this);
        }

        private FacilityStateSet GetFacilities()
        {
            var manager = _manager != null ? _manager : GameManager.Instance;
            if (manager == null || manager.State == null) return null;
            return EnsureStates(manager.State);
        }

        private static FacilityStateSet EnsureStates(GameState state)
        {
            if (state == null) return null;
            if (state.Facilities == null) state.Facilities = new FacilityStateSet();

            FacilityStateSet states = state.Facilities;
            if (states.Warehouse == null)
                states.Warehouse = new WarehouseState { FacilityId = "train.warehouse", Kind = FacilityKind.Warehouse };
            if (states.Warehouse.AllowedKinds == null || states.Warehouse.AllowedKinds.Length == 0)
                states.Warehouse.AllowedKinds = new[] { CardKind.Item, CardKind.Equipment };
            if (states.Workbench == null)
                states.Workbench = new WorkbenchState { FacilityId = "train.workbench", Kind = FacilityKind.Workbench, SlotCount = 9 };
            if (states.Stove == null)
                states.Stove = new StoveState { FacilityId = "train.stove", Kind = FacilityKind.Stove };
            if (states.Stove.FuelSlot == null)
                states.Stove.FuelSlot = new List<CardInstance>();
            else if (states.Stove.FuelSlot.Count == 1 && states.Stove.FuelSlot[0] == null)
                states.Stove.FuelSlot.Clear();

            if (states.Workbench.Slots == null)
                states.Workbench.Slots = new System.Collections.Generic.List<CardInstance>(new CardInstance[9]);
            return states;
        }
    }
}
