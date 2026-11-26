// =============================================================================
//  ExpeditionMapPlanner.cs —— 一次完整规划的入口（纯算法）
//  归属：Scripts/Exploration/
//
//  顺序：节点 → 地形事实 → 事件分配 → 事件地标 → 特征/道具 → 全量校验。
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
using Snowrail.Map.PCG;

namespace Snowrail.Exploration
{
    public static class ExpeditionMapPlanner
    {
        /// <summary>按规则生成一张地图；report 永远非空（失败时 Passed=false + 违规列表）。</summary>
        public static ExpeditionMapPlan Build(int seed, ExpeditionTerrainRules rules,
                                              out ExpeditionMapReport report)
            => Build(seed, rules, null, null, out report);

        public static ExpeditionMapPlan Build(int seed, ExpeditionTerrainRules rules,
            Func<ExpeditionMapPlan, bool> assignEvents, Func<ExpeditionMapPlan, bool> validateEvents,
            out ExpeditionMapReport report)
            => Build(seed, rules, assignEvents, validateEvents, null, out report);

        public static ExpeditionMapPlan Build(int seed, ExpeditionTerrainRules rules,
            Func<ExpeditionMapPlan, bool> assignEvents, Func<ExpeditionMapPlan, bool> validateEvents,
            Func<ExpeditionMapPlan, bool> advanceEvents, out ExpeditionMapReport report)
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
                var plan = BuildOnceCore(attemptSeed, attempt, rules, null,
                    assignEvents, validateEvents, advanceEvents);

                var rep = new ExpeditionMapReport { Seed = attemptSeed, Attempt = attempt };
                if (!plan.EventAssignmentValid)
                    rep.Violations.Add(new ExpeditionRuleViolation("Events", plan.EventAssignmentError ?? "节点缺少匹配事件"));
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
            => BuildOnceCore(seed, attempt, rules, null);

        /// <summary>只生成一次，地形由沙盘下车上下文决定。</summary>
        public static ExpeditionMapPlan BuildOnce(int seed, int attempt, ExpeditionTerrainRules rules,
                                                  PcgExplorationContext context)
            => BuildOnceCore(seed, attempt, rules, context);

        private static ExpeditionMapPlan BuildOnceCore(int seed, int attempt, ExpeditionTerrainRules rules,
                                                       PcgExplorationContext context,
                                                       Func<ExpeditionMapPlan, bool> assignEvents = null,
                                                       Func<ExpeditionMapPlan, bool> validateEvents = null,
                                                       Func<ExpeditionMapPlan, bool> advanceEvents = null)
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

            Dictionary<long, float[]> routes = null;
            plan.Nodes = context != null
                ? ExpeditionContextNodes.Generate(context, cfg, rules, out routes)
                : ExpeditionNodeField.Generate(cfg);
            if (routes != null) plan.LinkRoutes = routes;
            if (plan.Nodes.Count == 0) return plan;

            return CompleteLayout(plan, context, assignEvents, validateEvents, advanceEvents);
        }

        public static ExpeditionMapPlan CompleteLayout(ExpeditionMapPlan plan, PcgExplorationContext context,
            Func<ExpeditionMapPlan, bool> assignEvents, Func<ExpeditionMapPlan, bool> validateEvents,
            Func<ExpeditionMapPlan, bool> advanceEvents)
        {
            var rules = plan.Rules;
            int seed = plan.Seed;
            byte[] contextTheme = null;
            if (context != null)
            {
                ExpeditionContextSurface.Populate(context,plan);
                contextTheme = plan.Theme;

                int outsideNodes;
                var theme = ExpeditionContextTerrain.AssignNodeBiomes(context, plan.Nodes, seed, rules, out outsideNodes);
                plan.NodeTheme = theme;
                var structural = new ExpeditionBiome[theme.Length];
                for (int i = 0; i < theme.Length; i++)
                    structural[i] = ExpeditionContextTerrain.ToStructural(theme[i]);
                plan.NodeBiomes = structural;
            }
            else
            {
                plan.NodeBiomes = ExpeditionTerrainField.AssignNodeBiomes(seed, plan.Nodes, rules);
                plan.Grid = ExpeditionTerrainField.BuildBiomeGrid(plan.Nodes, plan.NodeBiomes,
                    plan.GridW, plan.GridH, plan.MapWidth, plan.MapLength, seed, rules);
            }

            if (assignEvents != null)
            {
                plan.EventAssignmentValid = assignEvents(plan);
                if (!plan.EventAssignmentValid)
                {
                    plan.EventAssignmentError = "节点缺少可分配的真实地理事件";
                    return plan;
                }
            }
            else
            {
                plan.NodePoi = ExpeditionPoiField.Assign(plan.Nodes, plan.NodeBiomes, seed, context);
            }

            while (true)
            {
                // 事件先选择地标语义，再创建其禁放区，后续山湖和道具都以事件地点避让。
                plan.Landmarks = ExpeditionLandmarks.Build(plan.Nodes, plan.NodeBiomes, plan.NodePoi, rules);

                if (context == null)
                {
                    byte[] feature;
                    float[] height;
                    ExpeditionFeatureField.Build(plan.Nodes, plan.Grid, plan.GridW, plan.GridH,
                        plan.MapWidth, plan.MapLength, seed, rules, plan.Landmarks,
                        out feature, out height, plan.Features, plan.Drifts);
                    plan.Feature = feature;
                    plan.Height = height;
                }

                plan.Props = ExpeditionPropField.Generate(
                    plan.Nodes, plan.Grid, plan.Feature, plan.GridW, plan.GridH,
                    plan.MapWidth, plan.MapLength, seed, rules, plan.Landmarks);
                if (context != null) ExpeditionContextSurface.FilterProps(plan, context);

                if (validateEvents == null || validateEvents(plan)) break;
                if (advanceEvents != null && advanceEvents(plan)) continue;

                plan.EventAssignmentValid = false;
                plan.EventAssignmentError = "候选事件的地形特征或必需近邻道具均未满足";
                break;
            }

            return plan;
        }

        /// <summary>
        /// 按沙盘下车上下文生成：节点地形、结构网格都来自 PcgExplorationContext 的事实。
        /// 下车点被地图拒绝时返回 null 并给出报告 —— 由调用方明确失败，不许悄悄换地点或降级成随机雪原。
        /// </summary>
        public static ExpeditionMapPlan Build(PcgExplorationContext context, ExpeditionTerrainRules rules,
                                              out ExpeditionMapReport report)
            => Build(context, rules, null, null, out report);

        public static ExpeditionMapPlan Build(PcgExplorationContext context, ExpeditionTerrainRules rules,
            Func<ExpeditionMapPlan, bool> assignEvents, Func<ExpeditionMapPlan, bool> validateEvents,
            out ExpeditionMapReport report)
            => Build(context, rules, assignEvents, validateEvents, null, out report);

        public static ExpeditionMapPlan Build(PcgExplorationContext context, ExpeditionTerrainRules rules,
            Func<ExpeditionMapPlan, bool> assignEvents, Func<ExpeditionMapPlan, bool> validateEvents,
            Func<ExpeditionMapPlan, bool> advanceEvents, out ExpeditionMapReport report)
        {
            if (rules == null) rules = ExpeditionTerrainRules.Default();
            rules.Sanitize();
            report = null;

            if (!ExpeditionContextTerrain.IsUsable(context))
            {
                var rejected = new ExpeditionMapReport { Seed = 0, Attempt = 0 };
                rejected.Violations.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Seed,
                    "地图不接受该下车点：" + (context != null && context.Area != null ? context.Area.Rejection : "缺少上下文")));
                report = rejected;
                return null;
            }

            context.Validate();
            // 地形是地理事实，不随访问变化：固定通道 + 不掺 visitSeed。
            int seed = context.DeriveContentSeed("expedition-structure", false);
            ExpeditionMapPlan best = null;
            ExpeditionMapReport bestReport = null;
            var ladder = BuildDegradeLadder(rules, context);
            int baseAttempts = Math.Max(1, rules.Generation.MaxAttempts);

            for (int profile = 0; profile < ladder.Count; profile++)
            {
                var active = ladder[profile];
                int attempts = profile == 0 ? baseAttempts : Math.Max(2, baseAttempts / 2);
                for (int attempt = 0; attempt < attempts; attempt++)
                {
                    int attemptSeed = Mix(seed, attempt + profile * 7919);
                    var plan = BuildOnceCore(attemptSeed, attempt, active, context,
                        assignEvents, validateEvents, advanceEvents);

                    var rep = new ExpeditionMapReport
                    {
                        Seed = attemptSeed,
                        Attempt = attempt,
                        Profile = profile == 0 ? "strict" : "degrade-" + profile,
                        NodeCount = plan.Nodes != null ? plan.Nodes.Count : 0,
                    };
                    if (!plan.EventAssignmentValid)
                        rep.Violations.Add(new ExpeditionRuleViolation("Events", plan.EventAssignmentError ?? "节点缺少匹配事件"));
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
            }

            report = bestReport;
            return null; // Explicit failure: invalid geography is never a playable fallback.
        }

        /// <summary>
        /// 沙盘上下文的生成降级阶梯：先按用户默认（4 层 8–9 颗）出图；
        /// 装不下时逐级减少层数/节点、收紧站台半径与间距，最后退到 3 节点小图。
        /// 只放宽「图结构」，不改水陆/未知等沙盘事实。
        /// </summary>
        static List<ExpeditionTerrainRules> BuildDegradeLadder(ExpeditionTerrainRules rules, PcgExplorationContext context)
        {
            var ladder = new List<ExpeditionTerrainRules>(4) { rules };
            if (context == null) return ladder;   // 随机世界不走降级，保持原行为

            ladder.Add(Degrade(rules, r =>
            {
                r.Node.Layers = 3;
                r.Node.MinPerLayer = 2;
                r.Node.MaxPerLayer = 3;
                r.Node.StandRadius = 0.60f;
                r.Node.SameLayerSpacing = 1.70f;
                r.Node.AnyNodeSpacing = 1.55f;
                if (r.Node.LinkChance < 0.75f) r.Node.LinkChance = 0.75f;
            }));
            ladder.Add(Degrade(rules, r =>
            {
                r.Node.Layers = 3;
                r.Node.MinPerLayer = 2;
                r.Node.MaxPerLayer = 2;
                r.Node.StandRadius = 0.50f;
                r.Node.SameLayerSpacing = 1.40f;
                r.Node.AnyNodeSpacing = 1.30f;
                if (r.Node.LinkChance < 0.85f) r.Node.LinkChance = 0.85f;
                r.Node.EdgeMarginX = Math.Min(r.Node.EdgeMarginX, 2.4f);
                r.Node.EdgeMarginZ = Math.Min(r.Node.EdgeMarginZ, 1.8f);
            }));
            ladder.Add(Degrade(rules, r =>
            {
                r.Node.Layers = 3;
                r.Node.MinPerLayer = 1;
                r.Node.MaxPerLayer = 1;
                r.Node.StandRadius = 0.45f;
                r.Node.SameLayerSpacing = 1.20f;
                r.Node.AnyNodeSpacing = 1.10f;
                if (r.Node.LinkChance < 0.90f) r.Node.LinkChance = 0.90f;
                r.Node.EdgeMarginX = Math.Min(r.Node.EdgeMarginX, 1.8f);
                r.Node.EdgeMarginZ = Math.Min(r.Node.EdgeMarginZ, 1.4f);
                r.Node.PropClearRadius = Math.Max(r.Node.StandRadius, 0.80f);
                r.Node.StartClearingRadius = Math.Min(r.Node.StartClearingRadius, 1.30f);
                r.Node.GoalClearingRadius = Math.Min(r.Node.GoalClearingRadius, 1.20f);
            }));
            return ladder;
        }

        static ExpeditionTerrainRules Degrade(ExpeditionTerrainRules source, Action<ExpeditionTerrainRules> tweak)
        {
            var copy = source.Clone();
            tweak(copy);
            copy.Sanitize();
            return copy;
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
            // 失败候选里优先保留「真的生成了节点」的那次，报告才看得懂为什么失败。
            bool aEmpty = a.NodeCount <= 0, bEmpty = b.NodeCount <= 0;
            if (aEmpty != bEmpty) return !aEmpty;
            int ha = a.HardViolationCount, hb = b.HardViolationCount;
            if (ha != hb) return ha < hb;
            if (a.Violations.Count != b.Violations.Count) return a.Violations.Count < b.Violations.Count;
            return a.Score < b.Score;
        }
    }
}
