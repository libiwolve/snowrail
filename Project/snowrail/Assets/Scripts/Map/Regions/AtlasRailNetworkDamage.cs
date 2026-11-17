using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Preserve the complete pre-war edge. A gap is an interval, never a truncated destination.
    public static class AtlasRailNetworkDamage
    {
        // Saved line arrays are immutable. Rebuild when authoring replaces a line or changes its gap.
        sealed class GapBounds {
            public Vector3[] points;public float from,to;public Bounds bounds;
            int edgeIndex=-1;
            public AtlasRailEdge Edge(AtlasRailNetwork network,string id){
                var edges=network.edges;if(edgeIndex>=0&&edgeIndex<edges.Length&&edges[edgeIndex].id==id)return edges[edgeIndex];
                for(int i=0;i<edges.Length;i++)if(edges[i].id==id){edgeIndex=i;return edges[i];}
                throw new System.InvalidOperationException("断口所属铁路不存在："+id);
            }
            public bool MayContain(AtlasRailEdge edge,AtlasNetworkHazard hazard,Vector3 p){
                if(points!=edge.points||from!=hazard.fromArc||to!=hazard.toArc){
                    points=edge.points;from=hazard.fromArc;to=hazard.toArc;
                    bounds=new Bounds(AtlasRailGeometry.At(points,from),Vector3.zero);
                    bounds.Encapsulate(AtlasRailGeometry.At(points,to));float arc=0;
                    for(int i=1;i<points.Length;i++){arc+=Vector3.Distance(points[i-1],points[i]);if(arc>=from&&arc<=to)bounds.Encapsulate(points[i]);}
                    bounds.Expand(6.02f); // Original predicate requires horizontal distance < 3.
                }
                return p.x>=bounds.min.x&&p.x<=bounds.max.x&&p.z>=bounds.min.z&&p.z<=bounds.max.z;
            }
        }
        static readonly ConditionalWeakTable<AtlasNetworkHazard,GapBounds> gapBounds=new ConditionalWeakTable<AtlasNetworkHazard,GapBounds>();
        public static bool Contains(AtlasRailNetwork network,Vector3 p)=>At(network,p)!=null;
        public static AtlasNetworkHazard At(AtlasRailNetwork network,Vector3 p){
            foreach(var hazard in network.hazards){
                var bounds=gapBounds.GetOrCreateValue(hazard);var edge=bounds.Edge(network,hazard.edgeId);
                if(!bounds.MayContain(edge,hazard,p))continue;
                float arc=HorizontalArc(edge.points,p);
                if(arc>=hazard.fromArc&&arc<=hazard.toArc&&AtlasTracePlanner.Horizontal(AtlasRailGeometry.At(edge.points,arc),p)<3)return hazard;
            }
            return null;
        }
        static float HorizontalArc(Vector3[] line,Vector3 point){
            float best=float.PositiveInfinity,arc=0,prefix=0;
            for(int i=1;i<line.Length;i++){
                var a=new Vector2(line[i-1].x,line[i-1].z);var d=new Vector2(line[i].x,line[i].z)-a;
                var delta=new Vector2(point.x,point.z)-a;float t=Mathf.Clamp01(Vector2.Dot(delta,d)/Mathf.Max(.000001f,d.sqrMagnitude));
                float distance=(delta-t*d).sqrMagnitude,length=Vector3.Distance(line[i-1],line[i]);
                if(distance<best){best=distance;arc=prefix+t*length;}prefix+=length;
            }
            return arc;
        }
        public static AtlasNetworkHazard[] NuclearGaps(RegionAtlasPlan plan,AtlasRailNetwork network)
        {
            var result=new List<AtlasNetworkHazard>();
            foreach(var impact in plan.impacts)foreach(var edge in network.edges){
                float arc=0,begin=-1,end=-1;
                for(int i=1;i<edge.points.Length;i++){
                    var a=edge.points[i-1];var b=edge.points[i];float length=Vector3.Distance(a,b);
                    var q=new Vector2(a.x-impact.position.x,a.z-impact.position.z);var d=new Vector2(b.x-a.x,b.z-a.z);
                    float aa=d.sqrMagnitude,bb=2*Vector2.Dot(q,d),cc=q.sqrMagnitude-impact.radius*impact.radius;
                    float discriminant=bb*bb-4*aa*cc;bool hit=false;float from=0,to=1;
                    if(aa<.000001f)hit=cc<=0;
                    else if(discriminant>=0){float root=Mathf.Sqrt(discriminant);from=Mathf.Max(0,(-bb-root)/(2*aa));to=Mathf.Min(1,(-bb+root)/(2*aa));hit=to>from;}
                    if(hit){float at=arc+from*length,last=arc+to*length;
                        if(begin<0){begin=at;end=last;}else if(at-end<.01f)end=last;
                        else{Add();begin=at;end=last;}
                    }
                    arc+=length;
                }
                Add();
                void Add(){if(begin<0)return;result.Add(new AtlasNetworkHazard{id=impact.id+"/"+edge.id+"/"+result.Count,edgeId=edge.id,sourceId=impact.id,kind=AtlasNetworkHazardKind.NuclearGap,fromArc=begin,toArc=end,potentiallyFatal=true});}
            }
            return result.ToArray();
        }
        public static IEnumerable<Vector3[]> SurvivingSegments(AtlasRailEdge edge,AtlasNetworkHazard[] hazards)
        {
            var ranges=new List<AtlasNetworkHazard>();foreach(var h in hazards)if(h.edgeId==edge.id)ranges.Add(h);
            ranges.Sort((a,b)=>a.fromArc.CompareTo(b.fromArc));float cursor=0,length=RegionAtlasPlan.Length(edge.points);
            foreach(var h in ranges){if(h.fromArc>cursor)yield return Slice(edge.points,cursor,h.fromArc);cursor=Mathf.Max(cursor,h.toArc);}
            if(cursor<length)yield return Slice(edge.points,cursor,length);
        }
        static Vector3[] Slice(Vector3[] points,float from,float to){
            var result=new List<Vector3>{AtlasRailGeometry.At(points,from)};float arc=0;
            for(int i=1;i<points.Length;i++){arc+=Vector3.Distance(points[i-1],points[i]);if(arc>from&&arc<to)result.Add(points[i]);}
            result.Add(AtlasRailGeometry.At(points,to));return result.ToArray();
        }
    }
}
