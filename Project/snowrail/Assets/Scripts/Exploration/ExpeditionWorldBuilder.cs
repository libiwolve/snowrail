using System.Collections.Generic;
using Snowrail.Map.PCG;
using UnityEngine;
using PcgTerrainLayer = Snowrail.Map.PCG.TerrainLayer;

namespace Snowrail.Exploration
{
    /// <summary>用沙盘的层系统搭一块探险图世界（只做表现，不跑沙盘的气候/群落/聚落前置）。</summary>
    public static class ExpeditionWorldBuilder
    {
        public static GameObject Build(PcgExplorationContext context, ExpeditionMapPlan plan,
                                       ExpeditionWorldArt art, Transform parent,
                                       out MapData data, out float gridW, out float gridL)
        {
            data = ExpeditionContextMapData.Build(context, plan, art, out gridW, out gridL);

            var root = new GameObject("[探险世界]");
            if (parent != null) root.transform.SetParent(parent, false);

            PcgSettings settings = art.settings != null
                ? Object.Instantiate(art.settings)
                : PcgSettings.CreateDefault();

            // 探险图比沙盘小得多：树的密度阈值单独调，别改沙盘那份设置。
            if (art.settings != null && settings.tree != null)
            {
                settings.tree = Object.Instantiate(settings.tree);
                settings.tree.treeMinForest = art.treeMinForest;
                settings.tree.treeMaxPerCell = art.treeMaxPerCell;
            }

            var ctx = new PcgContext(data, settings, root.transform, art.terrainMaterials, art.waterMaterials);
            PcgClearanceSettings temporaryClearance = AttachPathClearance(data, plan, settings);
            try
            {
                if (art.terrain) new PcgTerrainLayer().Build(ctx);
                if (art.lake) new LakeLayer().Build(ctx);
                if (art.water) new WaterLayer().Build(ctx);
                if (art.snow) new SnowLayer().Build(ctx);
                if (art.soil) new SoilLayer().Build(ctx);
                if (art.bush) new BushLayer().Build(ctx);
                if (art.tree) new TreeLayer().Build(ctx);
                if (art.stone) new StoneLayer().Build(ctx);
                if (art.steam) new SteamLayer().Build(ctx);
                ExpeditionBiomeCover.Build(data, art, root.transform);
                var heroArt = Resources.Load<ExpeditionBiomeHeroArt>("Expedition/BiomeHeroes");
                if (heroArt != null) ExpeditionBiomeHeroes.Build(data, art, heroArt, root.transform);
            }
            finally
            {
                data.Placement = null;
                if (temporaryClearance != null) Object.DestroyImmediate(temporaryClearance);
            }

            return root;
        }

        private static PcgClearanceSettings AttachPathClearance(MapData data, ExpeditionMapPlan plan,
                                                                 PcgSettings settings)
        {
            if (data == null || plan == null || plan.Nodes == null || settings == null) return null;
            var paths = new List<Vector3[]>();
            var seen = new HashSet<long>();
            for (int a = 0; a < plan.Nodes.Count; a++)
            {
                int[] links = plan.Nodes[a].Links;
                if (links == null) continue;
                for (int i = 0; i < links.Length; i++)
                {
                    int b = links[i];
                    if (b <= a || b >= plan.Nodes.Count) continue;
                    long key = ((long)a << 32) | (uint)b;
                    if (!seen.Add(key)) continue;
                    ExpeditionNodeSpec from = plan.Nodes[a];
                    ExpeditionNodeSpec to = plan.Nodes[b];
                    paths.Add(new[]
                    {
                        new Vector3(from.X, 0f, from.Z),
                        new Vector3(to.X, 0f, to.Z),
                    });
                }
            }

            if (paths.Count == 0) return null;
            PcgClearanceSettings clearance = settings.clearance;
            bool temporary = clearance == null;
            if (temporary) clearance = ScriptableObject.CreateInstance<PcgClearanceSettings>();
            data.Placement = PcgPlacementMask.ForPaths(data, clearance, paths);
            return temporary ? clearance : null;
        }

        /// <summary>世界 XZ → 该点脚下的地形高度（按格心最近邻，P0 够用）。</summary>
        public static float HeightAt(MapData data, float x, float z)
        {
            if (data == null || data.Cells == null || data.Cells.Length == 0) return 0f;

            float best = float.MaxValue;
            float height = 0f;
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                float dx = c.X - x;
                float dz = c.Z - z;
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; height = c.Height; }
            }
            return height;
        }
    }
}
