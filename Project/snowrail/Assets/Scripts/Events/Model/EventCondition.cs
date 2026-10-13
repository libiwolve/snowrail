// =============================================================================
// EventCondition.cs - T10 事件图的一个"条件"（纯数据 + 纯判定）
//
// 【是什么】一根箭头（EventEdge）只有在条件满足时才存在。条件可以看：
//   区域 / 地形 / 天气 / 时刻 / 队伍是否有伤 / 持不持有某张牌。
//
// 【为什么单独一个文件】条件求值是整个事件图里最容易出 bug 的地方（写反一个
//   大于号，整条链的走向就全变了）。所以它必须是**纯函数**：
//   不碰 UnityEngine，不开 Unity 就能被 dotnet 编译、真跑断言。
//   这是 TimeCurve.md:228-235 立下的纪律（时间曲线就是这么做的）。
//
// 【怎么加一个新条件】在这里加一个 enum 值 + 在 EventEvaluator 里加一个 case，
//   两处都改，别只改一处（漏改会让新条件恒为 false，且不报错）。
// =============================================================================
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>条件看哪个维度。</summary>
    public enum EventConditionKind
    {
        /// <summary>恒真。给"总是出现"的箭头用，比留空更好读。</summary>
        Always = 0,

        /// <summary>现在处于哪个区域。比较 <see cref="EventCondition.Region"/>。</summary>
        Region = 1,

        /// <summary>脚下的地形。比较 <see cref="EventCondition.Terrain"/>。</summary>
        Terrain = 2,

        /// <summary>天气。比较 <see cref="EventCondition.Weather"/>。</summary>
        Weather = 3,

        /// <summary>游戏时刻在 [<see cref="EventCondition.HourFrom"/>, <see cref="EventCondition.HourTo"/>) 内。支持跨零点（from &gt; to）。</summary>
        HourBetween = 4,

        /// <summary>队伍里是否有人带伤。比较 <see cref="EventCondition.BoolValue"/>。</summary>
        AnyCharacterInjured = 5,

        /// <summary>队伍里有没有这个人。比较 <see cref="EventCondition.CharacterId"/>。</summary>
        HasCharacter = 6,

        /// <summary>手上有没有这张牌。比较 <see cref="EventCondition.CardId"/>。</summary>
        HasCardInHand = 7,

        /// <summary>列车耐久是否低于 <see cref="EventCondition.NumberValue"/>。</summary>
        TrainDurabilityBelow = 8,

        /// <summary>当前受控角色的体温是否低于 <see cref="EventCondition.NumberValue"/>。</summary>
        BodyTemperatureBelow = 9,
    }

    /// <summary>
    /// 一个条件。用哪个字段取决于 <see cref="Kind"/>，用不到的字段会被忽略。
    /// 这是刻意的扁平结构：Unity 的 Inspector 不能序列化多态，扁平 = 策划能直接配。
    /// </summary>
    [System.Serializable]
    public sealed class EventCondition
    {
        public EventConditionKind Kind = EventConditionKind.Always;

        /// <summary>条件为真时是否需要取反（"不是夜晚"就写 Weather=Clear + Negate）。</summary>
        public bool Negate;

        // ── 按 Kind 取用，用不到的留默认值 ──────────────────────────────
        //  ★ 这里用的是 Core 枚举的真实默认值，不是 "None"——RegionType/TerrainType/
        //    WeatherType 都没有 None 这个成员（见 Core/GameEnums.cs）。
        //    代价：忽略这三个字段的 Kind 会带一个"看起来像真值"的默认（Unassigned /
        //    Snowfield / Clear）。所以求值器**必须严格按 Kind 分支**，不能"顺手看一眼
        //    枚举值"，否则 Always 条件会被误判。
        public RegionType Region = RegionType.Unassigned;
        public TerrainType Terrain = TerrainType.Snowfield;
        public WeatherType Weather = WeatherType.Clear;
        public float HourFrom;
        public float HourTo = 24f;
        public string CharacterId;
        public string CardId;
        public bool BoolValue = true;
        public float NumberValue;

        public static EventCondition AlwaysTrue()
        {
            return new EventCondition { Kind = EventConditionKind.Always };
        }
    }

    /// <summary>
    /// 求值时能看到的全部"世界状态"。由 <see cref="EventEvaluator"/> 的调用方
    /// （<see cref="EventSystem"/>）从 GameState / Services 里采样填好。
    ///
    /// ★ 为什么不让 EventEvaluator 自己去读 GameState：那样它就变成了不纯的函数，
    ///   没开 Unity 就测不了。所有外部依赖都必须从这个结构体进来。
    /// </summary>
    public struct EventContext
    {
        public RegionType Region;
        public TerrainType Terrain;
        public WeatherType Weather;

        /// <summary>0~24 的游戏时刻。</summary>
        public float HourOfDay;

        public bool AnyCharacterInjured;

        /// <summary>队伍成员 id；为 null 表示"没有队伍信息"。</summary>
        public string[] CharacterIds;

        /// <summary>手上所有牌的图纸 id；为 null 表示"没有手牌信息"。</summary>
        public string[] HandCardIds;

        /// <summary>列车耐久。</summary>
        public float TrainDurability;

        /// <summary>当前受控角色的体温。</summary>
        public float BodyTemperature;
    }
}
