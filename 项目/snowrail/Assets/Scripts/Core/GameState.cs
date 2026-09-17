// =============================================================================
//  GameState.cs —— ★ 全局变量总表（唯一数据源）
//  归属：Core（公共骨架）。改字段 = 改契约，改之前先在群里说。
//  规则：任何人可读；写要经过 GameManager / 各子系统的方法（配套发事件）。
//  本文件只依赖 UnityEngine 的 ScriptableObject（卡牌图纸 CardData），其余引擎无关。
// =============================================================================
using System;
using System.Collections.Generic;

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

        /// <summary>当前在哪个分区（手牌/抽牌堆/弃牌堆/背包/临时区）。</summary>
        public CardZone Zone = CardZone.Hand;

        /// <summary>谁持有。空 = 公共/列车公用。</summary>
        public string OwnerCharacterId;

        /// <summary>是否横置（已用）。策划书 7.1：横过来 = 已用。</summary>
        public bool IsTapped;

        /// <summary>是否反扣（信息隐藏）。</summary>
        public bool IsFaceDown;

        /// <summary>被临时改过的数值（比如被 buff 过），不写回图纸。</summary>
        public int RuntimeValue;

        /// <summary>叠加数量（货币/材料这类可堆叠的物品，先占位）。</summary>
        public int StackCount = 1;

        public string Id => Data != null ? Data.Id : "(空卡)";
        public string DisplayName => Data != null ? Data.DisplayName : "(空卡)";
        public CardKind Kind => Data != null ? Data.Kind : CardKind.Item;
        public bool IsValid => Data != null;

        /// <summary>快捷构造（一般由手牌系统调用，不用你手写）。</summary>
        public static CardInstance From(CardData data, CardZone zone = CardZone.Hand, string ownerId = null)
        {
            return new CardInstance { Data = data, Zone = zone, OwnerCharacterId = ownerId };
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

        /// <summary>生命值。清零 = 死亡。</summary>
        public float Health = 100f;
        /// <summary>饱食度。随时间下降；清零后开始扣生命值。</summary>
        public float Satiety = 100f;
        /// <summary>饥渴度。随时间下降；清零后开始扣生命值。</summary>
        public float Hydration = 100f;
        /// <summary>体温。清零 = 死亡；降温速率由 耐寒度 与 外部温度 共同决定。</summary>
        public float BodyTemperature = 37f;
        /// <summary>耐寒度。够就不掉体温，不够按时间掉。</summary>
        public float ColdResistance = 1f;
        /// <summary>精神力。策划书标"待补充"，先占位。</summary>
        public float Spirit = 100f;

        /// <summary>是否在车上。外出探险时 = false。</summary>
        public bool IsOnTrain = true;
        /// <summary>背包上限（物品牌作为手牌带出的容量约束，策划书 4.4）。</summary>
        public int BackpackCapacity = 6;
        /// <summary>已装备的牌（装备后挂在角色卡上，以"标签条"形式显示，策划书 7.1）。</summary>
        public List<CardInstance> Equipped = new List<CardInstance>();

        /// <summary>死亡判定：生命值 或 体温 清零 → 死亡。</summary>
        public bool IsAlive => Health > 0f && BodyTemperature > 0f;
    }

    /// <summary>环境状态：时间 / 天气 / 温度 / 所在区域。</summary>
    [Serializable]
    public class WorldState
    {
        /// <summary>第几天（从 1 开始，展示用）。</summary>
        public int DayCount = 1;
        /// <summary>当天时刻，0~24。列车行驶时一直流动（比例待定）。</summary>
        public float HourOfDay = 8f;
        public WeatherType Weather = WeatherType.LightSnow;
        /// <summary>外部温度（℃）。影响体温下降速率。</summary>
        public float OutsideTemperature = -30f;

        /// <summary>列车当前所在六边形格。</summary>
        public HexCoord CurrentHex = HexCoord.Zero;
        /// <summary>列车当前所在区域（下车时用它决定事件池）。</summary>
        public RegionType CurrentRegion = RegionType.Unassigned;
    }

    /// <summary>列车状态。</summary>
    [Serializable]
    public class TrainState
    {
        /// <summary>损坏程度：越高越健康（沿用旧原型的 0~100 语义：耐久值）。</summary>
        public float Durability = 60f;
        public float Fuel = 100f;
        public TrainMotion Motion = TrainMotion.Stopped;
        public TrainDirection Direction = TrainDirection.Forward;
        /// <summary>是否已解锁反向火车头（解锁后才能选方向）。</summary>
        public bool ReverseLocomotiveUnlocked = false;
        /// <summary>行驶速度（由 Train 子系统按惯性更新，别的系统只读）。</summary>
        public float Speed = 0f;
    }

    /// <summary>公共资源。策划书 5.2 待补充，先占位。</summary>
    [Serializable]
    public class ResourceState
    {
        public float Food = 10f;
        public float Water = 10f;
        public float Fuel = 10f;
        public float Material = 0f;
        /// <summary>货币（旧版设计文档提到"弹珠"，待定）。</summary>
        public float Currency = 0f;
    }

    /// <summary>卡牌分区。列表里装的是"实物" CardInstance（不是图纸）。</summary>
    [Serializable]
    public class CardZones
    {
        public List<CardInstance> Hand = new List<CardInstance>();
        public List<CardInstance> DrawPile = new List<CardInstance>();
        public List<CardInstance> DiscardPile = new List<CardInstance>();
        public List<CardInstance> Backpack = new List<CardInstance>();
        public List<CardInstance> Temporary = new List<CardInstance>();
    }

    /// <summary>探索进度 / 迷雾 / 线索。</summary>
    [Serializable]
    public class ProgressState
    {
        /// <summary>已探明的格（迷雾：视野默认为周围一格以内，策划书 4.2）。</summary>
        public List<HexCoord> ExploredHexes = new List<HexCoord>();
        /// <summary>探险中已访问的节点 id。</summary>
        public List<string> VisitedNodes = new List<string>();
        /// <summary>已获得的线索 id。</summary>
        public List<string> Clues = new List<string>();
    }

    // -------------------------------------------------------------------------
    //  总容器
    // -------------------------------------------------------------------------

    /// <summary>★ 全局变量总表。GameManager 只持有一个实例。</summary>
    [Serializable]
    public class GameState
    {
        public List<CharacterState> Characters = new List<CharacterState>();
        public WorldState World = new WorldState();
        public TrainState Train = new TrainState();
        public ResourceState Resources = new ResourceState();
        public CardZones Cards = new CardZones();
        public ProgressState Progress = new ProgressState();
        /// <summary>当前所在场景（由 GameManager.SetScene 维护）。</summary>
        public GameSceneId CurrentScene = GameSceneId.Boot;

        // ---- 常用查询（只读便利方法，避免各组员各写一份） ----

        /// <summary>车上还活着的人。</summary>
        public IEnumerable<CharacterState> AliveCharacters()
        {
            foreach (var c in Characters)
                if (c.IsAlive) yield return c;
        }

        /// <summary>整队是否全灭（策划书 2.3 的"全队失能"）。</summary>
        public bool IsPartyWiped()
        {
            foreach (var c in Characters)
                if (c.IsAlive) return false;
            return Characters.Count > 0;
        }

        public CharacterState FindCharacter(string id)
        {
            foreach (var c in Characters)
                if (c.Id == id) return c;
            return null;
        }
    }
}
