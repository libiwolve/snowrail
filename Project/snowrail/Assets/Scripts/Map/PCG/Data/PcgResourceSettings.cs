using System;
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 资源分布规则。**所有参数都在 Inspector 里调**，代码里不留魔法数字。
    ///
    /// 撒法两层（和雪层同一套思路）：
    ///   ① 低频噪声决定「这一带有没有」—— 资源要成簇，不然满图均匀点点像撒芝麻
    ///   ② 每一格再独立掷骰子决定「这一格有没有」—— 簇内也要有疏密
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/资源分布", fileName = "PcgResource")]
    public sealed class PcgResourceSettings : ScriptableObject
    {
        [Serializable]
        public sealed class Rule
        {
            [Tooltip("给自已看的名字，不影响逻辑")]
            public string name = "未命名";

            public ResourceKind kind = ResourceKind.Wood;

            [Tooltip("只在这些地形上撒。勾上 = 允许。山 0 / 雪原 1 / 平原 2 / 森林 3 / 湖 4 / 河 5；全勾 = 不限")]
            public bool[] terrainAllow = new bool[MapData.TerrainCount];

            [Tooltip("只在这些群落里撒（下标对应 PcgBiomeSettings.rules）。全不勾 = 不限群落")]
            public bool[] biomeAllow = new bool[0];

            [Tooltip("必须在森林核心（四周都是森林）—— 猎物这种要深林")]
            public bool requireForestCore;

            [Tooltip("必须紧挨水面（河或湖）—— 鱼这种")]
            public bool requireBank;

            [Tooltip("只在这些群落里撒（填群落名，运行时会去 PcgBiomeSettings 里找下标）。留空 = 不限群落")]
            public string[] biomeNames = new string[0];

            [Range(0f, 1f)]
            [Tooltip("这一格出现资源的概率（还会被成簇噪声调制）")]
            public float chance = 0.25f;

            [Range(1, 5)]
            [Tooltip("一格最多几个资源")]
            public int maxAmount = 3;
        }

        [Tooltip("关掉就整段跳过（不写 cell.Resources），方便临时关掉这项看别的")]
        public bool applyOnLoad = true;

        [Tooltip("成簇的尺度：越大簇越大。2.5 格 ≈ 二十来格一个斑（一片林子那么宽）")]
        public float clumpScale = 2.5f;

        [Tooltip("成簇强度 0 = 纯随机（撒芝麻）／1 = 完全跟着噪声走（大片有、大片没有）")]
        [Range(0f, 1f)]
        public float clump = 0.90f;

        public Rule[] rules = new Rule[0];

        /// <summary>代码里的默认表。改完要让用户点「资源：重置成代码默认值」才进 asset。</summary>
        public static PcgResourceSettings CreateDefault()
        {
            PcgResourceSettings s = CreateInstance<PcgResourceSettings>();
            s.rules = new Rule[]
            {
                // 枯木：森林里遍地是，苔原/冻沼零星也有（雪压断的树）
                MakeRule("枯木", ResourceKind.Wood, chance: 0.15f,
                         terrain: new[] { 3 }, biomes: new[] { "雪松林", "落叶松林", "白桦林", "阔叶枫林", "冻沼泥炭" }),

                // 地衣：苔原专属，是苔原唯一能入口的东西
                MakeRule("地衣苔藓", ResourceKind.Lichen, chance: 0.13f,
                         terrain: new[] { 1, 2 }, biomes: new[] { "冻土苔原" }),

                // 石头：碎石坡是唯一稳定产地，山脚也有一点
                MakeRule("石头", ResourceKind.Stone, chance: 0.40f,
                         terrain: new[] { 0 }, biomes: new[] { "碎石坡", "风吹雪脊" }),

                // 泥炭：冻沼专属（冻沼在地形 2 平原和 3 森林上都有）
                MakeRule("泥炭", ResourceKind.Peat, chance: 0.18f,
                         terrain: new[] { 2, 3 }, biomes: new[] { "冻沼泥炭" }),

                // 鱼：必须挨着水
                MakeRule("鱼", ResourceKind.Fish, chance: 0.16f, bank: true),

                // 猎物：深林里
                MakeRule("猎物", ResourceKind.Game, chance: 0.08f,
                         terrain: new[] { 3 }, biomes: new[] { "雪松林", "落叶松林", "阔叶枫林" }, core: true),
            };
            return s;
        }

        private static Rule MakeRule(string name, ResourceKind kind, float chance,
                                     int[] terrain = null, string[] biomes = null,
                                     bool core = false, bool bank = false)
        {
            Rule r = new Rule();
            r.name = name;
            r.kind = kind;
            r.chance = chance;
            if (terrain != null)
            {
                for (int i = 0; i < terrain.Length; i++)
                {
                    if (terrain[i] >= 0 && terrain[i] < r.terrainAllow.Length) r.terrainAllow[terrain[i]] = true;
                }
            }
            // biomes 是名字，运行时由 PcgResource 按 PcgBiomeSettings 解成下标
            r.biomeNames = biomes ?? new string[0];
            r.requireForestCore = core;
            r.requireBank = bank;
            return r;
        }

        /// <summary>把 biomeNames 解成 biomeAllow 掩码。PcgResource.Apply 开头调一次。</summary>
        public void ResolveNames(PcgBiomeSettings biome)
        {
            for (int i = 0; i < rules.Length; i++)
            {
                Rule r = rules[i];
                if (r.biomeNames == null || r.biomeNames.Length == 0) { r.biomeAllow = new bool[0]; continue; }
                bool[] allow = new bool[32];
                bool any = false;
                for (int k = 0; k < r.biomeNames.Length; k++)
                {
                    string n = r.biomeNames[k];
                    if (string.IsNullOrEmpty(n) || biome == null) continue;
                    for (int b = 0; b < biome.rules.Length; b++)
                    {
                        if (biome.rules[b] == null) continue;
                        if (biome.rules[b].name != n) continue;
                        if (b < allow.Length) allow[b] = true;
                        any = true;
                        break;
                    }
                }
                r.biomeAllow = any ? allow : new bool[0];
            }
        }
    }
}
