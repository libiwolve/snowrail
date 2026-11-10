using Snowrail.Core;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 石头层：把「资源层算出来有石头」的格子画成真的石块。
    ///
    /// 为什么不套 AI 模型（2026-11-05 定的）：石头是高频小物件，一图 188 格，
    /// 要能一键关掉、面数要低、颜色得跟着地形走 —— 这三条都是程序化的强项。
    /// 一颗 6 边石 = 18 个三角形 / 12 个顶点，比一格地形还便宜。
    ///
    /// 形态纪律：
    ///   - 底面比顶面大、每个角的半径和高度各自抖动 ⇒ 不是规整棱柱
    ///   - 每格 1~3 颗，位置在格内极坐标随机，**不许超出内切圆 0.78**
    ///   - 颜色走灰蓝（和山的岩石色同族），同一颗石头整颗同色，不做上下渐变
    /// </summary>
    public sealed class StoneLayer : IPcgLayer
    {
        public string Name { get { return "石头"; } }
        public bool Enabled { get { return true; } }

        private static readonly Color32 StoneLit = new Color32(126, 133, 143, 255);
        private static readonly Color32 StoneDark = new Color32(84, 91, 102, 255);

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            var mb = new MeshBuilder();
            int stoneIdx = data.ResourceIndexOf(ResourceIds.Stone);
            int cells = 0;
            int rocks = 0;

            if (stoneIdx >= 0 && set.resource != null)
            {
                for (int i = 0; i < data.Cells.Length; i++)
                {
                    MapCell c = data.Cells[i];
                    if (c.IsRiver || c.IsLake) continue;

                    int amount = PcgResource.AmountOf(c, stoneIdx);
                    if (amount <= 0) continue;

                    // 一格石头越密，掉的石粒越多（1~3 颗）
                    int count = Mathf.Clamp(amount, 1, 3);
                    bool any = false;

                    for (int k = 0; k < count; k++)
                    {
                        float a = Hash01(c.Index, k * 61 + 7) * 6.2831853f;
                        float d = 0.12f + 0.55f * Hash01(c.Index, k * 61 + 19);
                        float px = c.X + d * Mathf.Cos(a);
                        float pz = c.Z + d * Mathf.Sin(a);

                        // 别越出格子（六边形内切圆 0.866，留 0.78 的余量给石头自己那点半径）
                        float dx = px - c.X, dz = pz - c.Z;
                        if (dx * dx + dz * dz > 0.78f * 0.78f) continue;

                        float radius = 0.085f + 0.115f * Hash01(c.Index, k * 61 + 31);
                        if (data.Placement != null && data.Placement.Blocks(px, pz, false, radius)) continue;
                        float height = 0.085f + 0.145f * Hash01(c.Index, k * 61 + 43);
                        float shade = Hash01(c.Index, k * 61 + 53);

                        Color32 col = new Color32(
                            (byte)Mathf.Clamp(Mathf.Lerp(StoneLit.r, StoneDark.r, shade), 0f, 255f),
                            (byte)Mathf.Clamp(Mathf.Lerp(StoneLit.g, StoneDark.g, shade), 0f, 255f),
                            (byte)Mathf.Clamp(Mathf.Lerp(StoneLit.b, StoneDark.b, shade), 0f, 255f),
                            255);

                        mb.Tint(col);
                        mb.AddRock(px, pz, c.Height + 0.004f, radius, height, 6,
                                   (uint)(c.Index * 977 + k * 131 + 17));
                        rocks++;
                        any = true;
                    }

                    if (any) cells++;
                }
            }

            var root = ctx.CreateChild("[PCG石头]");
            if (!mb.IsEmpty)
            {
                Material mat = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 0) ? ctx.TerrainMats[0] : null;
                GameObject go = TerrainLayer.Attach(root.transform, "石块", mb, mat);
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Debug.Log(string.Format("[PCG] 石头层完成：{0} 格有石头 → {1} 颗石块", cells, rocks));
            return root;
        }

        /// <summary>确定性哈希（0~1），与 BushLayer 同一套</summary>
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
