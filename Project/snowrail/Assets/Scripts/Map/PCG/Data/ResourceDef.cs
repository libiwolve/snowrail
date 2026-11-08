using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>资源大类（背包分组、掉落表筛选用）。</summary>
    public enum ResourceCategory
    {
        /// <summary>没分类 —— 新加的还没想好放哪</summary>
        None = 0,
        /// <summary>燃料：能烧的（枯木、泥炭、煤）</summary>
        Fuel = 1,
        /// <summary>食物：能吃的（地衣、鱼、猎物）</summary>
        Food = 2,
        /// <summary>材料：能造的（石头、木头、金属）</summary>
        Material = 3,
        /// <summary>工具/器械：拾到就能用的</summary>
        Tool = 4,
        /// <summary>文明记忆：书、图纸、药品 —— 只在遗迹里</summary>
        Knowledge = 5,
    }

    /// <summary>
    /// 一种资源的**定义 + 撒点规则**，一个 asset 装完。
    ///
    /// ★ 为什么规则也放在这里（而不是留一张 PcgResourceSettings.rules 表）：
    ///   资源的"身份"（id/名字/图标/分类）和"它长在哪"（地形/群落/坡度/上限）本来就是同一件事。
    ///   拆成两个地方，改一个资源的产地要来回切两个 asset，还容易对不上号。
    ///   现在：**一个资源 = 一个 asset**，别处（背包 / UI / 掉落表 / 事件奖励）拖同一个引用即可。
    ///
    /// ★ 加一种新资源三步：
    ///   ① 右键 Create → Snowrail/PCG/资源定义 → 存进 `Assets/Settings/Resources/`
    ///   ② 把 id / 显示名 / 颜色 / 分类 / 在哪长 都填了
    ///   ③ 打开 `PcgResource.asset`，把新 asset 拖进 `resources` 数组
    ///   **不写代码、不编译。**
    ///
    /// ★ id 定了别改 —— 存档、离线预览脚本、事件配置都按 id 对齐。
    /// </summary>
    [CreateAssetMenu(menuName = "Snowrail/PCG/资源定义", fileName = "Res")]
    public sealed class ResourceDef : ScriptableObject
    {
        // ---------------- 身份 ----------------

        [Tooltip("唯一键（小写英文，如 wood / stone / sulfur）。改了旧存档就对不上")]
        public string id = "wood";

        [Tooltip("给玩家看的名字")]
        public string displayName = "枯木";

        [Tooltip("地图 / 背包里的显示色")]
        public Color color = new Color(0.6f, 0.6f, 0.6f, 1f);

        [TextArea(2, 4)]
        [Tooltip("一句话描述，拾取时给玩家看")]
        public string description = "";

        [Tooltip("大类：背包分组、掉落表筛选都用它")]
        public ResourceCategory category = ResourceCategory.Material;

        [Tooltip("背包里一叠最多多少个。和下面「一格最多几个」不是一回事")]
        public int stackLimit = 20;

        // ---------------- 撒点规则 ----------------

        [Tooltip("只在这些地形上撒。勾上 = 允许。全勾 = 不限")]
        public bool[] terrainAllow = new bool[MapData.TerrainCount];

        [Tooltip("只在这些群落里撒（填群落名，运行时会去 PcgBiomeSettings 里找下标）。留空 = 不限群落")]
        public string[] biomeNames = new string[0];

        [Tooltip("地热下限 0~1（0 = 不限）。温泉成泉、煤矿成矿都靠它 ——「有地热」是成因，不是结果")]
        [Range(0f, 1f)]
        public float minGeo = 0f;

        [Tooltip("离森林最多几格（0 = 不限）。煤矿这种要「古代森林 + 地质活动」：近林 + 有地热")]
        public int maxForestDist = 0;

        [Tooltip("必须在森林核心（四周都是森林）—— 猎物这种要深林")]
        public bool requireForestCore;

        [Tooltip("必须紧挨水面（河或湖）—— 鱼这种。勾上后就只撒在陆地岸线上")]
        public bool requireBank;

        [Tooltip("海拔下限 0~1（0 = 不限）。按全图高度归一化，不是绝对米数")]
        [Range(0f, 1f)]
        public float minHeight = 0f;        [Tooltip("海拔上限 0~1（1 = 不限）")]
        [Range(0f, 1f)]
        public float maxHeight = 1f;

        [Tooltip("坡度下限（0 = 不限）。碎石坡这种要陡：0.6 以上")]
        [Range(0f, 3f)]
        public float minSlope = 0f;

        [Tooltip("坡度上限（3 = 不限）")]
        [Range(0f, 3f)]
        public float maxSlope = 3f;

        [Tooltip("全图最多撒多少格（0 = 不限）。稀有感：渔点只有 5 处")]
        public int maxCells = 0;

        [Range(0f, 1f)]
        [Tooltip("这一格出现的概率（还会被成簇噪声调制）")]
        public float chance = 0.25f;

        [Range(1, 5)]
        [Tooltip("一格最多几个")]
        public int maxAmount = 3;

        // ---------------- 运行时派生 ----------------

        /// <summary>由 biomeNames 解出来的群落掩码。生成时算一次，不序列化、不进 Inspector。</summary>
        [System.NonSerialized]
        public bool[] biomeAllow = new bool[0];

        /// <summary>把 biomeNames 解成 biomeAllow 掩码。PcgResource.Apply 开头对每个 def 调一次。</summary>
        public void ResolveBiomes(PcgBiomeSettings biome)
        {
            if (biomeNames == null || biomeNames.Length == 0)
            {
                biomeAllow = new bool[0];
                return;
            }

            bool[] allow = new bool[32];
            bool any = false;
            for (int k = 0; k < biomeNames.Length; k++)
            {
                string n = biomeNames[k];
                if (string.IsNullOrEmpty(n) || biome == null) continue;
                for (int b = 0; b < biome.rules.Length; b++)
                {
                    if (biome.rules[b] == null || biome.rules[b].name != n) continue;
                    if (b < allow.Length) allow[b] = true;
                    any = true;
                    break;
                }
            }
            biomeAllow = any ? allow : new bool[0];
        }
    }
}
