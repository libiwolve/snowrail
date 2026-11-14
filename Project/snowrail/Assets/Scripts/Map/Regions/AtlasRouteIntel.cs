using System;
using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasRouteIntel
    {
        public static AtlasReport Nearby(RegionAtlasWorld world,Vector3 observer,bool paused,bool returning){
            if(!paused||returning||!world.profile.reports.enabledLayer)return null;
            return (world.Plan.reports??Array.Empty<AtlasReport>()).Where(r=>Vector3.Distance(observer,r.position)<=world.profile.reports.readDistance)
                .OrderBy(r=>Vector3.Distance(observer,r.position)).FirstOrDefault();
        }
        public static bool Read(RegionAtlasWorld world,string reportId,Vector3 observer,bool paused,bool returning){
            var nearby=Nearby(world,observer,paused,returning);
            if(nearby==null||nearby.id!=reportId)return false;
            world.RecordRouteObservation(nearby.legIndex,nearby.choice);return true;
        }
        public static string Text(RegionAtlasPlan plan,AtlasReport report){
            var leg=plan.legs[report.legIndex];string name=report.choice==0?leg.northLabel:report.choice==1?leg.southLabel:leg.spurLabel;
            var damage=AtlasRouteDamagePlanner.Find(plan,report.legIndex,report.choice);
            string content=leg.End(report.choice)==AtlasRouteEnd.BrokenTrack?"记录注明："+(damage?.Summary??"前方铁轨损毁")+"，不能穿越，驶入后需原路折返。":
                leg.End(report.choice)==AtlasRouteEnd.Terminus?"记录注明：这条线止于旧货场，不能由此进入下一个地区。":"记录注明：这条线可连接下一个地区。";
            return report.source+" · "+name+"\n"+content+"其余方向没有记录。";
        }
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform parent){
            foreach(var report in plan.reports??Array.Empty<AtlasReport>()){
                if(report.regionIndex!=region)continue;var go=UnityEngine.Object.Instantiate(report.departureBoard?profile.reports.departureBoard:profile.reports.shelter,parent);
                go.name=report.ObjectName+" ["+report.id+"]";go.transform.SetPositionAndRotation(report.position,Quaternion.Euler(0,report.yaw,0));
            }
        }
    }
}
