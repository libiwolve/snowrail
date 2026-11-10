// =============================================================================
//  ExpeditionPropField.cs —— 道具散布（纯算法）
//  归属：Scripts/Exploration/
//
//  为什么从 MonoBehaviour 里搬出来：
//    道具的“能不能放”本质是规则（只在林地 / 不压节点 / 不挡路 / 不出纸边），
//    不是引擎行为。搬到纯 C# 后可以离线跑 200 个种子验证，也方便把规则写进文档。
//
//  ★ 2026-10-26 第四轮（按现用美术重排位置）：
//    ① 尺寸/占位改用**墨迹**（ExpeditionArtMetrics），不再用画布宽高比 ——
//       瘦高的 Pine_A 不会再按满画布占位，稀疏的 Clump_A 也不会被当成一张宽图；
//    ② 树分「林心 / 林缘」两层：林心用密林 Clump_B + 宽冠 Pine_C/D，
//       林缘用稀疏 Clump_A/C + 细高孤树 Pine_A/E（贴图剪影和它在林里的位置对上了）；
//       林缘再加一道密度渐变 + 树根距边随机，树线不再是「一刀切」；
//    ③ 岩石只出现在**地貌交界**（林缘 / 山脚 / 湖岸），并且成组出现 1–3 块，
//       不再有「雪原正中悬着一块孤石」；
//    ④ 小屋优先落在林缘空地（背风、捡柴），而不是雪原正中；
//    ⑤ 所有道具都避让节点地标占位（令牌 / POI 建筑墨迹 / 地名名牌，ExpeditionLandmarks）。
//
//  生成顺序：小屋（唯一，靠近起点）→ 树簇 → 岩石。
//  每一类都先过“禁放区”，再看间距，最后才落。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    public enum ExpeditionPropKind
    {
        PineA = 0,
        PineB = 1,
        PineC = 2,
        PineCluster = 3,   // 旧的三棵一组（仅兜底）
        Rock = 4,
        Cabin = 5,
        PineD = 6,         // 2026-10-26 用户新增模板（640×884，宽冠雪松）
        PineE = 7,         // 2026-10-26 用户新增模板（640×884，细长孤树）
        RockB = 8,         // 2026-10-26 用户新增模板（640×559，水彩大石）
        ClumpA = 9,        // 稀疏三棵（林缘）
        ClumpB = 10,       // 密林一排（林心）
        ClumpC = 11,       // ClumpA 镜像（林缘）
    }

    /// <summary>一颗道具的落点与尺寸（世界单位；y 由表现层按类型给）。</summary>
    public struct ExpeditionPropSpec
    {
        public ExpeditionPropKind Kind;
        public float X;
        public float Z;
        /// <summary>贴图**画布**高度（quad 高）。墨迹高 = Height × InkHeight。</summary>
        public float Height;
        public bool Flip;
    }

    public static class ExpeditionPropField
    {

        private struct Lcg
        {
            private uint _s;
            public Lcg(int seed) { _s = seed == 0 ? 0xC2B2AE35u : (uint)seed; }
            public uint NextU() { _s = _s * 1664525u + 1013904223u; return _s; }
            public float Next01() => (NextU() >> 8) / 16777216f;
            public float Range(float a, float b) => a + (b - a) * Next01();
            public int Range(int a, int b) { int v = a + (int)(NextU() % (uint)Math.Max(1, b - a)); return v; }
        }

        // ------------------------------------------------------------------
        //  尺寸：渲染用画布，占位用墨迹（两边都从这里取，别再各写一套）
        // ------------------------------------------------------------------
        /// <summary>quad 宽度 = quad 高 × 画布宽高比（渲染用）。</summary>
        public static float CanvasAspectOf(ExpeditionPropKind kind)
        {
            return ExpeditionArtMetrics.Prop(kind).CanvasAspect;
        }

        /// <summary>墨迹占位半宽（碰撞/间距/纸边用）。</summary>
        public static float FootprintHalfWidth(ExpeditionPropKind kind, float height)
        {
            return ExpeditionArtMetrics.Prop(kind).FootprintHalfWidth(height);
        }

        public static bool IsTreeKind(ExpeditionPropKind kind)
        {
            return kind == ExpeditionPropKind.PineA || kind == ExpeditionPropKind.PineB
                || kind == ExpeditionPropKind.PineC || kind == ExpeditionPropKind.PineCluster
                || kind == ExpeditionPropKind.PineD || kind == ExpeditionPropKind.PineE
                || kind == ExpeditionPropKind.ClumpA || kind == ExpeditionPropKind.ClumpB
                || kind == ExpeditionPropKind.ClumpC;
        }

        public static bool IsClumpKind(ExpeditionPropKind kind)
        {
            return kind == ExpeditionPropKind.PineCluster || kind == ExpeditionPropKind.ClumpA
                || kind == ExpeditionPropKind.ClumpB || kind == ExpeditionPropKind.ClumpC;
        }

        // ------------------------------------------------------------------
        //  共用放置公式（生成器与校验器必须用同一套，避免假阳性）
        // ------------------------------------------------------------------
        public static float NodeClearance(ExpeditionTerrainRules rules, float footprintHalfWidth)
            => rules.Node.PropClearRadius + footprintHalfWidth * 0.35f;

        public static float CorridorClearance(ExpeditionTerrainRules rules, float footprintHalfWidth)
            => rules.Prop.LinkCorridorHalfWidth + footprintHalfWidth * 0.2f;

        public static bool InBorder(float x, float z, float halfWidth, float height,
                                    float mapWidth, float mapLength, float inset)
        {
            float halfW = mapWidth * 0.5f, halfL = mapLength * 0.5f;
            if (x - halfWidth < -halfW + inset) return false;
            if (x + halfWidth > halfW - inset) return false;
            if (z < -halfL + inset) return false;
            if (z + height > halfL - inset) return false;
            return true;
        }

        public static bool InBorder(ExpeditionMapPlan plan, float x, float z,
                                    float halfWidth, float height, float inset)
            => InBorder(x, z, halfWidth, height, plan.MapWidth, plan.MapLength, inset);

        public static bool FreeOfNodes(ExpeditionMapPlan plan, float x, float z,
                                       float footprintHalfWidth, ExpeditionTerrainRules rules)
        {
            float clear = NodeClearance(rules, footprintHalfWidth);
            for (int i = 0; i < plan.Nodes.Count; i++)
            {
                float dx = plan.Nodes[i].X - x, dz = plan.Nodes[i].Z - z;
                if (dx * dx + dz * dz < clear * clear) return false;
            }
            return true;
        }

        public static bool FreeOfCorridor(ExpeditionMapPlan plan, float x, float z,
                                          float footprintHalfWidth, ExpeditionTerrainRules rules)
        {
            float clear = CorridorClearance(rules, footprintHalfWidth);
            var nodes = plan.Nodes;
            for (int a = 0; a < nodes.Count; a++)
            {
                if (nodes[a].Links == null) continue;
                for (int k = 0; k < nodes[a].Links.Length; k++)
                {
                    int b = nodes[a].Links[k];
                    if (b <= a || b < 0 || b >= nodes.Count) continue;
                    float d = DistanceToSegment(x, z, nodes[a].X, nodes[a].Z, nodes[b].X, nodes[b].Z);
                    if (d < clear) return false;
                }
            }
            return true;
        }

        public static bool ForestInterior(ExpeditionMapPlan plan, float x, float z, float margin)
        {
            if (!plan.IsForest(x, z)) return false;
            for (int i = 0; i < 8; i++)
            {
                float a = i * (float)Math.PI / 4f;
                if (!plan.IsForest(x + (float)Math.Cos(a) * margin,
                                   z + (float)Math.Sin(a) * margin)) return false;
            }
            return true;
        }

        /// <summary>小屋这类大件：整个贴图包围盒底下都必须是雪地，不能一半压在林缘上。</summary>
        public static bool AllSnow(ExpeditionMapPlan plan, float x, float z,
                                   float halfWidth, float height)
        {
            if (plan.IsForest(x, z)) return false;
            if (plan.IsForest(x - halfWidth, z) || plan.IsForest(x + halfWidth, z)) return false;
            float back = z + height * 0.6f;
            if (plan.IsForest(x - halfWidth * 0.8f, back) || plan.IsForest(x + halfWidth * 0.8f, back)) return false;
            return true;
        }

        /// <summary>两颗道具之间的最小中心距（和放置时的公式同源）。</summary>
        public static float SpacingBetween(ExpeditionPropSpec a, ExpeditionPropSpec b,
                                           ExpeditionTerrainRules rules)
        {
            float halfA = FootprintHalfWidth(a.Kind, a.Height);
            float halfB = FootprintHalfWidth(b.Kind, b.Height);
            float maxHalf = Math.Max(halfA, halfB);
            if (a.Kind == ExpeditionPropKind.Cabin || b.Kind == ExpeditionPropKind.Cabin)
                return rules.Prop.CabinClearRadius + maxHalf * 0.4f;
            if (IsTreeKind(a.Kind) && IsTreeKind(b.Kind))
                return rules.Prop.TreeSpacing;   // 树冠允许重叠，只守中心距
            float baseSpacing = Math.Min(rules.Prop.TreeSpacing, rules.Prop.RockSpacing);
            return baseSpacing + maxHalf * 0.35f;
        }

        // ==================================================================
        //  入口
        // ==================================================================
        public static List<ExpeditionPropSpec> Generate(
            IList<ExpeditionNodeSpec> nodes,
            byte[] grid,
            byte[] feature,
            int w, int h,
            float mapWidth, float mapLength,
            int seed,
            ExpeditionTerrainRules rules,
            List<ExpeditionLandmarkSpec> landmarks)
        {
            var props = new List<ExpeditionPropSpec>(96);
            if (nodes == null || nodes.Count == 0 || grid == null) return props;

            var rng = new Lcg(seed ^ 0x2F6E2B1D);
            var ctx = new Ctx(nodes, grid, feature, w, h, mapWidth, mapLength, rules, landmarks);

            PlaceCabin(props, ctx, ref rng);
            PlaceTrees(props, ctx, ref rng);
            PlaceRocks(props, ctx, ref rng);

            // 收尾：任何贴图锚点落在山/湖上的道具直接剔除（R11 保险丝）
            for (int i = props.Count - 1; i >= 0; i--)
                if (ctx.HasFeature(props[i].X, props[i].Z)) props.RemoveAt(i);
            return props;
        }

        // ==================================================================
        //  小屋（唯一）：坐落在起点附近的**林缘空地**上
        // ==================================================================
        private static void PlaceCabin(List<ExpeditionPropSpec> props, Ctx ctx, ref Lcg rng)
        {
            ExpeditionNodeSpec start = default(ExpeditionNodeSpec);
            bool hasStart = false;
            for (int i = 0; i < ctx.Nodes.Count; i++)
                if (ctx.Nodes[i].IsStart) { start = ctx.Nodes[i]; hasStart = true; break; }
            if (!hasStart) return;

            var rules = ctx.Rules.Prop;
            float height = rules.CabinHeight;
            float halfW = FootprintHalfWidth(ExpeditionPropKind.Cabin, height);

            float bestX = 0f, bestZ = 0f, bestCost = float.MaxValue;
            bool found = false;
            const int attempts = 900;

            for (int a = 0; a < attempts; a++)
            {
                float ang = rng.Range(0f, (float)Math.PI * 2f);
                float dist = rng.Range(rules.CabinMinDistFromStart, rules.CabinMaxDistFromStart);
                float x = start.X + (float)Math.Cos(ang) * dist;
                float z = start.Z + (float)Math.Sin(ang) * dist;

                if (!ctx.InBorder(x, z, halfW, height, rules.BorderInset)) continue;
                if (ctx.HasFeatureWithin(x, z, halfW + 0.15f)) continue;
                if (!ctx.AllSnow(x, z, halfW, height)) continue;
                if (!ctx.FreeOfNodes(x, z, halfW)) continue;
                if (!ctx.FreeOfCorridor(x, z, halfW)) continue;
                if (!ctx.FreeOfProps(props, x, z, halfW, rules.CabinClearRadius)) continue;
                if (ctx.PropRectBlocked(x, z, halfW, height)) continue;

                // 小屋别贴着纸边、别贴起点太近（贴图底边为锚点，往北长）
                float d = (x - start.X) * (x - start.X) + (z - start.Z) * (z - start.Z);
                if (d < rules.CabinMinDistFromStart * rules.CabinMinDistFromStart) continue;

                // 打分：偏好起点侧后方 + 3.2 的距离 + 贴着林缘（背风、有柴）
                float cost = Math.Abs(dist - 3.2f);
                if (z > start.Z) cost += 0.8f;          // 起点在图下方，屋放南侧更像营地
                float edge = ctx.SnowToForest(x, z);
                if (edge < rules.CabinForestEdgeMin) cost += (rules.CabinForestEdgeMin - edge) * 2.2f;
                else if (edge > rules.CabinForestEdgeMax) cost += (edge - rules.CabinForestEdgeMax) * 0.9f;
                else cost -= 0.35f;                      // 正好在林缘：加分
                if (cost < bestCost) { bestCost = cost; bestX = x; bestZ = z; found = true; }
            }

            if (!found) return;
            props.Add(new ExpeditionPropSpec
            {
                Kind = ExpeditionPropKind.Cabin,
                X = bestX,
                Z = bestZ,
                Height = height,
                Flip = false,
            });
        }

        // ==================================================================
        //  树：成簇；林心 / 林缘 两层，选图和剪影跟着层走
        // ==================================================================
        private static void PlaceTrees(List<ExpeditionPropSpec> props, Ctx ctx, ref Lcg rng)
        {
            var rules = ctx.Rules.Prop;
            float area = ctx.MapWidth * ctx.MapLength;
            int budget = (int)Math.Round(area / 100f * rules.TreeDensityPer100);
            budget = Math.Max(rules.MinTrees, Math.Min(rules.MaxTrees, budget));

            int averageCluster = Math.Max(2, (rules.ClusterMin + rules.ClusterMax) / 2);
            int clusterTarget = Math.Max(3, (int)Math.Round((float)budget / averageCluster));

            var plantable = ctx.ForestPoints;
            if (plantable.Count == 0) return;

            // —— ① 簇心：从林地内部点里抽，按「离林缘多远」加权 ——
            var centers = new List<float[]>(clusterTarget);
            int centerAttempts = clusterTarget * 120;
            for (int a = 0; a < centerAttempts && centers.Count < clusterTarget; a++)
            {
                float[] pt = plantable[rng.Range(0, plantable.Count)];
                float x = pt[0] + rng.Range(-0.18f, 0.18f);
                float z = pt[1] + rng.Range(-0.18f, 0.18f);

                if (!ctx.ForestInterior(x, z, rules.ForestEdgeMargin + 0.05f)) continue;
                if (ctx.PropBaseBlocked(x, z)) continue;
                // 林缘更稀：同一块林地里，靠边的簇心按比例丢弃
                if (rng.Next01() > ctx.EdgeDensity(x, z)) continue;
                // 簇心不查节点/连线：单棵树会各自查，簇心放宽才能让林子铺满中段

                bool tooClose = false;
                for (int c = 0; c < centers.Count; c++)
                {
                    float dx = centers[c][0] - x, dz = centers[c][1] - z;
                    if (dx * dx + dz * dz < rules.ClusterCenterSpacing * rules.ClusterCenterSpacing)
                    { tooClose = true; break; }
                }
                if (tooClose) continue;
                centers.Add(new float[] { x, z });
            }

            int treeCount = 0;
            for (int c = 0; c < centers.Count; c++)
            {
                float cx = centers[c][0], cz = centers[c][1];
                bool core = ctx.ForestDepth(cx, cz) >= rules.TreeCoreDepth;

                // 一部分簇用「整片树丛」图：林心用密林图，林缘用稀疏图
                bool useClumpSprite = rng.Next01() < rules.ClusterSpriteShare;
                if (useClumpSprite)
                {
                    int placedClumps = 0;
                    // 一个簇心最多堆 2 片（错开一点），两三片就能连成一小块林
                    for (int k = 0; k < 3 && placedClumps < rules.ClusterMaxPerCenter; k++)
                    {
                        float ox = k == 0 ? 0f : rng.Range(-0.95f, 0.95f);
                        float oz = k == 0 ? 0f : rng.Range(-0.75f, 0.75f);
                        float px = cx + ox, pz = cz + oz;
                        var kind = PickClump(ref rng, core);
                        float hgt = core
                            ? rng.Range(rules.ClusterHeightMin, rules.ClusterHeightMax)
                            : rng.Range(rules.ClusterRimHeightMin, rules.ClusterRimHeightMax);
                        if (!TryPlaceTree(props, ctx, ref rng, px, pz, kind, hgt)) continue;
                        treeCount += 6;   // 一张树丛图按 6 棵计入预算
                        placedClumps++;
                    }
                    if (placedClumps > 0)
                    {
                        // 一丛周围再补 0~1 棵散树，避免“贴图复制”的重复感
                        if (rng.Next01() < 0.5f)
                        {
                            float ang = rng.Range(0f, (float)Math.PI * 2f);
                            float rad = rng.Range(rules.ClusterRadiusMin, rules.ClusterRadiusMax);
                            if (TryPlaceSingleTree(props, ctx, ref rng, cx + (float)Math.Cos(ang) * rad,
                                                   cz + (float)Math.Sin(ang) * rad, core))
                                treeCount++;
                        }
                        continue;
                    }
                }

                int count = rng.Range(rules.ClusterMin, rules.ClusterMax + 1);
                for (int i = 0; i < count; i++)
                {
                    // 在簇心周围随机取一点；失败就换角度再试
                    for (int tries = 0; tries < 6; tries++)
                    {
                        float ang = rng.Range(0f, (float)Math.PI * 2f);
                        float rad = rng.Range(rules.ClusterRadiusMin, rules.ClusterRadiusMax);
                        if (TryPlaceSingleTree(props, ctx, ref rng, cx + (float)Math.Cos(ang) * rad,
                                               cz + (float)Math.Sin(ang) * rad, core))
                        { treeCount++; break; }
                    }
                }
            }

            // —— ② 密度兜底：仍然守所有规则，但按林缘密度渐变丢点 ——
            for (int a = 0; a < 900 && treeCount < budget; a++)
            {
                float[] pt = plantable[rng.Range(0, plantable.Count)];
                float x = pt[0] + rng.Range(-0.10f, 0.10f);
                float z = pt[1] + rng.Range(-0.10f, 0.10f);
                if (rng.Next01() > ctx.EdgeDensity(x, z)) continue;
                bool core = ctx.ForestDepth(x, z) >= rules.TreeCoreDepth;
                if (TryPlaceSingleTree(props, ctx, ref rng, x, z, core)) treeCount++;
            }

            // 超上限就从后往前删树（保留小屋 / 岩石）
            int trees = CountTrees(props);
            for (int i = props.Count - 1; i >= 0 && trees > rules.MaxTrees; i--)
            {
                if (!IsTreeKind(props[i].Kind)) continue;
                var kind = props[i].Kind;
                props.RemoveAt(i);
                trees -= CountAs(kind);
            }
        }

        private static bool TryPlaceSingleTree(List<ExpeditionPropSpec> props, Ctx ctx, ref Lcg rng,
                                               float x, float z, bool core)
        {
            var rules = ctx.Rules.Prop;
            var kind = PickPine(ref rng, core);
            float height = rng.Range(rules.TreeHeightMin, rules.TreeHeightMax);
            return TryPlaceTree(props, ctx, ref rng, x, z, kind, height);
        }

        /// <summary>所有树（单棵/树丛）共用的落位检查。</summary>
        private static bool TryPlaceTree(List<ExpeditionPropSpec> props, Ctx ctx, ref Lcg rng,
                                         float x, float z, ExpeditionPropKind kind, float height)
        {
            var rules = ctx.Rules.Prop;
            float halfW = FootprintHalfWidth(kind, height);

            if (ctx.HasFeatureWithin(x, z, halfW + 0.10f)) return false;
            // 树根距林缘：每棵随机 0.12–0.28，树线才会毛糙，而不是一条直边
            float margin = rules.ForestEdgeMargin + rng.Range(0f, rules.TreeEdgeMarginJitter);
            if (!ctx.ForestInterior(x, z, margin)) return false;
            if (!ctx.InBorder(x, z, halfW, height, rules.BorderInset)) return false;
            if (!ctx.FreeOfNodes(x, z, halfW * rules.TreeClearanceScale)) return false;
            if (!ctx.FreeOfCorridor(x, z, halfW * rules.TreeClearanceScale)) return false;
            if (!ctx.FreeOfProps(props, x, z, halfW, rules.TreeSpacing)) return false;
            if (!ctx.FreeOfCabin(props, x, z, halfW, rules.CabinClearRadius)) return false;
            if (ctx.PropBaseBlocked(x, z)) return false;

            props.Add(new ExpeditionPropSpec
            {
                Kind = kind,
                X = x,
                Z = z,
                Height = height,
                Flip = rng.Next01() < 0.5f,
            });
            return true;
        }

        /// <summary>林心：宽冠、压雪的松；林缘：细高的孤树剪影。</summary>
        private static ExpeditionPropKind PickPine(ref Lcg rng, bool core)
        {
            int r = rng.Range(0, 100);
            if (core)
            {
                if (r < 34) return ExpeditionPropKind.PineC;    // 宽冠压雪
                if (r < 58) return ExpeditionPropKind.PineD;    // 灌木状雪松
                if (r < 84) return ExpeditionPropKind.PineB;    // 标准冷杉
                if (r < 92) return ExpeditionPropKind.PineA;    // 偶尔一棵瘦的
                return ExpeditionPropKind.PineE;
            }
            if (r < 34) return ExpeditionPropKind.PineA;        // 细高孤树
            if (r < 58) return ExpeditionPropKind.PineE;
            if (r < 82) return ExpeditionPropKind.PineB;
            if (r < 94) return ExpeditionPropKind.PineC;
            return ExpeditionPropKind.PineD;
        }

        /// <summary>林心用密林图（Clump_B），林缘用稀疏图（A/C）——剪影和位置对上。</summary>
        private static ExpeditionPropKind PickClump(ref Lcg rng, bool core)
        {
            int r = rng.Range(0, 100);
            if (core)
            {
                if (r < 70) return ExpeditionPropKind.ClumpB;
                if (r < 88) return ExpeditionPropKind.ClumpA;
                return ExpeditionPropKind.ClumpC;
            }
            if (r < 55) return ExpeditionPropKind.ClumpA;
            return ExpeditionPropKind.ClumpC;
        }

        // ==================================================================
        //  岩石：只在「地貌交界」出现，并且成组（1–3 块）
        // ==================================================================
        private static void PlaceRocks(List<ExpeditionPropSpec> props, Ctx ctx, ref Lcg rng)
        {
            var rules = ctx.Rules.Prop;
            float area = ctx.MapWidth * ctx.MapLength;
            int count = (int)Math.Round(area / 100f * rules.RockDensityPer100);
            count = Math.Max(rules.MinRocks, Math.Min(rules.MaxRocks, count));

            int placed = 0, guard = 0;
            while (placed < count && guard++ < count * 260)
            {
                int mode = PickRockAnchorMode(ctx, ref rng);
                float ax, az;
                if (!ctx.TryPickAnchor(mode, ref rng, out ax, out az)) continue;

                int group = rng.Range(rules.RockGroupMin, rules.RockGroupMax + 1);
                for (int k = 0; k < group && placed < count; k++)
                {
                    float ox = k == 0 ? 0f : rng.Range(-rules.RockGroupRadius, rules.RockGroupRadius);
                    float oz = k == 0 ? 0f : rng.Range(-rules.RockGroupRadius, rules.RockGroupRadius);
                    if (TryPlaceRock(props, ctx, ref rng, ax + ox, az + oz, mode, k == 0)) placed++;
                }
            }
        }

        private static int PickRockAnchorMode(Ctx ctx, ref Lcg rng)
        {
            var rules = ctx.Rules.Prop;
            if (ctx.HasMountain && ctx.HasLake)
            {
                float total = rules.RockAnchorForestShare + rules.RockAnchorMountainShare + rules.RockAnchorLakeShare;
                float r = rng.Next01() * Math.Max(0.0001f, total);
                if (r < rules.RockAnchorForestShare) return 0;
                if (r < rules.RockAnchorForestShare + rules.RockAnchorMountainShare) return 1;
                return 2;
            }
            if (ctx.HasLake) return rng.Next01() < 0.5f ? 0 : 2;
            if (ctx.HasMountain) return rng.Next01() < 0.5f ? 0 : 1;
            return 0;
        }

        private static bool TryPlaceRock(List<ExpeditionPropSpec> props, Ctx ctx, ref Lcg rng,
                                         float x, float z, int anchorMode, bool leader)
        {
            var rules = ctx.Rules.Prop;

            var kind = PickRockKind(ctx, ref rng, anchorMode);
            float height;
            if (kind == ExpeditionPropKind.RockB)
                height = leader ? rng.Range(rules.RockBHeightMin, rules.RockBHeightMax)
                                : rng.Range(rules.RockSmallHeightMin, rules.RockBHeightMin);
            else
                height = leader ? rng.Range(rules.RockHeightMin, rules.RockHeightMax)
                                : rng.Range(rules.RockSmallHeightMin, rules.RockSmallHeightMax);

            float halfW = FootprintHalfWidth(kind, height);

            if (ctx.HasFeatureWithin(x, z, halfW + 0.10f)) return false;
            if (!ctx.InBorder(x, z, halfW, height, rules.BorderInset)) return false;
            if (ctx.BiomeAt(x, z) != ExpeditionBiome.Snow) return false;

            // ★ 锚定条件：必须贴着一个「地貌交界」，否则就是雪原里凭空一块石头
            if (!ctx.AtAnchor(x, z, anchorMode)) return false;

            if (!ctx.FreeOfNodes(x, z, halfW)) return false;
            if (!ctx.FreeOfCorridor(x, z, halfW)) return false;
            if (!ctx.FreeOfProps(props, x, z, halfW, rules.RockSpacing)) return false;
            if (!ctx.FreeOfCabin(props, x, z, halfW, rules.CabinClearRadius)) return false;
            if (ctx.PropRectBlocked(x, z, halfW, height)) return false;

            props.Add(new ExpeditionPropSpec
            {
                Kind = kind,
                X = x,
                Z = z,
                Height = height,
                Flip = rng.Next01() < 0.5f,
            });
            return true;
        }

        /// <summary>山脚 / 湖岸用大块水彩石，林缘用紧凑的墨线石。</summary>
        private static ExpeditionPropKind PickRockKind(Ctx ctx, ref Lcg rng, int anchorMode)
        {
            float rockB = anchorMode == 0 ? 0.35f : 0.60f;
            return rng.Next01() < rockB ? ExpeditionPropKind.RockB : ExpeditionPropKind.Rock;
        }

        // ==================================================================
        //  查询上下文
        // ==================================================================
        private sealed class Ctx
        {
            public readonly IList<ExpeditionNodeSpec> Nodes;
            public readonly byte[] Grid;
            public readonly byte[] Feature;
            public readonly int W, H;
            public readonly float MapWidth, MapLength, HalfW, HalfL;
            public readonly ExpeditionTerrainRules Rules;
            public readonly List<ExpeditionLandmarkSpec> Landmarks;

            private readonly ExpeditionGridDistance _snowToForest;
            private readonly ExpeditionGridDistance _forestToSnow;
            private readonly ExpeditionGridDistance _mountainDist;
            private readonly ExpeditionGridDistance _lakeDist;
            private readonly List<ExpeditionFeatureSpec> _mountainFeatures = new List<ExpeditionFeatureSpec>(2);
            private readonly List<ExpeditionFeatureSpec> _lakeFeatures = new List<ExpeditionFeatureSpec>(2);

            public readonly bool HasMountain;
            public readonly bool HasLake;

            public Ctx(IList<ExpeditionNodeSpec> nodes, byte[] grid, byte[] feature, int w, int h,
                       float mapWidth, float mapLength, ExpeditionTerrainRules rules,
                       List<ExpeditionLandmarkSpec> landmarks)
            {
                Nodes = nodes; Grid = grid; Feature = feature; W = w; H = h;
                MapWidth = mapWidth; MapLength = mapLength;
                HalfW = mapWidth * 0.5f; HalfL = mapLength * 0.5f;
                Rules = rules;
                Landmarks = landmarks;

                // 距离场：树要知道「离林缘多远」，岩石要知道「离交界多近」
                _snowToForest = new ExpeditionGridDistance(grid, w, h, mapWidth, mapLength,
                                                           (byte)ExpeditionBiome.Forest);
                _forestToSnow = new ExpeditionGridDistance(grid, w, h, mapWidth, mapLength,
                                                           (byte)ExpeditionBiome.Snow);
                _mountainDist = new ExpeditionGridDistance(feature, w, h, mapWidth, mapLength,
                                                           (byte)ExpeditionFeatureKind.Mountain);
                _lakeDist = new ExpeditionGridDistance(feature, w, h, mapWidth, mapLength,
                                                       (byte)ExpeditionFeatureKind.Lake);

                CollectFeatureBlobs(_mountainFeatures, (byte)ExpeditionFeatureKind.Mountain);
                CollectFeatureBlobs(_lakeFeatures, (byte)ExpeditionFeatureKind.Lake);
                HasMountain = _mountainFeatures.Count > 0;
                HasLake = _lakeFeatures.Count > 0;
            }

            private int CellIndex(float x, float z)
            {
                int gx = (int)((x + HalfW) / MapWidth * W);
                int gy = (int)((z + HalfL) / MapLength * H);
                if (gx < 0 || gx >= W || gy < 0 || gy >= H) return -1;
                return gy * W + gx;
            }

            /// <summary>林地内部点到林缘的距离（世界单位；雪地返回 0）。</summary>
            public float ForestDepth(float x, float z)
            {
                return BiomeAt(x, z) == ExpeditionBiome.Forest ? _forestToSnow.At(x, z) : 0f;
            }

            /// <summary>雪点到林缘的距离（世界单位；林地返回 0）。</summary>
            public float SnowToForest(float x, float z)
            {
                return BiomeAt(x, z) == ExpeditionBiome.Snow ? _snowToForest.At(x, z) : 0f;
            }

            public float MountainDistance(float x, float z) { return _mountainDist.At(x, z); }
            public float LakeDistance(float x, float z) { return _lakeDist.At(x, z); }

            /// <summary>离林缘越远越密：0.35（贴边）→ 1（林心）。</summary>
            public float EdgeDensity(float x, float z)
            {
                float ramp = Math.Max(0.1f, Rules.Prop.TreeEdgeDensityRamp);
                float t = Math.Min(1f, Math.Max(0f, ForestDepth(x, z) / ramp));
                return Rules.Prop.TreeEdgeDensityMin + (1f - Rules.Prop.TreeEdgeDensityMin) * t;
            }

            public bool AtAnchor(float x, float z, int mode)
            {
                var p = Rules.Prop;
                if (mode == 0) { float d = SnowToForest(x, z); return d > 0.02f && d <= p.RockForestRange; }
                if (mode == 1) { float d = MountainDistance(x, z); return d >= p.RockMountainRangeMin && d <= p.RockMountainRangeMax; }
                float dl = LakeDistance(x, z);
                return dl >= p.RockLakeRangeMin && dl <= p.RockLakeRangeMax;
            }

            public bool TryPickAnchor(int mode, ref Lcg rng, out float x, out float z)
            {
                if (mode == 0)
                {
                    var pts = SnowEdgePoints;
                    if (pts.Count == 0) { x = 0f; z = 0f; return false; }
                    float[] pt = pts[rng.Range(0, pts.Count)];
                    x = pt[0] + rng.Range(-0.12f, 0.12f);
                    z = pt[1] + rng.Range(-0.12f, 0.12f);
                    return true;
                }

                // 山脚 / 湖岸：在特征椭圆外圈取一圈点，再用距离场复核
                var features = mode == 1 ? _mountainFeatures : _lakeFeatures;
                if (features.Count == 0) { x = 0f; z = 0f; return false; }

                var f = features[rng.Range(0, features.Count)];
                float ang;
                if (mode == 1)
                {
                    // 山脚：只取椭圆**南半圈**。山体贴图是个立起来的 billboard，
                    // 挂在坡上（侧后方）的石头会被画到山腰上；落在南侧才读作「山脚下的碎石」。
                    ang = (float)Math.PI + rng.Range(0.12f, 0.88f) * (float)Math.PI;
                }
                else
                {
                    ang = rng.Range(0f, (float)Math.PI * 2f);
                }
                float scale = rng.Range(1.05f, 1.55f);
                x = f.X + (float)Math.Cos(ang) * f.RadiusX * scale;
                z = f.Z + (float)Math.Sin(ang) * f.RadiusZ * scale;
                return true;
            }

            /// <summary>把距离场里的连通块折算成椭圆（中心 + 半轴），给山脚/湖岸取点用。</summary>
            private void CollectFeatureBlobs(List<ExpeditionFeatureSpec> into, byte kind)
            {
                if (Feature == null) return;
                int n = W * H;
                var visited = new bool[n];
                var stack = new Stack<int>();
                for (int i = 0; i < n; i++)
                {
                    if (visited[i] || Feature[i] != kind) continue;
                    int sumX = 0, sumY = 0, count = 0, minX = W, maxX = 0, minY = H, maxY = 0;
                    stack.Clear();
                    stack.Push(i);
                    visited[i] = true;
                    while (stack.Count > 0)
                    {
                        int a = stack.Pop();
                        int ay = a / W, ax = a % W;
                        count++; sumX += ax; sumY += ay;
                        if (ax < minX) minX = ax; if (ax > maxX) maxX = ax;
                        if (ay < minY) minY = ay; if (ay > maxY) maxY = ay;
                        for (int k = 0; k < 4; k++)
                        {
                            int bx = ax + (k == 0 ? 1 : k == 1 ? -1 : 0);
                            int by = ay + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (bx < 0 || bx >= W || by < 0 || by >= H) continue;
                            int b = by * W + bx;
                            if (visited[b] || Feature[b] != kind) continue;
                            visited[b] = true;
                            stack.Push(b);
                        }
                    }
                    if (count == 0) continue;
                    float cx = -HalfW + (sumX / (float)count + 0.5f) / W * MapWidth;
                    float cz = -HalfL + (sumY / (float)count + 0.5f) / H * MapLength;
                    float rx = Math.Max(0.2f, (maxX - minX + 1) * 0.5f * MapWidth / W);
                    float rz = Math.Max(0.2f, (maxY - minY + 1) * 0.5f * MapLength / H);
                    into.Add(new ExpeditionFeatureSpec
                    {
                        Kind = kind == (byte)ExpeditionFeatureKind.Mountain
                            ? ExpeditionFeatureKind.Mountain : ExpeditionFeatureKind.Lake,
                        X = cx,
                        Z = cz,
                        RadiusX = rx,
                        RadiusZ = rz,
                    });
                }
            }

            private List<float[]> _forestPoints;

            /// <summary>所有「林地内部点」（格子中心），树簇从这里抽样。</summary>
            public List<float[]> ForestPoints
            {
                get
                {
                    if (_forestPoints != null) return _forestPoints;
                    _forestPoints = new List<float[]>(512);
                    float margin = Rules.Prop.ForestEdgeMargin + 0.05f;
                    for (int y = 0; y < H; y++)
                    {
                        float wz = -HalfL + (y + 0.5f) / H * MapLength;
                        for (int x = 0; x < W; x++)
                        {
                            if (Grid[y * W + x] == 0) continue;
                            if (Feature != null && Feature.Length > y * W + x && Feature[y * W + x] != 0) continue;
                            float wx = -HalfW + (x + 0.5f) / W * MapWidth;
                            if (ForestInterior(wx, wz, margin)) _forestPoints.Add(new float[] { wx, wz });
                        }
                    }
                    return _forestPoints;
                }
            }

            private List<float[]> _snowEdgePoints;

            /// <summary>贴着林缘的雪地点（岩石/雪堆的锚点池）。</summary>
            public List<float[]> SnowEdgePoints
            {
                get
                {
                    if (_snowEdgePoints != null) return _snowEdgePoints;
                    _snowEdgePoints = new List<float[]>(256);
                    float range = Rules.Prop.RockForestRange;
                    for (int y = 0; y < H; y++)
                    {
                        float wz = -HalfL + (y + 0.5f) / H * MapLength;
                        for (int x = 0; x < W; x++)
                        {
                            if (Grid[y * W + x] != 0) continue;
                            if (Feature != null && Feature.Length > y * W + x && Feature[y * W + x] != 0) continue;
                            int d = _snowToForest.CellsAt(x, y);
                            if (d <= 0 || d * _snowToForest.CellWorld > range) continue;
                            float wx = -HalfW + (x + 0.5f) / W * MapWidth;
                            _snowEdgePoints.Add(new float[] { wx, wz });
                        }
                    }
                    return _snowEdgePoints;
                }
            }

            public ExpeditionBiome BiomeAt(float x, float z)
            {
                int i = CellIndex(x, z);
                if (i < 0) return ExpeditionBiome.Snow;
                return Grid[i] == 0 ? ExpeditionBiome.Snow : ExpeditionBiome.Forest;
            }

            /// <summary>整株树/石/屋子（含贴图包围盒）都在纸边内缩线以内。</summary>
            public bool HasFeatureWithin(float x, float z, float radius)
            {
                if (HasFeature(x, z)) return true;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * (float)Math.PI / 4f;
                    if (HasFeature(x + (float)Math.Cos(a) * radius, z + (float)Math.Sin(a) * radius)) return true;
                }
                return false;
            }

            public bool HasFeature(float x, float z)
            {
                int i = CellIndex(x, z);
                if (i < 0) return false;
                return Feature != null && i < Feature.Length && Feature[i] != 0;
            }

            public bool InBorder(float x, float z, float halfWidth, float height, float inset)
                => ExpeditionPropField.InBorder(x, z, halfWidth, height, MapWidth, MapLength, inset);

            public bool FreeOfNodes(float x, float z, float footprintHalfWidth)
            {
                float clear = NodeClearance(Rules, footprintHalfWidth);
                for (int i = 0; i < Nodes.Count; i++)
                {
                    float dx = Nodes[i].X - x, dz = Nodes[i].Z - z;
                    if (dx * dx + dz * dz < clear * clear) return false;
                }
                return true;
            }

            public bool FreeOfCorridor(float x, float z, float footprintHalfWidth)
            {
                float clear = CorridorClearance(Rules, footprintHalfWidth);
                for (int a = 0; a < Nodes.Count; a++)
                {
                    if (Nodes[a].Links == null) continue;
                    for (int k = 0; k < Nodes[a].Links.Length; k++)
                    {
                        int b = Nodes[a].Links[k];
                        if (b <= a || b < 0 || b >= Nodes.Count) continue;   // 每条边只查一次
                        float d = DistanceToSegment(x, z,
                            Nodes[a].X, Nodes[a].Z, Nodes[b].X, Nodes[b].Z);
                        if (d < clear) return false;
                    }
                }
                return true;
            }

            public bool FreeOfProps(List<ExpeditionPropSpec> props, float x, float z,
                                    float halfWidth, float spacing)
            {
                for (int i = 0; i < props.Count; i++)
                {
                    float otherHalf = FootprintHalfWidth(props[i].Kind, props[i].Height);
                    float need = spacing + Math.Max(halfWidth, otherHalf) * 0.35f;
                    float dx = props[i].X - x, dz = props[i].Z - z;
                    if (dx * dx + dz * dz < need * need) return false;
                }
                return true;
            }

            public bool FreeOfCabin(List<ExpeditionPropSpec> props, float x, float z,
                                    float halfWidth, float clearRadius)
            {
                for (int i = 0; i < props.Count; i++)
                {
                    if (props[i].Kind != ExpeditionPropKind.Cabin) continue;
                    float dx = props[i].X - x, dz = props[i].Z - z;
                    float otherHalf = FootprintHalfWidth(props[i].Kind, props[i].Height);
                    float need = clearRadius + Math.Max(halfWidth, otherHalf) * 0.4f;
                    if (dx * dx + dz * dz < need * need) return false;
                }
                return true;
            }

            /// <summary>林地内部：脚下是林地，且八个方向 margin 距离内也全是林地。</summary>
            public bool AllSnow(float x, float z, float halfWidth, float height)
            {
                if (BiomeAt(x, z) != ExpeditionBiome.Snow) return false;
                if (BiomeAt(x - halfWidth, z) != ExpeditionBiome.Snow) return false;
                if (BiomeAt(x + halfWidth, z) != ExpeditionBiome.Snow) return false;
                float back = z + height * 0.6f;
                if (BiomeAt(x - halfWidth * 0.8f, back) != ExpeditionBiome.Snow) return false;
                if (BiomeAt(x + halfWidth * 0.8f, back) != ExpeditionBiome.Snow) return false;
                return true;
            }

            public bool ForestInterior(float x, float z, float margin)
            {
                if (BiomeAt(x, z) != ExpeditionBiome.Forest) return false;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * (float)Math.PI / 4f;
                    if (BiomeAt(x + (float)Math.Cos(a) * margin,
                                z + (float)Math.Sin(a) * margin) != ExpeditionBiome.Forest)
                        return false;
                }
                return true;
            }

            // ---- 地标占位 ----
            public bool PropBaseBlocked(float x, float z)
                => ExpeditionLandmarks.BlocksPropBase(Landmarks, x, z);

            public bool PropRectBlocked(float x, float z, float halfWidth, float height)
                => ExpeditionLandmarks.BlocksPropRect(Landmarks, x, z, halfWidth, height);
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

        /// <summary>一张树丛图在预算里算几棵（不是精确棵数，是密度口径；非树返回 0）。</summary>
        public static int CountAs(ExpeditionPropKind kind)
        {
            if (!IsTreeKind(kind)) return 0;
            return IsClumpKind(kind) ? 6 : 1;
        }

        private static int CountTrees(List<ExpeditionPropSpec> props)
        {
            int n = 0;
            for (int i = 0; i < props.Count; i++) n += CountAs(props[i].Kind);
            return n;
        }
    }
}
