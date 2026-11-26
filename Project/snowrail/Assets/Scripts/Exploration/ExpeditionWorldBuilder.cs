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

            // These configurations are only read during this synchronous build.
            // Track owned copies explicitly; referenced source assets must survive.
            var ownedSettings = new List<ScriptableObject> { settings };
            if (art.settings == null)
                ownedSettings.AddRange(new ScriptableObject[] { settings.terrain, settings.snow,
                    settings.steam, settings.water, settings.tree, settings.climate,
                    settings.biome, settings.settlement, settings.resource });
            try
            {
                // 探险树密度独立于沙盘；默认回退配置沿用既有默认值。
                if (art.settings != null && settings.tree != null)
                {
                    settings.tree = Object.Instantiate(settings.tree);
                    ownedSettings.Add(settings.tree);
                    settings.tree.treeMinForest = art.treeMinForest;
                    settings.tree.treeMaxPerCell = art.treeMaxPerCell;
                    settings.tree.crownSeparation = art.treeCrownSeparation;
                }
                var terrainSettings = Object.Instantiate(settings.terrain);
                ownedSettings.Add(terrainSettings);
                terrainSettings.cellRadius = art.groundCellRadius;
                settings.terrain = terrainSettings;
                var ctx = new PcgContext(data, settings, root.transform, art.terrainMaterials, art.waterMaterials);
                var temporaryClearance = AttachPathClearance(data, plan, settings);
                if (temporaryClearance != null) ownedSettings.Add(temporaryClearance);
                if (art.boardStyle)
                {
                    root.AddComponent<ExpeditionBoardView>().Build(data, art.boardStyle);
                    return root;
                }
                if (art.terrain) new PcgTerrainLayer(art.groundPaletteBlend).Build(ctx);
                if (art.lake) new LakeLayer().Build(ctx);
                if (art.water) new WaterLayer(includeBiomePools: context == null).Build(ctx);
                if (art.snow) new SnowLayer(art.groundPaletteBlend).Build(ctx);
                if (art.soil) new SoilLayer().Build(ctx);
                if (art.bush) new BushLayer().Build(ctx);
                if (art.tree) new TreeLayer(art.treeGrouping, art.treeCrownWidth, art.bareDeadTrees).Build(ctx);
                if (art.stone) new StoneLayer().Build(ctx);
                if (art.steam) new SteamLayer().Build(ctx);
                ExpeditionBiomeCover.Build(data, art, root.transform);
                var heroArt = Resources.Load<ExpeditionBiomeHeroArt>("Expedition/BiomeHeroes");
                if (heroArt != null) ExpeditionBiomeHeroes.Build(data, art, heroArt, root.transform);
            }
            finally
            {
                data.Placement = null;
                for (int i = ownedSettings.Count - 1; i >= 0; i--)
                    if (ownedSettings[i] != null) Object.DestroyImmediate(ownedSettings[i]);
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
                    var street = ExpeditionContextSlot.Station?.Streets?.Path(from.Id, to.Id);
                    if (street != null)
                    {
                        var route = new Vector3[street.Length];
                        for (int p = 0; p < route.Length; p++) route[p] = new Vector3(street[p].x, 0, street[p].y);
                        paths.Add(route);
                        continue;
                    }
                    if (plan.LinkRoutes.TryGetValue(key,out var points))
                    {
                        var route=new Vector3[points.Length/2];
                        for(int p=0;p<route.Length;p++)route[p]=new Vector3(points[p*2],0,points[p*2+1]);
                        paths.Add(route);continue;
                    }
                    paths.Add(new[]
                    {
                        new Vector3(from.X, 0f, from.Z),
                        new Vector3(to.X, 0f, to.Z),
                    });
                }
            }

            if (paths.Count == 0) return null;
            var station = ExpeditionContextSlot.Station;
            if (station?.Streets != null)
                foreach (var node in station.Profile.nodes)
                    if (station.TryGetStreetBuilding(node.id, out var building, out _))
                    {
                        var stop = station.Profile.StreetPoint(node.streetCell);
                        paths.Add(new[] { new Vector3(stop.x, 0, stop.y), new Vector3(building.x, 0, building.y) });
                    }
            if (station?.Streets != null)
                foreach (var cell in station.Profile.courtyardCells)
                {
                    var p = station.Profile.StreetPoint(cell);
                    var point = new Vector3(p.x, 0, p.y);
                    paths.Add(new[] { point, point });
                }
            PcgClearanceSettings clearance = settings.clearance;
            bool temporary = clearance == null;
            if (temporary) clearance = ScriptableObject.CreateInstance<PcgClearanceSettings>();
            if (ExpeditionContextSlot.Station?.Streets != null)
            {
                if (!temporary) clearance = Object.Instantiate(clearance);
                temporary = true;
                clearance.trackHalfWidth = Mathf.Max(clearance.trackHalfWidth, ExpeditionContextSlot.Station.Streets.Radius);
            }
            data.Placement = PcgPlacementMask.ForPaths(data, clearance, paths, ExpeditionContextSlot.Station?.SceneryClearance());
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
