// =============================================================================
//  GameEnums.cs —— 全局枚举（公共词表）
//  归属：Core（公共骨架）。要加枚举值请在群里说一声，不要各自定义同义枚举。
//  本文件刻意不依赖 UnityEngine，方便独立编译校验。
// =============================================================================
using System.Collections.Generic;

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

    /// <summary>
    /// ★ 场景名登记表：`GameSceneId` → Unity 场景文件名。
    ///
    /// 为什么单独放这里：**整个 Core 只有这一处写具体场景名**。
    /// `SceneFlowManager` 只负责“播过场 + 加载你指定的场景”，不关心哪个场景叫什么、也不判断“下一步该去哪”——
    /// 那是调用方（按钮 / 剧情）的事。以后场景改名、加新场景，只动这张表。
    ///
    /// 没登记的 = 那个场景还没建（或名字还没确认）→ 切过去时只会打一条警告。
    /// TODO：MainMap 先**留着但不接线**（主场景就是 `intro-cabin`）；BattleTable / Settlement 还没建。
    /// ★ 2026-10-24：Exploration → `ExpeditionDiorama`（运行时 PCG：节点 + 地形 + 道具，
    ///   见 Scripts/Exploration/ExpeditionPCGGenerator.cs 与 Docs/探险地形生成规则.md）。
    ///   旧版 `ExpeditionMap3D`（整图 FBX）与 `ExplorationP0`（无美术原型）已于 2026-11-17 移除，只保留运行时 PCG 的 `ExpeditionDiorama`。
    /// </summary>
    public static class GameSceneCatalog
    {
        private static readonly Dictionary<GameSceneId, string> SceneNames = new Dictionary<GameSceneId, string>
        {
            { GameSceneId.IntroCabin, "intro-cabin" },
            { GameSceneId.InteriorCutaway, "Interior3D" },
            { GameSceneId.MainMap, "SandboxMap" },
            { GameSceneId.Exploration, "ExpeditionDiorama" }
        };

        /// <summary>取 Unity 场景文件名。返回 false = 还没登记。</summary>
        public static bool TryGetSceneName(GameSceneId id, out string sceneName)
            => SceneNames.TryGetValue(id, out sceneName);

        /// <summary>
        /// 反查：这个 Unity 场景对应哪个逻辑场景。认不出来返回 false。
        /// 用途：直接开某个场景 Play 时，根据“引擎当前加载的是哪个场景”推出逻辑场景。
        /// </summary>
        public static bool TryGetSceneId(string sceneName, out GameSceneId id)
        {
            if (!string.IsNullOrEmpty(sceneName))
            {
                foreach (var pair in SceneNames)
                {
                    if (pair.Value == sceneName) { id = pair.Key; return true; }
                }
            }

            id = GameSceneId.Boot;
            return false;
        }
    }

    /// <summary>卡牌所在分区。策划书 7.1。</summary>
    public enum CardZone
    {
        Hand = 0,        // 手牌

        // 保留枚举值，兼容旧数据和旧调用；按当前设计不再使用抽牌堆。
        // 新代码不要往 DrawPile 放牌，也不要依赖抽牌/洗牌流程。
        DrawPile = 1,

        // 保留枚举值，兼容旧数据和旧调用；当前设计弃牌 = 直接删除 CardInstance。
        // 新代码不要把弃牌放进 DiscardPile；旧实现暂时仍会放入，待后续统一删除。
        DiscardPile = 2,

        Backpack = 3,    // 背包（装备后从手牌移入）

        // 事件临时行动牌；保留。
        // 事件结束/换模块时按当前设计应删除，不再转入 DiscardPile。
        Temporary = 4,

        /// <summary>
        /// 摆在牌桌上、**还能被拿走 / 取回**的牌（结算候选、刚拖进槽位还没确认的回应牌）。
        /// ★ 不在 GameState 的分区里：由事件系统的牌桌桶持有（见 EventSystem.TableCards）。
        /// </summary>
        Pickable = 5,

        /// <summary>
        /// 摆在牌桌上、**已经定死、只作记录**的牌（节点牌、确认出牌之后的回应牌）。
        /// ★ 同样不在 GameState 的分区里。
        /// </summary>
        Table = 6,

        /// <summary>设施仓库。</summary>
        Storage = 7,

        /// <summary>工作台九宫格。</summary>
        Workbench = 8,

        /// <summary>火炉待燃槽位。</summary>
        Stove = 9
    }

    /// <summary>卡牌大类。策划书 7.1 的六类 + 战斗牌。</summary>
    /// <summary>
    /// 卡牌大类。
    /// ★ id 命名约定（CardData.Id 一律带前缀，一眼就能看出牌是什么类型）：
    ///     <c>EVT-xxx</c> 事件牌　　<c>ITM-xxx</c> 物品牌　　<c>ACT-xxx</c> 行动牌
    ///     <c>CMB-xxx</c> 战斗牌　　<c>EQP-xxx</c> 装备牌　　<c>CHR-xxx</c> 人物牌
    ///     <c>LOC-xxx</c> 地点牌　　<c>EFT-xxx</c> 效果牌
    /// </summary>
    public enum CardKind
    {
        Event = 0,      // 事件牌 —— id 前缀 EVT-（★ 不算手牌，用于弹窗与下车判定）
        Item = 1,       // 物品牌 —— id 前缀 ITM-（外出行动时作为手牌）
        Action = 2,     // 行动牌 —— id 前缀 ACT-（遇事件时系统插入手牌，事件结束丢弃）
        Combat = 3,     // 战斗牌 —— id 前缀 CMB-（进战斗牌桌时按装备发入）
        Equipment = 4,  // 装备牌 —— id 前缀 EQP-（装备时移入背包，角色卡上加标签条）
        Character = 5,  // 人物牌 —— id 前缀 CHR-（角色/NPC，外出时作为"棋子"）
        Location = 6,   // 地点牌 —— id 前缀 LOC-（翻开表示"这是什么地方"）
        Effect = 7      // 效果牌 —— id 前缀 EFT-（buff/debuff）
    }

    /// <summary>
    /// 内置资源的 id（**字符串**）。
    ///
    /// ★ 为什么不用 enum：加一种新资源如果要改 enum 就得重新编译，
    ///   而资源这种东西注定会不断追加。所以对外统一用字符串 id ——
    ///   以后加「硫磺」只要在 `PcgResource.asset` 的 rules 里填 `sulfur` 就行，不动代码。
    ///
    /// ★ 这里只是「常用那几个」的常量，**不是白名单**：你用任何没登记过的字符串都照样能跑。
    /// ★ id 一旦定下来别改 —— 存档、离线预览脚本、事件配置都按 id 对齐。
    /// </summary>
    public static class ResourceIds
    {
        /// <summary>枯木 —— 徒手能捡，开局的第一把火</summary>
        public const string Wood = "wood";
        /// <summary>地衣苔藓 —— 苔原上的食物，驯鹿也吃它</summary>
        public const string Lichen = "lichen";
        /// <summary>石头 —— 唯一稳定的石料，全图不到 2%</summary>
        public const string Stone = "stone";
        /// <summary>泥炭 —— 冻沼里挖出来的燃料，手就能挖，比枯木耐烧</summary>
        public const string Peat = "peat";
        /// <summary>煤 —— 古代森林 + 地质活动才成煤。要镐，比泥炭耐烧得多</summary>
        public const string Coal = "coal";
        /// <summary>鱼 —— 只有靠水的格子有</summary>
        public const string Fish = "fish";
        /// <summary>猎物 —— 森林深处的动物，给肉和皮毛</summary>
        public const string Game = "game";
    }
}
