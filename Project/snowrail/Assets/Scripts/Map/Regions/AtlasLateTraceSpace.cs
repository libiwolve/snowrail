using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Late landmarks use only remaining space; existing routes and work sites are authoritative.
    public static class AtlasLateTraceSpace
    {
        // One worksite asks many clearance questions against the same immutable geography.
        // Keep only blockers whose expanded bounds touch its search square; preserve the exact final test.
        public static Func<Vector3,bool> LocalAvailability(RegionAtlasPlan p,Vector3 center,float reach,float radius)
        {
            var blockers=new List<(Vector3 point,float margin)>();
            void Add(Vector3 point,float margin){float extent=reach+radius+margin;
                if(Mathf.Abs(point.x-center.x)<=extent&&Mathf.Abs(point.z-center.z)<=extent)blockers.Add((point,margin));}
            foreach(var pole in p.linePoles){Add(pole.foot,3);if(pole.fallen)Add(pole.fallenTip,3);}
            foreach(var turnout in p.turnouts)Add(turnout.position,5);
            if(p.fallout!=null)foreach(var closure in p.fallout.closures)if(closure.hasMarker)Add(closure.marker,4);
            foreach(var fishing in p.iceFishing){Add(fishing.position,5);Add(fishing.bank,5);}
            return point=>{
                // Outside the captured worksite, use the authoritative full query rather than miss a blocker.
                if(Mathf.Abs(point.x-center.x)>reach||Mathf.Abs(point.z-center.z)>reach)return Available(p,point,radius);
                foreach(var b in blockers)if(AtlasTracePlanner.Horizontal(point,b.point)<radius+b.margin)return false;
                return true;
            };
        }
        public static bool Available(RegionAtlasPlan p,Vector3 point,float radius)
        {
            bool Near(Vector3 v,float margin)=>AtlasTracePlanner.Horizontal(point,v)<radius+margin;
            return !p.linePoles.Any(t=>Near(t.foot,3)||t.fallen&&Near(t.fallenTip,3))&&
                !p.turnouts.Any(t=>Near(t.position,5))&&
                !(p.fallout?.closures.Any(t=>t.hasMarker&&Near(t.marker,4))??false)&&
                !p.iceFishing.Any(t=>Near(t.position,5)||Near(t.bank,5));
        }
        public static float RailDistance(RegionAtlasPlan p,Vector3 point)
        {
            float best=float.PositiveInfinity;var query=new Vector2(point.x,point.z);
            foreach(var line in p.RailLines())for(int i=1;i<line.Length;i++){
                var a=new Vector2(line[i-1].x,line[i-1].z);var b=new Vector2(line[i].x,line[i].z);var d=b-a;
                float t=Mathf.Clamp01(Vector2.Dot(query-a,d)/Mathf.Max(.00001f,d.sqrMagnitude));
                best=Mathf.Min(best,(query-a-t*d).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }
    }
}
