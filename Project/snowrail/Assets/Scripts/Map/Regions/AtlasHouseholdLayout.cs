using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    public static class AtlasHouseholdLayout
    {
        public static Vector3 Anchor(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasSite site){
            var obstacles=profile.Modules(site).Select(AtlasSettlementEdges.ModuleBounds).ToList();
            foreach(var edge in plan.settlementEdges.Where(e=>e.siteId==site.id))
                obstacles.Add(new Bounds(edge.position-site.position,Vector3.one*profile.settlementEdges.footprintRadius*2));
            Vector3 anchor=Vector3.zero;float clearance=-1;
            for(int i=0;i<12;i++){
                float angle=i*Mathf.PI/6;
                var point=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*(site.radius-1.25f);
                float distance=obstacles.Min(b=>{var probe=point;probe.y=b.center.y;return Vector3.Distance(b.ClosestPoint(probe),probe);});
                if(distance<=clearance)continue;clearance=distance;anchor=point;
            }
            if(clearance<1)throw new InvalidOperationException("住户院内没有可放晾架的空地："+site.id);
            return anchor;
        }
    }
}
