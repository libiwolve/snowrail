using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 土斑层：森林格一片"地皮"，机制和雪层一样 —— **每格一片，半径由森林密度决定**：
    ///   密林 → 整格（半径接近 1，被树盖住了也露边）
    ///   稀林 → 小片（半径 0.3 左右）
    /// 起因（2026-10-26 用户）：先做成了"撒小碎点"，结果和灌木分不清；改成按格铺，
    /// 和雪斑同一套语言，才读作"地面的一种"而不是"地上有个小物件"。
    ///
    /// 层级纪律：lift 高于雪层（0.006）⇒ 雪里的土能露出来；低于灌木与树脚 ⇒ 不压住它们。
    /// </summary>
    public sealed class SoilLayer : IPcgLayer
    {
        public string Name { get { return "土斑"; } }
        public bool Enabled { get { return true; } }

        // 三档土色：湿泥（深褐）/ 冻土（灰褐）/ 冻土带冰（灰青）
        private static readonly Color32 SoilWet = new Color32( 88,  72,  56, 255);
        private static readonly Color32 SoilFrozen = new Color32(112,  98,  82, 255);
        private static readonly Color32 SoilIcy = new Color32( 96, 102, 100, 255);

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            var mb = new MeshBuilder();
            var core = new ForestCoreMap(data, set);
            var byIndex = new Dictionary<int, MapCell>(data.Cells.Length);
            for (int i = 0; i < data.Cells.Length; i++) byIndex[data.Cells[i].Index] = data.Cells[i];
            float minF = set.tree.bushMinForest;
            int drawn = 0;

            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (c.IsRiver || c.IsLake) continue;
                if (c.Terrain != 3) continue;                     // 只在森林（含苔原）格

                float dens = Mathf.Clamp01((c.Forest - minF) / Mathf.Max(0.01f, 1f - minF));

                // 密林核心区不刷土斑：让重色成块（2026-10-27 评审）
                if (core.IsCore(c)) continue;

                // 土斑只留"林缘 + 溪流两岸"（2026-10-27 第二轮评审）：
                // 开阔雪坡上的土斑会打碎亮色块的完整性，中海拔基底应该还给苔原亮色。
                // 于是按位置给三档概率：近水 2 格 > 林缘 1 格 > 林内其它(几乎不撒)。
                bool nearWater = false;
                bool atEdge = false;
                if (c.Neighbours != null)
                {
                    for (int a = 0; a < c.Neighbours.Length; a++)
                    {
                        MapCell n1;
                        if (!byIndex.TryGetValue(c.Neighbours[a], out n1)) continue;
                        if (n1.IsRiver || n1.IsLake) nearWater = true;
                        if (n1.Terrain != 3) atEdge = true;
                        if (n1.Neighbours == null) continue;
                        for (int b = 0; b < n1.Neighbours.Length; b++)
                        {
                            int id2 = n1.Neighbours[b];
                            if (id2 == c.Index) continue;
                            MapCell n2;
                            if (!byIndex.TryGetValue(id2, out n2)) continue;
                            if (n2.IsRiver || n2.IsLake) nearWater = true;
                            if (n2.Terrain != 3) atEdge = true;
                        }
                    }
                }
                float chance = nearWater ? set.tree.soilChance * 2.2f
                             : (atEdge ? set.tree.soilChance * 1.2f : set.tree.soilChance * 0.12f);
                if (Hash01(c.Index, 11) > chance) continue;

                float radius = set.tree.soilRadius;
                if (data.Placement != null && data.Placement.Blocks(c.X, c.Z, false, radius)) continue;

                // 密林树荫下更潮 ⇒ 湿土；稀林风大 ⇒ 冻土 / 带霜
                float pick = Hash01(c.Index, 3);
                Color32 col;
                if (pick < Mathf.Lerp(0.30f, 0.85f, dens)) col = SoilWet;
                else if (pick < 0.90f) col = SoilFrozen;
                else col = SoilIcy;

                float v = 0.88f + 0.12f * Hash01(c.Index, 7);
                Color32 tinted = new Color32(
                    (byte)Mathf.Clamp(col.r * v, 0f, 255f),
                    (byte)Mathf.Clamp(col.g * v, 0f, 255f),
                    (byte)Mathf.Clamp(col.b * v, 0f, 255f),
                    255);

                mb.Tint(tinted);
                mb.AddHexPrism(c.X, c.Z, c.Height + set.tree.soilLift + 0.006f, c.Height + set.tree.soilLift - 0.004f, radius);
                drawn++;
            }

            var root = ctx.CreateChild("[PCG土斑]");
            if (!mb.IsEmpty)
            {
                Material mat = (ctx.TerrainMats != null && ctx.TerrainMats.Length > 3) ? ctx.TerrainMats[3] : null;
                GameObject go = TerrainLayer.Attach(root.transform, "土斑", mb, mat);
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Debug.Log(string.Format("[PCG] 土斑层完成：{0} 片（整格 r={1:F2}，概率 {2:P0}）",
                drawn, set.tree.soilRadius, set.tree.soilChance));
            return root;
        }

        /// <summary>确定性哈希（0~1）。位运算版，别改成线性取模 —— 那会在格子里画斜纹</summary>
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
