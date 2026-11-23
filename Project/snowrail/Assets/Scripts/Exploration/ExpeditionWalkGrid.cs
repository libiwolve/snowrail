using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Exploration
{
    // Physical walk cells are separate from story nodes and their stable IDs.
    public sealed class ExpeditionWalkGrid
    {
        public readonly Dictionary<Vector2Int, Vector3> Cells = new Dictionary<Vector2Int, Vector3>();
        public readonly Dictionary<Vector2Int, string> Nodes = new Dictionary<Vector2Int, string>();
        public readonly HashSet<Vector2Int> Streets = new HashSet<Vector2Int>();
        static readonly Vector2Int[] Directions = { new Vector2Int(1,0), new Vector2Int(1,-1),
            new Vector2Int(0,-1), new Vector2Int(-1,0), new Vector2Int(-1,1), new Vector2Int(0,1) };
        readonly float maxRise;
        readonly HashSet<string> blockedEdges = new HashSet<string>();
        static string Edge(Vector2Int a,Vector2Int b) => a.x<b.x || (a.x==b.x && a.y<b.y) ? a+"/"+b : b+"/"+a;

        // Read the generated scenery geometry once. No second random obstacle map,
        // no long-lived mesh colliders or physics scans during walking.
        public void ExcludeScenery(Transform root)
        {
            var probes=new List<MeshCollider>();
            var probeRoot=new GameObject("Walk clearance probes");
            try
            {
                foreach (var mesh in root.GetComponentsInChildren<MeshFilter>())
                {
                    bool scenery=false;
                    for(var t=mesh.transform;t!=null && t!=root;t=t.parent)
                        if(t.name=="[PCG树]" || t.name=="[PCG石头]" || t.name=="[群落主景]" || t.name=="[厂院陈设]") { scenery=true; break; }
                    if(!scenery || !mesh.sharedMesh) continue;
                    var go=new GameObject("Probe"); go.transform.SetParent(probeRoot.transform,false);
                    go.transform.SetPositionAndRotation(mesh.transform.position,mesh.transform.rotation);
                    go.transform.localScale=mesh.transform.lossyScale;
                    var collider=go.AddComponent<MeshCollider>(); collider.sharedMesh=mesh.sharedMesh; probes.Add(collider);
                }
                Physics.SyncTransforms();
                bool Blocked(Vector3 p)
                {
                    foreach(var collider in probes)
                        for(int i=0;i<5;i++)
                        {
                            var offset=i==0 ? Vector3.zero : Quaternion.Euler(0,(i-1)*90,0)*Vector3.forward*.25f;
                            if(collider.Raycast(new Ray(p+offset+Vector3.up*8,Vector3.down),out var hit,7.75f)) return true;
                        }
                    return false;
                }
                foreach(var c in Cells.Keys.ToArray())
                    if(!Streets.Contains(c) && !Nodes.ContainsKey(c) && Blocked(Cells[c])) Cells.Remove(c);
                foreach(var c in Cells.Keys)
                    foreach(var d in Directions)
                    {
                        var next=c+d;
                        if(!Cells.ContainsKey(next) || (Streets.Contains(c)&&Streets.Contains(next))) continue;
                        for(int i=1;i<5;i++)
                            if(Blocked(Vector3.Lerp(Cells[c],Cells[next],i/5f))) { blockedEdges.Add(Edge(c,next)); break; }
                    }
            }
            finally
            {
                foreach(var collider in probes) collider.enabled=false;
                if(Application.isPlaying) UnityEngine.Object.Destroy(probeRoot);
                else UnityEngine.Object.DestroyImmediate(probeRoot);
            }
        }
        public ExpeditionWalkGrid(ExpeditionStationMap station, ExpeditionMapPlan plan,
            Func<float,float,float> ground, float centreZ)
        {
            var profile = station.Profile;
            maxRise = profile.maximumStepHeight;
            foreach (var street in profile.streets) foreach (var cell in street.cells) Streets.Add(cell);
            foreach (var cell in profile.courtyardCells) Streets.Add(cell);
            foreach (var node in profile.nodes) Nodes.Add(node.streetCell, node.id);
            var buildings = station.BuildingClearance().ToArray();
            int extent = Mathf.CeilToInt(Mathf.Max(plan.MapWidth, plan.MapLength) / profile.streetRadius);
            for (int q = -extent; q <= extent; q++) for (int r = -extent; r <= extent; r++)
            {
                var cell = new Vector2Int(q,r); var p = profile.StreetPoint(cell);
                bool street = Streets.Contains(cell);
                if (Mathf.Abs(p.x) + profile.streetRadius > plan.MapWidth * .5f ||
                    Mathf.Abs(p.y) + profile.streetRadius > plan.MapLength * .5f) continue;
                if (!street && buildings.Any(b => b.Contains(new Vector3(p.x, 0, p.y)))) continue;
                float y = street ? station.Streets.Height(p) : ground(p.x,p.y) + .035f;
                bool passable = true;
                for (int i = 0; i < 7 && !street; i++)
                {
                    float a = (30 + 60 * i) * Mathf.Deg2Rad;
                    var sample = i == 6 ? p : p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * profile.streetRadius * .72f;
                    if (!station.Context.TrySample(sample, out var source) || source.HasWater ||
                        Mathf.Abs(ground(sample.x,sample.y) - y) > maxRise) { passable = false; break; }
                }
                if (passable) Cells.Add(cell,new Vector3(p.x,y,p.y+centreZ));
            }
            foreach (var cell in Streets)
                if (!Cells.ContainsKey(cell)) throw new InvalidOperationException("路格超出棋盘：" + cell);
        }
        public static int Distance(Vector2Int a, Vector2Int b)
        { var d = a-b; return Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.y),Mathf.Abs(d.x+d.y)); }
        public IEnumerable<Vector2Int> Neighbours(Vector2Int cell)
        {
            if (!Cells.TryGetValue(cell,out var p)) yield break;
            foreach (var d in Directions)
            {
                var next = cell+d;
                if (Cells.TryGetValue(next,out var n) &&
                    !blockedEdges.Contains(Edge(cell,next)) &&
                    (Mathf.Abs(n.y-p.y) <= maxRise || (Streets.Contains(cell) && Streets.Contains(next)))) yield return next;
            }
        }
        public List<Vector2Int> Path(Vector2Int from, Vector2Int to, Func<Vector2Int,bool> known)
        {
            if (!Cells.ContainsKey(from) || !Cells.ContainsKey(to) || !known(to)) return null;
            var queue = new Queue<Vector2Int>(); var previous = new Dictionary<Vector2Int,Vector2Int>();
            queue.Enqueue(from); previous.Add(from,from);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == to)
                {
                    var path = new List<Vector2Int>();
                    while (c != from) { path.Add(c); c=previous[c]; }
                    path.Reverse(); return path;
                }
                foreach (var n in Neighbours(c))
                    if (known(n) && !previous.ContainsKey(n)) { previous.Add(n,c); queue.Enqueue(n); }
            }
            return null;
        }
    }
}
