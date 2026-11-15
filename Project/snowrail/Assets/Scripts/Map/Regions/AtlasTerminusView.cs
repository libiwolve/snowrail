using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasTerminusView
    {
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
