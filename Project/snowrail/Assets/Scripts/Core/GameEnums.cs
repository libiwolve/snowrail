// =============================================================================
//  GameEnums.cs —— 全局枚举（公共词表）
//  归属：Core（公共骨架）。要加枚举值请在群里说一声，不要各自定义同义枚举。
//  本文件刻意不依赖 UnityEngine，方便独立编译校验。
// =============================================================================
namespace Snowrail.Core
{
    /// <summary>职业。策划书 6.1：机械师 / 医护人员 / 探路者 / 护卫。</summary>
    public enum Profession
    {
        Mechanic = 0,   // 机械师
        Medic = 1,      // 医护人员
        Pathfinder = 2, // 探路者（= 原来的"制图师/信息位"）
        Guard = 3       // 护卫
    }

    /// <summary>天气。影响体温流失、迷失率、事件池。档位沿用旧版设计文档的 8 档。</summary>
    public enum WeatherType
    {
        Clear = 0,        // 晴朗天
        LightSnow = 1,    // 小雪天
        Snowstorm = 2,    // 暴雪天
        Blizzard = 3,     // 暴风雪
        Hail = 4,         // 冰雹天
        IceFog = 5,       // 冰雾天
        Aurora = 6,       // 夜晚的极光
        MoonlitNight = 7  // 月光夜
    }

    /// <summary>地形。决定该格能不能走、列车停下时触发什么事件、美术贴什么。</summary>
    public enum TerrainType
    {
        Snowfield = 0,      // 雪原
        Ice = 1,            // 冰面 / 冻结湖面
        Forest = 2,         // 林线
        Mountain = 3,       // 山地 / 断崖
        Water = 4,          // 未冻水域
        Ruins = 5,          // 废弃建筑群
        IndustrialSite = 6, // 旧工业设施（矿井架 / 地热站 / 厂房）
        Station = 7,        // 车站 / 停靠点
        Rail = 8            // 铁轨（可通行）
    }

    /// <summary>
    /// 区域。策划书 4.1：沙盘划分为多个六边形区域（文明六式）；
    /// 玩家下车时判定所在区域，每个区域有各自的节点与事件池。
    /// </summary>
    public enum RegionType
    {
        Unassigned = 0,    // 未分配（占位）
        Mine = 1,          // 矿区
        Geothermal = 2,    // 地热区
        OldIndustrial = 3, // 旧工业区
        Greenhouse = 4,    // 温室区
        Settlement = 5,    // 聚居地
        Ruins = 6,         // 废墟区
        Wilderness = 7,    // 荒野
        ArkApproach = 8    // 方舟接近区（终点=诺亚方舟，地图上唯一的终点地标）
    }

    /// <summary>列车运动状态。策划书 1b：停车/前进/后退要有惯性。</summary>
    public enum TrainMotion
    {
        Stopped = 0,      // 停靠
        Accelerating = 1, // 加速中
        Moving = 2,       // 匀速行驶
        Decelerating = 3  // 减速中
    }

    /// <summary>列车方向。策划书 4.2 / 11：解锁反向火车头后可换方向。</summary>
    public enum TrainDirection
    {
        Forward = 0,
        Backward = 1
    }

    /// <summary>
    /// 场景。对应 Assets/Scenes 下的场景与 Camera 系统的转场链：
    /// 列车长室(开场) → 主场景沙盘 → 横版剖面 / 外出探险 / 战斗牌桌 → 结算
    /// </summary>
    public enum GameSceneId
    {
        Boot = 0,           // 启动（空场景，只放 Manager）
        IntroCabin = 1,     // 列车长室（开场暖色内景）
        MainMap = 2,        // 主场景：桌面沙盘
        InteriorCutaway = 3,// 列车内 2D 剖面侧视
        Exploration = 4,    // 外出探险（杀戮尖塔式节点图）
        BattleTable = 5,    // 战斗牌桌
        Settlement = 6      // 结算画面
    }

    /// <summary>卡牌所在分区。策划书 7.1。</summary>
    public enum CardZone
    {
        Hand = 0,        // 手牌
        DrawPile = 1,    // 抽牌堆
        DiscardPile = 2, // 弃牌堆
        Backpack = 3,    // 背包（装备后从手牌移入）
        Temporary = 4    // 临时区（事件插入的行动牌，事件结束由系统收回）
    }

    /// <summary>卡牌大类。策划书 7.1 的六类 + 战斗牌。</summary>
    public enum CardKind
    {
        Event = 0,      // 事件牌（★ 不算手牌，用于弹窗与下车判定）
        Item = 1,       // 物品牌（外出行动时作为手牌）
        Action = 2,     // 行动牌（遇事件时系统插入手牌，事件结束丢弃）
        Combat = 3,     // 战斗牌（进战斗牌桌时按装备发入）
        Equipment = 4,  // 装备牌（装备时移入背包，角色卡上加标签条）
        Character = 5,  // 人物牌（角色/NPC，外出时作为"棋子"）
        Location = 6,   // 地点牌（翻开表示"这是什么地方"）
        Effect = 7      // 效果牌（buff/debuff）
    }
}
