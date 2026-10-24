// =============================================================================
// VarSet.cs - 事件状态的一张表（纯 POCO，零 Unity 依赖）
//
// 【两张表，各是各的作用域】同一份类型用在两处：
//   剧情级  EventStory.Vars  → 复制到 EventRuntime.StoryVars，整条事件存活
//   模块级  EventModule.Vars → 复制到 EventRuntime.ModuleVars，离开模块即废（寄存器）
//
// 【每张表内部再分两个 Dictionary】int / string。
//   为什么能直接用 Dictionary：数据不走 .asset，就没有 Unity 序列化限制。
//   值只有两种：int（bool 记 0 / 1）与 string（卡牌 id 也是 string）。
//
// 【同一作用域内 key 唯一 —— 跨 int / str 也不许重名】
//   否则 hp 在两张表里各有一份，结果取决于查表顺序。这条由载入校验负责拦。
//   运行期 SetInt / SetStr 会把同名的另一种值踢掉，保证"一个 key 只有一个值"。
//
// 【为什么不是 List<VarEntry>】那是"Unity 存不了 Dictionary"时代的代价，
//   现在数据从 JSON 来，这层代价不存在了（设计文档 §2.1 / §5.1）。
// =============================================================================
using System.Collections.Generic;

namespace Snowrail.Events.Model
{
    /// <summary>
    /// 一张 key/value 表：<c>int</c> 表 + <c>string</c> 表。
    /// ★ 不只读：运行期会频繁写（引擎自动写 slot{n}，effect 写 story.* / module.*）。
    /// </summary>
    public sealed class VarSet
    {
        /// <summary>整数表。<c>bool</c> 也放这里（0 / 1）。</summary>
        public readonly Dictionary<string, int> Int = new Dictionary<string, int>();

        /// <summary>字符串表。卡牌 id 也放这里（校验时额外查一次 CardCatalog）。</summary>
        public readonly Dictionary<string, string> Str = new Dictionary<string, string>();

        /// <summary>两张表加起来有多少个 key。</summary>
        public int Count => Int.Count + Str.Count;

        public bool Contains(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            return Int.ContainsKey(key) || Str.ContainsKey(key);
        }

        public bool TryGetInt(string key, out int value)
        {
            if (string.IsNullOrEmpty(key)) { value = 0; return false; }
            return Int.TryGetValue(key, out value);
        }

        public bool TryGetStr(string key, out string value)
        {
            if (string.IsNullOrEmpty(key)) { value = null; return false; }
            return Str.TryGetValue(key, out value);
        }

        /// <summary>写整数。<paramref name="key"/> 若在字符串表里也存在，会被踢掉（一个 key 只有一个值）。</summary>
        public void SetInt(string key, int value)
        {
            if (string.IsNullOrEmpty(key)) return;
            Str.Remove(key);
            Int[key] = value;
        }

        /// <summary>写字符串。<paramref name="key"/> 若在整数表里也存在，会被踢掉。</summary>
        public void SetStr(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            Int.Remove(key);
            Str[key] = value;
        }

        public bool Remove(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            bool removed = Int.Remove(key);
            if (Str.Remove(key)) removed = true;
            return removed;
        }

        public void Clear()
        {
            Int.Clear();
            Str.Clear();
        }

        /// <summary>深拷贝一份（进模块时按声明重建寄存器用）。</summary>
        public VarSet Clone()
        {
            var copy = new VarSet();
            copy.LoadFrom(this);
            return copy;
        }

        /// <summary>清空后整份复制过来（不换引用，方便 EventRuntime 直接持有）。</summary>
        public void LoadFrom(VarSet source)
        {
            Clear();
            if (source == null) return;

            foreach (KeyValuePair<string, int> pair in source.Int) Int[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, string> pair in source.Str) Str[pair.Key] = pair.Value;
        }
    }
}
