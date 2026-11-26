// =============================================================================
// EventStoryLoader.cs - 外部 JSON → EventStory（纯逻辑，只依赖 Newtonsoft）
//
// 【职责边界】这里只做**结构解析**：
//   · JSON 语法对不对
//   · 字段类型对不对（to 必须是整数、cards 必须是字符串数组……）
//   · "kind" 是不是 node / demand / settlement
//   · 枚举名（区域 / 地形 / 卡牌种类）认不认得
//   ★ 跨引用的检查（出口目标存不存在、卡牌 id 在不在 CardCatalog、几个入口、有没有环）
//     不在这里 —— 那是 EventStoryValidator 的事（P0-4）。
//   分开的好处：这一层可以脱离 Unity 单测；配错时报告能精确到"哪个模块的哪个字段"。
//
// 【为什么手工遍历 JObject 而不是 DTO + 反序列化】
//   DTO 的报错只会说"第 N 行反序列化失败"，而这里要报"example_boar → modules[2].exits[0].to"。
//   内容作者才是主要用户，报错必须指到"我该改哪一行"。
//
// 【命名空间】过渡期与模型放一起（Snowrail.Events.Model），
//   否则 EventNode 同时来自 Snowrail.Events（旧）与 Snowrail.Events.Model（新）会产生歧义。
//
// 【两个语法糖】
//   "next": 4            ⇔ "exits": [{ "to": 4 }]   解析后统一成 Exits
//   "varsInt": { ... }   值类型由 JSON 自己描述，true/false 自动转 1/0
// =============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using Snowrail.Core;

namespace Snowrail.Events
{
    /// <summary>把一份剧情 JSON 解析成 <see cref="EventStory"/>。</summary>
    public static class EventStoryLoader
    {
        /// <summary>
        /// 解析一份剧情 JSON。
        /// </summary>
        /// <param name="json">JSON 文本。</param>
        /// <param name="sourceName">来源名（文件名），用于报错定位。</param>
        /// <param name="story">成功时的结果；有任何错误时为 null。</param>
        /// <param name="errors">人话错误列表（可为空表，不会为 null）。</param>
        /// <returns>完全没有错误才返回 true。</returns>
        public static bool TryLoad(string json, string sourceName, out EventStory story, out List<string> errors)
        {
            story = null;
            errors = new List<string>();

            string where = string.IsNullOrEmpty(sourceName) ? "(未命名)" : sourceName;

            if (string.IsNullOrWhiteSpace(json))
            {
                errors.Add($"{where}：内容为空。");
                return false;
            }

            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (Exception ex)
            {
                errors.Add($"{where}：JSON 语法错误 —— {ex.Message}");
                return false;
            }

            var result = new EventStory
            {
                StoryId = Str(root, "storyId", where, errors),
                DisplayName = Str(root, "displayName", where, errors),
                SkipRewardSummary = BoolOpt(root, "skipRewardSummary", where, errors) ?? false,
                RoomBackdrop = (string)root["roomBackdrop"],
                EntryModuleId = Str(root, "entryModuleId", where, errors),
                RollingWeight = ParseRollingWeight(root, where, errors),
                Geography = ParseGeography(root, where, errors),
            };
            RejectLegacyFilterFields(root, where, errors);
            result.Vars = ParseVarSet(root, where, errors);
            result.Sfx = new List<string>(ParseStringArray(root, "sfx", where, errors));

            JArray modules = root["modules"] as JArray;
            if (modules == null)
            {
                errors.Add($"{where}：缺少 modules 数组。");
            }
            else
            {
                for (int i = 0; i < modules.Count; i++)
                {
                    string mw = $"{where} → modules[{i}]";
                    if (!(modules[i] is JObject m))
                    {
                        errors.Add($"{mw}：应该是一个对象。");
                        continue;
                    }

                    EventModule module = ParseModule(m, mw, errors);
                    if (module != null) result.Modules.Add(module);
                }
            }

            if (string.IsNullOrEmpty(result.StoryId))
                errors.Add($"{where}：缺少 storyId（剧情 id，撞了就没法区分）。");

            if (result.Modules.Count == 0)
                errors.Add($"{where}：一个模块都没有。");

            result.RebuildIndex();

            if (errors.Count > 0) return false;

            story = result;
            return true;
        }

        // =====================================================================
        //  模块
        // =====================================================================

        private static EventModule ParseModule(JObject m, string where, List<string> errors)
        {
            string id = Str(m, "id", where, errors);
            if (string.IsNullOrEmpty(id))
                errors.Add($"{where}：缺少 id（如 NOD-bush-find，出口靠它找人）。");

            string kind = (Str(m, "kind", where, errors) ?? string.Empty).Trim().ToLowerInvariant();

            EventModule module;
            switch (kind)
            {
                case "node":
                    module = new EventNode { Card = Str(m, "card", where, errors),
                        Dialogue = Str(m, "dialogue", where, errors),
                        VoiceCue = Str(m, "voiceCue", where, errors),
                        WaitForContinue = BoolOpt(m, "waitForContinue", where, errors) ?? false };
                    break;

                case "demand":
                    module = new ResponseDemand
                    {
                        Slots = ParseSlots(m, where, errors),
                        TempCards = new List<string>(ParseStringArray(m, "tempCards", where, errors)),
                        TempCardRules = ParseTempCardRules(m, where, errors),
                        ReturnCards = new List<string>(ParseStringArray(m, "returnCards", where, errors)),
                        ResponseCondition = (string)m["responseCondition"],
                        ResponseFailure = (string)m["responseFailure"],
                    };
                    break;

                case "settlement":
                    module = new Settlement { Offers = ParseOffers(m, where, errors),
                        RewardClaimId = Str(m, "rewardClaimId", where, errors) };
                    break;

                default:
                    errors.Add($"{where}：kind 只能是 node / demand / settlement（实际「{kind}」）。");
                    return null;
            }

            module.Id = id;
            module.Label = Str(m, "label", where, errors);
            module.Vars = ParseVarSet(m, where, errors);

            if (m["timeCostMinutes"] != null)
                errors.Add($"{where}.timeCostMinutes：字段已删除；进入耗时改用 onEnter 的 buffer + applyTime。");
            module.OnEnter = ParseEffects(m["onEnter"] as JArray, where + ".onEnter", errors);
            module.OnResolve = ParseEffects(m["onResolve"] as JArray, where + ".onResolve", errors);
            module.Exits = ParseExits(m, where, errors);

            if (kind != "demand" && m["tempCards"] != null)
                errors.Add($"{where}：tempCards 只能写在 demand 模块上。");
            if (kind != "demand" && (m["tempCardRules"] != null || m["returnCards"] != null))
                errors.Add($"{where}：tempCardRules / returnCards 只能写在 demand 模块上。");

            return module;
        }

        private static List<TemporaryCardRule> ParseTempCardRules(JObject module, string where, List<string> errors)
        {
            var rules = new List<TemporaryCardRule>();
            if (module["tempCardRules"] == null) return rules;
            if (!(module["tempCardRules"] is JArray array))
            {
                errors.Add($"{where}.tempCardRules：应该是数组。");
                return rules;
            }
            for (int i = 0; i < array.Count; i++)
            {
                string at = $"{where}.tempCardRules[{i}]";
                if (!(array[i] is JObject rule))
                {
                    errors.Add($"{at}：应该是对象。");
                    continue;
                }
                string card = Str(rule, "card", at, errors);
                string condition = Str(rule, "when", at, errors);
                if (string.IsNullOrWhiteSpace(card) || string.IsNullOrWhiteSpace(condition))
                    errors.Add($"{at}：card 和 when 都不能为空。");
                rules.Add(new TemporaryCardRule { Card = card, Condition = condition });
            }
            return rules;
        }

        // =====================================================================
        //  出口
        // =====================================================================

        private static List<ModuleExit> ParseExits(JObject m, string where, List<string> errors)
        {
            var exits = new List<ModuleExit>();
            JArray array = m["exits"] as JArray;

            if (m["next"] != null)
                errors.Add($"{where}：next 已删除；所有转移写 exits，结束写 to:\"END-end\"。");

            if (array == null || array.Count == 0)
            {
                errors.Add($"{where}：缺少 exits（每个模块至少一条出口；结束写 to:\"END-end\"）。");
                return exits;
            }

            for (int i = 0; i < array.Count; i++)
            {
                string ew = $"{where}.exits[{i}]";
                if (!(array[i] is JObject o))
                {
                    errors.Add($"{ew}：应该是一个对象。");
                    continue;
                }

                string to = Str(o, "to", ew, errors);
                if (string.IsNullOrEmpty(to))
                    errors.Add($"{ew}.to：不能为空；结束写 \"END-end\"。");

                exits.Add(new ModuleExit
                {
                    ToModuleId = to,
                    Label = Str(o, "label", ew, errors),
                    Weight = FloatOpt(o, "weight", ew, errors) ?? 1f,
                    Condition = Str(o, "when", ew, errors),
                    Fallback = BoolOpt(o, "fallback", ew, errors) ?? false,
                    OnTake = ParseEffects(o["onTake"] as JArray, ew + ".onTake", errors),
                });
            }

            return exits;
        }

        // =====================================================================
        //  效果 / 槽位 / 结算
        // =====================================================================

        private static List<EventEffect> ParseEffects(JArray array, string where, List<string> errors)
        {
            var effects = new List<EventEffect>();
            if (array == null) return effects;

            for (int i = 0; i < array.Count; i++)
            {
                string ew = $"{where}[{i}]";
                if (!(array[i] is JObject o))
                {
                    errors.Add($"{ew}：应该是一个对象。");
                    continue;
                }

                string key = Str(o, "set", ew, errors);
                string applyTime = Str(o, "applyTime", ew, errors);
                string op = Str(o, "op", ew, errors);
                bool specifiesSfx = o["sfxIndex"] != null;
                // SFX 是独立 effect：没有 value 是合法的；只有 sfx 和 value 同时出现时才解析 value 并报混用。
                string value = specifiesSfx && o["value"] == null
                    ? null
                    : LiteralString(o["value"], ew, errors);
                string when = Str(o, "when", ew, errors);
                int sfxIndex = IntOpt(o, "sfxIndex", ew, errors) ?? -1;

                if (specifiesSfx)
                {
                    if (sfxIndex < -1)
                        errors.Add($"{ew}.sfxIndex：只能是 -1 或 >= 0（实际 {sfxIndex}）。");

                    if (sfxIndex >= 0 &&
                        (!string.IsNullOrEmpty(key) || !string.IsNullOrEmpty(applyTime) ||
                         !string.IsNullOrEmpty(op) || value != null))
                    {
                        errors.Add($"{ew}：sfxIndex 不能和 set/op/value/applyTime 同条。");
                    }
                }
                else if (string.IsNullOrEmpty(applyTime))
                {
                    if (string.IsNullOrEmpty(key))
                        errors.Add($"{ew}：缺少 set（写到哪个变量，形如 story.xxx / module.xxx）。");
                }
                else if (!string.IsNullOrEmpty(key) || !string.IsNullOrEmpty(op) || value != null)
                {
                    errors.Add($"{ew}：applyTime 不能和 set/op/value 同条。");
                }

                effects.Add(new EventEffect
                {
                    Key = key,
                    Op = op,
                    Value = value,
                    ApplyTime = applyTime,
                    Condition = when,
                    SfxIndex = sfxIndex,
                });
            }

            return effects;
        }

        private static List<EventSlot> ParseSlots(JObject m, string where, List<string> errors)
        {
            var slots = new List<EventSlot>();
            if (!(m["slots"] is JArray array)) return slots;

            for (int i = 0; i < array.Count; i++)
            {
                string sw = $"{where}.slots[{i}]";
                if (!(array[i] is JObject o))
                {
                    errors.Add($"{sw}：应该是一个对象。");
                    continue;
                }

                var slot = new EventSlot
                {
                    // 不写 index 就按位置来（校验器会检查"Index 必须等于所在位置"）
                    Index = IntOpt(o, "index", sw, errors) ?? i,
                    Label = Str(o, "label", sw, errors),
                    Optional = BoolOpt(o, "optional", sw, errors) ?? true,
                    AcceptsCardIds = new List<string>(ParseStringArray(o, "acceptsCardIds", sw, errors)),
                    AcceptsKinds = ParseEnums<CardKind>(o, "acceptsKinds", sw, errors),
                };
                slots.Add(slot);
            }

            return slots;
        }

        private static List<SettlementOffer> ParseOffers(JObject m, string where, List<string> errors)
        {
            var offers = new List<SettlementOffer>();
            if (!(m["offers"] is JArray array)) return offers;

            for (int i = 0; i < array.Count; i++)
            {
                string ow = $"{where}.offers[{i}]";
                if (!(array[i] is JObject o))
                {
                    errors.Add($"{ow}：应该是一个对象。");
                    continue;
                }

                string kindText = (Str(o, "kind", ow, errors) ?? "reward").Trim().ToLowerInvariant();
                SettlementKind kind;
                if (kindText == "reward") kind = SettlementKind.Reward;
                else if (kindText == "penalty") kind = SettlementKind.Penalty;
                else
                {
                    errors.Add($"{ow}：kind 只能是 reward / penalty（实际「{kindText}」）。");
                    kind = SettlementKind.Reward;
                }

                string[] cards = ParseStringArray(o, "cards", ow, errors);
                int minPick = IntOpt(o, "minPick", ow, errors) ?? 0;
                int maxPick = IntOpt(o, "maxPick", ow, errors) ?? cards.Length;

                if (maxPick > cards.Length)
                    errors.Add($"{ow}：maxPick = {maxPick} 超过候选牌张数 {cards.Length}。");
                if (minPick > maxPick)
                    errors.Add($"{ow}：minPick = {minPick} 大于 maxPick = {maxPick}。");

                offers.Add(new SettlementOffer
                {
                    Kind = kind,
                    Cards = cards,
                    MinPick = minPick,
                    MaxPick = maxPick,
                    AllOrNone = BoolOpt(o, "allOrNone", ow, errors) ?? false,
                });
            }

            return offers;
        }

        // =====================================================================
        //  状态表
        // =====================================================================

        // =====================================================================
        //  出现权重（rollingWeight）
        // =====================================================================

        /// <summary>旧字段已删除：写了就报错（不静默忽略，否则作者会以为它还生效）。</summary>
        private static void RejectLegacyFilterFields(JObject root, string where, List<string> errors)
        {
            if (root["allowedRegions"] != null)
                errors.Add($"{where}：allowedRegions 已删除，改用 rollingWeight.regions（写 0 = 不出现）。");

            if (root["allowedTerrains"] != null)
                errors.Add($"{where}：allowedTerrains 已删除（地形不参与摇取），条件请写进 rollingWeight。");
        }

        /// <summary>解析剧情顶层的 <c>rollingWeight</c> 段。整段缺失 = 全 1（所有剧情等概率）。</summary>
        private static EventRollingWeight ParseRollingWeight(JObject root, string where, List<string> errors)
        {
            var weight = new EventRollingWeight();
            if (!(root["rollingWeight"] is JObject o)) return weight;

            weight.Present = true;
            string w = $"{where}.rollingWeight";

            weight.Base = FloatOpt(o, "base", w, errors) ?? 1f;
            if (weight.Base < 0f)
                errors.Add($"{w}.base：基础概率不能为负（{weight.Base}）。");

            int explicitKeys = 0;
            weight.DefaultRegion = ParseFactorTable(o, "regions", w, weight.Regions, ref explicitKeys, errors);
            weight.DefaultTime = ParseFactorTable(o, "times", w, weight.Times, ref explicitKeys, errors);
            weight.DefaultWeather = ParseFactorTable(o, "weathers", w, weight.Weathers, ref explicitKeys, errors);
            weight.ExplicitKeyCount = explicitKeys;

            return weight;
        }

        private static EventGeographyConstraint ParseGeography(JObject root, string where, List<string> errors)
        {
            if (root["geography"] == null) return null;
            if (!(root["geography"] is JObject value))
            {
                errors.Add($"{where}.geography：应该是一个对象。");
                return null;
            }

            string at = where + ".geography";
            var constraint = new EventGeographyConstraint
            {
                MapType = Str(value, "mapType", at, errors),
                AllowedBiomes = ParseStringArray(value, "allowedBiomes", at, errors),
                AllowedLandmarkKinds = ParseStringArray(value, "allowedLandmarkKinds", at, errors),
                RequiredPropKinds = ParseStringArray(value, "requiredPropKinds", at, errors),
                RequiredFeature = Str(value, "requiredFeature", at, errors),
                RequiredPropRadius = FloatOpt(value, "requiredPropRadius", at, errors) ?? 2.5f,
                RequiresContext = BoolOpt(value, "requiresContext", at, errors) ?? false,
            };
            if (string.IsNullOrWhiteSpace(constraint.MapType))
                errors.Add($"{at}.mapType：必须指定地图类型。");
            if (constraint.RequiredPropRadius < 0f)
                errors.Add($"{at}.requiredPropRadius：不能小于 0。");
            return constraint;
        }

        /// <summary>
        /// 解析一张系数表：<c>{ "*": 0, "Mine": 1.5 }</c>。
        /// 返回该维默认值（"*"），并把键写进 <paramref name="table"/>。
        /// ★ 枚举名解析**忽略大小写**，与 <see cref="ParseEnums{TEnum}"/> 保持一致。
        /// </summary>
        private static float ParseFactorTable<TEnum>(JObject owner, string name, string where,
                                                     Dictionary<TEnum, float> table, ref int explicitKeys,
                                                     List<string> errors)
            where TEnum : struct, Enum
        {
            if (!(owner[name] is JObject o)) return 1f;

            float defaultValue = 1f;
            foreach (KeyValuePair<string, JToken> pair in o)
            {
                string at = $"{where}.{name}[\"{pair.Key}\"]";

                if (!(pair.Value.Type == JTokenType.Float || pair.Value.Type == JTokenType.Integer))
                {
                    errors.Add($"{at}：应该是数字（实际 {pair.Value.Type}）。");
                    continue;
                }

                float value = pair.Value.Value<float>();

                if (pair.Key == "*")
                {
                    defaultValue = value;
                    explicitKeys++;
                    continue;
                }

                if (!Enum.TryParse(pair.Key, true, out TEnum key) || !Enum.IsDefined(typeof(TEnum), key))
                {
                    errors.Add($"{at}：不是合法的 {typeof(TEnum).Name}。");
                    continue;
                }

                if (value < 0f)
                {
                    errors.Add($"{at}：系数不能为负（{value}）。");
                    continue;
                }

                table[key] = value;
                explicitKeys++;
            }

            return defaultValue;
        }

        private static VarSet ParseVarSet(JObject owner, string where, List<string> errors)
        {
            var set = new VarSet();

            if (owner["varsInt"] is JObject ints)
            {
                foreach (JProperty prop in ints.Properties())
                {
                    string vw = $"{where}.varsInt.{prop.Name}";
                    JToken v = prop.Value;
                    if (v.Type == JTokenType.Boolean)
                    {
                        set.SetInt(prop.Name, v.Value<bool>() ? 1 : 0);
                    }
                    else if (v.Type == JTokenType.Integer)
                    {
                        set.SetInt(prop.Name, v.Value<int>());
                    }
                    else
                    {
                        errors.Add($"{vw}：varsInt 里只能是整数或 true/false（实际 {v.Type}）。");
                    }
                }
            }

            if (owner["varsStr"] is JObject strs)
            {
                foreach (JProperty prop in strs.Properties())
                {
                    string vw = $"{where}.varsStr.{prop.Name}";
                    if (prop.Value.Type == JTokenType.String)
                    {
                        set.SetStr(prop.Name, prop.Value.Value<string>());
                    }
                    else
                    {
                        errors.Add($"{vw}：varsStr 里只能是字符串（实际 {prop.Value.Type}）。");
                    }
                }
            }

            // 同一作用域内 key 唯一：跨 int / str 也不许重名
            foreach (KeyValuePair<string, int> pair in set.Int)
            {
                if (set.Str.ContainsKey(pair.Key))
                    errors.Add($"{where}：变量「{pair.Key}」同时出现在 varsInt 和 varsStr 里 —— 同一作用域内 key 必须唯一。");
            }

            return set;
        }

        // =====================================================================
        //  基础读取（都带路径，报错能指到字段）
        // =====================================================================

        private static string Str(JObject o, string name, string where, List<string> errors)
        {
            JToken t = o[name];
            if (t == null || t.Type == JTokenType.Null) return null;
            if (t.Type == JTokenType.String) return t.Value<string>();

            errors.Add($"{where}.{name}：应该是字符串（实际 {t.Type}）。");
            return null;
        }

        private static int? IntOpt(JObject o, string name, string where, List<string> errors)
        {
            JToken t = o[name];
            if (t == null || t.Type == JTokenType.Null) return null;
            if (t.Type == JTokenType.Integer) return t.Value<int>();

            errors.Add($"{where}.{name}：应该是整数（实际 {t.Type}）。");
            return null;
        }

        private static float? FloatOpt(JObject o, string name, string where, List<string> errors)
        {
            JToken t = o[name];
            if (t == null || t.Type == JTokenType.Null) return null;
            if (t.Type == JTokenType.Float || t.Type == JTokenType.Integer) return t.Value<float>();

            errors.Add($"{where}.{name}：应该是数字（实际 {t.Type}）。");
            return null;
        }

        private static bool? BoolOpt(JObject o, string name, string where, List<string> errors)
        {
            JToken t = o[name];
            if (t == null || t.Type == JTokenType.Null) return null;
            if (t.Type == JTokenType.Boolean) return t.Value<bool>();

            errors.Add($"{where}.{name}：应该是 true / false（实际 {t.Type}）。");
            return null;
        }

        private static string[] ParseStringArray(JObject o, string name, string where, List<string> errors)
        {
            if (!(o[name] is JArray array)) return Array.Empty<string>();

            var list = new List<string>(array.Count);
            for (int i = 0; i < array.Count; i++)
            {
                if (array[i].Type == JTokenType.String) list.Add(array[i].Value<string>());
                else errors.Add($"{where}.{name}[{i}]：应该是字符串（实际 {array[i].Type}）。");
            }
            return list.ToArray();
        }

        private static List<TEnum> ParseEnums<TEnum>(JObject o, string name, string where, List<string> errors)
            where TEnum : struct, Enum
        {
            var list = new List<TEnum>();
            if (!(o[name] is JArray array)) return list;

            for (int i = 0; i < array.Count; i++)
            {
                string text = array[i].Type == JTokenType.String ? array[i].Value<string>() : null;
                if (string.IsNullOrEmpty(text))
                {
                    errors.Add($"{where}.{name}[{i}]：应该是字符串。");
                    continue;
                }

                if (Enum.TryParse(text, true, out TEnum value) && Enum.IsDefined(typeof(TEnum), value))
                {
                    list.Add(value);
                }
                else
                {
                    errors.Add($"{where}.{name}[{i}]：「{text}」不是合法的 {typeof(TEnum).Name}。");
                }
            }

            return list;
        }

        /// <summary>
        /// 把 JSON 里的 <c>true</c> / <c>12</c> / <c>"card_x"</c> 统一成字符串。
        /// ★ 小写 true/false：和表达式里的字面量保持一致（JSON 的 ToString 会给出 "True"）。
        /// </summary>
        private static string LiteralString(JToken t, string where, List<string> errors)
        {
            if (t == null || t.Type == JTokenType.Null)
            {
                errors.Add($"{where}.value：缺少 value（写到什么值）。");
                return null;
            }

            switch (t.Type)
            {
                case JTokenType.Boolean:
                    return t.Value<bool>() ? "true" : "false";

                case JTokenType.Integer:
                    return t.Value<long>().ToString(CultureInfo.InvariantCulture);

                case JTokenType.Float:
                    return t.Value<double>().ToString("R", CultureInfo.InvariantCulture);

                case JTokenType.String:
                    return t.Value<string>();

                default:
                    errors.Add($"{where}.value：只接受字符串 / 数字 / true-false（实际 {t.Type}）。");
                    return null;
            }
        }
    }
}
