using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>One validated layout shared by visual layers and gameplay queries. IDs are global cell IDs.</summary>
    public sealed class PcgWorldLayout
    {
        public readonly SettlementLayer.SettlementDto Settlements;
        public readonly RailLayer.RailDto Railway;
        public readonly Dictionary<int, MapCell> Cells;
        public readonly HashSet<int> RailCells = new HashSet<int>();
        public readonly HashSet<int> LostCells;
        readonly Dictionary<int, int> owners = new Dictionary<int, int>();
        readonly Dictionary<int, PcgSiteAppearance> appearances = new Dictionary<int, PcgSiteAppearance>();
        readonly HashSet<int> reserved = new HashSet<int>();

        public PcgWorldLayout(MapData map, SettlementLayer.SettlementDto settlements, RailLayer.RailDto railway)
        {
            Cells = map.Cells.ToDictionary(c => c.Index);
            int size = map.Cols * map.Rows;
            if (settlements == null || settlements.level == null || settlements.level.Length != size || settlements.centers == null)
                throw new ArgumentException("据点数据缺少完整 level/centers，停止生成。");
            if (railway == null) throw new ArgumentException("铁路数据为空。");
            Settlements = settlements; Railway = railway;
            LostCells = new HashSet<int>(settlements.lost_cells ?? new int[0]);
            var ids = new HashSet<int>();
            foreach (var c in settlements.centers)
                if (c == null || c.i < 0 || c.i >= size || !SettlementLevels.IsCenterLevel(c.lv) || !ids.Add(c.i))
                    throw new ArgumentException("据点中心无效或重复。");
            foreach (var p in Paths)
            {
                if (p == null || p.p == null) throw new ArgumentException("铁路路径为空。");
                foreach (int id in p.p)
                {
                    if (id < 0 || id >= size) throw new ArgumentException("铁路格号超出地图。");
                    RailCells.Add(id);
                }
            }
            // The offline format stores levels but no ownership: use connected equal-level regions.
            var seen = new HashSet<int>();
            foreach (var seed in map.Cells.Where(c => settlements.level[c.Index] > 0))
            {
                if (!seen.Add(seed.Index)) continue;
                var group = new List<int>(); var queue = new Queue<int>(); queue.Enqueue(seed.Index);
                while (queue.Count > 0)
                {
                    int id = queue.Dequeue(); group.Add(id);
                    foreach (int n in Cells[id].Neighbours ?? new int[0])
                        if (Cells.ContainsKey(n) && settlements.level[n] == settlements.level[seed.Index] && seen.Add(n)) queue.Enqueue(n);
                }
                var centers = settlements.centers.Where(c => group.Contains(c.i)).ToArray();
                if (centers.Length != 1) throw new ArgumentException("据点占地必须对应唯一中心：" + seed.Index);
                foreach (int id in group) owners[id] = centers[0].i;
            }
            foreach (var c in settlements.centers)
                if (Cells.ContainsKey(c.i) && !owners.ContainsKey(c.i)) throw new ArgumentException("据点中心缺少占地：" + c.i);
            foreach (int lv in settlements.level) if (lv != 0 && !SettlementLevels.IsCenterLevel(lv)) throw new ArgumentException("无效据点等级。");
            foreach (var s in settlements.scatter ?? new SettlementLayer.ScatterDto[0])
                if (s == null || s.i < 0 || s.i >= size) throw new ArgumentException("零散地点格号无效。");
        }

        public IEnumerable<RailLayer.PathDto> Paths => (Railway.trunk ?? new RailLayer.PathDto[0])
            .Concat(Railway.branches ?? new RailLayer.PathDto[0]).Concat(Railway.loops ?? new RailLayer.PathDto[0]).Concat(Railway.dead_ends ?? new RailLayer.PathDto[0]);
        public IEnumerable<PcgSiteAppearance> Appearances => appearances.Values;
        public int LevelAt(int id) => Settlements.level[id];
        public bool HasAppearance(int center) => appearances.ContainsKey(center);
        public bool IsCustomCell(int id) => reserved.Contains(id) || (owners.TryGetValue(id, out int owner) && HasAppearance(owner));
        public bool IsSettlementCell(int id) => reserved.Contains(id) || (LevelAt(id) > 0 && !IsCustomCell(id));
        public IEnumerable<int> Footprint(int center) => owners.Where(p => p.Value == center).Select(p => p.Key);

        public void Configure(IEnumerable<PcgSiteAppearance> sites)
        {
            int slot = 0;
            foreach (var site in sites ?? new PcgSiteAppearance[0])
            {
                if (!site) throw new ArgumentException("据点外观配置第 " + slot + " 项为空；请补齐 PcgSettings.siteAppearances 引用的资产及 .meta。");
                if (!site.prefab) throw new ArgumentException("据点外观 " + site.name + "（中心 " + site.centerCell + "）缺少 Prefab；请补齐建筑预制体及其依赖，不要删除据点绕过检查。");
                if (!Settlements.centers.Any(c => c.i == site.centerCell)) throw new ArgumentException("据点外观 " + site.name + " 的中心 " + site.centerCell + " 不在当前聚落数据中，请核对地图与外观配方版本。");
                if (appearances.ContainsKey(site.centerCell)) throw new ArgumentException("据点外观重复：" + site.centerCell);
                foreach (int id in site.reservedCells)
                {
                    if (!Cells.ContainsKey(id)) throw new ArgumentException("预留格不存在：" + id);
                    if (owners.TryGetValue(id, out int owner) && owner != site.centerCell) throw new ArgumentException("外观占用了另一据点：" + id);
                    if (!reserved.Add(id)) throw new ArgumentException("外观预留格重叠：" + id);
                }
                appearances.Add(site.centerCell, site);
                slot++;
            }
        }
    }
}
