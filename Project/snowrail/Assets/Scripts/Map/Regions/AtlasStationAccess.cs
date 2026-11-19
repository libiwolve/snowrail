using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // The route names a settlement; a nearby rail alone does not give it a station.
    internal static class AtlasStationAccess
    {
        public static Vector3[] ServingLine(RegionAtlasPlan plan, string id)
        {
            if(plan.UsesRailNetwork){
                var node=plan.railNetwork.nodes.FirstOrDefault(n=>n.siteId==id);if(node==null)return null;
                var junction=(plan.railNetwork.junctions??Array.Empty<AtlasRailJunction>()).FirstOrDefault(j=>j.nodeId==node.id);
                if(junction!=null){var station=plan.sites.Single(s=>s.id==id);
                    return junction.turns.OrderBy(t=>Vector3.Distance(AtlasRailGeometry.At(t.points,RegionAtlasPlan.ClosestArc(t.points,station.railPosition)),station.railPosition)).First().points;}
                var edge=plan.railNetwork.edges.FirstOrDefault(e=>e.fromNodeId==node.id||e.toNodeId==node.id);return edge==null?null:AtlasNetworkJunctions.Edge(plan.railNetwork,edge);
            }
            var site=plan.sites.FirstOrDefault(s=>s.id==id);
            if(site!=null&&site.supplemental&&site.supplementalRailLine>=0)
                return plan.RailLines().ElementAtOrDefault(site.supplementalRailLine);
            foreach (var leg in plan.legs)
            {
                if (leg.startSiteId == id) return leg.approach;
                if (leg.endSiteId == id) return leg.departure;
                if (leg.northSiteId == id) return leg.north;
                if (leg.southSiteId == id) return leg.south;
                if (leg.spurSiteId == id) return leg.spur;
            }
            return null;
        }

        // Query a few hexes at the entrance, independently of the requested snapshot radius.
        // A strip must touch BOTH the real track and the reserved site on traversable ground.
        public static HashSet<int> Entrance(RegionAtlasWorld world, AtlasSite site, Vector3[] line)
            =>Entrance(world.Plan,site,line,(ri,c,r)=>world.LoadFacts(ri).cells[r*world.Plan.cellColumns+c]);

        internal static HashSet<int> Entrance(RegionAtlasPlan plan, AtlasSite site, Vector3[] line,
            Func<int,int,int,RegionCell> sample)
            =>Entrance(plan,site,line,sample,out _);

        // A null sample means loading is pending, not that the ground is impassable.
        internal static HashSet<int> Entrance(RegionAtlasPlan plan, AtlasSite site, Vector3[] line,
            Func<int,int,int,RegionCell> sample,out bool complete)
        {
            complete=true;bool missing=false;
            float hex = plan.hexRadius;
            var port = AtlasRailGeometry.At(line, RegionAtlasPlan.ClosestArc(line, site.railPosition));
            var found = new HashSet<int>();
            if (AtlasTracePlanner.Horizontal(port, site.railPosition) > 2 * hex ||
                !plan.Coordinates(port, out int region, out int col, out int row)) return found;

            var town = new Vector2(site.position.x, site.position.z);
            var track = new Vector2(port.x, port.z);
            var axis = (track - town).normalized;
            var inner = town + axis * Mathf.Max(0, site.radius - hex);
            var segment = track - inner;
            int width = plan.regionColumns * plan.cellColumns;
            int gx = plan.regions[region].x * plan.cellColumns + col;
            int gy = plan.regions[region].z * plan.cellRows + row;
            var queue = new Queue<Vector2Int>();
            var center = new Vector2Int(gx, gy);
            var heights = new Dictionary<Vector2Int,float>();
            var stands = new HashSet<int>((plan.turnouts ?? Array.Empty<AtlasTurnout>()).Select(t => t.centerCell));
            bool reached = false;
            Visit(center, null);
            while (queue.Count > 0&&!missing)
            {
                var at = queue.Dequeue();
                int side = (at.y & 1) == 0 ? -1 : 1;
                foreach (var d in new[]{new Vector2Int(-1,0),new Vector2Int(1,0),new Vector2Int(0,-1),
                    new Vector2Int(side,-1),new Vector2Int(0,1),new Vector2Int(side,1)})
                    Visit(at + d, heights[at]);
            }
            complete=!missing;
            if (!reached||missing) found.Clear();
            return found;

            void Visit(Vector2Int cell, float? previous)
            {
                if (missing || cell.x < 0 || cell.y < 0 || cell.x >= width || cell.y >= plan.regionRows * plan.cellRows ||
                    heights.ContainsKey(cell)) return;
                int ri = cell.y / plan.cellRows * plan.regionColumns + cell.x / plan.cellColumns;
                int c = cell.x % plan.cellColumns, r = cell.y % plan.cellRows, id = cell.y * width + cell.x;
                var p = plan.CellPosition(ri, c, r, 0);
                var delta = new Vector2(p.x, p.z) - inner;
                float t = Mathf.Clamp01(Vector2.Dot(delta, segment) / Mathf.Max(.0001f, segment.sqrMagnitude));
                if ((delta - t * segment).sqrMagnitude > 4 * hex * hex || plan.InRailGap(p) || stands.Contains(id)) return;
                var f = sample(ri,c,r);
                if(f==null){missing=true;return;}
                if (f.water || (previous.HasValue && Mathf.Abs(f.height - previous.Value) > hex) ||
                    !string.IsNullOrEmpty(f.traceId) || !string.IsNullOrEmpty(f.springId) ||
                    !string.IsNullOrEmpty(f.sanctuaryId) || f.sanctuaryRoad || f.sanctuaryRidge ||
                    !string.IsNullOrEmpty(f.impactId) || !string.IsNullOrEmpty(f.reportId) ||
                    !string.IsNullOrEmpty(f.routeDamageId) || (!string.IsNullOrEmpty(f.siteId) && f.siteId != site.id)) return;
                heights[cell] = f.height;
                if (f.siteId == site.id) { reached = true; return; }
                found.Add(id);
                queue.Enqueue(cell);
            }
        }
    }
}
