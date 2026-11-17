using System.Collections.Generic;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    // A sloping track needs clearance over the whole supporting hex, not just at its centre.
    internal sealed class AtlasRailEarthworks
    {
        readonly Dictionary<int,float> ceilings=new Dictionary<int,float>();
        public AtlasRailEarthworks(RegionAtlasPlan plan){
            float radius=plan.hexRadius+plan.railBedHalfWidth;
            float rowStep=1.5f*plan.hexRadius,colStep=Mathf.Sqrt(3)*plan.hexRadius;
            int width=plan.cellColumns*plan.regionColumns,rows=plan.cellRows*plan.regionRows;
            foreach(var line in plan.RailLines())for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];var v=new Vector2(b.x-a.x,b.z-a.z);
                float length=v.sqrMagnitude;if(length<.000001f)continue;
                int r0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.z,b.z)-radius)/rowStep));
                int r1=Mathf.Min(rows-1,Mathf.CeilToInt((Mathf.Max(a.z,b.z)+radius)/rowStep));
                for(int r=r0;r<=r1;r++){
                    float shift=.5f*(r&1);
                    int c0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.x,b.x)-radius)/colStep-shift));
                    int c1=Mathf.Min(width-1,Mathf.CeilToInt((Mathf.Max(a.x,b.x)+radius)/colStep-shift));
                    for(int c=c0;c<=c1;c++){
                        var offset=new Vector2((c+shift)*colStep-a.x,r*rowStep-a.z);
                        float t=Vector2.Dot(offset,v)/length;
                        float perpendicular=Mathf.Max(0,offset.sqrMagnitude-t*t*length);
                        if(perpendicular>radius*radius)continue;
                        float reach=Mathf.Sqrt((radius*radius-perpendicular)/length);
                        float lo=Mathf.Max(0,t-reach),hi=Mathf.Min(1,t+reach);
                        if(lo>hi)continue;
                        float bottom=Mathf.Min(Mathf.Lerp(a.y,b.y,lo),Mathf.Lerp(a.y,b.y,hi))-plan.railCutClearance;
                        int id=r*width+c;
                        if(!ceilings.TryGetValue(id,out float before)||bottom<before)ceilings[id]=bottom;
                    }
                }
            }
        }
        public float Lower(int cellId,float height)=>ceilings.TryGetValue(cellId,out float ceiling)?Mathf.Min(height,ceiling):height;
    }
}
