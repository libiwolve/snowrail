using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasTerminusView
    {
        public static string StationName(string siteId)=>"普通站尽头车挡 ["+siteId+"]";
        public static void BuildNetworkStations(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform parent)
        {
            if(!plan.UsesRailNetwork||!profile.showNetworkStationBuffers)return;
            var net=plan.railNetwork;
            foreach(var node in net.nodes){
                if(string.IsNullOrEmpty(node.siteId)||node.siteId==net.startSiteId||node.siteId==net.endSiteId
                    ||!string.IsNullOrEmpty(node.placeId)||!plan.Coordinates(node.position,out int owner,out _,out _)||owner!=region)continue;
                var links=net.edges.Where(e=>e.fromNodeId==node.id||e.toNodeId==node.id).Take(2).ToArray();
                if(links.Length!=1||net.hazards.Any(h=>h.edgeId==links[0].id))continue;
                var line=AtlasNetworkNavigation.Orient(links[0],node.id);
                var basePoint=AtlasRailGeometry.At(line,profile.networkBufferInset);
                var tangent=line[0]-AtlasRailGeometry.At(line,.4f);tangent.y=0;
                var stop=Object.Instantiate(profile.terminusStop,parent);
                stop.name=StationName(node.siteId);
                stop.transform.SetPositionAndRotation(basePoint,Quaternion.LookRotation(tangent));
            }
        }
        public static string ObjectName(AtlasLeg leg)=>"旧货场车挡 ["+leg.id+"]";
        public static GameObject Build(AtlasLeg leg,RegionAtlasProfile profile,Transform parent)
        {
            if(leg.End(2)!=AtlasRouteEnd.Terminus)return null;
            var end=leg.spur[leg.spur.Length-1];
            var tangent=end-leg.spur[leg.spur.Length-2];tangent.y=0;
            var stop=Object.Instantiate(profile.terminusStop,parent);
            stop.name=ObjectName(leg);stop.transform.SetPositionAndRotation(end,Quaternion.LookRotation(tangent));
            return stop;
        }
    }
}
