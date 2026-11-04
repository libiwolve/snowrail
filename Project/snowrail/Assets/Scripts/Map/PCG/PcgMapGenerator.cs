using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 总装台：拿一份数据 + 一套参数，按顺序把每一层拼起来。
    /// 加一层 = new XxxLayer() 放进列表，其它层一个字都不用改。
    /// </summary>
    public sealed class PcgMapGenerator
    {
        public const string RootName = "[PCG]";

        private readonly List<IPcgLayer> _layers = new List<IPcgLayer>();

        public PcgMapGenerator()
        {
            // ★以后加聚落/资源/铁轨，就往这里加一行
            _layers.Add(new TerrainLayer());
            _layers.Add(new LakeLayer());
            _layers.Add(new WaterLayer());
            _layers.Add(new SnowLayer());    // 雪在地形+水之后、树之前盖上去
            _layers.Add(new SoilLayer());    // 土斑在雪之后、灌木之前
            _layers.Add(new BushLayer());    // 灌木在树之前：先铺地被，树再立上去
            _layers.Add(new TreeLayer());
            _layers.Add(new SteamLayer());   // 地热蒸汽放最上面：半透明，不挡任何东西
        }

        public IList<IPcgLayer> Layers { get { return _layers; } }

        public GameObject Generate(MapData data, PcgSettings settings,
                                   Material[] terrainMats, Material[] waterKinds)
        {
            if (data == null)
            {
                Debug.LogError("[PCG] 没有地图数据，生成取消");
                return null;
            }
            if (settings == null) settings = PcgSettings.CreateDefault();

            // 温度场重算冰：参数在 PcgClimate.asset 里；climate 留空或 applyOnLoad 关掉就跳过。
            PcgClimate.Apply(data, settings.climate);

            // 湖面高程：必须在 TerrainLayer 之前算好 —— 地形层要拿它当湖底，湖泊层要拿它当水面。
            PcgLakeBasin.Apply(data, settings);

            // 群落：读上面算好的温度 + 数据里的湿度/森林，给每格定一种自然景。
            // 地面色（TerrainLayer）和树（TreeLayer）都按它取规则；biome 留空就整段跳过。
            PcgBiome.Apply(data, settings.biome);

            // 聚落：宜居分 × 人气噪声 → 分位阈值 → 连通域 → 村/镇/城。
            // 这层只算数据（写 cell.Settlement），不建任何物体；砍树铺地是 SettlementLayer 的事。
            PcgSettlement.Apply(data, settings.settlement);

            // 资源：按地形 + 群落 + 成簇噪声撒「这一格有什么」。要在 biome 之后 —— 规则按群落名筛选。
            // 同样只算数据（写 cell.Resources / cell.ResourceAmount），出模型是 ResourceLayer 的事。
            PcgResourceSettings resSet = settings.resource;
            if (resSet == null)
            {
                // 干净环境（刚 clone、asset 丢了）不该静默跳过 —— 用代码默认规则跑一次。
                Debug.LogWarning("[PCG] PcgSettings.resource 没挂，改用 PcgResourceSettings.CreateDefault() 兜底。");
                resSet = PcgResourceSettings.CreateDefault();
            }
            if (resSet != null && resSet.applyOnLoad)
            {
                PcgResource.Apply(data, resSet, settings.biome);
            }

            var root = new GameObject(RootName);
            var ctx = new PcgContext(data, settings, root.transform, terrainMats, waterKinds);

            int built = 0;
            for (int i = 0; i < _layers.Count; i++)
            {
                IPcgLayer layer = _layers[i];
                if (layer == null || !layer.Enabled) continue;
                layer.Build(ctx);
                built++;
            }

            Debug.Log(string.Format("[PCG] 总装完成：{0} 格 / {1} 层（{2}）",
                data.Cells.Length, built, RootName));
            return root;
        }
    }
}
