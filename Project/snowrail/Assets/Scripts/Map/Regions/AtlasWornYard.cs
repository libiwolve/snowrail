using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // A swept apron at the cottage and a narrower tread to the washing rack. Clip
    // each strip to real land hexes, so the mark follows the snow terraces.
    public static class AtlasWornYard
    {
        public static string Name(AtlasSite site)=>"屋旁常走的雪院 ["+site.id+"]";
        public static GameObject Build(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,AtlasSite home,Transform root){
            GameObject result=null;var task=BuildIncremental(plan,p,data,home,root,value=>result=value);
            while(task.MoveNext()){}return result;
        }
        public static System.Collections.IEnumerator BuildIncremental(RegionAtlasPlan plan,RegionAtlasProfile p,AtlasRegionData data,AtlasSite home,Transform root,Action<GameObject> completed=null){
            var cfg=p.wildHouseholds;
            if(!home.inhabitedHousehold||!cfg||!cfg.packedYardSnow||data.index!=home.regionIndex){completed?.Invoke(null);yield break;}
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var modules=p.Modules(home);
            var cottage=modules.FirstOrDefault(m=>cfg.hearthOutlets.Any(o=>o.prefab==m.prefab));
            if(cottage==null){completed?.Invoke(null);yield break;}
            Vector2 XZ(Vector3 v)=>new Vector2(v.x,v.z);
            // Both authored occupied cottage facades have their stoop on local -Z.
            // Work in that frame so a rotated module keeps its real front door.
            var bounds=AtlasSettlementEdges.ModuleBounds(new CompactSiteModule{prefab=cottage.prefab,scale=cottage.scale});
            var rotation=Quaternion.Euler(0,cottage.yaw,0);
            Vector2 FromHouse(Vector2 v)=>XZ(cottage.offset+rotation*new Vector3(v.x,0,v.y));
            Vector2 ToHouse(Vector2 v)=>XZ(Quaternion.Inverse(rotation)*(new Vector3(v.x,0,v.y)-cottage.offset));
            var rack=XZ(AtlasHouseholdLayout.Anchor(plan,p,home));var end=rack*.94f;
            var start=FromHouse(new Vector2(bounds.center.x,bounds.min.z-.05f));
            var obstacles=modules.Where(m=>m!=cottage).Select(AtlasSettlementEdges.ModuleBounds).ToList();
            foreach(var remnant in plan.settlementEdges.Where(e=>e.siteId==home.id))obstacles.Add(new Bounds(remnant.position-home.position,Vector3.one*(2*p.settlementEdges.footprintRadius)));
            // Separate prefab-bound reads, route evaluation and final upload, including first use.
            yield return null;timer.Restart();
            float Clearance(Vector2 mark)=>obstacles.Count==0?5:obstacles.Min(b=>Mathf.Sqrt(b.SqrDistance(new Vector3(mark.x,b.center.y,mark.y))));
            var lo=XZ(bounds.min)-Vector2.one*.48f;var hi=XZ(bounds.max)+Vector2.one*.48f;
            var corners=new[]{FromHouse(lo),FromHouse(new Vector2(hi.x,lo.y)),FromHouse(hi),FromHouse(new Vector2(lo.x,hi.y))};
            var route=new List<Vector2>{start};List<Vector2> best=null;float bestCost=float.PositiveInfinity;
            // With a rectangular house, the short walk to any exterior point passes
            // at most two corners. Penalize crowding the actual shed and remnants.
            void Candidate(params Vector2[] via){
                route.Clear();route.Add(start);route.AddRange(via);route.Add(end);float cost=0;
                for(int j=1;j<route.Count;j++){
                    float length=Vector2.Distance(route[j-1],route[j]);if(length<.04f)return;
                    int samples=Mathf.CeilToInt(length/.12f);
                    for(int k=1;k<=samples;k++){var v=Vector2.Lerp(route[j-1],route[j],k/(float)samples);var q=ToHouse(v);
                        if(q.x>bounds.min.x&&q.x<bounds.max.x&&q.y>bounds.min.z&&q.y<bounds.max.z)return;
                        cost+=(1+Mathf.Max(0,.58f-Clearance(v))*8)*length/samples;
                    }
                }
                if(cost<bestCost){bestCost=cost;best=new List<Vector2>(route);}
            }
            Candidate();for(int j=0;j<4;j++){
                Candidate(corners[j]);Candidate(corners[j],corners[(j+1)%4]);Candidate(corners[j],corners[(j+3)%4]);
                if(timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
            }
            if(best==null){completed?.Invoke(null);yield break;}
            var walk=new List<Vector2>{start};for(int j=1;j<best.Count-1;j++){
                walk.Add(Vector2.MoveTowards(best[j],best[j-1],Mathf.Min(.28f,Vector2.Distance(best[j],best[j-1])*.3f)));
                walk.Add(Vector2.MoveTowards(best[j],best[j+1],Mathf.Min(.28f,Vector2.Distance(best[j],best[j+1])*.3f)));
            }walk.Add(end);
            var mesh=new AtlasMesh();var region=data.index;
            if(!plan.Coordinates(home.position,out _,out var col,out var row)){completed?.Invoke(null);yield break;}
            var strips=new List<Vector2[]>();var samplesAlong=new List<Vector2>{start};
            for(int j=1;j<walk.Count;j++){int steps=Mathf.CeilToInt(Vector2.Distance(walk[j-1],walk[j])/.32f);for(int k=1;k<=steps;k++)samplesAlong.Add(Vector2.Lerp(walk[j-1],walk[j],k/(float)steps));}
            Vector2 left=default,right=default;
            for(int i=0;i<samplesAlong.Count;i++){
                var center=samplesAlong[i];float t=i/(samplesAlong.Count-1f);
                var tangent=(samplesAlong[Mathf.Min(i+1,samplesAlong.Count-1)]-samplesAlong[Mathf.Max(0,i-1)]).normalized;var normal=new Vector2(-tangent.y,tangent.x);
                float half=.32f+.32f*Mathf.Exp(-32*t*t)+.27f*Mathf.Exp(-48*(t-.89f)*(t-.89f));
                half=Mathf.Min(half,Mathf.Max(.06f,Clearance(center)-.09f));
                if(i==0||i==samplesAlong.Count-1)half*=.55f;
                float uneven=.045f*Mathf.Sin(1.4f*i+home.natureCell%13);
                var a=center+normal*(half+uneven);var b=center-normal*(half-uneven);
                if(i>0)strips.Add(new[]{left,a,b,right});left=a;right=b;
                if((i&31)==31&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
            }
            // Most path strips are far from any given ground hex. Reject disjoint bounds
            // before allocating clipping polygons; touching bounds still use the exact clipper.
            var stripBounds=new (Vector2 min,Vector2 max)[strips.Count];
            for(int i=0;i<strips.Count;i++){
                var min=strips[i][0];var max=min;
                foreach(var point in strips[i]){min=Vector2.Min(min,point);max=Vector2.Max(max,point);}
                stripBounds[i]=(min,max);
            }
            int reach=Mathf.CeilToInt((home.radius+2)/plan.hexRadius)+1;
            int scanned=0;
            for(int z=Mathf.Max(0,row-reach);z<=Mathf.Min(plan.cellRows-1,row+reach);z++)
            for(int x=Mathf.Max(0,col-reach);x<=Mathf.Min(plan.cellColumns-1,col+reach);x++){
                if((scanned++&31)==0&&timer.Elapsed.TotalMilliseconds>=3){yield return null;timer.Restart();}
                var cell=data.cells[z*plan.cellColumns+x];if(cell.water||cell.impactFloor||cell.sanctuaryRoad)continue;
                var center=plan.CellPosition(region,x,z,cell.groundHeight);var local=XZ(center-home.position);
                if(local.magnitude>home.radius+2*plan.hexRadius)continue;
                var hex=new Vector2[6];for(int j=0;j<6;j++){float a=(30+60*j)*Mathf.Deg2Rad;hex[j]=local+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*plan.hexRadius;}
                var hexMin=hex[0];var hexMax=hex[0];
                foreach(var point in hex){hexMin=Vector2.Min(hexMin,point);hexMax=Vector2.Max(hexMax,point);}
                for(int i=0;i<strips.Count;i++){
                    var box=stripBounds[i];const float margin=.0001f;
                    if(box.min.x>hexMax.x+margin||box.max.x<hexMin.x-margin||box.min.y>hexMax.y+margin||box.max.y<hexMin.y-margin)continue;
                    var cut=new List<Vector2>(strips[i]);
                    for(int j=0;j<6&&cut.Count>0;j++)cut=Clip(cut,hex[j],hex[(j+1)%6]);
                    Vector3 OnSnow(Vector2 pos)=>new Vector3(home.position.x+pos.x,center.y+.014f,home.position.z+pos.y);
                    for(int j=2;j<cut.Count;j++)mesh.Triangle(OnSnow(cut[0]),OnSnow(cut[j-1]),OnSnow(cut[j]));
                }
            }
            yield return null;
            var result=mesh.Build(Name(home),root,cfg.packedYardSnow);completed?.Invoke(result);
        }
        static List<Vector2> Clip(List<Vector2> input,Vector2 a,Vector2 b){
            var output=new List<Vector2>();var last=input[input.Count-1];
            float Cross(Vector2 point)=>(b.x-a.x)*(point.y-a.y)-(b.y-a.y)*(point.x-a.x);
            float dl=Cross(last);
            foreach(var next in input){float dn=Cross(next);
                if((dl>=0)!=(dn>=0))output.Add(Vector2.LerpUnclamped(last,next,dl/(dl-dn)));
                if(dn>=0)output.Add(next);last=next;dl=dn;
            }
            return output;
        }
    }
}
