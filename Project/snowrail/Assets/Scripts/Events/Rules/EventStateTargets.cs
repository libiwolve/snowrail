// =============================================================================
// EventStateTargets.cs —— 事件能写哪些「角色数值」的唯一定义
//
// 【为什么要有这个文件】同一个白名单要被三处使用：
//   · EventStoryValidator（载入期校验）
//   · EventSystem.ApplyToGameState（运行时写入）
//   · EventSystem.GlobalFact（条件里读 char.*）
// 三处各写一份 => 迟早出现「校验放行、运行时认不出」。所以只放这一份。
//
// 【放在 Rules/ 的原因】它是无状态的判定逻辑（和 EventSlots 同类），不是数据。
// 不引用 Snowrail.Core：这里只做字符串解析，真正的读写都在 EventSystem。
//
// 【本版白名单】只有 5 个字段，且只认玩家（GameState.ControlledCharacter）。
// 新增字段的完整步骤见 Docs/CleverXiaobai/设计-事件写GameState-2026-11-13.md §五。
// =============================================================================
using System;
using System.Globalization;

namespace Snowrail.Events
{
    /// <summary>事件能写的角色数值。顺序与 <see cref="EventStateTargets.FieldNames"/> 一一对应。</summary>
    public enum EventStatField
    {
        None = 0,
        Health = 1,
        Satiety = 2,
        Hydration = 3,
        BodyTemperature = 4,
        Spirit = 5,
    }

    /// <summary>写入方式。本版只有覆盖与增量。</summary>
    public enum EventStatOp
    {
        /// <summary>覆盖（默认值）。</summary>
        Set = 0,

        /// <summary>在原值上加减。</summary>
        Add = 1,
    }

    /// <summary>角色数值白名单 + op / 字面量解析（纯函数，无状态）。</summary>
    public static class EventStateTargets
    {
        /// <summary>角色数值的前缀。`char.health` 这种。</summary>
        public const string Prefix = "char.";

        /// <summary>字段名表。★ 顺序必须与 <see cref="EventStatField"/> 一致（索引 + 1 = 枚举值）。</summary>
        public static readonly string[] FieldNames =
        {
            "health",           // 1
            "satiety",          // 2
            "hydration",        // 3
            "bodyTemperature",  // 4
            "spirit",           // 5
        };

        /// <summary>这个 key 是不是 `char.` 开头（不管字段认不认识）。Validator 分流用。</summary>
        public static bool IsStateKey(string key)
        {
            return !string.IsNullOrEmpty(key) && key.StartsWith(Prefix, StringComparison.Ordinal);
        }

        /// <summary>
        /// 完整路径（`char.satiety`）→ 字段。认不出返回 false。
        /// ★ 读侧与写侧都用它，别各自 substring。
        /// </summary>
        public static bool TryResolve(string key, out EventStatField field)
        {
            field = EventStatField.None;
            if (!IsStateKey(key)) return false;

            string name = key.Substring(Prefix.Length);
            for (int i = 0; i < FieldNames.Length; i++)
            {
                if (!string.Equals(FieldNames[i], name, StringComparison.Ordinal)) continue;
                field = (EventStatField)(i + 1);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 解析 op。★ 空 = set（JSON 里不写 op 就是覆盖）；大小写不敏感；
        /// 其他值（mul / clamp / 拼错）返回 false，由调用方报错。
        /// </summary>
        public static bool TryParseOp(string raw, out EventStatOp op)
        {
            op = EventStatOp.Set;
            if (string.IsNullOrEmpty(raw)) return true;

            if (string.Equals(raw, "set", StringComparison.OrdinalIgnoreCase)) { op = EventStatOp.Set; return true; }
            if (string.Equals(raw, "add", StringComparison.OrdinalIgnoreCase)) { op = EventStatOp.Add; return true; }
            return false;
        }

        /// <summary>
        /// 解析 value 字面量（事件侧一律整数语义）。
        /// ★ 只认整数：`"-15"` / `"-15"` 都行，`"-1.5"` / `"abc"` / `"true"` 都不行。
        /// </summary>
        public static bool TryParseInteger(string raw, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(raw)) return false;

            return int.TryParse(raw, NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite
                                      | NumberStyles.AllowTrailingWhite,
                                CultureInfo.InvariantCulture, out value);
        }

        /// <summary>给报错/日志用的字段清单。</summary>
        public static string DescribeFields()
        {
            return string.Join(" / ", FieldNames);
        }

        /// <summary>给日志用的 op 名（与 JSON 里写的一致）。</summary>
        public static string DescribeOp(EventStatOp op)
        {
            return op == EventStatOp.Add ? "add" : "set";
        }
    }
}
