using System.Collections.Generic;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.PCG
{
    // Event region only. Clip each verified platform's track span against the same odd-r
    // hexes as PcgMapSystem; never write occupation, administrative levels or base terrain.
    internal static class PcgStationRegionCells
    {
        public static HashSet<int> Build(MapData map,RailCurveSource rail,PcgStationTable table)
        {
            var ids=new HashSet<int>();
            foreach(var station in table.Stations){
                var curve=rail.Find(station.PathId);float s=0;
                Vector3 Point(int i)=>new Vector3(curve.p[i],curve.p[i+1]+rail.RailTopOffset,curve.p[i+2]);
                var prev=Point(0);
                for(int i=3;i<curve.p.Length&&s<station.PlatformEndS;i+=3){
                    var next=Point(i);float len=Vector3.Distance(prev,next),end=s+len;
                    if(len>=.001f&&end>=station.PlatformStartS){
                        var a=Vector3.Lerp(prev,next,(station.PlatformStartS-s)/len)-rail.RootOffset;
                        var b=Vector3.Lerp(prev,next,(station.PlatformEndS-s)/len)-rail.RootOffset;
                        AddSegment(map,a,b,ids);
                    }
                    prev=next;s=end;
                }
            }
            return ids;
        }
        internal static void AddSegment(MapData map,Vector3 a,Vector3 b,HashSet<int> ids)
        {
            var first=map.Cells[0];float w=map.CellW,rowPitch=w*.8660254f;
            int row0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.z,b.z)-first.Z)/rowPitch)-1);
            int row1=Mathf.Min(map.Rows-1,Mathf.CeilToInt((Mathf.Max(a.z,b.z)-first.Z)/rowPitch)+1);
            for(int row=row0;row<=row1;row++){
                float x0=first.X+(row&1)*w*.5f;
                int col0=Mathf.Max(0,Mathf.FloorToInt((Mathf.Min(a.x,b.x)-x0)/w)-1);
                int col1=Mathf.Min(map.Cols-1,Mathf.CeilToInt((Mathf.Max(a.x,b.x)-x0)/w)+1);
                for(int col=col0;col<=col1;col++){
                    var c=map.Cells[row*map.Cols+col];
                    if(!c.HasWater&&!c.IsLake&&Intersects(a,b,c.X,c.Z,w*.5f))ids.Add(c.Index);
                }
            }
        }
        static bool Intersects(Vector3 a,Vector3 b,float x,float z,float halfWidth){
            float lo=0,hi=1;float ax=a.x-x,az=a.z-z,dx=b.x-a.x,dz=b.z-a.z;
            // The three pairs of parallel sides are perpendicular to the neighbour vectors.
            bool Clip(float start,float delta){
                if(delta==0)return Mathf.Abs(start)<=halfWidth;
                float t0=(-halfWidth-start)/delta,t1=(halfWidth-start)/delta;
                lo=Mathf.Max(lo,Mathf.Min(t0,t1));hi=Mathf.Min(hi,Mathf.Max(t0,t1));return lo<=hi;
            }
            return Clip(ax,dx)&&Clip(ax*.5f+az*.8660254f,dx*.5f+dz*.8660254f)&&Clip(ax*.5f-az*.8660254f,dx*.5f-dz*.8660254f);
        }
    }
}
