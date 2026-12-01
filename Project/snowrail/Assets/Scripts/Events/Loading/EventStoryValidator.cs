// =============================================================================
// EventStoryValidator.cs - 剧情 JSON 的跨引用校验（载入时跑一次）
//
// 【和 Loader 的分工】
//   Loader    ：字段类型、kind 取值、枚举名 —— "这行 JSON 写得对不对"
//   Validator ：引用的东西存不存在、规则自洽不自洽 —— "这份剧情跑得起来吗"
//   分开之后，Validator 的每条报错都能用"内容作者能看懂"的话写出来。
//
// 【为什么必须有】放弃 .asset 之后，"编译期检查"没有了。
//   下面这些错误如果不在载入时报，就只会在运行时表现成"这条路永远走不到"
//   "发奖发不出来""事件卡在半路"，而且没有任何提示。
//
// 【错误 vs 提示】
//   Error   ：这份剧情不能跑（目标模块不存在、卡牌不存在、变量没声明……）→ 整份丢弃
//   Warning ：能跑，但很可能是配错了（不可达模块、权重为 0、兜底出口还有别的路）
//
// 【P0 阶段不做的事】
//   表达式语法检查（`when` / 条件里的括号、运算符）要等 P1 的 EventExpression，
//   这之前只查"变量有没有声明"，不查表达式写得对不对。
// =============================================================================
using System;
using System.Collections.Generic;
using Snowrail.Core;
using Snowrail.Exploration;

namespace Snowrail.Events
{
    /// <summary>校验结果：致命错误 + 提醒。</summary>
    public sealed class ValidationReport
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();

        /// <summary>没有 Error 就算可跑（Warning 不影响载入）。</summary>
        public bool IsValid => Errors.Count == 0;

        public int Total => Errors.Count + Warnings.Count;

        public void Error(string message)
        {
            if (!string.IsNullOrEmpty(message)) Errors.Add(message);
        }

        public void Warning(string message)
        {
            if (!string.IsNullOrEmpty(message)) Warnings.Add(message);
        }

        /// <summary>给日志用的一行摘要。</summary>
        public string Describe()
        {
            if (Total == 0) return "校验通过。";
            return $"校验发现 {Errors.Count} 个错误、{Warnings.Count} 个提醒。";
        }
    }

    /// <summary>把一份剧情通读一遍，查所有跨引用的东西。</summary>
    public static class EventStoryValidator
    {
        /// <summary>
        /// 校验一份剧情。
        /// </summary>
        /// <param name="story">已经解析好的剧情（Loader 的产物）。</param>
        /// <param name="cards">卡牌索引；为 null 时跳过"卡牌 id 是否存在"的检查（并给一条提示）。</param>
        public static ValidationReport Validate(EventStory story, CardCatalog cards)
        {
            var report = new ValidationReport();
            if (story == null)
            {
                report.Error("剧情是空的。");
                return report;
            }

            string at = $"剧情「{story.DisplayNameOrId}」";
            if (cards == null)
                report.Warning($"{at}：没有提供 CardCatalog，卡牌 id 都跳过了存在性检查。");

            ValidateModuleIds(story, at, report);
            ValidateEntry(story, at, report);
            ValidateRollingWeight(story, at, report);
            ValidateGeography(story, at, report);
            ValidateSfxTable(story, at, report);

            for (int i = 0; i < story.Modules.Count; i++)
            {
                EventModule module = story.Modules[i];
                if (module == null) continue;

                string mw = $"{at} → 模块 {module.Id}「{module.DisplayName}」";
                ValidateModule(story, module, mw, cards, report);
                if(module is ResponseDemand guarded) ValidateCondition(guarded.ResponseCondition, mw + ".responseCondition", report);
            }

            ValidateReachability(story, at, report);
            ValidateCycles(story, at, report);

            return report;
        }

        // =====================================================================
        //  id / 入口
        // =====================================================================

        private static void ValidateSfxTable(EventStory story, string at, ValidationReport report)
        {
            if (story.Sfx == null) return;

            var seen = new HashSet<string>();
            for (int i = 0; i < story.Sfx.Count; i++)
            {
                string cue = story.Sfx[i];
                if (string.IsNullOrWhiteSpace(cue))
                {
                    report.Error($"{at}.sfx[{i}]：cue id 不能为空。");
                    continue;
                }
                if (!seen.Add(cue))
                    report.Warning($"{at}.sfx[{i}]：cue「{cue}」重复，复用同一个 index 即可。");
            }
        }

        private static void ValidateSfxIndex(EventStory story, int index, string where, ValidationReport report)
        {
            if (index < 0) return;
            if (story.Sfx == null || index >= story.Sfx.Count)
            {
                int count = story.Sfx != null ? story.Sfx.Count : 0;
                report.Error($"{where}.sfxIndex：{index} 越界，本剧情 sfx 只有 {count} 项。");
                return;
            }
            if (string.IsNullOrWhiteSpace(story.Sfx[index]))
                report.Error($"{where}.sfxIndex：{index} 指向空 cue。");
        }

        private static void ValidateModuleIds(EventStory story, string at, ValidationReport report)
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < story.Modules.Count; i++)
            {
                EventModule module = story.Modules[i];
                if (module == null)
                {
                    report.Error($"{at} → modules[{i}]：空引用。");
                    continue;
                }

                if (string.IsNullOrEmpty(module.Id))
                {
                    report.Error($"{at} → modules[{i}]：缺少 id（如 NOD-bush-find）。");
                }
                else if (module.Id == ModuleExit.EndModuleId)
                {
                    report.Error($"{at}：模块 id 不能使用保留伪 id {ModuleExit.EndModuleId}。");
                }
                else if (!seen.Add(module.Id))
                {
                    report.Error($"{at}：模块 id {module.Id} 重复（出口会指到先出现的那个）。");
                }
            }
        }

        private static void ValidateEntry(EventStory story, string at, ValidationReport report)
        {
            if (string.IsNullOrEmpty(story.EntryModuleId))
            {
                report.Error($"{at}：没有配置 entryModuleId。");
                return;
            }

            if (story.FindModule(story.EntryModuleId) == null)
            {
                report.Error($"{at}：entryModuleId = {story.EntryModuleId}，但没有任何模块用这个 id。");
                return;
            }

            // ★ 入口必须是 node：事件列表拿"入口模块出示的牌"当封面（EventSystem.EntryCardOf），
            //   入口是 demand / settlement 时封面为空，牌堆上就是一张白牌。
            if (!(story.Entry is EventNode))
                report.Error($"{at}：入口模块 {story.EntryModuleId} 不是 node 模块。" +
                             "（事件列表用入口出示的牌做封面，入口必须是事件节点）");
        }

        // =====================================================================
        //  出现权重
        // =====================================================================

        /// <summary>系数超过这个值只提醒，不阻断（作者可能真想要夸张的偏向）。</summary>
        private const float AdvisedMaxFactor = 10f;

        private static void ValidateRollingWeight(EventStory story, string at, ValidationReport report)
        {
            EventRollingWeight weight = story.RollingWeight;
            if (weight == null)
            {
                report.Error($"{at}：rollingWeight 为空。");
                return;
            }

            if (!weight.Present) return;   // 没写 = 全 1，合法

            WarnIfTooLarge(weight.Base, $"{at} → rollingWeight.base", report);

            foreach (KeyValuePair<RegionType, float> pair in weight.Regions)
                WarnIfTooLarge(pair.Value, $"{at} → rollingWeight.regions[{pair.Key}]", report);
            foreach (KeyValuePair<EventTimeOfDay, float> pair in weight.Times)
                WarnIfTooLarge(pair.Value, $"{at} → rollingWeight.times[{pair.Key}]", report);
            foreach (KeyValuePair<WeatherType, float> pair in weight.Weathers)
                WarnIfTooLarge(pair.Value, $"{at} → rollingWeight.weathers[{pair.Key}]", report);

            if (weight.IsAllDefault)
                report.Warning($"{at}：rollingWeight 段写了但全是默认值（等于没配）。");

            if (!HasAnyPositiveCombination(weight))
                report.Warning($"{at}：四维乘积恒为 0 → 永远摇不到" +
                               "（若 base = 0 是有意的“只靠指定发布”，可忽略）。");
        }

        private static void ValidateGeography(EventStory story, string at, ValidationReport report)
        {
            EventGeographyConstraint geography = story.Geography;
            if (geography == null) return;
            bool expedition = string.Equals(geography.MapType, "Expedition", StringComparison.OrdinalIgnoreCase);
            bool sandbox = string.Equals(geography.MapType, "Sandbox", StringComparison.OrdinalIgnoreCase);
            if (!expedition && !sandbox)
                report.Error($"{at}：geography.mapType 必须是 Expedition 或 Sandbox。");
            if (geography.RequiredPropRadius < 0f || float.IsNaN(geography.RequiredPropRadius) ||
                float.IsInfinity(geography.RequiredPropRadius))
                report.Error($"{at}：geography.requiredPropRadius 必须是有限的非负数。");
            if (expedition)
            {
                ValidateGeographyEnumValues(geography.AllowedBiomes, typeof(ExpeditionBiome), at + ".geography.allowedBiomes", report);
                ValidateGeographyStrings(geography.AllowedLandmarkKinds,
                    new[] { "Camp", "Tower", "Ruins", "Chapel", "Depot", "Beacon", "HotSpringCamp",
                        "AbandonedRailcar", "AvalancheDeposit", "IceCave", "BunkerEntrance" },
                    at + ".geography.allowedLandmarkKinds", report);
                ValidateGeographyEnumValues(geography.RequiredPropKinds, typeof(ExpeditionPropKind), at + ".geography.requiredPropKinds", report);
                if (!string.IsNullOrEmpty(geography.RequiredFeature) &&
                    (!Enum.TryParse(geography.RequiredFeature, true, out ExpeditionFeatureKind feature) ||
                     !Enum.IsDefined(typeof(ExpeditionFeatureKind), feature)))
                    report.Error($"{at}：geography.requiredFeature 不是有效地形特征。");
            }
            else if ((geography.AllowedBiomes != null && geography.AllowedBiomes.Length > 0) ||
                     (geography.AllowedLandmarkKinds != null && geography.AllowedLandmarkKinds.Length > 0) ||
                     (geography.RequiredPropKinds != null && geography.RequiredPropKinds.Length > 0) ||
                     !string.IsNullOrEmpty(geography.RequiredFeature) || geography.RequiresContext)
            {
                report.Error($"{at}：当前沙盘候选由 SandboxEventRules 判定，不能配置探险专用的地形、地标或道具字段。");
            }
        }

        private static void ValidateGeographyEnumValues(string[] values, Type enumType, string where, ValidationReport report)
        {
            if (values == null) return;
            for (int i = 0; i < values.Length; i++)
            {
                bool valid = Enum.TryParse(enumType, values[i], true, out object parsed) &&
                             Enum.IsDefined(enumType, parsed);
                if (valid && enumType == typeof(ExpeditionBiome))
                {
                    ExpeditionBiome biome = (ExpeditionBiome)parsed;
                    valid = biome != ExpeditionBiome.Unknown && biome != ExpeditionBiome.Water;
                }
                if (!valid)
                    report.Error($"{where}[{i}]「{values[i]}」不是有效的 {enumType.Name}。");
            }
        }

        private static void ValidateGeographyStrings(string[] values, string[] allowed, string where, ValidationReport report)
        {
            if (values == null) return;
            for (int i = 0; i < values.Length; i++)
            {
                bool found = false;
                for (int j = 0; j < allowed.Length; j++)
                    if (string.Equals(values[i], allowed[j], StringComparison.OrdinalIgnoreCase)) found = true;
                if (!found) report.Error($"{where}[{i}]「{values[i]}」不是有效地标类型。");
            }
        }

        private static void WarnIfTooLarge(float value, string where, ValidationReport report)
        {
            if (value > AdvisedMaxFactor)
                report.Warning($"{where}：系数 {value} 偏大（建议 0.1~5），相乘后容易失控。");
        }

        /// <summary>遍历 区域 × 时段 × 天气（9×2×8 = 144），看是否存在权重 &gt; 0 的组合。</summary>
        private static bool HasAnyPositiveCombination(EventRollingWeight weight)
        {
            if (!(weight.Base > 0f)) return false;

            foreach (RegionType region in Enum.GetValues(typeof(RegionType)))
            {
                if (!(weight.RegionFactor(region) > 0f)) continue;

                foreach (EventTimeOfDay time in Enum.GetValues(typeof(EventTimeOfDay)))
                {
                    if (!(weight.TimeFactor(time) > 0f)) continue;

                    foreach (WeatherType weather in Enum.GetValues(typeof(WeatherType)))
                    {
                        if (weight.WeatherFactor(weather) > 0f) return true;
                    }
                }
            }

            return false;
        }

        // =====================================================================
        //  单个模块
        // =====================================================================

        private static void ValidateModule(EventStory story, EventModule module, string where,
                                           CardCatalog cards, ValidationReport report)
        {
            switch (module)
            {
                case EventNode node:
                    ValidateNode(node, where, cards, report);
                    break;

                case ResponseDemand demand:
                    ValidateSlots(demand, where, cards, report);
                    break;

                case Settlement settlement:
                    ValidateOffers(settlement, where, cards, report);
                    break;
            }

            ValidateEffects(module.OnEnter, where + ".onEnter", story, module, report);
            ValidateEffects(module.OnResolve, where + ".onResolve", story, module, report);
            ValidateExits(story, module, where, report);
        }

        private static void ValidateNode(EventNode node, string where, CardCatalog cards, ValidationReport report)
        {
            if (!node.HasCard)
            {
                report.Warning($"{where}：事件节点没有配 card（纯文字节点），牌桌可能画不出这一格。");
                return;
            }

            if (cards == null) return;

            CardData card = cards.Find(node.Card);
            if (card == null)
            {
                report.Error($"{where}.card：卡牌 id「{node.Card}」不在 CardCatalog 里（改完牌记得重建索引）。");
                return;
            }

            if (card.Kind != CardKind.Event)
                report.Warning($"{where}.card：「{node.Card}」的 Kind 是 {card.Kind}，不是 Event。");
        }

        /// <summary>
        /// 临时行动牌：只认模块自己写的 `tempCards`（没有全局池）。
        /// · 每个 id 必须在 CardCatalog
        /// · 不写只给 Warning（这个模块不会插临时牌，玩家只能用自己手牌）
        /// </summary>
        private static void ValidateTempCards(ResponseDemand demand, string where, CardCatalog cards, ValidationReport report)
        {
            if (demand.TempCards.Count == 0 && demand.TempCardRules.Count == 0)
            {
                report.Warning($"{where}：没写 tempCards —— 进这个模块不会插任何临时行动牌（不再有全局池兜底）。");
            }

            var seen = new HashSet<string>();
            for (int i = 0; i < demand.TempCards.Count; i++)
            {
                string cardId = demand.TempCards[i];
                if (string.IsNullOrEmpty(cardId))
                {
                    report.Error($"{where}.tempCards[{i}]：空字符串。");
                    continue;
                }
                if (!seen.Add(cardId))
                    report.Warning($"{where}.tempCards[{i}]：卡牌「{cardId}」写了兩遍。");
                if (cards != null && cards.Find(cardId) == null)
                    report.Error($"{where}.tempCards[{i}]：卡牌 id「{cardId}」不在 CardCatalog 里（改完牌记得重建 索引）。");
            }
            for (int i = 0; i < demand.TempCardRules.Count; i++)
            {
                var rule = demand.TempCardRules[i];
                string at = $"{where}.tempCardRules[{i}]";
                if (rule == null || string.IsNullOrWhiteSpace(rule.Card) || string.IsNullOrWhiteSpace(rule.Condition))
                {
                    report.Error($"{at}：card 和 when 都不能为空。");
                    continue;
                }
                if (!seen.Add(rule.Card)) report.Warning($"{at}：重复临时牌 {rule.Card}。");
                ValidateCondition(rule.Condition, at + ".when", report);
                if (cards != null && (cards.Find(rule.Card) == null || cards.Find(rule.Card).Kind != CardKind.Action))
                    report.Error($"{at}：{rule.Card} 必须是索引中的行动牌。");
            }
            var returned = new HashSet<string>();
            foreach (string id in demand.ReturnCards)
            {
                if (string.IsNullOrWhiteSpace(id) || !returned.Add(id))
                    report.Error($"{where}.returnCards：空或重复的卡牌 id。");
                if (seen.Contains(id)) report.Error($"{where}.returnCards：临时行动牌不能作为借用物品归还。");
                if (cards != null && (cards.Find(id) == null ||
                    (cards.Find(id).Kind != CardKind.Item && cards.Find(id).Kind != CardKind.Equipment)))
                    report.Error($"{where}.returnCards：{id} 必须是索引中的物品或装备。");
                if (!demand.Slots.Exists(slot => slot != null && slot.AcceptsCardIds.Contains(id)))
                    report.Error($"{where}.returnCards：{id} 必须列在回应槽的 acceptsCardIds 中。");
            }
        }

        private static void ValidateSlots(ResponseDemand demand, string where, CardCatalog cards, ValidationReport report)
        {
            ValidateTempCards(demand, where, cards, report);

            if (!demand.HasSlots)
            {
                report.Warning($"{where}：回应需求模块一个槽位都没有 —— 玩家只能空放，这个模块可以直接改成事件节点。");
                return;
            }

            var seenIndex = new HashSet<int>();
            for (int i = 0; i < demand.Slots.Count; i++)
            {
                EventSlot slot = demand.Slots[i];
                if (slot == null)
                {
                    report.Error($"{where}.slots[{i}]：空引用。");
                    continue;
                }

                if (slot.Index != i)
                    report.Error($"{where}.slots[{i}]：index = {slot.Index}，但它在表里是第 {i} 个 —— index 必须等于位置（回应按 index 回填）。");

                if (!seenIndex.Add(slot.Index))
                    report.Error($"{where}.slots[{i}]：index {slot.Index} 重复。");

                if (slot.AcceptsCardIds != null && slot.AcceptsCardIds.Count > 0
                    && slot.AcceptsKinds != null && slot.AcceptsKinds.Count > 0)
                    report.Warning($"{where}.slots[{i}]：同时按 id 和种类限制。两者是「或」，同时填等于放宽而不是收紧。");

                if (cards == null || slot.AcceptsCardIds == null) continue;
                for (int k = 0; k < slot.AcceptsCardIds.Count; k++)
                {
                    string cardId = slot.AcceptsCardIds[k];
                    if (string.IsNullOrEmpty(cardId)) continue;
                    if (cards.Find(cardId) == null)
                        report.Error($"{where}.slots[{i}].acceptsCardIds[{k}]：卡牌 id「{cardId}」不在 CardCatalog 里。");
                }
            }
        }

        private static void ValidateOffers(Settlement settlement, string where, CardCatalog cards, ValidationReport report)
        {
            if (!string.IsNullOrEmpty(settlement.RewardClaimId) && settlement.Offers != null)
                foreach (var offer in settlement.Offers)
                    if (offer != null && (offer.MinPick != offer.CardCount || offer.MaxPick != offer.CardCount) &&
                        !(settlement.Offers.Count == 1 && offer.MinPick == 0 && offer.MaxPick == offer.CardCount && (offer.CardCount == 1 || offer.AllOrNone)))
                        report.Error($"{where}：一次性奖励必须整组领取，避免只拿一部分就永久丢弃余下内容。");
            if (!settlement.HasOffers)
            {
                report.Error($"{where}：结算节点一栏都没有，走进去什么也不会发生。");                return;
            }

            for (int i = 0; i < settlement.Offers.Count; i++)
            {
                SettlementOffer offer = settlement.Offers[i];
                if (offer == null)
                {
                    report.Error($"{where}.offers[{i}]：空引用。");
                    continue;
                }

                string ow = $"{where}.offers[{i}]（{offer.Kind}）";

                if (offer.CardCount == 0)
                {
                    report.Error($"{ow}：cards 是空的。");
                    continue;
                }

                if (offer.MaxPick <= 0)
                    report.Warning($"{ow}：maxPick = {offer.MaxPick}，玩家一张也拿不到，这一栏没有意义。");

                if (cards == null) continue;
                for (int k = 0; k < offer.Cards.Length; k++)
                {
                    string cardId = offer.Cards[k];
                    if (string.IsNullOrEmpty(cardId))
                    {
                        report.Error($"{ow}.cards[{k}]：空字符串。");
                        continue;
                    }
                    if (cards.Find(cardId) == null)
                        report.Error($"{ow}.cards[{k}]：卡牌 id「{cardId}」不在 CardCatalog 里。");
                }
            }
        }

        // =====================================================================
        //  出口
        // =====================================================================

        private static void ValidateExits(EventStory story, EventModule module, string where, ValidationReport report)
        {
            if (!module.HasExits)
            {
                report.Error($"{where}.exits：每个模块至少一条出口；结束写 to:\"END-end\"。");
                return;
            }

            bool hasUnconditional = false;
            bool hasPositiveWeight = false;

            for (int i = 0; i < module.Exits.Count; i++)
            {
                ModuleExit exit = module.Exits[i];
                if (exit == null)
                {
                    report.Error($"{where}.exits[{i}]：空引用。");
                    continue;
                }

                string ew = $"{where}.exits[{i}]";
                string to = exit.ToModuleId;

                if (string.IsNullOrEmpty(to))
                {
                    report.Error($"{ew}.to：不能为空；结束写 \"END-end\"。");
                }
                else if (to != ModuleExit.EndModuleId && story.FindModule(to) == null)
                {
                    report.Error($"{ew}.to：目标模块 {to} 不存在。");
                }

                if (!exit.HasCondition) hasUnconditional = true;
                if (exit.Weight > 0f) hasPositiveWeight = true;
                else report.Warning($"{ew}：weight = {exit.Weight}，这条出口实际上不会被随机选中。");

                ValidateCondition(exit.Condition, ew + ".when", report);
                ValidateEffects(exit.OnTake, ew + ".onTake", story, module, report);
            }

            if (!hasPositiveWeight)
                report.Error($"{where}：所有出口 weight <= 0，永远没有可走的路。");

            if (!hasUnconditional)
                report.Warning($"{where}：所有出口都带条件；条件都不成立时会 Error 并强制结束。");
        }

        // =====================================================================
        //  条件表达式（只查语法，不求值——值要等运行时才有）
        // =====================================================================

        private static void ValidateCondition(string condition, string where, ValidationReport report)
        {
            if (string.IsNullOrWhiteSpace(condition)) return;

            EventExpression expression = EventExpressionCache.Get(condition, out string error);
            if (expression == null)
            {
                report.Error($"{where}：条件“{condition}”语法错 —— {error}");
                return;
            }

            // C2：引用了还没接入的全局 key ⇒ 恒不成立。不阻断载入（允许先写内容后接系统），但绝不静默。
            for (int i = 0; i < expression.Paths.Count; i++)
            {
                string path = expression.Paths[i];
                if (path == null) continue;

                // g.xxx —— 世界快照
                if (path.StartsWith("g.", StringComparison.Ordinal))
                {
                    string key = path.Substring(2);
                    if (!EventExpression.IsKnownGlobalKey(key))
                        report.Warning($"{where}：条件里的 {path} 还没接入 —— 这条条件现在恒不成立。");
                    continue;
                }

                // char.xxx —— 角色数值（与写侧共用 EventStateTargets 白名单）
                if (EventStateTargets.IsStateKey(path) && !EventStateTargets.TryResolve(path, out _))
                {
                    report.Warning($"{where}：条件里的 {path} 不是已接入的角色字段" +
                                   $"（可用：{EventStateTargets.DescribeFields()}）—— 这条条件现在恒不成立。");
                }
            }
        }

        // =====================================================================
        //  效果（唯一允许写状态的地方）
        // =====================================================================
        private static void ValidateEffects(List<EventEffect> effects, string where,
                                            EventStory story, EventModule module, ValidationReport report)
        {
            if (effects == null || effects.Count == 0) return;

            int applyTimeCount = 0;
            bool isEntryOnEnter = ReferenceEquals(module, story.Entry)
                               && where.EndsWith(".onEnter", StringComparison.Ordinal);

            for (int i = 0; i < effects.Count; i++)
            {
                EventEffect effect = effects[i];
                if (effect == null)
                {
                    report.Error($"{where}[{i}]：空引用。");
                    continue;
                }

                string ew = $"{where}[{i}]";
                ValidateCondition(effect.Condition, ew + ".when", report);

                if (effect.HasSfx)
                {
                    if (effect.HasKey || effect.HasApplyTime ||
                        !string.IsNullOrEmpty(effect.Op) || effect.Value != null)
                    {
                        report.Error($"{ew}：sfxIndex 不能和 set/op/value/applyTime 同条。");
                    }
                    ValidateSfxIndex(story, effect.SfxIndex, ew, report);
                    continue;
                }

                if (effect.HasApplyTime)
                {
                    applyTimeCount++;
                    if (applyTimeCount > 1)
                        report.Error($"{ew}：同一效果数组最多一条 applyTime。");
                    if (effect.HasKey || !string.IsNullOrEmpty(effect.Op) || effect.Value != null)
                        report.Error($"{ew}：applyTime 不能和 set/op/value 同条。");
                    ValidateApplyTime(effect.ApplyTime, ew, story, module, isEntryOnEnter, report);
                    continue;
                }

                string key = effect.Key;
                if (string.IsNullOrEmpty(key)) continue;   // Loader 已经报过

                // ★ char.* 是第一类目标：必须先分流，
                //   否则会被下面「必须以 story. / module. 开头」误报成前缀错误。
                if (EventStatusEffects.IsKey(key))
                {
                    if (!EventStatusEffects.Validate(effect, out string invalidStatus)) report.Error(ew + ": " + invalidStatus);
                    continue;
                }
                if (EventInventoryEffects.IsKey(key))
                {
                    if (!EventInventoryEffects.Validate(effect, out string invalid)) report.Error(ew + ": " + invalid);
                    continue;
                }
                if (EventStateTargets.IsStateKey(key))
                {
                    ValidateStateEffect(effect, ew, report);
                    continue;
                }

                if (!TrySplitScope(key, out bool isStory, out string name))
                {
                    report.Error($"{ew}.set：必须以 story. / module. / char. 开头（实际「{key}」）。");
                    continue;
                }

                VarSet table = isStory ? story.Vars : module.Vars;
                string scopeText = isStory ? "剧情级" : "模块级";

                if (!table.Contains(name))
                {
                    report.Error($"{ew}.set：{scopeText}变量「{name}」没有声明" +
                                 (isStory ? "（请加到剧情的 varsInt / varsStr 里）" : "（请加到本模块的 varsInt / varsStr 里）") + "。");
                    continue;
                }

                bool isInt = table.Int.ContainsKey(name);
                string op = string.IsNullOrEmpty(effect.Op) ? "set" : effect.Op;
                if (op != "set" && op != "add")
                {
                    report.Error($"{ew}.op：只支持 set / add（实际「{effect.Op}」）。");
                    continue;
                }
                if (op == "add" && !isInt)
                {
                    report.Error($"{ew}.op：字符串变量不能 add。");
                    continue;
                }

                // 类型一致性：value 是数字/bool 就不能写进字符串表，反之亦然
                bool valueIsNumeric = IsNumericOrBool(effect.Value);
                if (isInt && !valueIsNumeric)
                    report.Error($"{ew}：变量「{name}」是整数类型，但 value 写的是字符串。");
                else if (!isInt && effect.Value != null && valueIsNumeric)
                    report.Error($"{ew}：变量「{name}」是字符串类型，但 value 写的是数字/布尔。");
            }
        }

        private static void ValidateApplyTime(string path, string ew, EventStory story, EventModule module,
                                              bool isEntryOnEnter, ValidationReport report)
        {
            if (string.IsNullOrEmpty(path))
            {
                report.Error($"{ew}.applyTime：不能为空。");
                return;
            }

            if (!TrySplitScope(path, out bool isStory, out string name))
            {
                report.Error($"{ew}.applyTime：必须以 story. / module. 开头（实际「{path}」）。");
                return;
            }

            VarSet table = isStory ? story.Vars : module.Vars;
            string scopeText = isStory ? "剧情级" : "模块级";
            if (!table.Contains(name))
            {
                report.Error($"{ew}.applyTime：{scopeText}变量「{name}」没有声明" +
                             (isStory ? "（请加到剧情的 varsInt 里）" : "（请加到本模块的 varsInt 里）") + "。");
                return;
            }

            if (!table.Int.ContainsKey(name))
            {
                report.Error($"{ew}.applyTime：缓冲区「{path}」不是 int 变量。");
                return;
            }

            if (isEntryOnEnter)
                report.Error($"{ew}.applyTime：入口模块的 onEnter 不能推进时间。");
        }

        /// <summary>
        /// char.* 的三项校验：字段名 / op / value。
        /// ★ 三处都与 EventStateTargets 共用同一份定义，避免"校验放行、运行时认不出"。
        /// </summary>
        private static void ValidateStateEffect(EventEffect effect, string ew, ValidationReport report)
        {
            if (!EventStateTargets.TryResolve(effect.Key, out _))
            {
                report.Error($"{ew}.set：char. 后面只能是 {EventStateTargets.DescribeFields()}" +
                             $"（实际「{effect.Key}」）。");
                return;
            }

            if (!EventStateTargets.TryParseOp(effect.Op, out _))
            {
                report.Error($"{ew}.op：只支持 set / add（实际「{effect.Op}」）。");
                return;
            }

            // value 缺失 / 类型不支持时 Loader 已经报过，这里不重复报
            if (effect.Value != null && !EventStateTargets.TryParseInteger(effect.Value, out _))
            {
                report.Error($"{ew}.value：char.* 只接受整数（实际「{effect.Value}」）。");
            }
        }

        private static bool TrySplitScope(string key, out bool isStory, out string name)
        {
            isStory = false;
            name = null;
            if (string.IsNullOrEmpty(key)) return false;

            if (key.StartsWith("story.", StringComparison.Ordinal))
            {
                isStory = true;
                name = key.Substring("story.".Length);
                return name.Length > 0;
            }

            if (key.StartsWith("module.", StringComparison.Ordinal))
            {
                isStory = false;
                name = key.Substring("module.".Length);
                return name.Length > 0;
            }

            return false;
        }

        private static bool IsNumericOrBool(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            if (bool.TryParse(value, out _)) return true;
            return int.TryParse(value, System.Globalization.NumberStyles.Integer,
                                System.Globalization.CultureInfo.InvariantCulture, out _);
        }

        // =====================================================================
        //  可达性 / 环
        // =====================================================================

        /// <summary>从入口走不到的模块 → 多半是删了连线没删模块。</summary>
        private static void ValidateReachability(EventStory story, string at, ValidationReport report)
        {
            EventModule entry = story.Entry;
            if (entry == null) return;   // 入口错已经在 ValidateEntry 报过

            var reached = new HashSet<string>();
            var queue = new Queue<string>();
            bool reachedEnd = false;
            queue.Enqueue(entry.Id);
            reached.Add(entry.Id);

            while (queue.Count > 0)
            {
                EventModule module = story.FindModule(queue.Dequeue());
                if (module == null || module.Exits == null) continue;

                for (int i = 0; i < module.Exits.Count; i++)
                {
                    ModuleExit exit = module.Exits[i];
                    if (exit == null || string.IsNullOrEmpty(exit.ToModuleId)) continue;
                    if (exit.ToModuleId == ModuleExit.EndModuleId)
                    {
                        reachedEnd = true;
                        continue;
                    }
                    if (!reached.Add(exit.ToModuleId)) continue;

                    if (story.FindModule(exit.ToModuleId) != null) queue.Enqueue(exit.ToModuleId);
                }
            }

            if (!reachedEnd)
                report.Error($"{at}：从入口沿 exits 走不到 END-end（忽略条件/权重），剧情没有显式结尾。");

            for (int i = 0; i < story.Modules.Count; i++)
            {
                EventModule module = story.Modules[i];
                if (module == null || string.IsNullOrEmpty(module.Id)) continue;
                if (reached.Contains(module.Id)) continue;

                report.Warning($"{at}：模块 {module.Id}「{module.DisplayName}」从入口走不到（是不是删了连线没删模块？）。");
            }
        }

        /// <summary>图里有环时提醒 maxSteps（回退 / 循环剧情都靠它兜住）。</summary>
        private static void ValidateCycles(EventStory story, string at, ValidationReport report)
        {
            var state = new Dictionary<string, int>();   // 0 未访问 / 1 栈中 / 2 完成
            var path = new List<string>();
            var cycleNodes = new SortedSet<string>();

            for (int i = 0; i < story.Modules.Count; i++)
            {
                EventModule module = story.Modules[i];
                if (module == null || string.IsNullOrEmpty(module.Id)) continue;
                Walk(story, module.Id, state, path, cycleNodes);
            }

            if (cycleNodes.Count == 0) return;

            int maxSteps = 0;
            story.Vars.TryGetInt("maxSteps", out maxSteps);

            string ids = string.Join(",", cycleNodes);
            if (maxSteps > 0)
                report.Warning($"{at}：剧情里有环（涉及模块 {ids}），靠 maxSteps = {maxSteps} 兜住，确认这个上限够用。");
            else
                report.Warning($"{at}：剧情里有环（涉及模块 {ids}），但没设 story.varsInt.maxSteps —— 会退回引擎默认值。建议显式写一个。");
        }

        private static void Walk(EventStory story, string id, Dictionary<string, int> state,
                                 List<string> path, SortedSet<string> cycleNodes)
        {
            state.TryGetValue(id, out int st);
            if (st == 2) return;

            if (st == 1)
            {
                // 回边：把栈里从 id 开始的那一段全标成环
                int from = path.IndexOf(id);
                if (from >= 0)
                {
                    for (int i = from; i < path.Count; i++) cycleNodes.Add(path[i]);
                }
                return;
            }

            state[id] = 1;
            path.Add(id);

            EventModule module = story.FindModule(id);
            if (module != null && module.Exits != null)
            {
                for (int i = 0; i < module.Exits.Count; i++)
                {
                    ModuleExit exit = module.Exits[i];
                    if (exit == null || string.IsNullOrEmpty(exit.ToModuleId)) continue;
                    if (story.FindModule(exit.ToModuleId) == null) continue;
                    Walk(story, exit.ToModuleId, state, path, cycleNodes);
                }
            }

            path.RemoveAt(path.Count - 1);
            state[id] = 2;
        }
    }
}
