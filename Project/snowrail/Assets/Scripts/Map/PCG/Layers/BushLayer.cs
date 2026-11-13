using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 灌木层：森林格里树少的地方不能空着 —— 空绿格会被读成"草坪"（2026-10-26 用户）。
    /// 所以按森林密度**反比**撒矮灌木：密林里零星几丛，稀林里成簇铺开。
    ///
    /// 形态纪律（Blender 试片 v2 定稿）：
    ///   - 贴地的**不规则薄片**（高度 5~9 cm），不是圆台小球 —— 圆台看着像痘痘
    ///   - **簇状散布**：先撒 1~3 个簇心、每簇 2~3 片，半径 0.10~0.85 随机
    ///     绝不能用「角度 = 2πk/n」的等分公式，那会排成一个完美的圈
    ///   - 不带雪帽（雪交给 SnowLayer 的地面雪斑），颜色深青绿
    /// </summary>
    public sealed class BushLayer : IPcgLayer
    {
        public string Name { get { return "灌木"; } }
        public bool Enabled { get { return true; } }

        private static readonly Color32 BushLit = new Color32(46, 92, 72, 255);
        private static readonly Color32 BushDark = new Color32(26, 62, 50, 255);

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            var mb = new MeshBuilder();
            float minF = set.tree.bushMinForest;
            int patches = 0;
            int cells = 0;

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsRiver || c.IsLake) continue;
                if (c.Terrain != 3) continue;                       // 只长在森林格

                // ★ 温泉格不长灌木（2026-11-06 用户：「温泉上也长灌木丛了」）。
                //   和 TreeLayer 同一条判据：温泉是 40~90℃ 的酸性泉，草木活不了。
                if (set.biome != null)
                {
                    BiomeRule steamRule = set.biome.RuleOf(c.Biome);
                    if (steamRule != null && steamRule.steamPerCell > 0) continue;
                }

                float dens = Mathf.Clamp01((c.Forest - minF) / Mathf.Max(0.01f, 1f - minF));
                float sparse = 1f - dens;                           // 树越少 ⇒ 灌木越旺
                int clusters = 1 + Mathf.RoundToInt(sparse * 1.6f);
                if (clusters < 1) clusters = 1;
                if (clusters > 2) clusters = 2;

                bool any = false;
                for (int cl = 0; cl < clusters; cl++)
                {
                    float ca = Hash01(c.Index, cl * 37 + 11) * 6.2831853f;
                    float cd = 0.14f + 0.52f * Hash01(c.Index, cl * 37 + 23);
                    float ccx = c.X + cd * Mathf.Cos(ca);
                    float ccz = c.Z + cd * Mathf.Sin(ca);

                    int subs = 1 + (Hash01(c.Index, cl * 37 + 31) > 0.45f ? 1 : 0);
                    for (int s = 0; s < subs; s++)
                    {
                        float sa = Hash01(c.Index, cl * 37 + s * 7 + 41) * 6.2831853f;
                        float sd = 0.08f + 0.10f * Hash01(c.Index, cl * 37 + s * 7 + 53);
                        float px = ccx + sd * Mathf.Cos(sa);
                        float pz = ccz + sd * Mathf.Sin(sa);

                        // 别越出格子（六边形内切圆 0.866）
                        float dx = px - c.X, dz = pz - c.Z;
                        if (dx * dx + dz * dz > 0.72f * 0.72f) continue;

                        float radius = 0.07f + 0.06f * Hash01(c.Index, cl * 37 + s * 7 + 67);
                        if (data.Placement != null && data.Placement.Blocks(px, pz, false, radius)) continue;
                        float height = 0.090f + 0.060f * Hash01(c.Index, cl * 37 + s * 7 + 79);
                        float shade = 0.55f * Hash01(c.Index, cl * 37 + s * 7 + 83) + 0.45f * dens;

                        Color32 col = new Color32(
                            (byte)Mathf.Clamp(Mathf.Lerp(BushLit.r, BushDark.r, shade), 0f, 255f),
                            (byte)Mathf.Clamp(Mathf.Lerp(BushLit.g, BushDark.g, shade), 0f, 255f),
                            (byte)Mathf.Clamp(Mathf.Lerp(BushLit.b, BushDark.b, shade), 0f, 255f),
                            255);

                        mb.Tint(col);
                        mb.AddHexPrism(px, pz, c.Height + set.tree.bushLift + height, c.Height + set.tree.bushLift - 0.010f, radius);
                        patches++;
                        any = true;
                    }
                }
                if (any) cells++;
            }

            var root = ctx.CreateChild("[PCG灌木]");
            if (!mb.IsEmpty)
            {
                Material mat = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 3) ? ctx.TerrainMats[3] : null;
                GameObject go = TerrainLayer.Attach(root.transform, "灌木丛", mb, mat);
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Debug.Log(string.Format("[PCG] 灌木层完成：{0} 格有灌木 → {1} 片矮丛", cells, patches));
            return root;
        }

        /// <summary>确定性哈希（0~1）。用位运算而不是线性取模 —— 后者会在格子里画出斜条纹（2026-10-26 实测）</summary>
        private static float Hash01(int index, int salt)
        {
            uint h = (uint)(index * 73856093) ^ (uint)(salt * 19349663);
            h ^= h >> 13;
            h *= 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777215f;
        }
    }
}
