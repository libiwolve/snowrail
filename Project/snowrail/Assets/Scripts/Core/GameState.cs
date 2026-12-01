// =============================================================================
//  GameState.cs —— ★ 全局变量总表（唯一数据源）
//  归属：Core（公共骨架）。改字段 = 改契约，改之前先在群里说。
//  规则：任何人可读；写要经过 GameManager / 各子系统的方法（配套发事件）。
//  ★ 例外（2026-11-13）：事件效果写角色数值走 EventSystem.ApplyToGameState，
//    写完发 GameEvents.CharacterChanged —— 同样是"配套发事件"，不是绕过约定。
//  本文件只依赖 UnityEngine 的 ScriptableObject（卡牌图纸 CardData），其余引擎无关。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Utils;

namespace Snowrail.Core
{
    /// <summary>六边形坐标（轴向坐标 axial：q + r + s = 0）。逻辑格，与美术表现无关。</summary>
    [Serializable]
    public readonly struct HexCoord : IEquatable<HexCoord>
    {
        public readonly int Q;
        public readonly int R;

        public HexCoord(int q, int r) { Q = q; R = r; }

        public int S => -Q - R;

        public static readonly HexCoord Zero = new HexCoord(0, 0);
        public static readonly HexCoord None = new HexCoord(int.MinValue, int.MinValue);

        /// <summary>六个相邻方向（轴向）。地图系统铺网格时用同一套顺序。</summary>
        public static readonly HexCoord[] Directions =
        {
            new HexCoord(+1, 0), new HexCoord(+1, -1), new HexCoord(0, -1),
            new HexCoord(-1, 0), new HexCoord(-1, +1), new HexCoord(0, +1)
        };

        public HexCoord Neighbor(int dirIndex) => this + Directions[((dirIndex % 6) + 6) % 6];

        public static HexCoord operator +(HexCoord a, HexCoord b) => new HexCoord(a.Q + b.Q, a.R + b.R);
        public static HexCoord operator -(HexCoord a, HexCoord b) => new HexCoord(a.Q - b.Q, a.R - b.R);

        /// <summary>六边形距离（轴向公式）。</summary>
        public static int Distance(HexCoord a, HexCoord b)
        {
            int dq = a.Q - b.Q, dr = a.R - b.R, ds = a.S - b.S;
            return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(ds)) / 2;
        }

        public bool Equals(HexCoord other) => Q == other.Q && R == other.R;
        public override bool Equals(object obj) => obj is HexCoord h && Equals(h);
        public override int GetHashCode() => (Q * 397) ^ R;
        public static bool operator ==(HexCoord a, HexCoord b) => a.Equals(b);
        public static bool operator !=(HexCoord a, HexCoord b) => !a.Equals(b);
        public override string ToString() => $"({Q},{R})";
    }

    /// <summary>
    /// ★ 一张具体的牌（"实物"）。
    /// 静态数据看 <see cref="Data"/>（图纸 CardData）；"这张牌现在什么状态"看本类自己的字段。
    /// ★ 运行时只改本类的字段，**永远不要改 Data 里的值**（那会污染图纸、影响所有同款牌）。
    /// </summary>
    [Serializable]
    public class CardInstance
    {
        /// <summary>指向图纸。可能为空（占位/异常数据），用时先判空。</summary>
        public CardData Data;
        public WarehouseState Contents;

        /// <summary>当前在哪个分区（手牌/抽牌堆/弃牌堆/背包/临时区）。</summary>
        public CardZone Zone;

        /// <summary>谁持有。空 = 公共/列车公用。</summary>
        public string OwnerCharacterId;

        /// <summary>是否反扣（信息隐藏）。</summary>
        public bool IsFaceDown;

        private int _runtimeValue;
        private int _stackCount;

        /// <summary>被临时改过的数值（比如被 buff 过），不写回图纸。不允许为负。</summary>
        public int RuntimeValue { get => _runtimeValue; set => _runtimeValue = StatGuard.NonNegative(value); }

        /// <summary>叠加数量（货币/材料这类可堆叠的物品，先占位）。不允许为负。</summary>
        public int StackCount { get => _stackCount; set => _stackCount = StatGuard.NonNegative(value); }

        public string Id => Data != null ? Data.Id : "(空卡)";
        public string DisplayName => Data != null ? Data.DisplayName : "(空卡)";
        public CardKind Kind => Data != null ? Data.Kind : CardKind.Item;
        public bool IsValid => Data != null;

        /// <summary>★ 造一张牌必须把每项都传全（没有默认值）。</summary>
        public CardInstance(CardData data, CardZone zone, string ownerCharacterId,
                            bool isFaceDown, int runtimeValue, int stackCount)
        {
            Data = data;
            Zone = zone;
            OwnerCharacterId = ownerCharacterId;
            IsFaceDown = isFaceDown;
            RuntimeValue = runtimeValue;
            StackCount = stackCount;
            if (data && data.Container && !data.Container.IsStationary)
            {
                Contents = new WarehouseState { Capacity = data.Container.Capacity, FacilityId = data.Id };
                foreach (var item in data.Container.InitialItems)
                    if (item && !item.Container) Contents.Cards.Add(new CardInstance(item, CardZone.Storage, null, false, 0, 1));
            }
        }

        /// <summary>手牌系统的常用造法：未反扣、无临时改值、数量 1。</summary>
        public static CardInstance From(CardData data, CardZone zone, string ownerId)
        {
            return new CardInstance(data, zone, ownerId,
                                    isFaceDown: false, runtimeValue: 0, stackCount: 1);
        }

        public override string ToString() => $"{DisplayName}({Id})[{Zone}]";
    }

    // -------------------------------------------------------------------------
    //  六大块状态
    // -------------------------------------------------------------------------

    /// <summary>角色状态。策划书 2.3 的死亡判定就落在这里。</summary>
    [Serializable]
    public class CharacterState
    {
        public string Id;
        public string DisplayName;
        public Profession Profession;

        // 下面这些数值一律走属性：不允许为负（越界静默夹到 0）。
        private float _health;
        private float _satiety;
        private float _hydration;
        private float _bodyTemperature;
        private float _coldResistance;
        private float _spirit;
        private int _backpackCapacity;

        /// <summary>生命值。不允许为负；降到 0 = 死亡。</summary>
        public float Health { get => _health; set => _health = StatGuard.Clamp(value, 0f, GameState.MaxStatValue); }
        /// <summary>饱食度。不允许为负；随时间下降，清零后开始扣生命值。</summary>
        public float Satiety { get => _satiety; set => _satiety = StatGuard.Clamp(value, 0f, GameState.MaxStatValue); }
        /// <summary>饥渴度。不允许为负；随时间下降，清零后开始扣生命值。</summary>
        public float Hydration { get => _hydration; set => _hydration = StatGuard.Clamp(value, 0f, GameState.MaxStatValue); }
        /// <summary>体温。不允许为负；降到 0 = 死亡。降温速率由 耐寒度 与 外部温度 共同决定。</summary>
        public float BodyTemperature { get => _bodyTemperature; set => _bodyTemperature = StatGuard.Clamp(value, 0f, GameState.MaxBodyTemperature); }
        /// <summary>耐寒度。够就不掉体温，不够按时间掉。</summary>
        public float ColdResistance { get => _coldResistance; set => _coldResistance = StatGuard.Clamp(value, 0f, GameState.MaxStatValue); }
        /// <summary>精神力。策划书标"待补充"，先占位。</summary>
        public float Spirit { get => _spirit; set => _spirit = StatGuard.Clamp(value, 0f, GameState.MaxStatValue); }
        /// <summary>背包上限（物品牌作为手牌带出的容量约束，策划书 4.4）。不允许为负。</summary>
        public int HandCapacity = 8;
        public int BackpackCapacity { get => _backpackCapacity; set => _backpackCapacity = StatGuard.Clamp(value, 0, GameState.MaxBackpackCapacity); }

        /// <summary>是否在车上。外出探险时 = false。</summary>
        public bool IsOnTrain;

        /// <summary>来源明确的行动消耗修正，跨场景保留；通过 Services.Survival 管理。</summary>
        public List<SurvivalModifier> SurvivalModifiers = new List<SurvivalModifier>();
        /// <summary>已装备的牌（装备后挂在角色卡上，以"标签条"形式显示，策划书 7.1）。构造时建空表。</summary>
        public List<CardInstance> Equipped;

        /// <summary>角色自己的卡牌分区；多角色后 Hand/Backpack/Temporary 等都从这里取。</summary>
        public CharacterCards Cards;

        /// <summary>★ 建角必须显式传全参数（没有默认值）。Equipped 由构造函数建空表。</summary>
        public CharacterState(string id, string displayName, Profession profession,
                              float health, float satiety, float hydration, float bodyTemperature,
                              float coldResistance, float spirit, bool isOnTrain, int backpackCapacity)
        {
            Id = id;
            DisplayName = displayName;
            Profession = profession;
            Health = health;
            Satiety = satiety;
            Hydration = hydration;
            BodyTemperature = bodyTemperature;
            ColdResistance = coldResistance;
            Spirit = spirit;
            IsOnTrain = isOnTrain;
            BackpackCapacity = backpackCapacity;
            Equipped = new List<CardInstance>();
            Cards = new CharacterCards();
        }

        /// <summary>死亡判定：生命值 或 体温 清零 → 死亡。</summary>
        public bool IsAlive => _health > 0f && _bodyTemperature > 0f;
    }

    // -------------------------------------------------------------------------
    //  角色名册
    // -------------------------------------------------------------------------

    /// <summary>
    /// ★ 角色名册：本局所有人（玩家角色 + NPC），按 id 查。
    ///
    /// 为什么是 Dictionary 而不是 List：
    ///   - 保证 id 唯一（List 里两个同 id 会静默并存，查出来是先出现那个，谁都搞不清）；
    ///   - 按 id 删除不用挪索引。
    ///
    /// 两个必须知道的代价：
    ///   - ★ Unity **不序列化** Dictionary：以后做存档要在这里手写中转（读档时用 Add 一个个灌回来）；
    ///   - ★ 遍历**顺序不保证**：别依赖“第 0 个是谁”。以后要“上阵顺序 / 回合顺序”，
    ///     那是**另一条数据**，另存一份，别指望名册保住顺序。
    ///
    /// 写入口径：**建角流程用 Add()**，别直接写 All（Add 会保证 key == character.Id）。
    /// </summary>
    [Serializable]
    public class Characters
    {
        /// <summary>id → 角色。★ 优先走下面的方法；直接操作它要自己保证 key == character.Id。</summary>
        public Dictionary<string, CharacterState> All;

        public Characters()
        {
            All = new Dictionary<string, CharacterState>();
        }

        /// <summary>名册人数。</summary>
        public int Count => All.Count;

        /// <summary>按 id 取角色。找不到返回 null —— ★ 不在这里兜底成“第一个角色”，那是调用方的策略。</summary>
        public CharacterState Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return All.TryGetValue(id, out var c) ? c : null;
        }

        /// <summary>
        /// 加入名册（建角流程用）。
        /// ★ 返回 false = 没加进去（character 为空 / Id 为空 / id 重复）。
        ///   本文件刻意不依赖 UnityEngine（不打日志、不抛异常），报不报错由调用方决定。
        /// </summary>
        public bool Add(CharacterState character)
        {
            if (character == null) return false;
            if (string.IsNullOrEmpty(character.Id)) return false;
            if (All.ContainsKey(character.Id)) return false;

            All.Add(character.Id, character);
            return true;
        }

        /// <summary>按 id 移除（人死了不一定要移除，看玩法）。</summary>
        public bool Remove(string id) => !string.IsNullOrEmpty(id) && All.Remove(id);

        /// <summary>还活着的角色（车上/车外都算）。★ 顺序不保证。</summary>
        public IEnumerable<CharacterState> Alive()
        {
            foreach (var c in All.Values)
                if (c.IsAlive) yield return c;
        }

        /// <summary>整队是否全灭（策划书 2.3 的“全队失能”）。★ 空名册 = false（还没建角不算全灭）。</summary>
        public bool IsPartyWiped()
        {
            foreach (var c in All.Values)
                if (c.IsAlive) return false;
            return All.Count > 0;
        }
    }

    /// <summary>环境状态：时间 / 天气 / 温度 / 所在区域。</summary>
    [Serializable]
    public class WorldState
    {
        private int _totalMinutes;

        /// <summary>
        /// 游戏时间权威：从第 1 天 00:00 起累计的游戏分钟数（int，避免 float 累加漂移）。
        /// DayCount / HourOfDay 都由它派生。
        /// </summary>
        public int TotalMinutes { get => _totalMinutes; set => _totalMinutes = StatGuard.NonNegative(value); }

        /// <summary>第几天（从 1 开始，展示用）。由 TotalMinutes 派生。</summary>
        public int DayCount => TotalMinutes / 1440 + 1;

        /// <summary>当天时刻，0~24。由 TotalMinutes 派生，恒在 [0, 24)。</summary>
        public float HourOfDay => (TotalMinutes % 1440) / 60f;

        public WeatherType Weather;
        /// <summary>外部温度（℃）。影响体温下降速率。★ 这个允许为负（零下），不做下限保护。</summary>
        public float OutsideTemperature;

        /// <summary>列车当前所在六边形格。</summary>
        public HexCoord CurrentHex;
        /// <summary>列车当前所在区域（下车时用它决定事件池）。</summary>
        public RegionType CurrentRegion;

        /// <summary>★ 显式传全参数（没有默认值）。</summary>
        public WorldState(int totalMinutes, WeatherType weather, float outsideTemperature,
                          HexCoord currentHex, RegionType currentRegion)
        {
            TotalMinutes = totalMinutes;
            Weather = weather;
            OutsideTemperature = outsideTemperature;
            CurrentHex = currentHex;
            CurrentRegion = currentRegion;
        }
    }

    /// <summary>列车状态。</summary>
    [Serializable]
    public class TrainState
    {
        private float _durability;
        private float _fuel;
        private float _speed;

        /// <summary>损坏程度：越高越健康（沿用旧原型的 0~100 语义：耐久值）。不允许为负。</summary>
        public float Durability { get => _durability; set => _durability = StatGuard.NonNegative(value); }
        /// <summary>燃料。不允许为负。</summary>
        public float Fuel { get => _fuel; set => _fuel = StatGuard.NonNegative(value); }
        public TrainMotion Motion;
        public TrainDirection Direction;
        /// <summary>是否已解锁反向火车头（解锁后才能选方向）。</summary>
        public bool ReverseLocomotiveUnlocked;
        /// <summary>行驶速度（由 Train 子系统按惯性更新，别的系统只读）。不允许为负；方向另看 Direction。</summary>
        public float Speed { get => _speed; set => _speed = StatGuard.NonNegative(value); }

        /// <summary>★ 显式传全参数（没有默认值）。</summary>
        public TrainState(float durability, float fuel, TrainMotion motion, TrainDirection direction,
                          bool reverseLocomotiveUnlocked, float speed)
        {
            Durability = durability;
            Fuel = fuel;
            Motion = motion;
            Direction = direction;
            ReverseLocomotiveUnlocked = reverseLocomotiveUnlocked;
            Speed = speed;
        }
    }

    /// <summary>公共资源。策划书 5.2 待补充，先占位。</summary>
    [Serializable]
    public class ResourceState
    {
        private float _food;
        private float _water;
        private float _fuel;
        private float _material;
        private float _currency;

        public float Food { get => _food; set => _food = StatGuard.NonNegative(value); }
        public float Water { get => _water; set => _water = StatGuard.NonNegative(value); }
        public float Fuel { get => _fuel; set => _fuel = StatGuard.NonNegative(value); }
        public float Material { get => _material; set => _material = StatGuard.NonNegative(value); }
        /// <summary>货币（旧版设计文档提到"弹珠"，待定）。不允许为负。</summary>
        public float Currency { get => _currency; set => _currency = StatGuard.NonNegative(value); }

        /// <summary>★ 显式传全参数（没有默认值）。</summary>
        public ResourceState(float food, float water, float fuel, float material, float currency)
        {
            Food = food;
            Water = water;
            Fuel = fuel;
            Material = material;
            Currency = currency;
        }
    }

    /// <summary>卡牌分区。列表里装的是"实物" CardInstance（不是图纸）。构造函数里显式建空表。</summary>
    [Serializable]
    public class CardZones
    {
        public List<CardInstance> Hand;

        // 保留字段，兼容旧数据；当前设计不再使用抽牌堆，新代码不要写入。
        public List<CardInstance> DrawPile;

        // 保留字段，兼容旧数据；当前设计弃牌 = 直接删除，新代码不要写入。
        // 旧实现仍会把弃牌放进来，后续统一改为删除。
        public List<CardInstance> DiscardPile;

        public List<CardInstance> Backpack;

        // 事件临时行动牌；保留。事件结束时按新设计应删除，不再转入弃牌堆。
        public List<CardInstance> Temporary;

        public CardZones()
        {
            Hand = new List<CardInstance>();
            DrawPile = new List<CardInstance>();
            DiscardPile = new List<CardInstance>();
            Backpack = new List<CardInstance>();
            Temporary = new List<CardInstance>();
        }
    }

    /// <summary>某个角色自己的卡牌分区。字段继承 CardZones，便于逐步迁移旧代码。</summary>
    [Serializable]
    public sealed class CharacterCards : CardZones
    {
    }

    public enum FacilityKind
    {
        Warehouse,
        Workbench,
        Stove,
    }

    /// <summary>设施本体公共数据；不是 MonoBehaviour。</summary>
    [Serializable]
    public abstract class FacilityState
    {
        public string FacilityId;
        public FacilityKind Kind;
    }

    [Serializable]
    public sealed class WarehouseState : FacilityState
    {
        public List<CardInstance> Cards = new List<CardInstance>();
        public int Capacity;
        public CardKind[] AllowedKinds = { CardKind.Item, CardKind.Equipment };
    }

    [Serializable]
    public sealed class WorkbenchState : FacilityState
    {
        public List<CardInstance> Slots = new List<CardInstance>(new CardInstance[9]);
        public int SlotCount = 9;
    }

    [Serializable]
    public sealed class StoveState : FacilityState
    {
        public List<CardInstance> FuelSlot = new List<CardInstance>();
        public float RemainingFuelGameMinutes;
        public float CooldownGameMinutes;
        /// <summary>本次冷却一共多久（UI 拿它做分母）。</summary>
        public float CooldownTotalGameMinutes = 30f;
    }

    [Serializable]
    public sealed class FacilityStateSet
    {
        public List<WarehouseState> StoryContainers = new List<WarehouseState>();
        public WarehouseState Residence = new WarehouseState { FacilityId = "industrial.residence" };

        public WarehouseState Warehouse = new WarehouseState
        {
            FacilityId = "train.warehouse",
            Kind = FacilityKind.Warehouse,
        };

        public WorkbenchState Workbench = new WorkbenchState
        {
            FacilityId = "train.workbench",
            Kind = FacilityKind.Workbench,
        };

        public StoveState Stove = new StoveState
        {
            FacilityId = "train.stove",
            Kind = FacilityKind.Stove,
        };
    }

    /// <summary>探索进度 / 迷雾 / 线索。构造函数里显式建空表。</summary>
    [Serializable]
    public class ProgressState
    {
        /// <summary>已探明的格（迷雾：视野默认为周围一格以内，策划书 4.2）。</summary>
        public List<HexCoord> ExploredHexes;
        /// <summary>探险中已访问的节点 id。</summary>
        public List<string> VisitedNodes;
        /// <summary>已获得的线索 id。</summary>
        public List<string> Clues;
        /// <summary>本局已实际领取的一次性事件奖励；与地点到访和线索分开保存。</summary>
        public List<string> ClaimedEventRewards = new List<string>();
        /// <summary>已发生的剧情节点，和奖励领取、地点访问分开。</summary>
        public List<string> StoryMilestones = new List<string>();

        public ProgressState()
        {
            ExploredHexes = new List<HexCoord>();
            VisitedNodes = new List<string>();
            Clues = new List<string>();
        }
    }

    // -------------------------------------------------------------------------
    //  总容器
    // -------------------------------------------------------------------------

    /// <summary>★ 全局变量总表。GameManager 只持有一个实例。</summary>
    [Serializable]
    public class GameState
    {
        /// <summary>生命 / 饱食 / 水分的满值。★ GameState 只存数值不存上限，满值在这里统一约定。</summary>
        public const float MaxStatValue = 100f;

        /// <summary>正常体温（摄氏度）。剖面 HUD 的体温上限是 40，所以 37 会显示成接近满。</summary>
        public const float NormalBodyTemperature = 37f;

        /// <summary>体温上限（℃）。与剖面 HUD 体温图标的上限（InteriorHudBuilder 传的 40f）一致。</summary>
        public const float MaxBodyTemperature = 40f;

        /// <summary>背包容量上限。★ 占位值，等背包系统定了再改（CharacterState 用它夹取）。</summary>
        public const int MaxBackpackCapacity = 99;

        /// <summary>开局默认角色 id。建角流程接上后由它决定，这里只是临时占位。</summary>
        public const string DefaultPlayerId = "player";

        /// <summary>★ 角色名册（按 id 查）。建角流程填，其余系统只读。</summary>
        public Characters Characters;

        /// <summary>
        /// ★ 玩家当前操控的角色 id。空 = 还没选人（建角流程还没实现，现在一直是空）。
        /// 用它的是 UI 层（例如剖面 HUD 默认就显示这个人）。
        /// </summary>
        public string ControlledCharacterId;

        public WorldState World;
        public TrainState Train;
        public ResourceState Resources;
        public FacilityStateSet Facilities;
        public ProgressState Progress;
        /// <summary>当前所在场景（由 GameManager.SetScene 维护）。</summary>
        public GameSceneId CurrentScene;

        /// <summary>
        /// 玩家当前操控的角色。找不到（没设 / id 写错 / 人已经没了）返回 null。
        /// ★ 不在这里兜底成“第一个角色” —— “找不到怎么办”是调用方的策略。
        /// TODO（策划）：操控的角色死亡之后，是自动切下一个存活者，还是保留显示？（定了再实现）
        /// </summary>
        public CharacterState ControlledCharacter => Characters.Get(ControlledCharacterId);

        /// <summary>
        /// ★ 开局状态。GameManager.Awake() 里的 `new GameState()` 拿到的就是这一套。
        /// 想改开局数值只改这里，不要在字段上加默认值。
        /// </summary>
        public GameState()
        {
            Characters = new Characters();

            // ★ 临时默认角色：建角流程（选职业 / 起名）还没做，但剖面 HUD 要有一个具体的人来显示，
            //   否则四条状态全是 0。建角流程接上后由它替换这里，其余系统不用改。
            var starter = new CharacterState(
                id: DefaultPlayerId,
                displayName: "Player",
                profession: Profession.Guard,
                health: MaxStatValue,
                satiety: MaxStatValue,
                hydration: MaxStatValue,
                bodyTemperature: NormalBodyTemperature,
                coldResistance: 50f,
                spirit: MaxStatValue,
                isOnTrain: true,
                backpackCapacity: 5);

            Characters.Add(starter);
            ControlledCharacterId = starter.Id;

            World = new WorldState(
                totalMinutes: 480,   // 第 1 天 08:00
                weather: WeatherType.LightSnow,
                outsideTemperature: -30f,
                currentHex: HexCoord.Zero,
                currentRegion: RegionType.Unassigned);

            Train = new TrainState(
                durability: 60f,
                fuel: 100f,
                motion: TrainMotion.Stopped,
                direction: TrainDirection.Forward,
                reverseLocomotiveUnlocked: false,
                speed: 0f);

            Resources = new ResourceState(
                food: 10f, water: 10f, fuel: 10f, material: 0f, currency: 0f);

            Facilities = new FacilityStateSet();
            Progress = new ProgressState();

            CurrentScene = GameSceneId.Boot;
        }
    }
}
