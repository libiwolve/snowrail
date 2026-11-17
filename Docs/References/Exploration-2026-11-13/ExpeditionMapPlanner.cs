// =============================================================================
//  ExpeditionMapPlanner.cs —— 一次完整规划的入口（纯算法）
//  归属：Scripts/Exploration/
//
//  顺序（用户口径，不要改）：节点 → 地形 → 道具 → 校验。
//
//  失败策略（R10）：
//    硬约束不过 → 换一个派生种子重来（最多 MaxAttempts 次）；
//    全部失败   → 返回“硬违规最少、软分最好”的那次，并在报告里标 FAIL。
//    这样即使某张图不完美，玩家也不会卡在加载里。
//
//  ★ 种子派生：第 0 次尝试就用调用方给的 seed（保证同上下文同图）；
//    之后每次 +0x9E3779B9，序列固定，可复现。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    public static class ExpeditionMapPlanner
    {
        /// <summary>按规则生成一张地图；report 永远非空（失败时 Passed=false + 违规列表）。</summary>
        public static ExpeditionMapPlan Build(int seed, ExpeditionTerrainRules rules,
                                              out ExpeditionMapReport report)
        {
            if (rules == null) rules = ExpeditionTerrainRules.Default();
            rules.Sanitize();

            report = null;
            ExpeditionMapPlan best = null;
            ExpeditionMapReport bestReport = null;
            int attempts = Math.Max(1, rules.Generation.MaxAttempts);

            for (int attempt = 0; attempt < attempts; attempt++)
            {
                int attemptSeed = Mix(seed, attempt);
                var plan = BuildOnce(attemptSeed, attempt, rules);

                var rep = new ExpeditionMapReport { Seed = attemptSeed, Attempt = attempt };
                var violations = ExpeditionTerrainValidator.Validate(plan);
                rep.Violations.AddRange(violations);
                rep.Passed = rep.HardViolationCount == 0;
                rep.Score = ExpeditionTerrainValidator.Score(plan);
                ExpeditionTerrainValidator.FillStats(plan, rep);

                if (rep.Passed)
                {
                    report = rep;
                    return plan;
                }

                if (best == null || Better(rep, bestReport))
                {
                    best = plan;
                    bestReport = rep;
                }
            }

            report = bestReport;
            return best;
        }

        /// <summary>只生成一次（编辑器调参 / 预览用；不重试）。</summary>
        public static ExpeditionMapPlan BuildOnce(int seed, int attempt, ExpeditionTerrainRules rules)
        {
            if (rules == null) rules = ExpeditionTerrainRules.Default();
            rules.Sanitize();

            var plan = new ExpeditionMapPlan
            {
                Seed = seed,
                Attempt = attempt,
                MapWidth = rules.Node.MapWidth,
                MapLength = rules.Node.MapLength,
                GridW = rules.Bake.GridResX,
                GridH = rules.Bake.GridResY,
                Rules = rules,
            };

            var cfg = ExpeditionNodeConfig.Default(seed);
            cfg.Layers = rules.Node.Layers;
            cfg.MinPerLayer = rules.Node.MinPerLayer;
            cfg.MaxPerLayer = rules.Node.MaxPerLayer;
            cfg.MapWidth = rules.Node.MapWidth;
            cfg.MapLength = rules.Node.MapLength;
            // 多留 0.05：节点正好压在「距纸边 = margin」的边界上时，
            // 浮点误差会让校验器误判成越界（Unity 的优化编译就踩过一次）。
            cfg.MarginX = rules.Node.EdgeMarginX + 0.05f;
            cfg.MarginZ = rules.Node.EdgeMarginZ + 0.05f;
            cfg.MinSpacing = rules.Node.SameLayerSpacing;
            cfg.AnySpacing = rules.Node.AnyNodeSpacing;
            cfg.LayerJitterZ = rules.Node.LayerJitterZ;
            cfg.LinkChance = rules.Node.LinkChance;

            plan.Nodes = ExpeditionNodeField.Generate(cfg);
            if (plan.Nodes.Count == 0) return plan;

            plan.NodeBiomes = ExpeditionTerrainField.AssignNodeBiomes(seed, plan.Nodes, rules);
            // 地标语义跟着地形走（雪原=营地/补给站，林地=教堂/废墟），
            // 一出来就把「令牌 / 建筑墨迹 / 名牌」的占位算好，后面地形/道具都按它避让（R13）。
            plan.NodePoi = ExpeditionPoiField.Assign(plan.Nodes, plan.NodeBiomes, seed);
            plan.Landmarks = ExpeditionLandmarks.Build(plan.Nodes, plan.NodeBiomes, plan.NodePoi, rules);

            plan.Grid = ExpeditionTerrainField.BuildBiomeGrid(
                plan.Nodes, plan.NodeBiomes,
                plan.GridW, plan.GridH,
                plan.MapWidth, plan.MapLength,
                seed, rules);

            byte[] feature;
            float[] height;
            ExpeditionFeatureField.Build(
                plan.Nodes, plan.Grid, plan.GridW, plan.GridH,
                plan.MapWidth, plan.MapLength,
                seed, rules, plan.Landmarks,
                out feature, out height, plan.Features, plan.Drifts);
            plan.Feature = feature;
            plan.Height = height;

            plan.Props = ExpeditionPropField.Generate(
                plan.Nodes, plan.Grid, plan.Feature, plan.GridW, plan.GridH,
                plan.MapWidth, plan.MapLength,
                seed, rules, plan.Landmarks);

            return plan;
        }

        private static int Mix(int seed, int attempt)
        {
            unchecked
            {
                if (attempt == 0) return seed == 0 ? 1 : seed;
                const int Step = -1640531527;   // 0x9E3779B9 的有符号写法
                return seed + attempt * Step;
            }
        }

        private static bool Better(ExpeditionMapReport a, ExpeditionMapReport b)
        {
            if (b == null) return true;
            int ha = a.HardViolationCount, hb = b.HardViolationCount;
            if (ha != hb) return ha < hb;
            if (a.Violations.Count != b.Violations.Count) return a.Violations.Count < b.Violations.Count;
            return a.Score < b.Score;
        }
    }
}
