using System;
using System.Collections.Generic;
using System.Linq;
using Snowrail.Train;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTurnouts
    {
        // Walk two polylines at equal travelled distance, including lines with different vertex spacing.
        static bool Divergence(Vector3[] a,Vector3[] b,out float shared,out Vector3 split,out Vector3 incoming){
            shared=0;split=a[0];incoming=Vector3.zero;
            int i=1,j=1;var p=a[0];var q=b[0];
            while(i<a.Length&&j<b.Length){
                float da=Vector3.Distance(p,a[i]),db=Vector3.Distance(q,b[j]);
                if(da<.0001f){p=a[i++];continue;}if(db<.0001f){q=b[j++];continue;}
                float step=Mathf.Min(da,db);var u=Vector3.MoveTowards(p,a[i],step);var v=Vector3.MoveTowards(q,b[j],step);
                if(Vector3.Distance(u,v)>.075f)return true;
                incoming=(u-p).normalized;split=(u+v)*.5f;shared+=step;p=u;q=v;
            }
            return false;
        }
        public static AtlasTurnout[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile){
            if(!profile.turnouts.enabledLayer)return Array.Empty<AtlasTurnout>();
            var field=new RegionAtlasField(plan,profile);var records=new List<AtlasTurnout>();var poles=new List<Vector3>();
            var lines=plan.RailLines().ToArray();float radius=profile.turnouts.searchRadius;
            foreach(var line in plan.UsesRailNetwork?Array.Empty<Vector3[]>():lines){
                var spline=new TrainRailSpline(line,1,1,0,0,0);
                for(float s=14;s<spline.Length;s+=22){
                    spline.Sample(s,out var p,out var tangent);
                    if(!plan.InRailGap(p))poles.Add(p+Vector3.Cross(Vector3.up,tangent).normalized*2.1f);
                }
            }
            foreach(var seed in Seeds(plan)){
                var split=seed.split;var incoming=seed.incoming;
                if(plan.InRailGap(split)||!plan.Coordinates(split,out int ri,out int col,out int row))continue;
                var segments=new List<(Vector3 a,Vector3 b)>();
                foreach(var line in lines)for(int k=1;k<line.Length;k++){
                    var a=line[k-1];var b=line[k];float margin=radius+4;
                    if(Mathf.Max(a.x,b.x)>=split.x-margin&&Mathf.Min(a.x,b.x)<=split.x+margin&&
                       Mathf.Max(a.z,b.z)>=split.z-margin&&Mathf.Min(a.z,b.z)<=split.z+margin)segments.Add((a,b));
                }
                float best=float.PositiveInfinity;AtlasTurnout hit=null;
                int n=Mathf.CeilToInt(radius/plan.hexRadius)+1;
                for(int dr=-n;dr<=n;dr++)for(int dc=-n;dc<=n;dc++){
                    var p=plan.CellPosition(ri,col+dc,row+dr,0);float dist=Flat(p,split);
                    if(dist>radius||!plan.Coordinates(p,out int r,out int c,out int z))continue;
                    float rail=float.PositiveInfinity;foreach(var ab in segments)rail=Mathf.Min(rail,Distance(p,ab.a,ab.b));
                    if(rail<1.65f||rail>3.65f||field.RailDistance(p)>=3.8f||poles.Any(v=>Flat(v,p)<1.22f)||records.Any(v=>Flat(v.position,p)<2))continue;
                    var cell=field.Sample(r,c,z);
                    if(cell.water||cell.tree||plan.InRailGap(p)||cell.sanctuaryRoad||cell.sanctuaryRidge||
                        !string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)||!string.IsNullOrEmpty(cell.impactId)||
                        !string.IsNullOrEmpty(cell.reportId)||!string.IsNullOrEmpty(cell.routeDamageId)||!string.IsNullOrEmpty(cell.sanctuaryId))continue;
                    p.y=cell.height;if(Mathf.Abs(split.y-p.y)>profile.turnouts.maximumRailHeightDifference)continue;
                    float score=dist+.8f*Mathf.Abs(rail-2.15f)+.3f*Mathf.Abs(split.y-p.y);
                    if(score>=best||Obscured(plan,field,p,profile.turnouts.maximumBankRise))continue;
                    best=score;hit=new AtlasTurnout{id=seed.id,nodeId=seed.nodeId,legIndex=seed.legIndex,regionIndex=r,split=split,position=p,
                        yaw=Quaternion.LookRotation(new Vector3(incoming.x,0,incoming.z)).eulerAngles.y,sharedApproach=seed.shared,
                        centerCell=(plan.regions[r].z*plan.cellRows+z)*plan.cellColumns*plan.regionColumns+plan.regions[r].x*plan.cellColumns+c};
                }
                if(hit!=null)records.Add(hit);
            }
            return records.ToArray();
        }
        sealed class Seed {
            public string id,nodeId;public int legIndex;public float shared;
            public Vector3 split,incoming;
        }
        static IEnumerable<Seed> Seeds(RegionAtlasPlan plan){
            if(plan.UsesRailNetwork){
                foreach(var junction in plan.railNetwork.junctions){
                    var node=plan.railNetwork.nodes.Single(n=>n.id==junction.nodeId);
                    var edge=plan.railNetwork.edges.First(e=>e.fromNodeId==node.id||e.toNodeId==node.id);
                    var line=edge.points;var outward=edge.fromNodeId==node.id?line[1]-line[0]:line[line.Length-2]-line.Last();
                    yield return new Seed{id="network-switch-"+node.id,nodeId=node.id,legIndex=-1,split=node.position,incoming=-outward};
                }
                yield break;
            }
            foreach(var leg in plan.legs){
                var considered=new List<Vector3>();
                for(int i=0;i<3;i++)for(int j=i+1;j<3;j++){
                    if(!Divergence(leg.Branch(i),leg.Branch(j),out float shared,out var split,out var incoming)||considered.Any(v=>Flat(v,split)<4))continue;
                    considered.Add(split);
                    if(shared<.5f)incoming=(leg.approach.Last()-leg.approach[leg.approach.Length-2]).normalized;
                    yield return new Seed{id=leg.id+"-switch-"+i+j,legIndex=leg.order,split=split,incoming=incoming,shared=shared};
                }
            }
        }
        static bool Obscured(RegionAtlasPlan plan,RegionAtlasField field,Vector3 p,float bankRise){
            for(int k=0;k<6;k++){float a=k*Mathf.PI/3;var q=p+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*plan.hexRadius*Mathf.Sqrt(3);
                if(plan.Coordinates(q,out int ri,out int c,out int r)){
                    var cell=field.Sample(ri,c,r);if(cell.tree||cell.height>p.y+bankRise)return true;
                }}
            return false;
        }
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
        static float Distance(Vector3 p,Vector3 a,Vector3 b){p.y=a.y=b.y=0;var ab=b-a;
            return Vector3.Distance(p,a+ab*Mathf.Clamp01(Vector3.Dot(p-a,ab)/Mathf.Max(.000001f,ab.sqrMagnitude)));}
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform parent){
            if(!profile.turnouts.enabledLayer)return;
            foreach(var t in plan.turnouts??Array.Empty<AtlasTurnout>())if(t.regionIndex==region){
                var obj=UnityEngine.Object.Instantiate(profile.turnouts.stand,t.position,Quaternion.Euler(0,t.yaw,0),parent);obj.name="旧扳道器 ["+t.id+"]";
            }
            AtlasRouteWayfinding.Build(plan,profile,region,parent);
        }
    }
}
