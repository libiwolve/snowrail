// =============================================================================
// EventExpression.cs —— 文本条件的最小求值器（P1）
//
// 【为什么要它】JSON 里的 condition 是**人写的字符串**（`slot0 == "action_rest"`），
//   引擎只负责"把这段话算成真假"。策划改条件不用改代码、不用重编译。
//
// 【语法】（按优先级从低到高）
//   or    := and ( '||' and )*
//   and   := unary ( '&&' unary )*
//   unary := '!' unary | compare
//   compare := add ( ('=='|'!='|'<'|'<='|'>'|'>='|'in'|'not in') add )?
//   add   := mul ( ('+'|'-') mul )*
//   mul   := atom ( ('*'|'/'|'%') atom )*
//   atom  := 整数 | 字符串 | true | false | 路径 | '(' or ')'
//   路径  := ident ('.' ident)*          —— story.hunted / module.count / slot0 / g.hour …
//
// 【求值策略】
//   · 未知路径 = None：参与比较一律 false（"宁可走不了"），并在 TryParse 阶段不报错
//     （内容随时可能引用还没接入的 g.xxx，不该让整份剧情载入失败）。
//   · 布尔上下文（最终结果 / `!` / `&&`）：Int≠0、Str非空、List非空 都算真。
//   · `in`：左值是字符串，右值是 List（`"card_x" in g.hand`）或字符串（子串包含）。
//
// 【不做的事】函数调用、括号索引、浮点字面量、赋值。够用即止。
// =============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Snowrail.Events
{
    /// <summary>表达式里能出现的值。</summary>
    public enum ExprKind
    {
        None = 0,
        Int = 1,
        Bool = 2,
        Str = 3,
        List = 4,
    }

    /// <summary>一个求值结果（结构体，别装箱）。</summary>
    public struct ExprValue
    {
        public ExprKind Kind;
        public int Int;
        public bool Bool;
        public string Str;
        public IReadOnlyList<string> List;

        public static readonly ExprValue None = default;

        public static ExprValue FromInt(int v) => new ExprValue { Kind = ExprKind.Int, Int = v };
        public static ExprValue FromBool(bool v) => new ExprValue { Kind = ExprKind.Bool, Bool = v };
        public static ExprValue FromStr(string v) => new ExprValue { Kind = ExprKind.Str, Str = v ?? string.Empty };

        public static ExprValue FromList(IReadOnlyList<string> v) =>
            new ExprValue { Kind = ExprKind.List, List = v ?? Array.Empty<string>() };

        /// <summary>布尔上下文：None 恒 false。</summary>
        public bool IsTruthy
        {
            get
            {
                switch (Kind)
                {
                    case ExprKind.Bool: return Bool;
                    case ExprKind.Int: return Int != 0;
                    case ExprKind.Str: return !string.IsNullOrEmpty(Str);
                    case ExprKind.List: return List != null && List.Count > 0;
                    default: return false;
                }
            }
        }

        /// <summary>当数字看（Bool 记 0/1，Str 尝试解析）。</summary>
        public bool TryAsNumber(out float value)
        {
            switch (Kind)
            {
                case ExprKind.Int: value = Int; return true;
                case ExprKind.Bool: value = Bool ? 1f : 0f; return true;
                case ExprKind.Str:
                    return float.TryParse(Str, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
                default: value = 0f; return false;
            }
        }

        /// <summary>当字符串看（数字按不变文化转，列表不支持）。</summary>
        public bool TryAsString(out string value)
        {
            switch (Kind)
            {
                case ExprKind.Str: value = Str; return true;
                case ExprKind.Int: value = Int.ToString(CultureInfo.InvariantCulture); return true;
                case ExprKind.Bool: value = Bool ? "true" : "false"; return true;
                default: value = null; return false;
            }
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case ExprKind.Int: return Int.ToString(CultureInfo.InvariantCulture);
                case ExprKind.Bool: return Bool ? "true" : "false";
                case ExprKind.Str: return Str ?? string.Empty;
                case ExprKind.List: return List != null ? "[" + string.Join(",", List) + "]" : "[]";
                default: return "(未接入)";
            }
        }
    }

    /// <summary>表达式读数据的地方（引擎侧实现，UI/单测可以塞假的）。</summary>
    public interface IExpressionContext
    {
        /// <summary>按路径取值（<c>story.hunted</c> / <c>slot0</c> / <c>g.hand</c>）。取不到返回 false。</summary>
        bool TryGet(string path, out ExprValue value);
    }

    /// <summary>一条编译好的条件（token 流 + 递归下降求值）。</summary>
    public sealed class EventExpression
    {
        public readonly string Source;

        private readonly List<Token> _tokens;

        /// <summary>
        /// 表达式里出现过的所有路径（<c>story.x</c> / <c>module.x</c> / <c>slot0</c> / <c>g.hand</c>…）。
        /// Validator 用它查“引用了未接入的 g.xxx”（C2）。
        /// </summary>
        public IReadOnlyList<string> Paths { get; }

        /// <summary>已接入的 <c>g.xxx</c> key。不在表里的 ⇒ 条件恒不成立，载入时给 Warning。</summary>
        public static readonly string[] KnownGlobalKeys = { "region", "terrain", "hour", "hand", "boardingReady" };

        /// <summary>这个 <c>g.</c> 之后的 key 接过吗。</summary>
        public static bool IsKnownGlobalKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.StartsWith("claimed.", StringComparison.Ordinal) && key.Length > 8) return true;
            if (key.StartsWith("progress.", StringComparison.Ordinal) && key.Length > 9) return true;
            for (int i = 0; i < KnownGlobalKeys.Length; i++)
            {
                if (string.Equals(KnownGlobalKeys[i], key, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private EventExpression(string source, List<Token> tokens)
        {
            Source = source;
            _tokens = tokens;

            var paths = new List<string>();
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Type == TokenType.Path) paths.Add(tokens[i].Text);
            }
            Paths = paths;
        }

        /// <summary>解析一段条件文本。语法错时 <paramref name="error"/> 带位置信息。</summary>
        public static bool TryParse(string source, out EventExpression expression, out string error)
        {
            expression = null;
            error = null;

            if (string.IsNullOrWhiteSpace(source))
            {
                error = "条件为空。";
                return false;
            }

            List<Token> tokens;
            try
            {
                tokens = Tokenize(source);
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return false;
            }

            try
            {
                int pos = 0;
                var probe = new EmptyContext();
                EvalOr(tokens, ref pos, probe);          // 走一遍，语法错在这里抛
                if (pos < tokens.Count)
                {
                    error = $"位置 {tokens[pos].Pos}：多余的内容“{tokens[pos].Text}”。";
                    return false;
                }
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return false;
            }

            expression = new EventExpression(source.Trim(), tokens);
            return true;
        }

        /// <summary>求值。语法在 Parse 阶段已保证正确，这里不会再抛。</summary>
        public bool Evaluate(IExpressionContext context)
        {
            if (context == null) context = new EmptyContext();
            int pos = 0;
            try
            {
                return EvalOr(_tokens, ref pos, context).IsTruthy;
            }
            catch (FormatException)
            {
                return false;   // 理论上到不了这儿
            }
        }

        // ── 递归下降 ────────────────────────────────────────────────────────

        private static ExprValue EvalOr(List<Token> t, ref int p, IExpressionContext ctx)
        {
            ExprValue left = EvalAnd(t, ref p, ctx);
            while (Match(t, ref p, TokenType.Or))
            {
                ExprValue right = EvalAnd(t, ref p, ctx);
                left = ExprValue.FromBool(left.IsTruthy || right.IsTruthy);
            }
            return left;
        }

        private static ExprValue EvalAnd(List<Token> t, ref int p, IExpressionContext ctx)
        {
            ExprValue left = EvalUnary(t, ref p, ctx);
            while (Match(t, ref p, TokenType.And))
            {
                ExprValue right = EvalUnary(t, ref p, ctx);
                left = ExprValue.FromBool(left.IsTruthy && right.IsTruthy);
            }
            return left;
        }

        private static ExprValue EvalUnary(List<Token> t, ref int p, IExpressionContext ctx)
        {
            if (Match(t, ref p, TokenType.Not))
                return ExprValue.FromBool(!EvalUnary(t, ref p, ctx).IsTruthy);

            if (Match(t, ref p, TokenType.Minus))
            {
                ExprValue v = EvalUnary(t, ref p, ctx);
                return v.TryAsNumber(out float n) ? ExprValue.FromInt((int)-n) : ExprValue.None;
            }

            return EvalCompare(t, ref p, ctx);
        }

        private static ExprValue EvalCompare(List<Token> t, ref int p, IExpressionContext ctx)
        {
            ExprValue left = EvalAdd(t, ref p, ctx);

            // not in：左值不在右边集合里
            if (Peek(t, p, TokenType.Not) && Peek(t, p + 1, TokenType.In))
            {
                p += 2;
                ExprValue notList = EvalAdd(t, ref p, ctx);
                return ExprValue.FromBool(!Contains(notList, left));
            }

            if (Match(t, ref p, TokenType.In))
            {
                ExprValue right = EvalAdd(t, ref p, ctx);
                return ExprValue.FromBool(Contains(right, left));
            }

            TokenType op = Peek(t, p) ? t[p].Type : TokenType.End;
            switch (op)
            {
                case TokenType.Eq:
                case TokenType.Ne:
                case TokenType.Lt:
                case TokenType.Le:
                case TokenType.Gt:
                case TokenType.Ge:
                    p++;
                    break;
                default:
                    return left;
            }

            ExprValue rhs = EvalAdd(t, ref p, ctx);
            return ExprValue.FromBool(Compare(op, left, rhs));
        }

        private static ExprValue EvalAdd(List<Token> t, ref int p, IExpressionContext ctx)
        {
            ExprValue left = EvalMul(t, ref p, ctx);
            while (true)
            {
                bool minus = Peek(t, p, TokenType.Minus);
                if (!minus && !Peek(t, p, TokenType.Plus)) return left;

                p++;
                ExprValue right = EvalMul(t, ref p, ctx);
                if (!left.TryAsNumber(out float a) || !right.TryAsNumber(out float b)) return ExprValue.None;
                left = ExprValue.FromInt((int)(minus ? a - b : a + b));
            }
        }

        private static ExprValue EvalMul(List<Token> t, ref int p, IExpressionContext ctx)
        {
            ExprValue left = EvalAtom(t, ref p, ctx);
            while (true)
            {
                TokenType op = Peek(t, p) ? t[p].Type : TokenType.End;
                if (op != TokenType.Star && op != TokenType.Slash && op != TokenType.Percent) return left;

                p++;
                ExprValue right = EvalAtom(t, ref p, ctx);
                if (!left.TryAsNumber(out float a) || !right.TryAsNumber(out float b)) return ExprValue.None;

                if (op == TokenType.Star) left = ExprValue.FromInt((int)(a * b));
                else if (op == TokenType.Slash) left = Math.Abs(b) < 0.00001f ? ExprValue.None : ExprValue.FromInt((int)(a / b));
                else left = Math.Abs(b) < 0.00001f ? ExprValue.None : ExprValue.FromInt((int)(a % b));
            }
        }

        private static ExprValue EvalAtom(List<Token> t, ref int p, IExpressionContext ctx)
        {
            if (!Peek(t, p)) throw new FormatException("条件不完整（结尾缺少值）。");

            Token tok = t[p];
            switch (tok.Type)
            {
                case TokenType.Number:
                    p++;
                    return ExprValue.FromInt((int)tok.Number);

                case TokenType.String:
                    p++;
                    return ExprValue.FromStr(tok.Text);

                case TokenType.True:
                    p++;
                    return ExprValue.FromBool(true);

                case TokenType.False:
                    p++;
                    return ExprValue.FromBool(false);

                case TokenType.Path:
                    p++;
                    return ctx != null && ctx.TryGet(tok.Text, out ExprValue got) ? got : ExprValue.None;

                case TokenType.LParen:
                {
                    p++;
                    ExprValue inner = EvalOr(t, ref p, ctx);
                    if (!Peek(t, p, TokenType.RParen))
                        throw new FormatException($"位置 {tok.Pos}：括号没有闭合。");
                    p++;
                    return inner;
                }

                default:
                    throw new FormatException($"位置 {tok.Pos}：这里应该是一个值，却是“{tok.Text}”。");
            }
        }

        // ── 比较语义 ────────────────────────────────────────────────────────

        private static bool Compare(TokenType op, ExprValue a, ExprValue b)
        {
            if (a.Kind == ExprKind.None || b.Kind == ExprKind.None)
                return false;                       // 未接入的路径：一律不成立

            // 两边都能当数字 ⇒ 按数字比（布尔记 0/1，`story.hunted == true` 也走这条）
            if (a.TryAsNumber(out float na) && b.TryAsNumber(out float nb))
            {
                switch (op)
                {
                    case TokenType.Eq: return Math.Abs(na - nb) < 0.0001f;
                    case TokenType.Ne: return Math.Abs(na - nb) >= 0.0001f;
                    case TokenType.Lt: return na < nb;
                    case TokenType.Le: return na <= nb;
                    case TokenType.Gt: return na > nb;
                    case TokenType.Ge: return na >= nb;
                }
            }

            if (!a.TryAsString(out string sa) || !b.TryAsString(out string sb)) return false;

            int cmp = string.CompareOrdinal(sa, sb);
            switch (op)
            {
                case TokenType.Eq: return cmp == 0;
                case TokenType.Ne: return cmp != 0;
                case TokenType.Lt: return cmp < 0;
                case TokenType.Le: return cmp <= 0;
                case TokenType.Gt: return cmp > 0;
                case TokenType.Ge: return cmp >= 0;
                default: return false;
            }
        }

        /// <summary>左值在右值里吗（List = 元素相等；Str = 子串包含）。</summary>
        private static bool Contains(ExprValue container, ExprValue item)
        {
            if (!item.TryAsString(out string needle)) return false;

            if (container.Kind == ExprKind.List)
            {
                IReadOnlyList<string> list = container.List;
                if (list == null) return false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (string.Equals(list[i], needle, StringComparison.Ordinal)) return true;
                }
                return false;
            }

            if (container.TryAsString(out string hay)) return hay.IndexOf(needle, StringComparison.Ordinal) >= 0;
            return false;
        }

        // ── 词法 ────────────────────────────────────────────────────────────

        private enum TokenType
        {
            None = 0, End,
            Number, String, True, False, Path,
            Eq, Ne, Lt, Le, Gt, Ge,
            And, Or, Not, In,
            Plus, Minus, Star, Slash, Percent,
            LParen, RParen,
        }

        private struct Token
        {
            public TokenType Type;
            public string Text;
            public float Number;
            public int Pos;
        }

        private static List<Token> Tokenize(string src)
        {
            var tokens = new List<Token>(16);
            int i = 0;

            while (i < src.Length)
            {
                char c = src[i];

                if (char.IsWhiteSpace(c)) { i++; continue; }

                // 字符串："..." 或 '...'
                if (c == '"' || c == '\'')
                {
                    int start = i;
                    char quote = c;
                    i++;
                    var sb = new System.Text.StringBuilder();
                    bool closed = false;
                    while (i < src.Length)
                    {
                        char d = src[i];
                        if (d == '\\' && i + 1 < src.Length)
                        {
                            char e = src[i + 1];
                            sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                            i += 2;
                            continue;
                        }
                        if (d == quote) { i++; closed = true; break; }
                        sb.Append(d);
                        i++;
                    }
                    if (!closed) throw new FormatException($"位置 {start}：字符串没有收尾引号。");
                    tokens.Add(new Token { Type = TokenType.String, Text = sb.ToString(), Pos = start });
                    continue;
                }

                // 数字（只支持整数；g.hour 这类小数由运行时值提供）
                if (char.IsDigit(c))
                {
                    int start = i;
                    while (i < src.Length && (char.IsDigit(src[i]) || src[i] == '.')) i++;
                    string text = src.Substring(start, i - start);
                    if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float num))
                        throw new FormatException($"位置 {start}：看不懂的数字“{text}”。");
                    tokens.Add(new Token { Type = TokenType.Number, Text = text, Number = num, Pos = start });
                    continue;
                }

                // 路径 / 关键字
                if (char.IsLetter(c) || c == '_')
                {
                    int start = i;
                    while (i < src.Length && (char.IsLetterOrDigit(src[i]) || src[i] == '_' || src[i] == '.')) i++;
                    string word = src.Substring(start, i - start);

                    switch (word)
                    {
                        case "true": tokens.Add(new Token { Type = TokenType.True, Text = word, Pos = start }); continue;
                        case "false": tokens.Add(new Token { Type = TokenType.False, Text = word, Pos = start }); continue;
                        case "and": tokens.Add(new Token { Type = TokenType.And, Text = word, Pos = start }); continue;
                        case "or": tokens.Add(new Token { Type = TokenType.Or, Text = word, Pos = start }); continue;
                        case "not": tokens.Add(new Token { Type = TokenType.Not, Text = word, Pos = start }); continue;
                        case "in": tokens.Add(new Token { Type = TokenType.In, Text = word, Pos = start }); continue;
                    }

                    if (word.EndsWith(".", StringComparison.Ordinal) || word.Contains(".."))
                        throw new FormatException($"位置 {start}：路径“{word}”写坏了。");

                    tokens.Add(new Token { Type = TokenType.Path, Text = word, Pos = start });
                    continue;
                }

                // 运算符
                int at = i;
                if (i + 1 < src.Length)
                {
                    string two = src.Substring(i, 2);
                    switch (two)
                    {
                        case "==": tokens.Add(new Token { Type = TokenType.Eq, Text = two, Pos = at }); i += 2; continue;
                        case "!=": tokens.Add(new Token { Type = TokenType.Ne, Text = two, Pos = at }); i += 2; continue;
                        case "<=": tokens.Add(new Token { Type = TokenType.Le, Text = two, Pos = at }); i += 2; continue;
                        case ">=": tokens.Add(new Token { Type = TokenType.Ge, Text = two, Pos = at }); i += 2; continue;
                        case "&&": tokens.Add(new Token { Type = TokenType.And, Text = two, Pos = at }); i += 2; continue;
                        case "||": tokens.Add(new Token { Type = TokenType.Or, Text = two, Pos = at }); i += 2; continue;
                    }
                }

                switch (c)
                {
                    case '=': throw new FormatException($"位置 {at}：相等要用“==”。");
                    case '<': tokens.Add(new Token { Type = TokenType.Lt, Text = "<", Pos = at }); break;
                    case '>': tokens.Add(new Token { Type = TokenType.Gt, Text = ">", Pos = at }); break;
                    case '!': tokens.Add(new Token { Type = TokenType.Not, Text = "!", Pos = at }); break;
                    case '+': tokens.Add(new Token { Type = TokenType.Plus, Text = "+", Pos = at }); break;
                    case '-': tokens.Add(new Token { Type = TokenType.Minus, Text = "-", Pos = at }); break;
                    case '*': tokens.Add(new Token { Type = TokenType.Star, Text = "*", Pos = at }); break;
                    case '/': tokens.Add(new Token { Type = TokenType.Slash, Text = "/", Pos = at }); break;
                    case '%': tokens.Add(new Token { Type = TokenType.Percent, Text = "%", Pos = at }); break;
                    case '(': tokens.Add(new Token { Type = TokenType.LParen, Text = "(", Pos = at }); break;
                    case ')': tokens.Add(new Token { Type = TokenType.RParen, Text = ")", Pos = at }); break;
                    default:
                        throw new FormatException($"位置 {at}：不能识别的字符“{c}”。");
                }
                i++;
            }

            return tokens;
        }

        // ── token 小工具 ────────────────────────────────────────────────────

        private static bool Peek(List<Token> t, int p) => t != null && p >= 0 && p < t.Count;

        private static bool Peek(List<Token> t, int p, TokenType type) => Peek(t, p) && t[p].Type == type;

        private static bool Match(List<Token> t, ref int p, TokenType type)
        {
            if (!Peek(t, p, type)) return false;
            p++;
            return true;
        }

        /// <summary>空上下文（解析期探语法用）。</summary>
        private sealed class EmptyContext : IExpressionContext
        {
            public bool TryGet(string path, out ExprValue value)
            {
                value = ExprValue.None;
                return false;
            }
        }
    }

    /// <summary>编译缓存：同一段条件文本只解析一次（每帧重画牌桌会反复求值）。</summary>
    public static class EventExpressionCache
    {
        private static readonly Dictionary<string, EventExpression> Cache =
            new Dictionary<string, EventExpression>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> Errors =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>取（或首次解析）一条条件。解析失败返回 null，<paramref name="error"/> 带原因。</summary>
        public static EventExpression Get(string source, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(source)) return null;

            string key = source.Trim();
            if (Cache.TryGetValue(key, out EventExpression cached)) return cached;

            if (Errors.TryGetValue(key, out error)) return null;

            if (!EventExpression.TryParse(key, out EventExpression parsed, out error))
            {
                Errors[key] = error;
                return null;
            }

            Cache[key] = parsed;
            return parsed;
        }

        /// <summary>语法自检（编辑器菜单 / Validator 用）：不读数据，只看能不能解析。</summary>
        public static bool Validate(string source, out string error) => Get(source, out error) != null;

        public static void Clear()
        {
            Cache.Clear();
            Errors.Clear();
        }
    }
}
