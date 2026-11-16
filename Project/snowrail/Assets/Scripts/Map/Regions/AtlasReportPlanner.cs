using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasReportPlanner
    {
        public static AtlasReport[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var cfg=profile.reports;if(!cfg.enabledLayer)return Array.Empty<AtlasReport>();
            if(plan.UsesRailNetwork)return AtlasNetworkReports.Select(plan,profile);
            var field=new RegionAtlasField(plan,profile);var result=new List<AtlasReport>();
            for(int li=0;li<plan.legs.Length;li++){
                var leg=plan.legs[li];int branch=2;
                if(cfg.preferBlockedRoute)for(int c=0;c<3;c++)if(leg.End(c)==AtlasRouteEnd.BrokenTrack){branch=c;break;}
                AtlasReport found=null;
                // Search the approach before the fork, beyond the departure settlement's footprint.
                float length=RegionAtlasPlan.Length(leg.approach);
                var blast=cfg.militaryDispatchEnabled?plan.routeDamage.FirstOrDefault(d=>d.legIndex==li&&d.kind==AtlasRouteDamageKind.MilitaryBlast):null;
                if(blast!=null&&leg.End(blast.choice)==AtlasRouteEnd.BrokenTrack){
                    foreach(float t in new[]{.25f,.1f,.4f}){
                        if(length*(1-t)<=8)continue; // Must still allow the approaching player to change route.
                        found=SmallRecord(plan,field,cfg,leg,li,blast.choice,length*t,true);
                        if(found!=null)break;
                    }
                    if(found!=null){result.Add(found);continue;}
                }
                if(li==0&&cfg.departureBoardEnabled&&leg.End(branch)==AtlasRouteEnd.BrokenTrack){
                    var board=SmallRecord(plan,field,cfg,leg,li,branch,length*.25f,false);
                    if(board!=null){result.Add(board);continue;}
                }
                foreach(float beforeFork in new[]{9f,12f,6f,15f,18f,21f}){
                    float arc=Mathf.Max(0,length-beforeFork);
                    var at=AtlasRailGeometry.At(leg.approach,arc);var direction=(AtlasRailGeometry.At(leg.approach,arc+1)-at).normalized;
                    var right=Vector3.Cross(Vector3.up,direction).normalized;
                    foreach(float side in new[]{1f,-1f}){foreach(float offset in new[]{5f,7f,9f}){
                        var p=at+right*side*offset;if(!plan.Coordinates(p,out int ri,out int col,out int row))continue;
                        var points=new List<int>();float low=float.MaxValue,high=float.MinValue;bool valid=true;int span=Mathf.CeilToInt(cfg.footprintRadius)+2;
                        for(int dr=-span;dr<=span&&valid;dr++)for(int dc=-span;dc<=span;dc++){
                            var q=plan.CellPosition(ri,col+dc,row+dr,0);if(AtlasTracePlanner.Horizontal(q,p)>cfg.footprintRadius+plan.hexRadius)continue;
                            if(!plan.Coordinates(q,out int region,out int c,out int r)||region!=ri){valid=false;break;}
                            var cell=field.Sample(ri,c,r);
                            if(cell.water||!string.IsNullOrEmpty(cell.siteId)||!string.IsNullOrEmpty(cell.traceId)||!string.IsNullOrEmpty(cell.sanctuaryId)||!string.IsNullOrEmpty(cell.impactId)||plan.InRailGap(q)||field.RailDistance(q)<2.8f){valid=false;break;}
                            low=Mathf.Min(low,cell.height);high=Mathf.Max(high,cell.height);
                            points.Add((plan.regions[ri].z*plan.cellRows+r)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+c);
                        }
                        if(!valid||points.Count==0||high-low>1.1f)continue;
                        p.y=(low+high)*.5f;int center=(plan.regions[ri].z*plan.cellRows+row)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+col;
                        found=new AtlasReport{id="route-report-"+leg.id,siteId=leg.startSiteId,legIndex=li,choice=branch,regionIndex=ri,centerCell=center,
                            position=p,railPosition=at,yaw=Quaternion.LookRotation(-right*side).eulerAngles.y,footprint=points.Distinct().OrderBy(i=>i).ToArray()};break;
                    }if(found!=null)break;}
                    if(found!=null)break;
                }
                // If the normal lateral offsets are taken by the line or station, search real dry hexes
                // within reading distance, first on the approach and then on its incoming connector.
                if(found==null){
                    foreach(float before in new[]{12f,18f,24f}){
                        found=FindOnBank(plan,field,cfg,leg,li,branch,AtlasRailGeometry.At(leg.approach,Mathf.Max(0,length-before)),false,true);
                        if(found!=null)break;
                    }
                    if(found==null&&li>0){
                        var line=plan.legs[li-1].connector;float total=RegionAtlasPlan.Length(line);
                        for(float back=cfg.readDistance*.5f;back<=Mathf.Min(total,4*cfg.readDistance);back+=cfg.readDistance*.5f){
                            found=FindOnBank(plan,field,cfg,leg,li,branch,AtlasRailGeometry.At(line,total-back),false,true);
                            if(found!=null)break;
                        }
                    }
                }
                if(found!=null)result.Add(found);
            }
            return result.ToArray();
        }
        // Search original hexes alongside the departure track, without claiming the city's footprint.
        static AtlasReport SmallRecord(RegionAtlasPlan plan,RegionAtlasField field,AtlasReportProfile cfg,AtlasLeg leg,int legIndex,int branch,float arc,bool military){
            return FindOnBank(plan,field,cfg,leg,legIndex,branch,AtlasRailGeometry.At(leg.approach,arc),military,false);
        }
        internal static AtlasReport FindOnBank(RegionAtlasPlan plan,RegionAtlasField field,AtlasReportProfile cfg,AtlasLeg leg,int legIndex,int branch,Vector3 at,bool military,bool shelter){
            float radius=shelter?cfg.footprintRadius:cfg.boardRadius;
            if(!plan.Coordinates(at,out int ri,out int cc,out int rr))return null;
            var candidates=new List<(AtlasReport report,float score)>();
            int span=Mathf.CeilToInt(cfg.readDistance/plan.hexRadius)+1;
            for(int z=-span;z<=span;z++)for(int x=-span;x<=span;x++){
                var p=plan.CellPosition(ri,cc+x,rr+z,0);
                if(!plan.Coordinates(p,out int owner,out int col,out int row)||owner!=ri)continue;
                float dist=AtlasTracePlanner.Horizontal(at,p);if(dist>cfg.readDistance||dist<3)continue;
                var ids=new List<int>();float lo=float.PositiveInfinity,hi=float.NegativeInfinity;bool ok=true;
                int reach=Mathf.CeilToInt(radius/plan.hexRadius)+2;
                for(int dz=-reach;dz<=reach&&ok;dz++)for(int dx=-reach;dx<=reach;dx++){
                    var q=plan.CellPosition(ri,col+dx,row+dz,0);if(AtlasTracePlanner.Horizontal(p,q)>radius+plan.hexRadius)continue;
                    if(!plan.Coordinates(q,out int qi,out int qc,out int qr)||qi!=ri||field.RailDistance(q)<2.8f||plan.InRailGap(q)){ok=false;break;}
                    var c=field.Sample(qi,qc,qr);
                    if(c.water||c.sanctuaryRoad||c.sanctuaryRidge||!string.IsNullOrEmpty(c.reportId)||!string.IsNullOrEmpty(c.siteId)||!string.IsNullOrEmpty(c.traceId)||!string.IsNullOrEmpty(c.impactId)||!string.IsNullOrEmpty(c.sanctuaryId)){ok=false;break;}
                    lo=Mathf.Min(lo,c.height);hi=Mathf.Max(hi,c.height);
                    ids.Add(CellId(qc,qr));
                }
                if(!ok||ids.Count==0||hi-lo>1.1f)continue;
                p.y=(lo+hi)*.5f;if(Vector3.Distance(at,p)>cfg.readDistance)continue;
                var look=at-p;look.y=0;
                candidates.Add((new AtlasReport{id=(shelter?"route-report-":military?"dispatch-copy-":"departure-board-")+leg?.id,siteId=leg?.startSiteId,source=shelter?"旧养路班记录":military?"旧铁路电话箱 · 末班车退行抄件":"出发站 · 巡道班交接簿",
                    departureBoard=!military&&!shelter,dispatchCabinet=military,legIndex=legIndex,choice=branch,regionIndex=ri,centerCell=CellId(col,row),position=p,railPosition=at,
                    yaw=Quaternion.LookRotation(look).eulerAngles.y,footprint=ids.OrderBy(i=>i).ToArray()},dist+2*(hi-lo)));
            }
            return candidates.OrderBy(c=>c.score).ThenBy(c=>c.report.centerCell).Select(c=>c.report).FirstOrDefault();
            int CellId(int col,int row)=>(plan.regions[ri].z*plan.cellRows+row)*plan.regionColumns*plan.cellColumns+plan.regions[ri].x*plan.cellColumns+col;
        }
    }
}
