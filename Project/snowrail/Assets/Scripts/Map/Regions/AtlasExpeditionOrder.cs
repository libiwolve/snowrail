using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Order existing transport districts without moving their naturally selected settlements.
    internal static class AtlasExpeditionOrder
    {
        internal static void WestToEast(RegionAtlasPlan plan){
            var sites=plan.sites.ToDictionary(s=>s.id);
            var blocks=plan.legs.Select(leg=>{
                var region=plan.regions[sites[leg.startSiteId].regionIndex];
                return new {leg,x=region.x/2,z=region.z/2};
            }).OrderBy(b=>b.x).ThenBy(b=>b.x%2==0?b.z:-b.z).ToArray();
            Vector3 Center(int i)=>new Vector3((blocks[i].x*2+1)*plan.Width,0,(blocks[i].z*2+1)*plan.Depth);
            var previous=sites[plan.legs[0].startSiteId].position;
            for(int i=0;i<blocks.Length;i++){
                var leg=blocks[i].leg;leg.id="leg-"+i;leg.order=i;
                if(i==0&&blocks.Length>1){previous=sites[leg.endSiteId].position;continue;}
                var options=new[]{leg.startSiteId,leg.endSiteId,leg.northSiteId,leg.southSiteId}
                    .Distinct().Where(id=>id!=leg.spurSiteId).Select(id=>sites[id]).ToArray();
                if(options.Length<3)throw new InvalidOperationException("东西向远征缺少独立的通过聚落。");
                var outgoing=i+1<blocks.Length?Center(i+1):new Vector3(plan.regionColumns*plan.Width,0,Center(i).z);
                var eastern=options.OrderByDescending(s=>s.position.x).ThenBy(s=>s.id,StringComparer.Ordinal).First();
                var pairs=from start in options from end in options
                          where start!=end&&(i!=blocks.Length-1||end==eastern)
                          orderby Horizontal(start.position,previous)+Horizontal(end.position,outgoing),start.id,end.id
                          select new{start,end};
                var pair=pairs.First();
                var middle=options.Where(s=>s!=pair.start&&s!=pair.end).OrderByDescending(s=>plan.nature.cells[s.natureCell].forest).ThenBy(s=>s.id,StringComparer.Ordinal).ToArray();
                leg.startSiteId=pair.start.id;leg.endSiteId=pair.end.id;
                leg.northSiteId=middle[0].id;leg.southSiteId=middle.Length>1?middle[1].id:middle[0].id;
                previous=pair.end.position;
            }
            plan.legs=blocks.Select(b=>b.leg).ToArray();
            float width=plan.regionColumns*plan.Width;
            var first=sites[plan.legs[0].startSiteId];var last=sites[plan.legs.Last().endSiteId];
            if(first.position.x>=width*.5f||last.position.x<=width*.5f)
                throw new InvalidOperationException("自然聚落未能覆盖地图左右两侧，不能生成伪装为横贯远征的路线。");
        }
        static float Horizontal(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Distance(a,b);}
    }
}
