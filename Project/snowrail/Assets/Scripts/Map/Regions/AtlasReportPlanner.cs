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
            var field=new RegionAtlasField(plan,profile);var result=new List<AtlasReport>();
            for(int li=0;li<plan.legs.Length;li++){
                var leg=plan.legs[li];int branch=2;
                if(cfg.preferBlockedRoute)for(int c=0;c<3;c++)if(leg.End(c)==AtlasRouteEnd.BrokenTrack){branch=c;break;}
                AtlasReport found=null;
                // Search the approach before the fork, beyond the departure settlement's footprint.
                float length=RegionAtlasPlan.Length(leg.approach);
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
                if(found!=null)result.Add(found);
            }
            return result.ToArray();
        }
    }
}
