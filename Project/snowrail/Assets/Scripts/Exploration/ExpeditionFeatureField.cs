// =============================================================================
//  ExpeditionFeatureField.cs —— 山体 / 湖泊 / 高度场（纯算法）
//  归属：Scripts/Exploration/
//
//  为什么单独一层：
//    节点和 biome 决定“能不能走、长什么”，山/湖是**地形特征层**（装饰 + 高度），
//    不应该塞进 2 值 biome 场里。这里输出三样东西：
//      · Feature[]  0 无 / 1 山 / 2 湖
//      · Height[]   归一化高度 0..1（等高线的来源）
//      · Features   椭圆参数 + **贴图摆放**（2026-10-26 起由这里算好）
//
//  ★ 山/湖不参与移动判定（这是个节点图游戏）：它们只负责让地图看起来有起伏。
//    规则只保证它们不盖住节点站台、起点/终点空地。
//
//  ★ 2026-10-26 第四轮（按现用美术重排）：
//    ① 贴图尺寸由椭圆反推：墨迹宽 = 2×RadiusX×FeatureSpriteFit，再换算成 quad 高；
//       以前是「quad 高 = rx×1.35」，山体贴图比椭圆宽一圈，会跨到旁边的节点上；
//    ② 山体贴图按**墨迹底**锚在椭圆南缘（以前底边留白 10%/23%，山体是浮在纸上的）；
//    ③ 一山三图，挑「墨迹矩形不压节点令牌」的那张（矮山脊 C 适合夹在节点之间）；
//    ④ 雪堆只堆在地貌交界（林缘 / 山脚），开阔雪原只用最淡的山脊线图，
//       云朵剪影的 TinySlope_C 不再当雪堆用。
// =============================================================================
using System;
using System.Collections.Generic;

namespace Snowrail.Exploration
{
    public static class ExpeditionFeatureField
    {
        private struct Lcg
        {
            private uint _s;
            public Lcg(int seed) { _s = seed == 0 ? 0xA511E9B3u : (uint)seed; }
            public uint NextU() { _s = _s * 1664525u + 1013904223u; return _s; }
            public float Next01() => (NextU() >> 8) / 16777216f;
            public float Range(float a, float b) => a + (b - a) * Next01();
            public int Range(int a, int b) { int v = a + (int)(NextU() % (uint)Math.Max(1, b - a)); return v; }
        }

        /// <summary>一次生成山/湖/高度场；结果直接写进 plan。</summary>
        public static void Build(
            IList<ExpeditionNodeSpec> nodes,
            byte[] grid,
            int w, int h, float mapWidth, float mapLength,
            int seed, ExpeditionTerrainRules rules,
            List<ExpeditionLandmarkSpec> landmarks,
            out byte[] feature, out float[] height,
            List<ExpeditionFeatureSpec> features,
            List<ExpeditionDriftSpec> drifts)
        {
            w = Math.Max(8, w);
            h = Math.Max(8, h);
            int n = w * h;
            feature = new byte[n];
            height = new float[n];
            features.Clear();
            drifts.Clear();

            if (nodes == null || nodes.Count == 0 || rules == null)
            {
                for (int i = 0; i < n; i++) height[i] = 0.2f;
                return;
            }

            var fr = rules.Feature;
            var rng = new Lcg(seed ^ 0x51ED270B);
            var noise = new FbmNoise(seed ^ 0x1B873593, 3, 24);
            float halfW = mapWidth * 0.5f;
            float halfL = mapLength * 0.5f;

            // ① 基础高度：低频噪声，保证整张图都有可画的等高线
            for (int y = 0; y < h; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = 0; x < w; x++)
                {
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;
                    float f = noise.Sample(wx * 0.34f, wz * 0.34f);
                    height[y * w + x] = fr.MountainBaseHeight * 0.70f + f * 0.28f;
                }
            }

            // ② 山体
            int mountainTarget = Math.Max(fr.MountainMinCount, 1);
            int mountainMax = Math.Max(mountainTarget, fr.MountainMaxCount);
            for (int i = 0; i < mountainMax; i++)
            {
                ExpeditionFeatureSpec spec;
                if (!TryPickFeature(nodes, feature, features, w, h, mapWidth, mapLength,
                                    ExpeditionFeatureKind.Mountain, fr.MountainRadiusMin, fr.MountainRadiusMax,
                                    fr.MountainAspectMin, fr.MountainAspectMax, fr, rules, landmarks,
                                    ref rng, height, out spec))
                    break;

                int painted = Stamp(height, feature, w, h, halfW, halfL, mapWidth, mapLength, spec,
                                    ExpeditionFeatureKind.Mountain, fr.MountainHeightBoost, fr.WaterLevel);
                if (painted <= 0) break;
                features.Add(spec);

                float share = Share(feature, n, (byte)ExpeditionFeatureKind.Mountain);
                if (i + 1 >= mountainTarget && share >= fr.MountainAreaMin) break;
            }

            // ②b 兜底：一个山都没放出来时，找离节点最远的空地硬放一块（之后会挖节点站台）
            bool hasMountain = false;
            for (int i = 0; i < feature.Length; i++) if (feature[i] == 1) { hasMountain = true; break; }
            if (!hasMountain)
            {
                ExpeditionFeatureSpec fallback;
                if (TryFallbackMountain(nodes, feature, features, w, h, mapWidth, mapLength,
                                        fr, rules, landmarks, ref rng, height, out fallback))
                {
                    Stamp(height, feature, w, h, halfW, halfL, mapWidth, mapLength, fallback,
                          ExpeditionFeatureKind.Mountain, fr.MountainHeightBoost, fr.WaterLevel);
                    features.Add(fallback);
                }
            }

            // ③ 湖泊
            int lakeTarget = Math.Max(fr.LakeMinCount, 1);
            int lakeMax = Math.Max(lakeTarget, fr.LakeMaxCount);
            for (int i = 0; i < lakeMax; i++)
            {
                ExpeditionFeatureSpec spec;
                if (!TryPickFeature(nodes, feature, features, w, h, mapWidth, mapLength,
                                    ExpeditionFeatureKind.Lake, fr.LakeRadiusMin, fr.LakeRadiusMax,
                                    fr.LakeAspectMin, fr.LakeAspectMax, fr, rules, landmarks,
                                    ref rng, height, out spec))
                    break;

                int painted = Stamp(height, feature, w, h, halfW, halfL, mapWidth, mapLength, spec,
                                    ExpeditionFeatureKind.Lake, 0f, fr.WaterLevel);
                if (painted <= 0) break;
                features.Add(spec);

                float share = Share(feature, n, (byte)ExpeditionFeatureKind.Lake);
                if (i + 1 >= lakeTarget && share >= fr.LakeAreaMin) break;
            }

            // ④ 小雪堆 / 雪痕：只抬高度场，不参与山湖/道具规则
            AddDrifts(grid, feature, height, nodes, features, drifts,
                      w, h, mapWidth, mapLength, fr, rules, landmarks, ref rng);

            // ⑤ 路径是可通行的硬走廊：山/湖不能跨过节点连线。
            //    树和石会在 PropField 中复用同一条走廊规则，这里先清掉地形特征。
            CarveLinkCorridors(feature, height, nodes, w, h, mapWidth, mapLength, rules);

            // ⑥ 兜底：节点站台 / 起点终点空地里不允许有山湖（万一候选筛选漏了）
            CarveNodeClears(feature, height, nodes, w, h, mapWidth, mapLength, rules);
        }

        // ==================================================================
        //  贴图摆放：按墨迹定尺寸、按墨迹底接地、按占位挑品种
        // ==================================================================
        /// <summary>
        /// 给定椭圆，挑一张「墨迹矩形不压节点令牌、不出纸边」的贴图，并算好 quad 高与基线。
        /// 山体：底边锚在椭圆南缘；湖泊：墨迹中心对准椭圆中心（它是平铺的水面）。
        /// </summary>
        private static bool TryFitSprite(ExpeditionFeatureKind kind, float x, float z,
                                         float rx, float rz, float rot,
                                         float mapWidth, float mapLength,
                                         ExpeditionFeatureRules fr,
                                         List<ExpeditionLandmarkSpec> landmarks,
                                         out ExpeditionFeatureSpec best)
        {
            best = default(ExpeditionFeatureSpec);
            int count = kind == ExpeditionFeatureKind.Mountain ? ExpeditionArtMetrics.MountainCount : 1;
            float inset = Math.Max(0f, fr.BorderInset);
            float halfW = mapWidth * 0.5f, halfL = mapLength * 0.5f;
            float bestArea = -1f;

            for (int s = 0; s < count; s++)
            {
                var art = kind == ExpeditionFeatureKind.Mountain
                    ? ExpeditionArtMetrics.Mountain(s)
                    : ExpeditionArtMetrics.Lake();
                float fit = kind == ExpeditionFeatureKind.Mountain ? fr.FeatureSpriteFit : fr.LakeSizeFit;
                float quad = 2f * rx * fit / Math.Max(0.01f, art.InkWidthPerHeight);
                float floor = kind == ExpeditionFeatureKind.Mountain ? fr.MountainSpriteHeight : fr.LakeSpriteHeight;
                if (quad < floor) quad = floor;

                float inkW = quad * art.InkWidthPerHeight;
                float inkH = art.InkWorldHeight(quad);
                float centreX = x + art.CenterShift(quad);
                float baseZ;
                if (kind == ExpeditionFeatureKind.Mountain)
                    baseZ = z - rz * fr.MountainFootZScale + art.GroundShift(quad);
                else
                    baseZ = z - (art.GroundPad + art.InkHeight * 0.5f) * quad;

                float x0 = centreX - inkW * 0.5f, x1 = centreX + inkW * 0.5f;
                float z0 = baseZ, z1 = baseZ + inkH;
                if (x0 < -halfW + inset || x1 > halfW - inset) continue;
                if (z0 < -halfL + inset || z1 > halfL - inset) continue;
                if (ExpeditionLandmarks.BlocksFeatureRect(landmarks, x0, x1, z0, z1)) continue;

                // 优先用「墨迹面积最大」的那张（山体越饱满越好），但必须过上面的占位检查
                float area = inkW * inkH;
                if (area > bestArea)
                {
                    bestArea = area;
                    best = new ExpeditionFeatureSpec
                    {
                        Kind = kind,
                        X = x,
                        Z = z,
                        RadiusX = rx,
                        RadiusZ = rz,
                        Rotation = rot,
                        SpriteIndex = (byte)s,
                        QuadHeight = quad,
                        BaseX = centreX,
                        BaseZ = baseZ,
                    };
                }
            }
            return bestArea > 0f;
        }

        // ------------------------------------------------------------------
        private static void AddDrifts(byte[] grid, byte[] feature, float[] height,
                                      IList<ExpeditionNodeSpec> nodes,
                                      List<ExpeditionFeatureSpec> features,
                                      List<ExpeditionDriftSpec> drifts,
                                      int w, int h, float mapWidth, float mapLength,
                                      ExpeditionFeatureRules fr, ExpeditionTerrainRules rules,
                                      List<ExpeditionLandmarkSpec> landmarks,
                                      ref Lcg rng)
        {
            int target = (int)rng.Range(fr.DriftMinCount, fr.DriftMaxCount + 1);
            if (target <= 0) return;

            float halfW = mapWidth * 0.5f, halfL = mapLength * 0.5f;

            // 锚点池：贴着林缘的雪地（雪堆是风把雪吹到林带边积起来的）+ 山脚
            var forestEdge = new ExpeditionGridDistance(grid, w, h, mapWidth, mapLength,
                                                        (byte)ExpeditionBiome.Forest);
            var mountainDist = new ExpeditionGridDistance(feature, w, h, mapWidth, mapLength,
                                                          (byte)ExpeditionFeatureKind.Mountain);
            var edgePoints = new List<float[]>(256);
            for (int y = 0; y < h; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (grid[idx] != 0) continue;          // 只放雪地
                    if (feature[idx] != 0) continue;        // 不压山湖
                    int d = forestEdge.CellsAt(x, y);
                    if (d <= 0 || d * forestEdge.CellWorld > fr.DriftForestRangeMax) continue;
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;
                    edgePoints.Add(new float[] { wx, wz });
                }
            }

            int placed = 0;
            for (int a = 0; a < target * 90 && placed < target; a++)
            {
                float rx = rng.Range(fr.DriftRadiusMin, fr.DriftRadiusMax);
                float rz = rx * rng.Range(fr.DriftAspectMin, fr.DriftAspectMax);
                float x, z, rot;
                int anchor;
                float mode = rng.Next01();
                if (mode < fr.DriftOpenSnowShare)
                {
                    // 开阔雪原：只放最淡的「山脊线」，别在空地上堆白团
                    x = rng.Range(-halfW + rx + 0.3f, halfW - rx - 0.3f);
                    z = rng.Range(-halfL + rz + 0.3f, halfL - rz - 0.3f);
                    rot = rng.Range(0f, (float)Math.PI);
                    anchor = 2;
                }
                else if (mode < fr.DriftOpenSnowShare + (1f - fr.DriftOpenSnowShare) * 0.55f
                         && edgePoints.Count > 0)
                {
                    float[] pt = edgePoints[rng.Range(0, edgePoints.Count)];
                    x = pt[0] + rng.Range(-0.12f, 0.12f);
                    z = pt[1] + rng.Range(-0.10f, 0.10f);
                    rot = rng.Range(0f, (float)Math.PI);
                    anchor = 0;                       // 林缘
                }
                else
                {
                    var mountains = new List<ExpeditionFeatureSpec>(2);
                    for (int i = 0; i < features.Count; i++)
                        if (features[i].Kind == ExpeditionFeatureKind.Mountain) mountains.Add(features[i]);
                    if (mountains.Count == 0) continue;
                    var m = mountains[rng.Range(0, mountains.Count)];
                    float ang = rng.Range(0f, (float)Math.PI * 2f);
                    x = m.X + (float)Math.Cos(ang) * rx * 1.35f;
                    z = m.Z + (float)Math.Sin(ang) * rz * 1.35f;
                    rot = rng.Range(0f, (float)Math.PI);
                    anchor = 1;                       // 山脚
                }

                int gx = (int)((x + halfW) / mapWidth * w);
                int gy = (int)((z + halfL) / mapLength * h);
                if (gx < 0 || gx >= w || gy < 0 || gy >= h) continue;
                if (grid[gy * w + gx] != 0) continue;          // 只放雪地
                if (feature[gy * w + gx] != 0) continue;        // 不压山湖

                if (anchor == 0)
                {
                    int d = forestEdge.CellsAt(gx, gy);
                    if (d <= 0 || d * forestEdge.CellWorld > fr.DriftForestRangeMax) continue;
                    // 越贴林缘越容易留下雪堆（风把雪吹到林带边），离得越远越稀疏
                    float t = d * forestEdge.CellWorld / Math.Max(0.05f, fr.DriftForestRangeMax);
                    if (rng.Next01() < t * t) continue;
                }
                else if (anchor == 1)
                {
                    float d = mountainDist.At(x, z);
                    if (d < fr.DriftMountainRangeMin || d > fr.DriftMountainRangeMax) continue;
                }

                if (HitsNode(nodes, x, z, rx, rz, rot, fr.DriftNodeClear)) continue;
                if (HitsEndpoint(nodes, x, z, rx, rz, rot, 0.2f, rules)) continue;
                if (HitsFeature(features, x, z, rx, rz, 0.15f)) continue;
                if (MinLinkDistance(nodes, x, z) < fr.DriftLinkClear) continue;
                if (ExpeditionLandmarks.BlocksPropBase(landmarks, x, z)) continue;

                bool tooClose = false;
                for (int d = 0; d < drifts.Count; d++)
                {
                    float dx = drifts[d].X - x, dz = drifts[d].Z - z;
                    float need = Math.Max(rx, rz) + Math.Max(drifts[d].RadiusX, drifts[d].RadiusZ) + fr.DriftSpacing;
                    if (dx * dx + dz * dz < need * need) { tooClose = true; break; }
                }
                if (tooClose) continue;

                // 雪堆品种跟着位置走：交界处是「雪堆」，开阔地是「山脊线」
                int sprite = anchor == 2 ? 0 : 1;
                if (!ExpeditionArtMetrics.IsDriftUsable(sprite)) sprite = 0;
                var art = ExpeditionArtMetrics.Drift(sprite);
                float quad = 2f * rx * fr.DriftSpriteSize / Math.Max(0.01f, art.InkWidthPerHeight);
                if (quad < fr.DriftSpriteHeightMin) quad = fr.DriftSpriteHeightMin;
                if (quad > fr.DriftSpriteHeightMax) quad = fr.DriftSpriteHeightMax;
                float baseX = x + art.CenterShift(quad);
                float baseZ = z - (art.GroundPad + art.InkHeight * 0.5f) * quad;

                // 雪堆是「压在地形上的一张薄片」：整张 quad（含透明留白）都要落在纸边内缩线内。
                // 否则靠近纸边的那几张会画到纸外的桌面上（2026-10-26 预览里看到白团漂在纸边）。
                float inset = Math.Max(0f, rules.Prop.BorderInset);
                float quadW = quad * art.CanvasAspect;
                if (baseX - quadW * 0.5f < -halfW + inset) continue;
                if (baseX + quadW * 0.5f > halfW - inset) continue;
                if (baseZ < -halfL + inset) continue;
                if (baseZ + quad > halfL - inset) continue;
                if (SpriteRectHitsLink(nodes, baseX - quadW * 0.5f, baseX + quadW * 0.5f,
                                       baseZ, baseZ + quad, rules.Link.HalfWidth)) continue;

                float amp = rng.Range(fr.DriftHeightMin, fr.DriftHeightMax);
                int painted = StampDrift(height, w, h, halfW, halfL, mapWidth, mapLength, x, z, rx, rz, rot, amp);
                if (painted <= 0) continue;
                drifts.Add(new ExpeditionDriftSpec
                {
                    X = x,
                    Z = z,
                    RadiusX = rx,
                    RadiusZ = rz,
                    Rotation = rot,
                    Height = amp,
                    SpriteIndex = (byte)sprite,
                    QuadHeight = quad,
                    BaseX = baseX,
                    BaseZ = baseZ,
                });
                placed++;
            }
        }

        private static int StampDrift(float[] height, int w, int h,
                                      float halfW, float halfL, float mapWidth, float mapLength,
                                      float cx, float cz, float rx, float rz, float rot, float amp)
        {
            float cos = (float)Math.Cos(-rot), sin = (float)Math.Sin(-rot);
            int x0 = Math.Max(0, (int)((cx - rx + halfW) / mapWidth * w) - 1);
            int x1 = Math.Min(w - 1, (int)((cx + rx + halfW) / mapWidth * w) + 1);
            int y0 = Math.Max(0, (int)((cz - rz + halfL) / mapLength * h) - 1);
            int y1 = Math.Min(h - 1, (int)((cz + rz + halfL) / mapLength * h) + 1);
            int count = 0;

            for (int y = y0; y <= y1; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = x0; x <= x1; x++)
                {
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;
                    float dx = wx - cx, dz = wz - cz;
                    float lx = dx * cos - dz * sin;
                    float lz = dx * sin + dz * cos;
                    float d = lx * lx / (rx * rx) + lz * lz / (rz * rz);
                    if (d >= 1f) continue;
                    float falloff = 1f - d;
                    float bump = amp * falloff * falloff;
                    int idx = y * w + x;
                    if (height[idx] + bump < 1.4f) height[idx] += bump;
                    count++;
                }
            }
            return count;
        }

        // ------------------------------------------------------------------
        private static bool TryPickFeature(
            IList<ExpeditionNodeSpec> nodes, byte[] feature, List<ExpeditionFeatureSpec> existing,
            int w, int h, float mapWidth, float mapLength,
            ExpeditionFeatureKind kind, float radiusMin, float radiusMax,
            float aspectMin, float aspectMax, ExpeditionFeatureRules fr,
            ExpeditionTerrainRules rules, List<ExpeditionLandmarkSpec> landmarks,
            ref Lcg rng, float[] height, out ExpeditionFeatureSpec best)
        {
            best = default(ExpeditionFeatureSpec);
            float halfW = mapWidth * 0.5f, halfL = mapLength * 0.5f;
            float bestScore = float.MinValue;
            bool found = false;

            for (int a = 0; a < 520; a++)
            {
                float rx = rng.Range(radiusMin, radiusMax);
                float rz = rx * rng.Range(aspectMin, aspectMax);
                // ★ 椭圆必须整块留在纸面内（含 3.1/5.7 次摆动约 1.2 倍），否则湖会被纸边切掉
                float x = rng.Range(-halfW + fr.BorderInset + rx * 1.25f, halfW - fr.BorderInset - rx * 1.25f);
                float z = rng.Range(-halfL + fr.BorderInset + rz * 1.25f, halfL - fr.BorderInset - rz * 1.25f);
                float rot = rng.Range(0f, (float)Math.PI);

                if (HitsNode(nodes, x, z, rx, rz, rot, fr.NodeClearance)) continue;
                if (HitsEndpoint(nodes, x, z, rx, rz, rot, fr.NodeClearance, rules)) continue;
                if (HitsLinkCorridor(nodes, x, z, rx, rz,
                                     rules.Prop.LinkCorridorHalfWidth + 0.15f)) continue;
                if (HitsFeature(existing, x, z, rx, rz, fr.FeatureSpacing)) continue;

                // 贴图占位：墨迹矩形不压节点令牌 / 不出纸边，否则换一张图或换位置
                ExpeditionFeatureSpec fitted;
                if (!TryFitSprite(kind, x, z, rx, rz, rot, mapWidth, mapLength, fr, landmarks, out fitted))
                    continue;
                if (FeatureSpriteHitsLink(fitted, nodes, rules.Prop.LinkCorridorHalfWidth + 0.15f)) continue;

                // 山偏边缘、湖偏低地；再加一点随机，避免总是同一个角
                float edge = Math.Min(Math.Min(x + halfW, halfW - x), Math.Min(z + halfL, halfL - z));
                float score;
                if (kind == ExpeditionFeatureKind.Mountain)
                    score = -Math.Abs(edge - 2.2f) * 0.6f;
                else
                {
                    int gi = (int)((z + halfL) / mapLength * h) * w + (int)((x + halfW) / mapWidth * w);
                    gi = Math.Max(0, Math.Min(height.Length - 1, gi));
                    score = (0.30f - height[gi]) * 3.2f;
                }
                score += rng.Range(0f, 0.7f);
                score += Math.Min(2.0f, MinLinkDistance(nodes, x, z)) * 0.35f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = fitted;
                    found = true;
                }
            }
            return found;
        }

        private static float MinLinkDistance(IList<ExpeditionNodeSpec> nodes, float x, float z)
        {
            float best = 9f;
            for (int a = 0; a < nodes.Count; a++)
            {
                if (nodes[a].Links == null) continue;
                for (int k = 0; k < nodes[a].Links.Length; k++)
                {
                    int b = nodes[a].Links[k];
                    if (b <= a || b >= nodes.Count) continue;
                    float d = DistanceToSegment(x, z, nodes[a].X, nodes[a].Z, nodes[b].X, nodes[b].Z);
                    if (d < best) best = d;
                }
            }
            return best;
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

        private static bool HitsNode(IList<ExpeditionNodeSpec> nodes, float cx, float cz,
                                     float rx, float rz, float rot, float clearance)
        {
            float cos = (float)Math.Cos(-rot), sin = (float)Math.Sin(-rot);
            for (int i = 0; i < nodes.Count; i++)
            {
                float dx = nodes[i].X - cx, dz = nodes[i].Z - cz;
                float lx = dx * cos - dz * sin;
                float lz = dx * sin + dz * cos;
                float ex = rx + clearance;
                float ez = rz + clearance;
                if (lx * lx / (ex * ex) + lz * lz / (ez * ez) < 1f) return true;
            }
            return false;
        }

        private static bool HitsEndpoint(IList<ExpeditionNodeSpec> nodes, float cx, float cz,
                                         float rx, float rz, float rot, float clearance,
                                         ExpeditionTerrainRules rules)
        {
            float cos = (float)Math.Cos(-rot), sin = (float)Math.Sin(-rot);
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!nodes[i].IsStart && !nodes[i].IsGoal) continue;
                float r = (nodes[i].IsStart ? rules.Node.StartClearingRadius : rules.Node.GoalClearingRadius) + clearance;
                float dx = nodes[i].X - cx, dz = nodes[i].Z - cz;
                float lx = dx * cos - dz * sin;
                float lz = dx * sin + dz * cos;
                float ex = rx + r, ez = rz + r;
                if (lx * lx / (ex * ex) + lz * lz / (ez * ez) < 1f) return true;
            }
            return false;
        }

        private static bool HitsFeature(List<ExpeditionFeatureSpec> existing, float cx, float cz,
                                        float rx, float rz, float spacing)
        {
            for (int i = 0; i < existing.Count; i++)
            {
                float dx = existing[i].X - cx, dz = existing[i].Z - cz;
                float need = Math.Max(rx, rz) + Math.Max(existing[i].RadiusX, existing[i].RadiusZ) + spacing;
                if (dx * dx + dz * dz < need * need) return true;
            }
            return false;
        }

        private static bool TryFallbackMountain(
            IList<ExpeditionNodeSpec> nodes, byte[] feature, List<ExpeditionFeatureSpec> existing,
            int w, int h, float mapWidth, float mapLength, ExpeditionFeatureRules fr,
            ExpeditionTerrainRules rules, List<ExpeditionLandmarkSpec> landmarks, ref Lcg rng, float[] height,
            out ExpeditionFeatureSpec best)
        {
            best = default(ExpeditionFeatureSpec);
            float halfW = mapWidth * 0.5f, halfL = mapLength * 0.5f;
            float bestDist = -1f;
            bool found = false;

            for (int gy = 1; gy <= 11; gy++)
            {
                float z = -halfL + (gy / 12f) * mapLength;
                for (int gx = 1; gx <= 7; gx++)
                {
                    float x = -halfW + (gx / 8f) * mapWidth;
                    float minNode = float.MaxValue;
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        float dx = nodes[i].X - x, dz = nodes[i].Z - z;
                        float d = (float)Math.Sqrt(dx * dx + dz * dz);
                        if (d < minNode) minNode = d;
                    }
                    if (minNode < 2.2f) continue;
                    if (HitsFeature(existing, x, z, fr.MountainRadiusMin, fr.MountainRadiusMin * 0.7f, 0f)) continue;

                    float rx = Math.Max(1.4f, fr.MountainRadiusMin * 0.8f);
                    float rz = rx * 0.7f;
                    float rot = rng.Range(0f, (float)Math.PI);
                    if (HitsNode(nodes, x, z, rx, rz, rot, 0.2f)) continue;
                    if (HitsLinkCorridor(nodes, x, z, rx, rz,
                                         rules.Prop.LinkCorridorHalfWidth + 0.15f)) continue;

                    ExpeditionFeatureSpec fitted;
                    if (!TryFitSprite(ExpeditionFeatureKind.Mountain, x, z, rx, rz, rot,
                                      mapWidth, mapLength, fr, landmarks, out fitted)) continue;
                    if (FeatureSpriteHitsLink(fitted, nodes, rules.Prop.LinkCorridorHalfWidth + 0.15f)) continue;

                    if (minNode > bestDist)
                    {
                        bestDist = minNode;
                        best = fitted;
                        found = true;
                    }
                }
            }
            return found;
        }

        /// <summary>把椭圆（带角度摆动）刷进 feature/height，返回刷到的格子数。</summary>
        private static int Stamp(float[] height, byte[] feature, int w, int h,
                                 float halfW, float halfL, float mapWidth, float mapLength,
                                 ExpeditionFeatureSpec spec, ExpeditionFeatureKind kind,
                                 float mountainBoost, float waterLevel)
        {
            float cos = (float)Math.Cos(-spec.Rotation), sin = (float)Math.Sin(-spec.Rotation);
            int x0 = Math.Max(0, (int)((spec.X - spec.RadiusX * 1.3f + halfW) / mapWidth * w) - 1);
            int x1 = Math.Min(w - 1, (int)((spec.X + spec.RadiusX * 1.3f + halfW) / mapWidth * w) + 1);
            int y0 = Math.Max(0, (int)((spec.Z - spec.RadiusZ * 1.3f + halfL) / mapLength * h) - 1);
            int y1 = Math.Min(h - 1, (int)((spec.Z + spec.RadiusZ * 1.3f + halfL) / mapLength * h) + 1);
            int count = 0;

            for (int y = y0; y <= y1; y++)
            {
                float wz = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = x0; x <= x1; x++)
                {
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;
                    float dx = wx - spec.X, dz = wz - spec.Z;
                    float lx = dx * cos - dz * sin;
                    float lz = dx * sin + dz * cos;

                    float ang = (float)Math.Atan2(lz / Math.Max(0.001f, spec.RadiusZ),
                                                  lx / Math.Max(0.001f, spec.RadiusX));
                    float wobble = 1f + 0.13f * (float)Math.Sin(ang * 3.1f + spec.Rotation * 2.3f)
                                      + 0.07f * (float)Math.Sin(ang * 5.7f + spec.X * 1.7f);

                    float d = (lx * lx) / (spec.RadiusX * spec.RadiusX)
                            + (lz * lz) / (spec.RadiusZ * spec.RadiusZ);
                    if (d > wobble * wobble) continue;

                    int idx = y * w + x;
                    feature[idx] = (byte)kind;
                    count++;

                    if (kind == ExpeditionFeatureKind.Mountain)
                    {
                        float falloff = 1f - Math.Min(1f, d);
                        float ripple = 0.055f * (float)Math.Sin(wx * 3.1f + wz * 2.7f + spec.X);
                        float hh = 0.22f + mountainBoost * (0.30f + 0.70f * falloff) + ripple;
                        if (hh > height[idx]) height[idx] = hh;
                    }
                    else
                    {
                        height[idx] = waterLevel * 0.45f;
                    }
                }
            }
            return count;
        }

        private static float Share(byte[] feature, int n, byte kind)
        {
            int c = 0;
            for (int i = 0; i < n; i++) if (feature[i] == kind) c++;
            return (float)c / Math.Max(1, n);
        }

        private static void CarveNodeClears(byte[] feature, float[] height, IList<ExpeditionNodeSpec> nodes,
                                            int w, int h, float mapWidth, float mapLength,
                                            ExpeditionTerrainRules rules)
        {
            float halfW = mapWidth * 0.5f, halfL = mapLength * 0.5f;
            for (int i = 0; i < nodes.Count; i++)
            {
                float clear = nodes[i].IsStart ? rules.Node.StartClearingRadius
                            : nodes[i].IsGoal ? rules.Node.GoalClearingRadius
                            : rules.Node.PropClearRadius + 0.30f;
                float cx = nodes[i].X, cz = nodes[i].Z;
                float r2 = clear * clear;
                int x0 = Math.Max(0, (int)((cx - clear + halfW) / mapWidth * w) - 1);
                int x1 = Math.Min(w - 1, (int)((cx + clear + halfW) / mapWidth * w) + 1);
                int y0 = Math.Max(0, (int)((cz - clear + halfL) / mapLength * h) - 1);
                int y1 = Math.Min(h - 1, (int)((cz + clear + halfL) / mapLength * h) + 1);
                for (int y = y0; y <= y1; y++)
                {
                    float wz = -halfL + (y + 0.5f) / h * mapLength;
                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = -halfW + (x + 0.5f) / w * mapWidth;
                        float dx = wx - cx, dz = wz - cz;
                        if (dx * dx + dz * dz > r2) continue;
                        int idx = y * w + x;
                        if (feature[idx] != 0)
                        {
                            feature[idx] = 0;
                            height[idx] = Math.Min(height[idx], 0.24f);
                        }
                    }
                }
            }
        }

        private static void CarveLinkCorridors(byte[] feature, float[] height,
                                               IList<ExpeditionNodeSpec> nodes,
                                               int w, int h, float mapWidth, float mapLength,
                                               ExpeditionTerrainRules rules)
        {
            if (feature == null || height == null || nodes == null) return;
            float halfW = mapWidth * 0.5f, halfL = mapLength * 0.5f;
            float clear = Math.Max(0.05f, rules.Prop.LinkCorridorHalfWidth);
            for (int y = 0; y < h; y++)
            {
                float z = -halfL + (y + 0.5f) / h * mapLength;
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (feature[idx] == 0) continue;
                    float wx = -halfW + (x + 0.5f) / w * mapWidth;
                    if (DistanceToLink(nodes, wx, z) > clear) continue;
                    feature[idx] = 0;
                    height[idx] = Math.Min(height[idx], 0.24f);
                }
            }
        }

        private static bool HitsLinkCorridor(IList<ExpeditionNodeSpec> nodes,
                                             float x, float z, float rx, float rz, float corridorClear)
        {
            // The feature stamp has a 20% irregular edge wobble. Keep that full
            // footprint outside the corridor, including at every rotation.
            float radius = (float)Math.Sqrt(rx * rx + rz * rz) * 1.2f + Math.Max(0.05f, corridorClear);
            return DistanceToLink(nodes, x, z) < radius;
        }

        private static bool FeatureSpriteHitsLink(ExpeditionFeatureSpec feature,
                                                  IList<ExpeditionNodeSpec> nodes,
                                                  float corridorClear)
        {
            ExpeditionArtInfo art = feature.Kind == ExpeditionFeatureKind.Mountain
                ? ExpeditionArtMetrics.Mountain(feature.SpriteIndex)
                : ExpeditionArtMetrics.Lake();
            float width = feature.QuadHeight * art.CanvasAspect;
            float radius = (float)Math.Sqrt(width * width + feature.QuadHeight * feature.QuadHeight) * 0.5f;
            float centerX = feature.BaseX;
            float centerZ = feature.BaseZ + feature.QuadHeight * 0.5f;
            return DistanceToLink(nodes, centerX, centerZ) < radius + Math.Max(0.05f, corridorClear);
        }

        private static bool SpriteRectHitsLink(IList<ExpeditionNodeSpec> nodes,
                                               float minX, float maxX, float minZ, float maxZ,
                                               float lineHalfWidth)
        {
            float expand = Math.Max(0f, lineHalfWidth);
            minX -= expand; maxX += expand;
            minZ -= expand; maxZ += expand;
            for (int a = 0; a < nodes.Count; a++)
            {
                if (nodes[a].Links == null) continue;
                for (int k = 0; k < nodes[a].Links.Length; k++)
                {
                    int b = nodes[a].Links[k];
                    if (b <= a || b >= nodes.Count) continue;
                    if (SegmentIntersectsRect(nodes[a].X, nodes[a].Z, nodes[b].X, nodes[b].Z,
                                              minX, maxX, minZ, maxZ)) return true;
                }
            }
            return false;
        }

        private static bool SegmentIntersectsRect(float ax, float az, float bx, float bz,
                                                  float minX, float maxX, float minZ, float maxZ)
        {
            float tMin = 0f, tMax = 1f;
            float dx = bx - ax, dz = bz - az;
            return Clip(-dx, ax - minX, ref tMin, ref tMax) &&
                   Clip(dx, maxX - ax, ref tMin, ref tMax) &&
                   Clip(-dz, az - minZ, ref tMin, ref tMax) &&
                   Clip(dz, maxZ - az, ref tMin, ref tMax);
        }

        private static bool Clip(float p, float q, ref float tMin, ref float tMax)
        {
            if (Math.Abs(p) < 0.000001f) return q >= 0f;
            float t = q / p;
            if (p < 0f)
            {
                if (t > tMax) return false;
                if (t > tMin) tMin = t;
            }
            else
            {
                if (t < tMin) return false;
                if (t < tMax) tMax = t;
            }
            return true;
        }

        private static float DistanceToLink(IList<ExpeditionNodeSpec> nodes, float x, float z)
        {
            float best = float.MaxValue;
            if (nodes == null) return best;
            for (int a = 0; a < nodes.Count; a++)
            {
                if (nodes[a].Links == null) continue;
                for (int k = 0; k < nodes[a].Links.Length; k++)
                {
                    int b = nodes[a].Links[k];
                    if (b <= a || b >= nodes.Count) continue;
                    float d = DistanceToSegment(x, z, nodes[a].X, nodes[a].Z,
                                                nodes[b].X, nodes[b].Z);
                    if (d < best) best = d;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------
        private sealed class FbmNoise
        {
            private readonly ValueNoise2D[] _layers;
            private readonly float[] _freq;
            private float _norm;

            public FbmNoise(int seed, int octaves, int baseSize)
            {
                octaves = Math.Max(1, Math.Min(6, octaves));
                _layers = new ValueNoise2D[octaves];
                _freq = new float[octaves];
                _norm = 0f;
                float amp = 1f;
                for (int i = 0; i < octaves; i++)
                {
                    _layers[i] = ValueNoise2D.Create(seed + i * 1013, baseSize << i, baseSize << i);
                    _freq[i] = 1f + i * 1.03f;
                    _norm += amp;
                    amp *= 0.5f;
                }
            }

            public float Sample(float x, float y)
            {
                float sum = 0f, amp = 1f;
                for (int i = 0; i < _layers.Length; i++)
                {
                    sum += _layers[i].Sample(x * _freq[i], y * _freq[i]) * amp;
                    amp *= 0.5f;
                }
                return sum / _norm;
            }
        }

        private sealed class ValueNoise2D
        {
            private readonly float[] _v;
            private readonly int _w, _h;

            private ValueNoise2D(int w, int h, float[] v) { _w = w; _h = h; _v = v; }

            public static ValueNoise2D Create(int seed, int w, int h)
            {
                var rng = new Lcg(seed);
                var v = new float[w * h];
                for (int i = 0; i < v.Length; i++) v[i] = rng.Next01();
                return new ValueNoise2D(w, h, v);
            }

            public float Sample(float x, float y)
            {
                int x0 = FloorMod((int)Math.Floor(x), _w);
                int y0 = FloorMod((int)Math.Floor(y), _h);
                int x1 = (x0 + 1) % _w, y1 = (y0 + 1) % _h;
                float fx = x - (float)Math.Floor(x);
                float fy = y - (float)Math.Floor(y);
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                float a = _v[y0 * _w + x0] * (1 - fx) + _v[y0 * _w + x1] * fx;
                float b = _v[y1 * _w + x0] * (1 - fx) + _v[y1 * _w + x1] * fx;
                return a * (1 - fy) + b * fy;
            }

            private static int FloorMod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
        }
    }
}
