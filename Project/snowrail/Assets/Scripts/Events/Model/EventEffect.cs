// =============================================================================
// EventEffect.cs - 一条"效果"：唯一允许写状态的地方（纯数据）
//
// 【为什么必须单独存在】条件（Condition）是**只读**的，一旦允许条件赋值，
//   "求值几次 / 谁先谁后 / 回退回到哪"就全都要回答，回退与存档的确定性立刻失效。
//   所以"如果 X 则 Vars[k]=v"一律写成 effect（设计文档 §3.4）。
//
// 【执行规则】
//   · 数组按顺序执行、后者覆盖前者 —— 这是唯一允许的"顺序"，而且写在数组里看得见
//   · 每条自己带一个可选的 Condition，不成立就跳过
//   · 三个执行点：OnEnter / OnResolve / OnTake
//
// 【Key 的前缀决定写哪张表】
//   story.xxx  → 剧情级（跨模块，活全程）
//   module.xxx → 模块级（当前模块的寄存器）
//   char.xxx   → 玩家角色数值，写进 GameState（白名单见 EventStateTargets）
// =============================================================================
namespace Snowrail.Events
{
    /// <summary>一条赋值效果：「可选的 when 条件」+「set 目标」+「value」。</summary>
    public sealed class EventEffect
    {
        /// <summary>
        /// 写哪个变量。形如 <c>story.hpHigh</c> / <c>module.fled</c> / <c>char.satiety</c>。
        /// ★ <c>char.</c> 前缀走 EventSystem 的 GameState 出口（白名单见 EventStateTargets）。
        /// </summary>
        public string Key;

        /// <summary>
        /// 写入方式：<c>set</c>（默认，省略即此）/ <c>add</c>。
        /// <c>char.*</c> 和 <c>varsInt</c> 的 int buffer 支持 add；字符串变量不支持。
        /// </summary>
        public string Op;

        /// <summary>
        /// 值（字面量，JSON 里写 <c>true</c> / <c>12</c> / <c>"card_x"</c>）。
        /// ★ 能解析成数字或 bool ⇒ 写 int 表；否则写 string 表。
        /// </summary>
        public string Value;

        /// <summary>
        /// 把哪个 buffer 的值应用为推进时间，如 <c>module.timeCost</c>。
        /// ★ 与 Key/Op/Value 互斥；一个 effect 数组最多一条；没有 set 是合法的。
        /// </summary>
        public string ApplyTime;

        /// <summary>
        /// 播放本剧情音效表的下标：-1 = 不是音效；>=0 = <see cref="EventStory.Sfx"/> 下标。
        /// ★ 与 Key / ApplyTime 互斥，一条 effect 只做一件事。
        /// </summary>
        public int SfxIndex = -1;

        /// <summary>这条效果什么时候执行。空 = 必执行。</summary>
        public string Condition;

        public bool HasCondition => !string.IsNullOrEmpty(Condition);
        public bool HasKey => !string.IsNullOrEmpty(Key);
        public bool HasApplyTime => !string.IsNullOrEmpty(ApplyTime);
        public bool HasSfx => SfxIndex >= 0;
    }
}
