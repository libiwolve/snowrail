using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>
    /// 湖泊层：湖不是"几条河带交叉出来的形状"，而是**一格一个六边形水面**。
    /// 每格按冰档位分 4 个桶（敞水 / 冰边 / 冰盖 / 雪盖），材质与河道共用 WaterKinds
    /// —— 以后把水换成一张动图材质，湖和河一起动。
    /// </summary>
    public sealed class LakeLayer : IPcgLayer
    {
        public string Name { get { return "湖泊"; } }
        public bool Enabled { get { return true; } }

        public GameObject Build(PcgContext ctx)
        {
            MapData data = ctx.Data;
            PcgSettings set = ctx.Settings;

            var builders = new List<MeshBuilder>(MapData.IceKindCount);
            for (int k = 0; k < MapData.IceKindCount; k++) builders.Add(new MeshBuilder());

            int lakes = 0, open = 0;
            for (int i = 0; i < data.Cells.Length; i++)
            {
                MapCell c = data.Cells[i];
                if (!c.IsLake) continue;

                int kind = Mathf.Clamp(c.Ice, 0, MapData.IceKindCount - 1);
                // ★ 2026-11-03：水面高度读 PcgLakeBasin 按这个湖最低的岸算好的 LakeSurface；
                //   lakeLift 只剩 0.02 防 z-fighting（原来是 0.45，当成"水深"用，叠上没下沉的湖格就成了悬河）。
                builders[kind].AddHexDisc(c.X, c.LakeSurface + set.water.lakeLift, c.Z, set.water.lakeRadius);
                lakes++;
                if (kind == 0) open++;
            }

            var root = ctx.CreateChild("[PCG湖泊]");
            for (int k = 0; k < builders.Count; k++)
            {
                if (builders[k].IsEmpty) continue;
                Material mat = (ctx.WaterKinds != null && k < ctx.WaterKinds.Length) ? ctx.WaterKinds[k] : null;
                TerrainLayer.Attach(root.transform, "湖面_" + WaterLayer.IceName(k), builders[k], mat);
            }

            Debug.Log(string.Format("[PCG] 湖泊层完成：{0} 格湖面（其中 {1} 格敞水没冻上）", lakes, open));
            return root;
        }
    }
}
