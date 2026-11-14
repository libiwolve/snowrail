using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    public static class AtlasTraceView
    {
        public static void Build(RegionAtlasPlan plan,RegionAtlasProfile profile,int region,Transform parent)
        {
            foreach(var trace in plan.traces){
                if(trace.regionIndex!=region)continue;
                var rule=profile.traces.rules.First(r=>r.id==trace.ruleId);
                var go=Object.Instantiate(rule.variants[trace.variant],parent);
                go.name=trace.name+" ["+trace.id+"]";go.transform.localPosition=trace.position;
                go.transform.localRotation=Quaternion.Euler(0,trace.yaw,0);
            }
        }
    }
}
