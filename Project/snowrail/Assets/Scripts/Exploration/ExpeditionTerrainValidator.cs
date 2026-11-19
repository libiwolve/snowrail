// =============================================================================
//  ExpeditionTerrainValidator.cs —— 规则校验器（纯算法）
//  归属：Scripts/Exploration/
//
//  它干两件事：
//    ① Validate(plan) → 逐条检查硬约束，返回带规则编号的违规列表；
//    ② Score(plan)    → 软约束打分（越小越好），重试时用来挑“最不坏”的候选。
//
//  ★ 放置公式必须和 ExpeditionPropField 保持一致（NodeClearance / CorridorClearance /
//    InBorder / ForestInterior），否则会出现“生成器说能放、校验器说违规”的假阳性。
//    所以这些公式统一放在 ExpeditionPropField 的 public static 里，两边共用。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    public static class ExpeditionTerrainValidator
    {
        // ==================================================================
        //  硬约束
        // ==================================================================
        public static List<ExpeditionRuleViolation> Validate(ExpeditionMapPlan plan)
        {
            var v = new List<ExpeditionRuleViolation>();
            if (plan == null || plan.Nodes == null || plan.Nodes.Count == 0
                || plan.Grid == null || plan.Grid.Length == 0)
            {
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Robustness, "没有生成结果（节点或网格为空）"));
                return v;
            }

            var rules = plan.Rules ?? ExpeditionTerrainRules.Default();

            ValidateNodes(plan, rules, v);
            ValidateMapFrame(plan, rules, v);
            ValidateDistribution(plan, rules, v);
            ValidateFeatures(plan, rules, v);
            ValidateLinks(plan, rules, v);
            ValidateProps(plan, rules, v);
            return v;
        }

        // ------------------------------------------------------------------
        private static void ValidateNodes(ExpeditionMapPlan plan, ExpeditionTerrainRules rules,
                                          List<ExpeditionRuleViolation> v)
        {
            var nodes = plan.Nodes;
            float halfW = plan.MapWidth * 0.5f;
            float halfL = plan.MapLength * 0.5f;

            string reason;
            if (!ExpeditionNodeField.Validate(nodes, out reason))
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand, "图不连通：" + reason));

            // 边界（留 0.02 容差：节点正好落在边界上时浮点误差不应算违规）
            const float BoundaryTolerance = 0.02f;
            float minX = -halfW + rules.Node.EdgeMarginX - BoundaryTolerance;
            float maxX = halfW - rules.Node.EdgeMarginX + BoundaryTolerance;
            float minZ = -halfL + rules.Node.EdgeMarginZ - BoundaryTolerance;
            float maxZ = halfL - rules.Node.EdgeMarginZ + BoundaryTolerance;
            for (int i = 0; i < nodes.Count; i++)
            {
                float x = nodes[i].X, z = nodes[i].Z;
                if (x < minX || x > maxX || z < minZ || z > maxZ)
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,
                        nodes[i].Id + " 离纸边太近（" + x.ToString("F3") + "," + z.ToString("F3")
                        + "；允许 x∈[" + minX.ToString("F3") + "," + maxX.ToString("F3")
                        + "] z∈[" + minZ.ToString("F3") + "," + maxZ.ToString("F3") + "]）"));
                }
            }

            // 间距
            for (int i = 0; i < nodes.Count; i++)
            {
                for (int k = i + 1; k < nodes.Count; k++)
                {
                    float dx = nodes[i].X - nodes[k].X, dz = nodes[i].Z - nodes[k].Z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < rules.Node.AnyNodeSpacing * rules.Node.AnyNodeSpacing)
                    {
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,
                            nodes[i].Id + " 与 " + nodes[k].Id + " 距离过近"));
                    }
                    else if (nodes[i].Layer == nodes[k].Layer
                             && d2 < rules.Node.SameLayerSpacing * rules.Node.SameLayerSpacing)
                    {
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,
                            nodes[i].Id + " 与 " + nodes[k].Id + " 同层间距不足"));
                    }
                }
            }

            if (plan.ContextDriven)
            {
                for (int i=0;i<nodes.Count;i++)
                {
                    if (plan.NodeTheme[i] == ExpeditionBiome.Unknown || plan.NodeTheme[i] == ExpeditionBiome.Water)
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,nodes[i].Id+" 位于水面或无快照区域"));
                    int bad=0;
                    ForEachCellInDisc(plan,nodes[i].X,nodes[i].Z,rules.Node.StandRadius,
                        delegate(int idx,float x,float z) {
                            if(plan.Theme[idx]==(byte)ExpeditionBiome.Unknown || plan.Theme[idx]==(byte)ExpeditionBiome.Water)bad++;
                        });
                    if(bad>0)v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,nodes[i].Id+" 站台跨越水域/未知边界"));
                }
                return; // Nodes do not paint a clearing over the source biome.
            }

            // 站台：半径内必须全是自己的 biome
            for (int i = 0; i < nodes.Count; i++)
            {
                byte want = (byte)(plan.NodeBiomes[i] == ExpeditionBiome.Forest ? 1 : 0);
                int bad = 0, total = 0;
                ForEachCellInDisc(plan, nodes[i].X, nodes[i].Z, rules.Node.StandRadius,
                    delegate (int idx, float cx, float cz)
                    {
                        total++;
                        if (plan.Grid[idx] != want) bad++;
                    });
                if (total > 0 && bad > 0)
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,
                        nodes[i].Id + " 的站台被地形边界切到（" + bad + "/" + total + " 格不是自己的 biome）"));
                }
            }

            // 沙盘事实模式：节点落在水面上必须报出来（水面不能站人，也不许被填成雪原）
            if (plan.ContextDriven && plan.NodeTheme != null)
            {
                for (int i = 0; i < nodes.Count && i < plan.NodeTheme.Length; i++)
                {
                    if (plan.NodeTheme[i] != ExpeditionBiome.Water) continue;
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,
                        nodes[i].Id + " 落在水面上（沙盘事实）：需要改下车点或缩小可玩范围，不能填湖"));
                }
            }

            // 起点 / 终点空地：必须是雪原（跳过其它节点的站台圆）
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!nodes[i].IsStart && !nodes[i].IsGoal) continue;
                float r = nodes[i].IsStart ? rules.Node.StartClearingRadius : rules.Node.GoalClearingRadius;
                int bad = 0;
                ForEachCellInDisc(plan, nodes[i].X, nodes[i].Z, r,
                    delegate (int idx, float cx, float cz)
                    {
                        if (plan.Grid[idx] == 0) return;
                        if (InsideAnyOtherNode(plan, nodes[i], cx, cz, rules.Biome.StampRadius)) return;
                        bad++;
                    });
                if (bad > 0)
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.NodeStand,
                        (nodes[i].IsStart ? "起点" : "终点") + "空地里有林地（" + bad + " 格）"));
                }
            }
        }

        private static bool InsideAnyOtherNode(ExpeditionMapPlan plan, ExpeditionNodeSpec self,
                                               float x, float z, float radius)
        {
            float r2 = radius * radius;
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                var n = plan.Nodes[i];
                if (n.Id == self.Id && n.Layer == self.Layer) continue;
                float dx = n.X - x, dz = n.Z - z;
                if (dx * dx + dz * dz < r2) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        private static void ValidateMapFrame(ExpeditionMapPlan plan, ExpeditionTerrainRules rules,
                                             List<ExpeditionRuleViolation> v)
        {
            // 沙盘事实模式：纸边雪带是「凭空造世界」时的设计规则，和现实地貌冲突时不得反过来改写地形。
            if (plan.ContextDriven) return;
            float halfW = plan.MapWidth * 0.5f;
            float halfL = plan.MapLength * 0.5f;
            float band = rules.Biome.EdgeSnowBand;
            int bad = 0;

            for (int y = 0; y < plan.GridH; y++)
            {
                float z = -halfL + (y + 0.5f) / plan.GridH * plan.MapLength;
                for (int x = 0; x < plan.GridW; x++)
                {
                    float wx = -halfW + (x + 0.5f) / plan.GridW * plan.MapWidth;
                    float edge = Math.Min(Math.Min(wx + halfW, halfW - wx),
                                          Math.Min(z + halfL, halfL - z));
                    if (edge < band && plan.Grid[y * plan.GridW + x] != 0) bad++;
                }
            }
            if (bad > 0)
            {
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.MapFrame,
                    "纸边 " + band + " 范围内必须全是雪原，有 " + bad + " 格是林地"));
            }
        }

        // ------------------------------------------------------------------
        private static void ValidateDistribution(ExpeditionMapPlan plan, ExpeditionTerrainRules rules,
                                                 List<ExpeditionRuleViolation> v)
        {
            // 沙盘事实模式：林地占比由沙盘决定，规则里的 30–46% 目标不再适用。
            if (plan.ContextDriven) return;
            float share = plan.ForestShare();
            if (share < rules.Biome.MinForestShare || share > rules.Biome.MaxForestShare)
            {
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Distribution,
                    "林地占比 " + (share * 100f).ToString("F1") + "% 不在 ["
                    + (rules.Biome.MinForestShare * 100f).ToString("F0") + "%,"
                    + (rules.Biome.MaxForestShare * 100f).ToString("F0") + "%]"));
            }

            int minCells = Math.Max(1, (int)Math.Floor(rules.Biome.MinPatchShare * plan.Grid.Length));
            for (int value = 0; value <= 1; value++)
            {
                var comps = Components(plan, (byte)value);
                if (comps.Count > rules.Biome.MaxPatchesPerBiome)
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Distribution,
                        (value == 0 ? "雪原" : "林地") + "斑块 " + comps.Count + " 块，超过上限 "
                        + rules.Biome.MaxPatchesPerBiome));
                }
                for (int i = 0; i < comps.Count; i++)
                {
                    if (comps[i].Count < minCells)
                    {
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Distribution,
                            (value == 0 ? "雪原" : "林地") + "有碎斑（" + comps[i].Count + " 格）"));
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        private static void ValidateFeatures(ExpeditionMapPlan plan, ExpeditionTerrainRules rules,
                                             List<ExpeditionRuleViolation> v)
        {
            if (plan.Feature == null || plan.Feature.Length < plan.Grid.Length)
            {
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features, "特征层为空"));
                return;
            }

            if (plan.ContextDriven)
            {
                if(plan.SourceCellIds.Length!=plan.Grid.Length || plan.Theme.Length!=plan.Grid.Length)
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,"缺少沙盘地理来源网格"));
                else for(int i=0;i<plan.Theme.Length;i++)
                {
                    bool unknown=plan.Theme[i]==(byte)ExpeditionBiome.Unknown;
                    bool water=plan.Theme[i]==(byte)ExpeditionBiome.Water;
                    if(unknown!=(plan.SourceCellIds[i]<0) || water!=(plan.Feature[i]==2))
                    { v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,"水域/未知区域与来源不一致"));break; }
                }
                return; // No invented mountain/lake quotas or flat endpoint clearings.
            }

            int n = plan.Feature.Length;
            int mountains = 0, lakes = 0;
            float minH = float.MaxValue, maxH = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (plan.Feature[i] == 1) mountains++;
                else if (plan.Feature[i] == 2) lakes++;
                if (plan.Height != null && i < plan.Height.Length)
                {
                    if (plan.Height[i] < minH) minH = plan.Height[i];
                    if (plan.Height[i] > maxH) maxH = plan.Height[i];
                }
            }

            float mountainShare = (float)mountains / n;
            float lakeShare = (float)lakes / n;
            if (mountains == 0)
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features, "没有山体"));
            if (lakes == 0)
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features, "没有湖泊"));
            if (mountainShare > 0.32f)
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,
                    "山体面积 " + (mountainShare * 100f).ToString("F1") + "% 过大"));
            if (lakeShare > 0.16f)
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,
                    "湖泊面积 " + (lakeShare * 100f).ToString("F1") + "% 过大"));
            if (maxH > 1.6f || minH < -0.1f)
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Contours,
                    "高度场越界（" + minH.ToString("F2") + ".." + maxH.ToString("F2") + "）"));

            // R11：山/湖**贴图墨迹**不能压在节点令牌上（椭圆检查管不到贴图宽度）
            for (int i = 0; i < plan.Features.Count; i++)
            {
                var f = plan.Features[i];
                var art = f.Kind == ExpeditionFeatureKind.Mountain
                    ? ExpeditionArtMetrics.Mountain(f.SpriteIndex)
                    : ExpeditionArtMetrics.Lake();
                float halfW = art.FootprintHalfWidth(f.QuadHeight);
                float inkH = art.InkWorldHeight(f.QuadHeight);
                if (halfW <= 0.001f || f.QuadHeight <= 0.001f) continue;
                if (ExpeditionLandmarks.BlocksFeatureRect(plan.Landmarks,
                        f.BaseX - halfW, f.BaseX + halfW, f.BaseZ, f.BaseZ + inkH))
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,
                        (f.Kind == ExpeditionFeatureKind.Mountain ? "山体" : "湖泊")
                        + "贴图压到节点令牌"));
                }
            }

            // 节点站台 / 起点终点空地不能有山湖
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                int bad = 0, total = 0;
                ForEachCellInDisc(plan, plan.Nodes[i].X, plan.Nodes[i].Z, rules.Node.StandRadius,
                    delegate (int idx, float cx, float cz)
                    {
                        total++;
                        if (plan.Feature[idx] != 0) bad++;
                    });
                if (bad > 0)
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,
                        plan.Nodes[i].Id + " 的站台被山/湖盖住（" + bad + "/" + total + "）"));
            }

            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                if (!plan.Nodes[i].IsStart && !plan.Nodes[i].IsGoal) continue;
                float r = plan.Nodes[i].IsStart ? rules.Node.StartClearingRadius : rules.Node.GoalClearingRadius;
                int bad = 0;
                ForEachCellInDisc(plan, plan.Nodes[i].X, plan.Nodes[i].Z, r,
                    delegate (int idx, float cx, float cz)
                    {
                        if (plan.Feature[idx] != 0) bad++;
                    });
                if (bad > 0)
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,
                        (plan.Nodes[i].IsStart ? "起点" : "终点") + "空地里出现山/湖（" + bad + " 格）"));
            }

        }

        // ------------------------------------------------------------------
        private static void ValidateLinks(ExpeditionMapPlan plan, ExpeditionTerrainRules rules,
                                          List<ExpeditionRuleViolation> v)
        {
            float halfW = plan.MapWidth * 0.5f;
            float halfL = plan.MapLength * 0.5f;
            for (int a = 0; a < plan.Nodes.Count; a++)
            {
                var links = plan.Nodes[a].Links;
                if (links == null) continue;
                for (int k = 0; k < links.Length; k++)
                {
                    int b = links[k];
                    if (b <= a || b < 0 || b >= plan.Nodes.Count) continue;
                    float ax = plan.Nodes[a].X, az = plan.Nodes[a].Z;
                    float bx = plan.Nodes[b].X, bz = plan.Nodes[b].Z;
                    if (Math.Abs(ax) > halfW || Math.Abs(bx) > halfW
                        || Math.Abs(az) > halfL || Math.Abs(bz) > halfL)
                    {
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Links,
                            plan.Nodes[a].Id + " → " + plan.Nodes[b].Id + " 的线跑出纸面"));
                    }

                    // 线不能从别的节点标记底下穿过去（会让人以为那里也能走）
                    for (int c = 0; c < plan.Nodes.Count; c++)
                    {
                        if (c == a || c == b) continue;
                        float d = DistanceToSegment(plan.Nodes[c].X, plan.Nodes[c].Z, ax, az, bx, bz);
                        if (d < rules.Link.EndTrim)
                        {
                            v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Links,
                                plan.Nodes[a].Id + " → " + plan.Nodes[b].Id + " 的线穿过 "
                                + plan.Nodes[c].Id + " 的标记"));
                            break;
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        private static void ValidateProps(ExpeditionMapPlan plan, ExpeditionTerrainRules rules,
                                          List<ExpeditionRuleViolation> v)
        {
            var props = plan.Props;
            var p = rules.Prop;
            int cabin = 0, trees = 0, rocks = 0;
            int startIdx = plan.IndexOfStart();

            for (int i = 0; i < props.Count; i++)
            {
                var s = props[i];
                float halfW = ExpeditionPropField.FootprintHalfWidth(s.Kind, s.Height);

                if (plan.FeatureAt(s.X, s.Z) != ExpeditionFeatureKind.None)
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Features,
                        s.Kind + " 长在山/湖上"));
                }

                if (!ExpeditionPropField.InBorder(plan, s.X, s.Z, halfW, s.Height, p.BorderInset))
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props,
                        s.Kind + " 超出纸边内缩线"));
                }

                if (plan.IsForest(s.X, s.Z) == false)
                {
                    if (s.Kind != ExpeditionPropKind.Rock && s.Kind != ExpeditionPropKind.RockB
                        && s.Kind != ExpeditionPropKind.Cabin)
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Vegetation,
                            s.Kind + " 长在雪地上"));
                }
                else if (s.Kind == ExpeditionPropKind.Rock || s.Kind == ExpeditionPropKind.RockB)
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props, "岩石压在林地上"));
                }

                if (s.Kind == ExpeditionPropKind.Cabin)
                {
                    cabin++;
                    if (!ExpeditionPropField.AllSnow(plan, s.X, s.Z, halfW, s.Height))
                    {
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props,
                            "小屋没有完整落在雪地上"));
                    }
                    if (startIdx >= 0)
                    {
                        float dx = s.X - plan.Nodes[startIdx].X, dz = s.Z - plan.Nodes[startIdx].Z;
                        float d = (float)Math.Sqrt(dx * dx + dz * dz);
                        if (d < p.CabinMinDistFromStart || d > p.CabinMaxDistFromStart)
                        {
                            v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props,
                                "小屋距起点 " + d.ToString("F1") + "，不在 ["
                                + p.CabinMinDistFromStart + "," + p.CabinMaxDistFromStart + "]"));
                        }
                    }
                }
                else if (s.Kind == ExpeditionPropKind.Rock || s.Kind == ExpeditionPropKind.RockB) rocks++;
                else trees += ExpeditionPropField.CountAs(s.Kind);

                bool isTree = ExpeditionPropField.IsTreeKind(s.Kind);
                float clearHalf = isTree ? halfW * p.TreeClearanceScale : halfW;

                // 节点清空
                if (!ExpeditionPropField.FreeOfNodes(plan, s.X, s.Z, clearHalf, rules))
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props,
                        s.Kind + " 压到节点清了"));
                }
                // 连线走廊
                if (!ExpeditionPropField.FreeOfCorridor(plan, s.X, s.Z, clearHalf, rules))
                {
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Links,
                        s.Kind + " 挡住节点连线"));
                }
                // 树必须在林地内部（不骑边界）
                if (ExpeditionPropField.IsTreeKind(s.Kind))
                {
                    if (!ExpeditionPropField.ForestInterior(plan, s.X, s.Z, p.ForestEdgeMargin))
                    {
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Vegetation,
                            s.Kind + " 骑在林地边界上"));
                    }
                }
            }

            // R13 地标占位：树干/石脚不能插在令牌、POI 建筑、地名名牌里
            for (int i = 0; i < props.Count; i++)
            {
                var s = props[i];
                float footprint = ExpeditionPropField.FootprintHalfWidth(s.Kind, s.Height);
                bool blocked = ExpeditionPropField.IsTreeKind(s.Kind)
                    ? ExpeditionLandmarks.BlocksPropBase(plan.Landmarks, s.X, s.Z)
                    : ExpeditionLandmarks.BlocksPropRect(plan.Landmarks, s.X, s.Z, footprint, s.Height);
                if (blocked)
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Landmarks,
                        s.Kind + " 压到节点地标占位"));
            }

            // R06 岩石锚定：只允许出现在地貌交界（林缘 / 山脚 / 湖岸）
            var toForest = new ExpeditionGridDistance(plan.Grid, plan.GridW, plan.GridH,
                                                      plan.MapWidth, plan.MapLength, (byte)ExpeditionBiome.Forest);
            var toMountain = new ExpeditionGridDistance(plan.Feature, plan.GridW, plan.GridH,
                                                        plan.MapWidth, plan.MapLength, (byte)ExpeditionFeatureKind.Mountain);
            var toLake = new ExpeditionGridDistance(plan.Feature, plan.GridW, plan.GridH,
                                                    plan.MapWidth, plan.MapLength, (byte)ExpeditionFeatureKind.Lake);
            const float anchorTolerance = 0.15f;
            for (int i = 0; i < props.Count; i++)
            {
                var s = props[i];
                if (s.Kind != ExpeditionPropKind.Rock && s.Kind != ExpeditionPropKind.RockB) continue;
                float dF = toForest.At(s.X, s.Z);
                float dM = toMountain.At(s.X, s.Z);
                float dL = toLake.At(s.X, s.Z);
                bool atForest = dF > 0.02f && dF <= p.RockForestRange + anchorTolerance;
                bool atMountain = dM >= p.RockMountainRangeMin - anchorTolerance
                               && dM <= p.RockMountainRangeMax + anchorTolerance;
                bool atLake = dL >= p.RockLakeRangeMin - anchorTolerance
                           && dL <= p.RockLakeRangeMax + anchorTolerance;
                if (!atForest && !atMountain && !atLake)
                    v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props,
                        s.Kind + " 孤零零立在雪原上（不在林缘/山脚/湖岸）"));
            }

            // 两两间距
            for (int i = 0; i < props.Count; i++)
            {
                for (int k = i + 1; k < props.Count; k++)
                {
                    float need = ExpeditionPropField.SpacingBetween(props[i], props[k], rules);
                    float dx = props[i].X - props[k].X, dz = props[i].Z - props[k].Z;
                    if (dx * dx + dz * dz < need * need)
                    {
                        v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props,
                            props[i].Kind + " 与 " + props[k].Kind + " 重叠"));
                    }
                }
            }

            if (cabin == 0 && !plan.ContextDriven) v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props, "缺少小屋（营地锚点）"));
            if (cabin > 1) v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props, "小屋不止一间"));
            // 沙盘事实模式：树只能长在真实林地里；林地少时不能拿「30–46% 林地」的数量下限判失败。
            int minTrees = p.MinTrees;
            if (plan.ContextDriven)
            {
                float forestShare = plan.ForestShare();
                double ratio = rules.Biome.TargetForestShare > 0.001f
                    ? Math.Min(1.0, forestShare / rules.Biome.TargetForestShare)
                    : 1.0;
                minTrees = (int)Math.Round(p.MinTrees * ratio);
            }
            // 沙盘事实模式里树数量是表现问题，不是地理契约问题：只扣分，不阻止出图。
            if (trees < minTrees)
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Vegetation,
                    "树太少：" + trees + " < " + minTrees, !plan.ContextDriven));
            if (trees > p.MaxTrees)
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Vegetation,
                    "树太多：" + trees + " > " + p.MaxTrees, !plan.ContextDriven));
            if (rocks < p.MinRocks || rocks > p.MaxRocks)
            {
                // 岩石数量只扣分，不阻止出图
                v.Add(new ExpeditionRuleViolation(ExpeditionRuleId.Props,
                    "岩石数量 " + rocks + " 不在 [" + p.MinRocks + "," + p.MaxRocks + "]", false));
            }
        }

        // ==================================================================
        //  软约束评分（越小越好）
        // ==================================================================
        public static float Score(ExpeditionMapPlan plan)
        {
            if (plan == null || plan.Grid == null || plan.Grid.Length == 0) return 999f;
            var rules = plan.Rules ?? ExpeditionTerrainRules.Default();
            var p = rules.Prop;

            float share = plan.ForestShare();
            float score = Math.Abs(share - rules.Biome.TargetForestShare) * 4f;

            var forest = Components(plan, 1);
            var snow = Components(plan, 0);
            int extra = Math.Max(0, forest.Count - 2) + Math.Max(0, snow.Count - 2);
            score += extra * 0.12f;

            int trees = 0, rocks = 0;
            bool cabin = false;
            for (int i = 0; i < plan.Props.Count; i++)
            {
                var s = plan.Props[i];
                if (s.Kind == ExpeditionPropKind.Cabin) cabin = true;
                else if (s.Kind == ExpeditionPropKind.Rock || s.Kind == ExpeditionPropKind.RockB) rocks++;
                else trees += ExpeditionPropField.CountAs(s.Kind);
            }

            float area = plan.MapWidth * plan.MapLength;
            int treeBudget = (int)Math.Round(area / 100f * p.TreeDensityPer100);
            treeBudget = Math.Max(p.MinTrees, Math.Min(p.MaxTrees, treeBudget));
            score += Math.Abs(trees - treeBudget) / (float)Math.Max(1, treeBudget) * 0.6f;
            score += Math.Abs(rocks - (int)Math.Round(area / 100f * p.RockDensityPer100)) * 0.03f;
            if (!cabin) score += 0.8f;

            // 节点 biome 倾向单边 → 加一点分（希望两条路线都有可看的地形）
            int forestNodes = 0;
            for (int i = 0; i < plan.NodeBiomes.Length; i++)
                if (plan.NodeBiomes[i] == ExpeditionBiome.Forest) forestNodes++;
            float ratio = plan.NodeBiomes.Length > 0 ? (float)forestNodes / plan.NodeBiomes.Length : 0.5f;
            if (ratio < 0.25f || ratio > 0.75f) score += 0.2f;

            return score;
        }

        // ==================================================================
        //  工具
        // ==================================================================
        public static void FillStats(ExpeditionMapPlan plan, ExpeditionMapReport report)
        {
            if (plan == null || report == null) return;
            report.ForestShare = plan.ForestShare();
            report.ForestPatches = Components(plan, 1).Count;
            report.SnowPatches = Components(plan, 0).Count;
            report.TreeCount = 0;
            report.RockCount = 0;
            report.HasCabin = false;
            for (int i = 0; i < plan.Props.Count; i++)
            {
                var s = plan.Props[i];
                if (s.Kind == ExpeditionPropKind.Cabin) report.HasCabin = true;
                else if (s.Kind == ExpeditionPropKind.Rock || s.Kind == ExpeditionPropKind.RockB) report.RockCount++;
                else report.TreeCount += ExpeditionPropField.CountAs(s.Kind);
            }
        }

        private struct Blob
        {
            public int Count;
            public int SeedCell;
        }

        private static List<Blob> Components(ExpeditionMapPlan plan, byte value)
        {
            var result = new List<Blob>();
            int w = plan.GridW, h = plan.GridH;
            var visited = new bool[plan.Grid.Length];
            var stack = new Stack<int>();

            for (int i = 0; i < plan.Grid.Length; i++)
            {
                if (visited[i] || plan.Grid[i] != value) continue;
                int count = 0, seed = i;
                stack.Clear();
                stack.Push(i);
                visited[i] = true;
                while (stack.Count > 0)
                {
                    int a = stack.Pop();
                    count++;
                    int ay = a / w, ax = a % w;
                    for (int k = 0; k < 4; k++)
                    {
                        int bx = ax + (k == 0 ? 1 : k == 1 ? -1 : 0);
                        int by = ay + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (bx < 0 || bx >= w || by < 0 || by >= h) continue;
                        int b = by * w + bx;
                        if (visited[b] || plan.Grid[b] != value) continue;
                        visited[b] = true;
                        stack.Push(b);
                    }
                }
                result.Add(new Blob { Count = count, SeedCell = seed });
            }
            return result;
        }

        private static float DistanceToSegment(float px, float pz,
                                               float ax, float az, float bx, float bz)
        {
            float vx = bx - ax, vz = bz - az;
            float wx = px - ax, wz = pz - az;
            float c1 = vx * wx + vz * wz;
            if (c1 <= 0f) return (float)Math.Sqrt(wx * wx + wz * wz);
            float c2 = vx * vx + vz * vz;
            if (c2 <= c1) return (float)Math.Sqrt((px - bx) * (px - bx) + (pz - bz) * (pz - bz));
            float t = c1 / c2;
            float dx = px - (ax + t * vx), dz = pz - (az + t * vz);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private delegate void CellVisitor(int index, float x, float z);

        private static void ForEachCellInDisc(ExpeditionMapPlan plan, float cx, float cz,
                                              float radius, CellVisitor visit)
        {
            int w = plan.GridW, h = plan.GridH;
            float halfW = plan.MapWidth * 0.5f, halfL = plan.MapLength * 0.5f;
            int x0 = Math.Max(0, (int)((cx - radius + halfW) / plan.MapWidth * w) - 1);
            int x1 = Math.Min(w - 1, (int)((cx + radius + halfW) / plan.MapWidth * w) + 1);
            int y0 = Math.Max(0, (int)((cz - radius + halfL) / plan.MapLength * h) - 1);
            int y1 = Math.Min(h - 1, (int)((cz + radius + halfL) / plan.MapLength * h) + 1);
            float r2 = radius * radius;

            for (int y = y0; y <= y1; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * plan.MapLength;
                for (int x = x0; x <= x1; x++)
                {
                    float wx = -halfW + (x + 0.5f) / w * plan.MapWidth;
                    float dx = wx - cx, dz = wz - cz;
                    if (dx * dx + dz * dz > r2) continue;
                    visit(y * w + x, wx, wz);
                }
            }
        }
    }
}
