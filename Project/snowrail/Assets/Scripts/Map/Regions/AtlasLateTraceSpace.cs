using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Late landmarks use only remaining space; existing routes and work sites are authoritative.
    public static class AtlasLateTraceSpace
    {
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
