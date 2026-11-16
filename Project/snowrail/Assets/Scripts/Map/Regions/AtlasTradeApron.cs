using System.Linq;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    internal static class AtlasTradeApron
    {
        internal static CompactSiteModule Find(RegionAtlasPlan plan,RegionAtlasProfile profile,RegionAtlasField field,AtlasSite s,GameObject prefab){
            var module=new CompactSiteModule{prefab=prefab};
            var buildings=profile.Modules(s).Select(AtlasSettlementEdges.ModuleBounds).ToArray();
            var dir=s.railPosition-s.position;dir.y=0;dir.Normalize();
            // Search the apron from its rail-facing side, leaving the central walking strip free.
            for(int step=0;step<18;step++)foreach(int sign in new[]{1,-1}){
                var axis=Quaternion.Euler(0,sign*(38+step*8),0)*dir;
                module.yaw=Mathf.Round(Quaternion.LookRotation(-dir).eulerAngles.y/60)*60;
                var baseBounds=AtlasSettlementEdges.ModuleBounds(new CompactSiteModule{prefab=module.prefab,yaw=module.yaw});
                foreach(float inset in new[]{.2f,1f,1.8f,2.6f}){
                    module.offset=axis*(s.radius-new Vector2(baseBounds.extents.x,baseBounds.extents.z).magnitude-inset);
                    var b=baseBounds;b.center+=module.offset;
                    float dx=Mathf.Abs(b.center.x)+b.extents.x,dz=Mathf.Abs(b.center.z)+b.extents.z;
                    if(dx*dx+dz*dz>s.radius*s.radius||buildings.Any(bb=>Overlaps(b,bb,.22f)))continue;
                    if(plan.settlementEdges.Any(e=>e.siteId==s.id&&Overlaps(b,new Bounds(e.position-s.position,Vector3.one*2*profile.settlementEdges.footprintRadius),.12f)))continue;
                    var center=s.position+b.center;
                    if(!plan.Coordinates(center,out int ri,out _,out _)||ri!=s.regionIndex)continue;
                    bool ok=true;
                    foreach(int x in new[]{-1,0,1})foreach(int z in new[]{-1,0,1}){
                        var pos=center+new Vector3(x*b.extents.x,0,z*b.extents.z);
                        if(!plan.Coordinates(pos,out int r,out int c,out int row)||r!=ri){ok=false;continue;}
                        var cell=field.Sample(r,c,row);
                        if(cell.water||cell.siteId!=s.id||field.RailDistance(pos)<3||!string.IsNullOrEmpty(cell.traceId))ok=false;
                    }
                    if(!ok)continue;
                    return module;
                }
            }
            return null;
        }
        static bool Overlaps(Bounds a,Bounds b,float gap)=>Mathf.Abs(a.center.x-b.center.x)<a.extents.x+b.extents.x+gap&&
            Mathf.Abs(a.center.z-b.center.z)<a.extents.z+b.extents.z+gap;
    }
}
