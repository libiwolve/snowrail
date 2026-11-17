using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // A historical timber line can justify a different alignment only if it serves actual
    // timber on workable ground and still reaches its original terminal at reasonable cost.
    public static class AtlasTimberCorridor
    {
        [Serializable] public sealed class Choice {
            public int woodCell;public Vector3[] points;public float oldLength,length,oldClose,close,oldGrade,grade;
        }
        static Vector2 XZ(Vector3 p)=>new Vector2(p.x,p.z);
        static float Flat(Vector3 a,Vector3 b)=>Vector2.Distance(XZ(a),XZ(b));
        static float Grade(Vector3[] points){float max=0;for(int i=1;i<points.Length;i++)max=Mathf.Max(max,Mathf.Abs(points[i].y-points[i-1].y)/Mathf.Max(.001f,Flat(points[i],points[i-1])));return max;}
        public static Choice Apply(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasNetworkHazard cliff){
            var net=plan.railNetwork;var edge=net.edges.Single(e=>e.id==cliff.edgeId);
            var demand=net.demands.FirstOrDefault(d=>edge.demandIds.Contains(d.id)&&d.role==AtlasRailRole.Industrial&&plan.sites.Any(s=>s.id==d.toSiteId&&s.livelihood=="forestry"));
            if(demand==null||demand.resourceCells?.Length>0||net.hazards.Count(h=>h.edgeId==edge.id)!=1)return null;
            int line=1+Array.IndexOf(net.edges,edge);
            if(plan.tunnels.Any(t=>t.edgeId==edge.id)||plan.overpasses.Any(o=>o.upperLine==line||o.lowerLine==line))return null;
            var chosen=Find(plan,profile,edge,cliff,profile.networkLayout.timberCorridor);if(chosen==null)return null;
            var old=edge.points;edge.points=chosen.points;demand.length=chosen.length;demand.resourceCells=new[]{chosen.woodCell};
            plan.linePoles=AtlasLinePoles.RefreshFreightEdge(plan,profile,edge,old);return chosen;
        }
        // Grid of actual physical segments; in particular a crossing is not a long parallel line.
        sealed class Nearby {
            readonly Dictionary<Vector2Int,List<(Vector2 a,Vector2 b)>> bins=new Dictionary<Vector2Int,List<(Vector2,Vector2)>>();
            static Vector2Int Bin(Vector2 p)=>new Vector2Int(Mathf.FloorToInt(p.x/20),Mathf.FloorToInt(p.y/20));
            public Nearby(IEnumerable<Vector3[]> lines){foreach(var line in lines)for(int i=1;i<line.Length;i++){
                var a=XZ(line[i-1]);var b=XZ(line[i]);var lo=Bin(Vector2.Min(a,b)-Vector2.one*20);var hi=Bin(Vector2.Max(a,b)+Vector2.one*20);
                for(int x=lo.x;x<=hi.x;x++)for(int y=lo.y;y<=hi.y;y++){var k=new Vector2Int(x,y);if(!bins.TryGetValue(k,out var bucket))bins[k]=bucket=new List<(Vector2,Vector2)>();bucket.Add((a,b));}
            }}
            public float Distance(Vector3 p,Vector2 direction){float best=400;var pt=XZ(p);
                if(bins.TryGetValue(Bin(pt),out var bucket))foreach(var s in bucket){var d=s.b-s.a;
                    if(direction!=Vector2.zero&&Mathf.Abs(Vector2.Dot(d.normalized,direction))<.9f)continue;
                    float t=Mathf.Clamp01(Vector2.Dot(pt-s.a,d)/Mathf.Max(.000001f,d.sqrMagnitude));best=Mathf.Min(best,(pt-s.a-t*d).sqrMagnitude);
                }return Mathf.Sqrt(best);
            }
            public float Parallel(Vector3[] points,float distance){float sum=0;for(int i=1;i<points.Length;i++){
                var d=XZ(points[i])-XZ(points[i-1]);if(Distance((points[i]+points[i-1])*.5f,d.normalized)<distance)sum+=d.magnitude;
            }return sum;}
        }
        public static Choice Find(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRailEdge edge,AtlasNetworkHazard cliff,AtlasTimberCorridorProfile cfg,Action<string> trace=null){
            if(!cfg||!cfg.enabledLayer)return null;cfg.Validate();
            var original=edge.points;float length=RegionAtlasPlan.Length(original);
            float from=cliff.toArc+16,to=length-14;if(to-from<75)return null;
            var head=AtlasRailGeometry.At(original,from);var tail=AtlasRailGeometry.At(original,to);
            var net=plan.railNetwork;var neighbour=new Nearby(net.edges.Where(e=>e.id!=edge.id).Select(e=>e.points));
            float oldClose=neighbour.Parallel(original,cfg.nearTrackDistance),oldGrade=Grade(original);if(oldClose<cfg.minimumParallelLength)return null;
            int wood=Array.IndexOf(plan.nature.resourceIds,"wood");if(wood<0)return null;
            var direct=XZ(tail)-XZ(head);float len=direct.magnitude;if(len<55)return null;var axis=direct/len;
            float Along(Vector3 p)=>Vector2.Dot(XZ(p)-XZ(head),axis);
            var cells=plan.nature.cells.Where(c=>!c.Wet&&(c.resources&(1<<wood))!=0&&c.forest>=cfg.minimumForest&&c.slope<=cfg.maximumSourceSlope&&Along(c.position)>len*.28f&&Along(c.position)<len*.82f)
                .Where(c=>Flat(head,c.position)+Flat(c.position,tail)<(to-from)*1.25f&&neighbour.Distance(c.position,Vector2.zero)>=18)
                .OrderByDescending(c=>c.forest-.35f*c.slope).ThenBy(c=>c.id);
            var options=new List<AtlasNaturalCell>();foreach(var c in cells){if(options.All(o=>Flat(o.position,c.position)>9))options.Add(c);if(options.Count==cfg.maximumCandidates)break;}
            trace?.Invoke("eligible sample="+options.Count+" initial parallel="+oldClose);
            var prefix=AtlasNetworkJunctions.Slice(original,0,from);var suffix=AtlasNetworkJunctions.Slice(original,to,length);
            // Slicing by a float arc can interpolate a point just short of the final vertex.
            // A reused terminal's contact is an existing network fact; preserve it bit-for-bit.
            prefix[0]=original[0];suffix[suffix.Length-1]=original[original.Length-1];
            var startHeading=head-AtlasRailGeometry.At(original,from-.25f);var endHeading=AtlasRailGeometry.At(original,to+.25f)-tail;
            bool ClearPoint(Vector3 p)=>neighbour.Distance(p,Vector2.zero)>=2.5f&&
                !plan.traces.Any(t=>Flat(p,t.position)<t.radius+2)&&!plan.impacts.Any(t=>Flat(p,t.position)<t.radius+3)&&
                !plan.reports.Any(r=>Flat(p,r.position)<3)&&!plan.turnouts.Any(t=>Flat(p,t.position)<2);
            bool Clear(Vector3 a,Vector3 b){int steps=Mathf.Max(1,Mathf.CeilToInt(Flat(a,b)));for(int i=0;i<=steps;i++)if(!ClearPoint(Vector3.Lerp(a,b,i/(float)steps)))return false;return true;}
            Choice best=null;float bestScore=float.MaxValue;
            foreach(var c in options){Vector3[] left,right;
                try{left=AtlasTransportPlanner.NetworkConnection(plan,profile.routeRules,head,c.position,startHeading,Vector3.zero,Clear);
                    right=AtlasTransportPlanner.NetworkConnection(plan,profile.routeRules,c.position,tail,Vector3.zero,endHeading,Clear);}
                catch(InvalidOperationException ex){trace?.Invoke(c.id+" no path: "+ex.Message);continue;}
                // Preserve each end lead and the timber cell. Take a longer tangent only when it
                // tracks the same terrain and all skipped controls stay close in height and plan.
                var controls=Fair(left).Concat(Fair(right).Skip(1)).ToArray();
                float turn=Enumerable.Range(1,controls.Length-2).Max(i=>Vector3.Angle(controls[i]-controls[i-1],controls[i+1]-controls[i]));
                if(turn>125){trace?.Invoke(c.id+" reverses: "+turn);continue;}
                var middle=AtlasRailGeometry.RoundLimited(7,controls);var points=prefix.Concat(middle.Skip(1)).Concat(suffix.Skip(1)).ToArray();
                float total=RegionAtlasPlan.Length(points),grade=Grade(points);if(total>length*cfg.maximumLengthRatio||grade>oldGrade+cfg.maximumGradeIncrease){trace?.Invoke(c.id+" length="+total+" grade="+grade);continue;}
                if(Enumerable.Range(1,middle.Length-1).Any(i=>!AtlasTransportPlanner.ClearsSettlements(plan,middle[i-1],middle[i]))){trace?.Invoke(c.id+" site clearance");continue;}
                if(middle.Any(q=>!plan.Coordinates(q,out _,out _,out _)||!ClearPoint(q))){trace?.Invoke(c.id+" rail/trace clearance");continue;}
                if(!middle.Any(q=>plan.nature.IndexAt(q)==c.id))continue;
                float close=neighbour.Parallel(points,cfg.nearTrackDistance);if(close>oldClose*cfg.maximumParallelFraction){trace?.Invoke(c.id+" parallel="+close);continue;}
                float score=close+Mathf.Max(0,total-length)*1.8f+grade*30-c.forest*8;
                if(score<bestScore){bestScore=score;best=new Choice{woodCell=c.id,points=points,oldLength=length,length=total,oldClose=oldClose,close=close,oldGrade=oldGrade,grade=grade};}
            }return best;
            Vector3[] Fair(Vector3[] raw){
                if(raw.Length<5)return raw;
                var result=new List<Vector3>{raw[0],raw[1]};int at=1;
                while(at<raw.Length-2){int next=at+1;
                    for(int end=at+2;end<=raw.Length-2;end++){
                        var a=raw[at];var b=raw[end];var axis2=XZ(b)-XZ(a);if(axis2.sqrMagnitude>45*45)break;
                        if(!AtlasTransportPlanner.ClearsSettlements(plan,a,b)||!Clear(a,b))continue;
                        bool ok=true;for(int k=at+1;k<end;k++){var offset=XZ(raw[k])-XZ(a);float t=Vector2.Dot(offset,axis2)/Mathf.Max(.001f,axis2.sqrMagnitude);
                            if(t<0||t>1||(offset-axis2*t).sqrMagnitude>3.5f*3.5f||Mathf.Abs(Mathf.Lerp(a.y,b.y,t)-raw[k].y)>.48f){ok=false;break;}}
                        for(int k=1;ok&&k<8;k++){var q=Vector3.Lerp(a,b,k/8f);if(plan.nature.At(q).Wet)ok=false;}
                        if(ok)next=end;
                    }result.Add(raw[next]);at=next;
                }result.Add(raw.Last());return result.ToArray();
            }
        }
    }
}
