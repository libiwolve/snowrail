using System;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    [Serializable]
    public struct PcgForestTree
    {
        public int cellId, variant, palette;
        public Vector3 position;
        public float height;
        public Vector2 colorJitter;
    }

    /// <summary>Stable per-cell ecological candidates, followed by the shared world's placement mask.</summary>
    public static class PcgForestScatter
    {
        public static List<PcgForestTree> Candidates(MapData map, PcgBiomeSettings biome, PcgForestProfile profile,
            int col, int row, int columns, int rows,PcgLandscapeData landscape=null)
        {
            if (map == null || !biome || !profile || profile.minimumForest < 0 || profile.minimumForest >= 1 ||
                profile.density < 0 || profile.densityExponent <= 0 || profile.treeHeight <= 0 ||
                profile.heightVariation < 0 || profile.heightVariation >= 1 || profile.variantWeights.x < 0 ||
                profile.variantWeights.y < 0 || profile.variantWeights.z < 0 ||
                profile.variantWeights.x + profile.variantWeights.y + profile.variantWeights.z <= 0 ||
                col < 0 || row < 0 || columns <= 0 || rows <= 0 || col >= map.Cols || row >= map.Rows)
                throw new ArgumentException("植被输入、权重或格范围不完整。");
            if(profile.palette&&profile.palette.source!=biome)throw new ArgumentException("树木颜色与分布必须使用同一群落源。");
            if(landscape!=null&&!ReferenceEquals(landscape.Map,map))throw new ArgumentException("森林适生必须来自同一地图实例。");
            if(profile.woodland&&profile.woodland.precipitation)profile.woodland.precipitation.ValidateMap(map);
            var result = new List<PcgForestTree>();
            for (int r = row; r < Math.Min(map.Rows, row + rows); r++)
            for (int c = col; c < Math.Min(map.Cols, col + columns); c++)
            {
                var cell = map.Cells[r * map.Cols + c];
                if (cell.HasWater || cell.WaterDist <= profile.bankClearCells) continue;
                float weight=profile.woodland?profile.woodland.Weight(cell):cell.Forest;
                bool covered=landscape!=null&&landscape.Covers(cell.Index);
                if(covered)weight*=landscape.Multiplier(cell.Index);
                if(weight<=profile.minimumForest)continue;
                var rule = biome.RuleOf(cell.Biome);
                if (rule == null || rule.steamPerCell > 0 || rule.treeDensity <= 0) continue;
                float slope = 0;
                foreach (int id in cell.Neighbours)
                {
                    var next = map.Cells[id]; float dx = next.X - cell.X, dz = next.Z - cell.Z;
                    slope = Mathf.Max(slope, Mathf.Abs(cell.Height - next.Height) / Mathf.Max(.01f, Mathf.Sqrt(dx * dx + dz * dz)));
                }
                if (!covered && slope > profile.maximumSlope) continue;
                float forest = Mathf.Clamp01((weight - profile.minimumForest) / (1 - profile.minimumForest));
                float expected = Mathf.Pow(forest, profile.densityExponent) * profile.density * rule.treeDensity;
                if (expected > 64 || float.IsNaN(expected) || float.IsInfinity(expected))
                    throw new InvalidOperationException("每格候选树数量异常，请检查植被密度和群落倍率。");
                int count = Mathf.FloorToInt(expected);
                if (Sample(profile.seed, cell.Index, 0) < expected - count) count++;
                for (int i = 0; i < count; i++)
                {
                    int salt = 1 + i * 4;
                    float angle = Sample(profile.seed, cell.Index, salt) * Mathf.PI * 2;
                    float radius = Mathf.Sqrt(Sample(profile.seed, cell.Index, salt + 1)) * map.CellW * .4f;
                    float height = profile.treeHeight * Mathf.Max(.05f, rule.treeHeight) *
                        (1 + (Sample(profile.seed, cell.Index, salt + 2) * 2 - 1) * profile.heightVariation);
                    var weights=profile.palette?profile.palette.Weights(cell.Biome,profile.variantWeights):profile.variantWeights;
                    if(profile.fringeHeight<1 && profile.fringeHeight>=.4f){
                        float exposure=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.66f,forest));
                        height*=1-(1-profile.fringeHeight)*exposure*(.55f+.45f*Sample(profile.seed,cell.Index,40001+i));
                    }
                    float choice = Sample(profile.seed, cell.Index, salt + 3) * (weights.x+weights.y+weights.z);
                    result.Add(new PcgForestTree
                    {
                        palette=profile.palette?profile.palette.Pick(cell.Biome,Sample(profile.seed,cell.Index,10001+i)):0,
                        colorJitter=new Vector2((Sample(profile.seed,cell.Index,20001+i)*2-1)*profile.colorVariation.x,(Sample(profile.seed,cell.Index,30001+i)*2-1)*profile.colorVariation.y),
                        cellId = cell.Index, position = new Vector3(cell.X + Mathf.Cos(angle) * radius, cell.Height, cell.Z + Mathf.Sin(angle) * radius),
                        height = height, variant = choice < weights.x ? 0 : choice < weights.x + weights.y ? 1 : 2
                    });
                }
            }
            return result;
        }

        public static List<PcgForestTree> Filter(MapData map, IEnumerable<PcgForestTree> candidates, PcgForestProfile profile)
        {
            if (map?.Placement == null || !profile || profile.variants == null || profile.variants.Length != 3 || profile.referenceHeight <= 0)
                throw new ArgumentException("过滤树木必须提供统一净空和完整树形资产。");

            var result = new List<PcgForestTree>();
            var radii = new Dictionary<Mesh,float>();
            foreach (var tree in candidates)
            {
                if (tree.variant < 0 || tree.variant >= 3) throw new ArgumentException("树形编号越界。");
                var mesh=profile.Model(tree);if(!mesh)throw new ArgumentException("树形模型缺失。");
                if(!radii.TryGetValue(mesh,out float radius)){
                    var bounds=mesh.bounds;
                    float x=Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x)),z=Mathf.Max(Mathf.Abs(bounds.min.z),Mathf.Abs(bounds.max.z));
                    radius=Mathf.Sqrt(x*x+z*z)/profile.referenceHeight;radii.Add(mesh,radius);
                }
                if (!map.Placement.Blocks(tree.position.x, tree.position.z, true, radius * tree.height)) result.Add(tree);
            }
            return result;
        }

        /// <summary>Ground filtered trees once, before generating either near models or far proxies.
        /// The actual model's lowest vertices must remain at or below the terrain, including on slopes.</summary>
        public static List<PcgForestTree> Ground(MapData map,IReadOnlyList<PcgForestTree> trees,PcgForestProfile profile,IMapSurface surface)
        {
            if(map==null||surface==null||!ReferenceEquals(surface.Map,map)||trees==null||!profile
                ||profile.variants==null||profile.variants.Length!=3||profile.referenceHeight<=0)
                throw new ArgumentException("树木贴地必须消费同一份地图表面及完整模型配置。");
            var bases=new Dictionary<Mesh,Vector3[]>();
            Vector3[] Support(Mesh mesh){
                if(bases.TryGetValue(mesh,out var cached))return cached;
                if(!mesh||!mesh.isReadable)throw new ArgumentException("贴地需要可读取的源树形网格。");
                var vertices=mesh.vertices;
                if(vertices.Length==0)throw new ArgumentException("源树形网格为空。");
                float lowest=float.PositiveInfinity;foreach(var vertex in vertices)lowest=Mathf.Min(lowest,vertex.y);
                var support=new HashSet<Vector3>();foreach(var vertex in vertices)if(vertex.y<=lowest+.00001f)support.Add(vertex);
                var points=new Vector3[support.Count];support.CopyTo(points);bases.Add(mesh,points);return points;
            }
            var result=new List<PcgForestTree>(trees.Count);
            foreach(var source in trees)
            {
                if(source.variant<0||source.variant>=3||source.height<=0||float.IsNaN(source.height)||float.IsInfinity(source.height))
                    throw new ArgumentException("树形编号或尺寸无效。");
                var tree=source;float scale=tree.height/profile.referenceHeight;
                float y=Sample(tree.position.x,tree.position.z);
                foreach(var support in Support(profile.Model(tree)))
                    y=Mathf.Min(y,Sample(tree.position.x+support.x*scale,tree.position.z+support.z*scale)-support.y*scale);
                tree.position.y=y;result.Add(tree);
            }
            return result;
            float Sample(float x,float z)
            {
                if(!surface.TrySample(x,z,out float h)||float.IsNaN(h)||float.IsInfinity(h))
                    throw new InvalidOperationException("树木落点超出有效地表，不能退回旧格高。");
                return h;
            }
        }

        static float Sample(int seed, int cell, int salt)
        {
            unchecked
            {
                uint n = (uint)seed ^ ((uint)cell * 0x9E3779B9u) ^ ((uint)salt * 0x85EBCA6Bu);
                n ^= n >> 16; n *= 0x7FEB352Du; n ^= n >> 15; n *= 0x846CA68Bu; n ^= n >> 16;
                return (n & 0xFFFFFFu) / 16777216f;
            }
        }
    }
}


