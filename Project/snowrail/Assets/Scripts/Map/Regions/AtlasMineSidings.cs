using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [Serializable] public sealed class AtlasMineSiding{
        public string siteId;public int sourceLine,sourceVertex;
        public Vector3[] points;public Vector3 switchStand;public float standYaw;
    }
    public static class AtlasMineSidings
    {
        public static void Populate(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var cfg=profile.mineSiding;
            var mine=plan.sites.FirstOrDefault(s=>s.majorFuelDepot);
            if(!cfg.enabledLayer||mine==null||AtlasFalloutRules.Closure(plan,mine.id)!=null)return;
            var lines=plan.RailLines().ToArray();int index=mine.supplementalRailLine;
            if(index<0||index>=lines.Length)return;
            var field=new RegionAtlasField(plan,profile);
            var end=mine.position+cfg.loadingEnd;
            var heading=new Vector3(cfg.arrivalHeading.x,0,cfg.arrivalHeading.y).normalized;
            var obstacles=profile.Modules(mine).Select(AtlasSettlementEdges.ModuleBounds).ToArray();
            var chosen=Find(plan,profile,field,lines[index],index,mine.railPosition,end,heading,mine.position,mine.radius,obstacles,mine.id,true,lines[index].Length);
            if(chosen==null)return;
            plan.mineSidings=new[]{chosen};mine.supplementalRailLine=lines.Length;
            mine.railPosition=chosen.points.OrderBy(p=>Mathf.Abs(Flat(p,mine.position)-mine.radius-2)).First();
        }
        internal static AtlasMineSiding Find(RegionAtlasPlan plan,RegionAtlasProfile profile,RegionAtlasField field,Vector3[] main,int index,Vector3 access,
            Vector3 end,Vector3 heading,Vector3 center,float radius,Bounds[] obstacles,string owner,bool withinSite,int limit,string allowedTraceId=null,Action<string> rejected=null){
            var cfg=profile.mineSiding;
            float best=float.PositiveInfinity;AtlasMineSiding chosen=null;
            // Try actual interior vertices, with room for the continuing track on both sides.
            for(int i=1;i<Mathf.Min(limit,main.Length-1);i+=3){
                var start=main[i];
                if(Flat(start,main[0])<6||Flat(start,main.Last())<6||Flat(start,access)>cfg.joinSearchRadius||plan.InRailGap(start))continue;
                var chord=end-start;chord.y=0;float span=chord.magnitude;if(span<20||span>cfg.maxLength)continue;
                var tangent=main[i+1]-main[i-1];tangent.y=0;tangent.Normalize();
                if(Vector3.Dot(tangent,chord)<0)tangent=-tangent;
                var side=Vector3.Cross(Vector3.up,chord.normalized);
                foreach(var bow in cfg.bows)foreach(int sign in new[]{1,-1}){
                    var count=Mathf.CeilToInt((span+bow*2)/.65f);
                    var path=new Vector3[count+1];float cost=0,length=0;bool valid=true;
                    for(int k=0;k<=count;k++){
                        float t=k/(float)count,u=1-t,w=t*t*(3-2*t);
                        // Cubic tangent at both ends; lateral displacement and gradient vanish at the join.
                        var p=start*(1-w)+end*w+span*(t*u*u*tangent-t*t*u*heading)+side*(sign*bow*Mathf.Pow(Mathf.Sin(Mathf.PI*t),2));
                        p.y=Mathf.Lerp(start.y,end.y,w);path[k]=p;
                        if(!plan.Coordinates(p,out int ri,out int c,out int r)||plan.InRailGap(p)){valid=false;break;}
                        var cell=field.Sample(ri,c,r);float cut=cell.height+.18f-p.y;
                        if(cut>cfg.maxCut||-cut>cfg.maxFill||cell.water&&cut>-.22f||
                            (!string.IsNullOrEmpty(cell.siteId)&&(!withinSite||cell.siteId!=owner))||(!string.IsNullOrEmpty(cell.traceId)&&cell.traceId!=allowedTraceId)||
                            !string.IsNullOrEmpty(cell.sanctuaryId)||cell.sanctuaryRidge||cell.sanctuaryRoad||!string.IsNullOrEmpty(cell.routeDamageId)||
                            !string.IsNullOrEmpty(cell.impactId)||!string.IsNullOrEmpty(cell.reportId)){
                            rejected?.Invoke(cut>cfg.maxCut?"cut":-cut>cfg.maxFill?"fill":cell.water&&cut>-.22f?"water":!string.IsNullOrEmpty(cell.siteId)?"site":!string.IsNullOrEmpty(cell.traceId)&&cell.traceId!=allowedTraceId?"trace":"landmark");valid=false;break;}
                        if(Flat(p,center)<radius+2){
                            var local=p-center;
                            if(obstacles.Any(b=>Mathf.Abs(local.x-b.center.x)<b.extents.x+.78f&&Mathf.Abs(local.z-b.center.z)<b.extents.z+.78f)||
                                plan.settlementEdges.Any(e=>e.siteId==owner&&Flat(e.position,p)<profile.settlementEdges.footprintRadius+1)){rejected?.Invoke("building");valid=false;break;}
                        }
                        if(plan.linePoles.Any(v=>Flat(p,v.foot)<1.0f||v.fallen&&SegmentDistance(p,v.foot,v.fallenTip)<.85f)||
                            plan.turnouts.Any(v=>Flat(p,v.position)<1f)){valid=false;break;}
                        if(k==0)continue;
                        float delta=Flat(p,path[k-1]);length+=delta;
                        if(delta<.001f||Mathf.Abs(p.y-path[k-1].y)>delta*cfg.maxGrade||length>cfg.maxLength||
                            (Flat(p,start)>14&&field.RailDistance(p)<1.8f)){rejected?.Invoke(Mathf.Abs(p.y-path[k-1].y)>delta*cfg.maxGrade?"grade":length>cfg.maxLength?"length":"rail");valid=false;break;}
                        cost+=delta*(1+Mathf.Max(0,cut)*.8f+Mathf.Max(0,-cut)*.42f+(cell.water?.8f:0));
                    }
                    if(!valid||cost>=best)continue;
                    // The stand sits on the outside of the split and is not part of the running surface.
                    var lateral=Vector3.Cross(Vector3.up,tangent);
                    var stand=start-lateral*Mathf.Sign(Vector3.Dot(lateral,side)*sign)*2.2f;
                    if(!plan.Coordinates(stand,out int sr,out int sc,out int sz))continue;
                    var f=field.Sample(sr,sc,sz);stand.y=f.height;
                    if(f.water||Mathf.Abs(stand.y-start.y)>1.7f||plan.linePoles.Any(v=>Flat(v.foot,stand)<1.7f))continue;
                    chosen=new AtlasMineSiding{siteId=owner,sourceLine=index,sourceVertex=i,points=path,switchStand=stand,standYaw=Quaternion.LookRotation(tangent).eulerAngles.y};best=cost;
                }
            }
            return chosen;
        }
        static float Flat(Vector3 a,Vector3 b)=>AtlasTracePlanner.Horizontal(a,b);
        static float SegmentDistance(Vector3 p,Vector3 a,Vector3 b){p.y=a.y=b.y=0;var d=b-a;return Vector3.Distance(p,a+d*Mathf.Clamp01(Vector3.Dot(p-a,d)/Mathf.Max(.0001f,d.sqrMagnitude)));}
    }
}
