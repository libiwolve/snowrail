using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 水面层：不"把格子涂蓝"，而是沿河道铺带子。
    /// 一跨一格拆三段——上格水平段 → 边界竖直水墙 → 下格水平段，
    /// 平地上是平河、落差处是瀑布（水墙把高低差接住）。
    ///
    /// 冰：按格子的冰档位分 4 个 mesh（敞水/冰边/冰盖/雪盖）；
    /// 冰盖多铺一条更窄的冰带，底下那条河蓝从边上露一圈 ⇒ 一眼看出"冰下有水在流"。
    /// </summary>
    public sealed class WaterLayer : IPcgLayer
    {
        private readonly bool _includeBiomePools;

        // Source-backed exploration already has water facts. A geothermal biome
        // alone must not paint an additional pool over its walkable land.
        public WaterLayer(bool includeBiomePools = true)
        {
            _includeBiomePools = includeBiomePools;
        }

        public string Name { get { return "水面"; } }
        public bool Enabled { get { return true; } }

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            var builders = new List<MeshBuilder>(MapData.IceKindCount);
            for (int k = 0; k < MapData.IceKindCount; k++) builders.Add(new MeshBuilder());

            var byIndex = new Dictionary<int, MapCell>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++) byIndex[data.Cells[i].Index] = data.Cells[i];

            int segments = 0;
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell a = data.Cells[i];
                if (!a.IsRiver || a.IsLake) continue;   // 湖走 LakeLayer，铺整格水面

                // 只连【自己的下游】。以前是把所有相邻河格两两相连，于是两条平行的河之间
                // 会长出一排横档，看着像河互相交织（2026-10-23 用户实测）。走 dn 指针 ⇒ 一棵树。
                {
                    MapCell b;
                    if (!byIndex.TryGetValue(a.Downstream, out b) || !b.IsRiver || b.IsLake) continue;

                    int iceKind = Mathf.Clamp(Mathf.Max(a.Ice, b.Ice), 0, MapData.IceKindCount - 1);
                    segments++;
                    float bias = set.water.layerStep * (segments % 5);  // 错开高度，避免共面重叠闪面

                    if (iceKind >= 2)
                    {
                        EmitRiver(builders[0], a, b, set, 1f, bias, true);
                        EmitRiver(builders[iceKind], a, b, set, set.water.iceCapScale, bias + set.water.iceCapLift, false);
                    }
                    else
                    {
                        EmitRiver(builders[iceKind], a, b, set, 1f, bias, true);
                    }
                }
            }

            // 补缝：同一片水体里相邻的两个湿格，如果彼此没有上下游关系（分水岭两侧），
            // 两条带子就互不相接 —— 画面上看就是"河断了"（2026-10-24 用户实测）。
            // 这里补一层不带立壁的平片把它们连起来；平片略低一点，避免和带子共面闪面。
            int patches = 0;
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell a = data.Cells[i];
                if (!a.IsRiver || a.IsLake || a.Neighbours == null) continue;
                for (int n = 0; n < a.Neighbours.Length; n++)
                {
                    int j = a.Neighbours[n];
                    if (j <= a.Index) continue;
                    MapCell b;
                    if (!byIndex.TryGetValue(j, out b) || !b.IsRiver || b.IsLake) continue;
                    if (a.Downstream == j || b.Downstream == a.Index) continue;

                    int patchKind = Mathf.Clamp(Mathf.Max(a.Ice, b.Ice), 0, MapData.IceKindCount - 1);
                    float y = Mathf.Max(a.Height, b.Height) + set.water.waterLift - set.water.layerStep;
                    MeshBuilder mb = patchKind >= 2 ? builders[0] : builders[patchKind];
                    mb.AddQuad(a.X, a.Z, y, b.X, b.Z, y, a.WaterWidth, b.WaterWidth);
                    patches++;
                }
            }

            int flatIce = 0;
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (!c.IsFlatWet) continue;
                int kind = c.Ice >= 2 ? 3 : 2;
                builders[kind].AddHexDisc(c.X, c.Height + set.water.flatIceLift, c.Z, set.water.flatIceRadius);
                flatIce++;
            }

            // ★ 温泉格出水：地热把地下水顶上来 ⇒ 温泉自己就是一汪水。
            //   因果链是「地热 → 上面有水 → 才是温泉」，所以这汪水归**水层**铺，
            //   SteamLayer 只管往上冒的气柱（2026-11-06 用户：
            //   「不应该先有地热层然后上面有水才有温泉层」）。
            int steamPond = 0;
            if (_includeBiomePools && set.biome != null)
            {
                for (int i = 0; i < data.Cells.Length; i++)
                {
                    MapCell c = data.Cells[i];
                    if (c.IsRiver || c.IsLake) continue;
                    BiomeRule sr = set.biome.RuleOf(c.Biome);
                    if (sr == null || sr.steamPerCell <= 0) continue;
                    builders[0].AddHexDisc(c.X, c.Height + 0.02f, c.Z, 0.98f);
                    steamPond++;
                }
            }

            var root = ctx.CreateChild("[PCG水面]");
            for (int k = 0; k < builders.Count; k++)
            {
                if (builders[k].IsEmpty) continue;
                Material mat = (ctx.WaterKinds != null && k < ctx.WaterKinds.Length) ? ctx.WaterKinds[k] : null;
                TerrainLayer.Attach(root.transform, "水面_" + IceName(k), builders[k], mat);
            }

            Debug.Log(string.Format("[PCG] 水面层完成：{0} 段河道，{1} 段补缝，{2} 片平地冰",
                segments, patches, flatIce));
            return root;
        }

        public static string IceName(int kind)
        {
            switch (kind)
            {
                case 1: return "冰边";
                case 2: return "冰盖";
                case 3: return "雪盖";
                default: return "敞水";
            }
        }

        /// <summary>一段河道：水平 → 竖直水墙 → 水平（落差为 0 时退化成一条平带）</summary>
        private static void EmitRiver(MeshBuilder mb, MapCell a, MapCell b, PcgSettings set,
                                      float scale, float lift, bool withWall)
        {
            // ★ 2026-10-27：主干用顶点色压暗 15% —— 水面材质只有一套，顶点色是乘法，
            //   于是"主干深、支流浅"不用拆材质也不用拆 mesh（豆包评审的成本建议）。
            mb.Tint(a.Level == 1
                ? new Color32(217, 224, 235, 255)
                : new Color32(255, 255, 255, 255));
            float wa = a.WaterWidth * scale;
            float wb = b.WaterWidth * scale;
            float wm = (wa + wb) * 0.5f;
            float ya = a.Height + set.water.waterLift + lift;
            float yb = b.Height + set.water.waterLift + lift;

            if (Mathf.Abs(ya - yb) < 1e-4f)
            {
                mb.AddQuad(a.X, a.Z, ya, b.X, b.Z, ya, wa, wb);
                return;
            }

            bool aHigh = ya > yb;
            MapCell hi = aHigh ? a : b;
            MapCell lo = aHigh ? b : a;
            float yh = Mathf.Max(ya, yb);
            float yl = Mathf.Min(ya, yb);
            float mx = (a.X + b.X) * 0.5f;
            float mz = (a.Z + b.Z) * 0.5f;

            float dx = b.X - a.X, dz = b.Z - a.Z;
            float len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 1e-6f) { dx = 0f; dz = 1f; len = 1f; }
            float px = -dz / len, pz = dx / len;   // 水墙横跨方向 = 流向的垂线

            // 水墙本来正好落在两格共用的那条边上，而六棱柱自己的侧面也在那条边上 ⇒ 两个面完全共面，
            // 必然 z-fighting（2026-10-23 用户实测）。往【下游格】里缩进一点点，让水墙贴在瀑布内侧。
            float toLoX = (lo.X - hi.X) / len, toLoZ = (lo.Z - hi.Z) / len;
            float wx = mx + toLoX * set.water.waterWallInset;
            float wz = mz + toLoZ * set.water.waterWallInset;
            float ww = wm * Mathf.Clamp(set.water.waterWallWidthScale, 0.2f, 1f);

            mb.AddQuad(hi.X, hi.Z, yh, wx, wz, yh, hi.WaterWidth * scale, wm);
            // 冰盖不画竖直段：它的竖直面与底下河水完全共面（只窄 16%，内圈照样重合）⇒ 必然闪。
            // 去掉之后落差处露出的就是底下的河蓝，读作“瀑布 + 冰台”。
            if (withWall) mb.AddWall(wx, wz, yh, yl, ww, px, pz);
            mb.AddQuad(wx, wz, yl, lo.X, lo.Z, yl, wm, lo.WaterWidth * scale);
        }
    }
}
