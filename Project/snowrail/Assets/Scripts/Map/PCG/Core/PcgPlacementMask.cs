using System;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    /// <summary>Spatial lookup for settlement footprints, custom yards, scattered sites and smoothed tracks.</summary>
    public sealed class PcgPlacementMask
    {
        struct Segment { public Vector2 a, b; }
        struct TreeTransition { public PcgSiteAppearance site; public Bounds bounds; }
        readonly List<TreeTransition> treeTransitions=new List<TreeTransition>();
        readonly Dictionary<Vector2Int, List<Segment>> bins = new Dictionary<Vector2Int, List<Segment>>();
        readonly PcgWorldLayout layout;
        readonly PcgClearanceSettings settings;
        readonly MapData map;

        public PcgPlacementMask(MapData map, PcgWorldLayout layout, PcgClearanceSettings settings)
        {
            this.map = map; this.layout = layout; this.settings = settings;
            if (!settings) throw new ArgumentException("必须指定植被净空配置。");
            foreach(var site in layout.Appearances)
            {
                if(site.treeTransitionWidth<=0 || site.zones.Length==0)continue;
                var bounds=site.zones[0].bounds;
                foreach(var zone in site.zones)bounds.Encapsulate(zone.bounds);
                bounds.Expand(new Vector3(2*(site.treeTransitionWidth+settings.siteEdgeMargin),0,2*(site.treeTransitionWidth+settings.siteEdgeMargin)));
                treeTransitions.Add(new TreeTransition{site=site,bounds=bounds});
            }
            var used = new HashSet<ulong>();
            foreach (var path in layout.Paths)
            for (int i = 1; i < path.p.Length; i++)
            {
                int ai = path.p[i - 1], bi = path.p[i];
                ulong key = ((ulong)(uint)Math.Min(ai, bi) << 32) | (uint)Math.Max(ai, bi);
                if (!used.Add(key)) continue;
                if (!layout.Cells.TryGetValue(ai, out var a) || !layout.Cells.TryGetValue(bi, out var b)) continue;
                var p0 = Point(layout.Cells[path.p[Math.Max(0, i - 2)]]);
                var p1 = Point(a); var p2 = Point(b);
                var p3 = Point(layout.Cells[path.p[Math.Min(path.p.Length - 1, i + 1)]]);
                var previous = p1;
                for (int j = 1; j <= 16; j++)
                {
                    float t = j / 16f;
                    var current = Vector3.Lerp(Vector3.Lerp(p1, p2, t), RailPath.CatmullRom(p0, p1, p2, p3, t), .8f);
                    Add(previous, current); previous = current;
                }
            }
        }
        static Vector3 Point(MapCell c) => new Vector3(c.X, 0, c.Z);
        void Add(Vector3 a, Vector3 b)
        {
            var s = new Segment { a = new Vector2(a.x, a.z), b = new Vector2(b.x, b.z) };
            for (int x = Mathf.FloorToInt(Math.Min(a.x, b.x) / 4); x <= Mathf.FloorToInt(Math.Max(a.x, b.x) / 4); x++)
            for (int z = Mathf.FloorToInt(Math.Min(a.z, b.z) / 4); z <= Mathf.FloorToInt(Math.Max(a.z, b.z) / 4); z++)
            {
                var key = new Vector2Int(x, z);
                if (!bins.TryGetValue(key, out var list)) bins[key] = list = new List<Segment>();
                list.Add(s);
            }
        }
        public float RailDistance(float x, float z, float search = 4)
        {
            var p = new Vector2(x, z); float best = float.PositiveInfinity;
            int bx = Mathf.FloorToInt(x / 4), bz = Mathf.FloorToInt(z / 4), reach = Mathf.CeilToInt(search / 4) + 1;
            for (int i = bx - reach; i <= bx + reach; i++) for (int j = bz - reach; j <= bz + reach; j++)
            if (bins.TryGetValue(new Vector2Int(i, j), out var list)) foreach (var s in list)
            {
                var d = s.b - s.a; float t = d.sqrMagnitude < .000001f ? 0 : Mathf.Clamp01(Vector2.Dot(p - s.a, d) / d.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, s.a + d * t));
            }
            return best;
        }
        public bool Blocks(float x, float z, bool tree = false, float radius = 0)
        {
            if(tree && TreeSample(x,z)>TreeDensity(x,z))return true;
            if (RailDistance(x, z, settings.trackHalfWidth + radius + settings.treeMargin) < settings.trackHalfWidth + (tree ? settings.treeMargin : settings.lowPlantMargin) + radius) return true;
            foreach (var site in layout.Appearances)
                foreach (var zone in site.zones)
                {
                    var b = zone.bounds; b.Expand(new Vector3(2 * (radius + settings.siteEdgeMargin), 0, 2 * (radius + settings.siteEdgeMargin)));
                    if (x >= b.min.x && x <= b.max.x && z >= b.min.z && z <= b.max.z) return true;
                }
            foreach (var s in layout.Settlements.scatter ?? new SettlementLayer.ScatterDto[0])
                if (layout.Cells.TryGetValue(s.i, out var c) && new Vector2(x - c.X, z - c.Z).sqrMagnitude < Mathf.Pow(settings.scatterRadius + radius, 2)) return true;
            int row = Mathf.Clamp(Mathf.RoundToInt(z / 1.5f), 0, map.Rows - 1);
            int col = Mathf.Clamp(Mathf.RoundToInt(x / map.CellW - (row & 1) * .5f), 0, map.Cols - 1);
            int center = row * map.Cols + col;
            if (!layout.Cells.TryGetValue(center, out var cell)) return false;
            int closest = center; float dist = FlatSquared(cell, x, z);
            foreach (int id in cell.Neighbours ?? new int[0]) if (layout.Cells.TryGetValue(id, out var n))
            { float next = FlatSquared(n, x, z); if (next < dist) { closest = id; dist = next; } }
            return layout.IsSettlementCell(closest);
        }
        static float FlatSquared(MapCell c, float x, float z) => (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z);
        /// <summary>Thins existing forest near configured yards; never adds trees or changes administrative ownership.</summary>
        public float TreeDensity(float x,float z)
        {
            float density=1;
            foreach(var transition in treeTransitions)
            {
                var site=transition.site;var envelope=transition.bounds;
                if(site.treeTransitionWidth<=0)continue;
                if(x<envelope.min.x || x>envelope.max.x || z<envelope.min.z || z>envelope.max.z)continue;
                float distance=float.PositiveInfinity;
                foreach(var zone in site.zones)
                {
                    var b=zone.bounds;
                    float dx=Mathf.Max(0,Mathf.Max(b.min.x-x,x-b.max.x)-settings.siteEdgeMargin);
                    float dz=Mathf.Max(0,Mathf.Max(b.min.z-z,z-b.max.z)-settings.siteEdgeMargin);
                    distance=Mathf.Min(distance,Mathf.Sqrt(dx*dx+dz*dz));
                }
                density=Mathf.Min(density,Mathf.Lerp(Mathf.Clamp01(site.treeEdgeDensity),1,Mathf.Clamp01(distance/site.treeTransitionWidth)));
            }
            return density;
        }
        static float TreeSample(float x,float z)
        {
            unchecked
            {
                uint h=(uint)Mathf.RoundToInt(x*100)*73856093u^(uint)Mathf.RoundToInt(z*100)*19349663u;
                h^=h>>16;h*=2246822519u;h^=h>>13;
                return (h&0xFFFFFF)/16777216f;
            }
        }
    }
}
