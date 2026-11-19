using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 资源分布的总开关 + 全局撒法参数。
    ///
    /// **每种资源自己的东西（id / 名字 / 颜色 / 地形 / 群落 / 概率 / 上限）都在各自的
    /// `ResourceDef` asset 里**（`Assets/Settings/Resources/`），这里只留两个"全图一起调"的旋钮：
    ///   ① `clumpScale` —— 资源斑块多大
    ///   ② `clump`      —— 成簇强度（0 = 撒芝麻，1 = 大片有/大片没有）
    ///
    /// 撒法两层（和雪层同一套思路）：
    ///   ① 低频噪声决定「这一带有没有」—— 资源要成簇，不然满图均匀点点像撒芝麻
    ///   ② 每一格再独立掷骰子决定「这一格有没有」—— 簇内也要有疏密
    /// 平均密度 ≈ `def.chance`（噪声项均值 1.0）。
    ///
    /// 位序不靠枚举，靠「`resources` 里出现过的 id 按 ordinal 排一次序」，确定性排序 ⇒ id 不改则位序不变。
    /// 上限：`MapCell.Resources` 是 int ⇒ 最多 32 种。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/资源分布", fileName = "PcgResource")]
    public sealed class PcgResourceSettings : ScriptableObject
    {
        [Tooltip("关掉就整段跳过（不写 cell.Resources），方便临时关掉这项看别的")]
        public bool applyOnLoad = true;

        [Tooltip("成簇的尺度：越大簇越大。2.5 格 ≈ 二十来格一个斑（一片林子那么宽）")]
        public float clumpScale = 2.5f;

        [Tooltip("成簇强度 0 = 纯随机（撒芝麻）／1 = 完全跟着噪声走（大片有、大片没有）")]
        [Range(0f, 1f)]
        public float clump = 0.90f;

        [Tooltip("这张图上撒哪些资源。加一种资源就往这里拖一个 ResourceDef，代码不用改")]
        public ResourceDef[] resources = new ResourceDef[0];

        // ---------- 表现：贴地那几种资源怎么"画"在格子上 ----------
        // 2026-11-05 用户：「矿类的可以在局部地表露一点，然后枯木和猎物就不用了（地图里原本就有），
        //   泥炭就是让泥土颜色更深一点，石头我们可能需要那种低三角面的建模」。
        // ⇒ 分两类：贴地的靠染色（不占模型），立起来的靠模型（石头交给 StoneLayer）。
        //   染色是按 cell.Resources 位掩码逐格判断的 —— 只染"这一格真的长了"的格子，
        //   不动整片群落色（否则没长泥炭的冻沼也会跟着变深，就看不出哪儿有泥炭了）。

        [Tooltip("泥炭格把地面压深多少（0 = 不压，1 = 压到很黑）。只作用于长了泥炭的格子，邻居不受影响")]
        [Range(0f, 1f)]
        public float peatDarken = 0.38f;

        [Tooltip("地衣苔藓格把地面偏黄绿多少（0 = 不着色）")]
        [Range(0f, 1f)]
        public float lichenTint = 0.32f;

        /// <summary>代码里的默认值。只造两个全局旋钮，具体资源让用户拖 —— 代码造不出 asset。</summary>
        public static PcgResourceSettings CreateDefault()
        {
            PcgResourceSettings s = CreateInstance<PcgResourceSettings>();
            s.applyOnLoad = true;
            s.clumpScale = 2.5f;
            s.clump = 0.90f;
            s.resources = new ResourceDef[0];
            return s;
        }
    }
}
