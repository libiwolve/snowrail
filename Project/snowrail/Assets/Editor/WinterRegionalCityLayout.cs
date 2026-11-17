using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    /// <summary>A compact strip layout around a hex-edge avenue. Every token becomes an editable named plot in Layout.asset.</summary>
    internal static class WinterRegionalCityLayout
    {
        internal static void Fill(SettlementLayoutPattern layout, bool mining)
        {
            var rows = new List<SettlementPlotRow>(); var lanes = new List<SettlementLane>(); var spine = new List<Vector2>();
            const float step = 13f, bay = 11f, split = 9.5f;
            float bend = step / Mathf.Sqrt(3f);
            // A different width and height sequence for every block; an empty central slot is the avenue, never housing.
            float[] centers = mining ? new[] { -bend, 0, bend, 0, -bend, 0, bend } : new[] { 0, bend, 0, -bend, 0, bend, 0 };
            void Strip(int r, string district, string[] left, string[] right)
            {
                float z = (r - 3) * step, cx = centers[r];
                spine.Add(new Vector2(cx, z));
                void Plots(string[] ids, int side)
                {
                    for (int i = 0; i < ids.Length; i++)
                    {
                        string id = ids[i]; var facility = Facility(id);
                        float x = cx + side * (split + i * bay);
                        float yaw = (r % 2 == 0 ? 180f : 0f);
                        // A few corner houses follow the avenue's ±60° turns; the long storage halls stay parallel to their yard.
                        if (facility == SettlementFacility.Housing && i == 0 && (r + (mining ? 1 : 0)) % 3 == 0) yaw += side * 60f;
                        var at = new Vector2(x, z);
                        rows.Add(new SettlementPlotRow { id = "block" + (r+1) + (side < 0 ? "W" : "E") + (i+1), district = district,
                            facility = facility, moduleId = id, capacity = 1, start = at, end = at, facing = yaw });
                    }
                }
                Plots(left, -1); Plots(right, 1);
                // One cross street in each shared gap serves both adjoining rows, with no duplicate road segments.
                if (r < 6)
                {
                    float laneZ = z + step * .5f;
                    lanes.Add(new SettlementLane { name = district + "横街", width = r == 0 || r == 5 ? 1.6f : 1.05f,
                        points = new[] { new Vector2(cx - split - (left.Length - 1) * bay - 2, laneZ),
                            new Vector2(cx + split + (right.Length - 1) * bay + 2, laneZ) } });
                }
            }
            if (!mining)
            {
                Strip(0, "南端集货场", new[] { "store", "freightDepot" }, new[] { "freightDepot", "store", "works" });
                Strip(1, "转运仓栈与修配", new[] { "freightDepot", "freightDepot", "works" }, new[] { "water", "power", "heat" });
                Strip(2, "仓街旧住房", new[] { "home3", "home2" }, new[] { "home3", "home2" });
                Strip(3, "运输职工中心街", new[] { "home6", "home5", "home3" }, new[] { "home5", "home4", "home2" });
                Strip(4, "北折街公寓", new[] { "home5", "home3" }, new[] { "home6", "home4", "home3" });
                Strip(5, "坡脚旧街", new[] { "home4", "home3", "home2" }, new[] { "home3", "home2" });
                Strip(6, "北缘短街", new[] { "home3", "home2" }, new[] { "home2", "home3" });
            }
            else
            {
                Strip(0, "南端矿工旧街", new[] { "home2", "home3" }, new[] { "home2", "home2" });
                Strip(1, "雪坡住区", new[] { "home3", "home2", "home3" }, new[] { "home4", "home2" });
                Strip(2, "检修工长街", new[] { "home4", "home3" }, new[] { "home5", "home3", "home2" });
                Strip(3, "阶梯公寓街区", new[] { "home6", "home5", "home4" }, new[] { "home6", "home4", "home3" });
                Strip(4, "生产街值班住宅", new[] { "home4", "home3" }, new[] { "home5", "home3" });
                Strip(5, "矿料周转与机修", new[] { "oreLoader", "store", "works" }, new[] { "oreLoader", "store", "works" });
                Strip(6, "能源与供暖场", new[] { "power", "power", "heat" }, new[] { "water", "power", "heat" });
            }
            lanes.Add(new SettlementLane { name = mining ? "供能工区折街" : "货栈折街", width = 1.9f, points = spine.ToArray() });
            layout.rows = rows.ToArray(); layout.lanes = lanes.ToArray(); layout.openCourts = new Bounds[0];
        }

        static SettlementFacility Facility(string id)
        {
            if (id.StartsWith("home", System.StringComparison.Ordinal)) return SettlementFacility.Housing;
            switch (id)
            {
                case "oreLoader": case "works": return SettlementFacility.Workshop;
                case "store": case "freightDepot": return SettlementFacility.Warehouse;
                case "power": return SettlementFacility.Power;
                case "heat": return SettlementFacility.Heating;
                case "water": return SettlementFacility.WaterStore;
                default: throw new System.ArgumentException("未设定区域城市设施类型：" + id);
            }
        }
    }
}
