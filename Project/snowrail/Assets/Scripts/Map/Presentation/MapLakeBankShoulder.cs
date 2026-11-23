using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    // Only visit a narrow strip of dry land around lake edges. Shared corners,
    // mesh generation and tree grounding all read the same adjusted centres.
    static class MapLakeBankShoulder
    {
        struct Shore {public float distance,low,high;}
        public static Dictionary<int,float> Build(MapData map,bool[] locked,float width,float clearance)
        {
            var shores=new Dictionary<int,Shore>();
            float half=map.CellW*.5f,reach=width+half;
            int extent=Mathf.CeilToInt(reach/(map.CellW*.8f))+1;
            foreach(var lake in map.Cells)
            {
                if(!lake.IsLake)continue;
                bool coast=false;
                foreach(int n in lake.Neighbours)if(!map.Cells[n].HasWater){coast=true;break;}
                if(!coast)continue;
                int row=lake.Index/map.Cols,col=lake.Index%map.Cols;
                for(int r=Mathf.Max(0,row-extent);r<=Mathf.Min(map.Rows-1,row+extent);r++)
                for(int c=Mathf.Max(0,col-extent);c<=Mathf.Min(map.Cols-1,col+extent);c++)
                {
                    int id=r*map.Cols+c;var land=map.Cells[id];
                    if(locked[id]||land.HasWater)continue;
                    float dx=land.X-lake.X,dz=land.Z-lake.Z,d2=dx*dx+dz*dz;
                    if(d2>=reach*reach)continue;
                    if(!shores.TryGetValue(id,out var s))s=new Shore{distance=d2,low=lake.LakeSurface,high=lake.LakeSurface};
                    else{s.distance=Mathf.Min(s.distance,d2);s.low=Mathf.Min(s.low,lake.LakeSurface);s.high=Mathf.Max(s.high,lake.LakeSurface);}
                    shores[id]=s;
                }
            }
            var heights=new Dictionary<int,float>();
            foreach(var pair in shores)
            {
                var s=pair.Value;float original=map.Cells[pair.Key].Height;
                // Keep the existing divide if two nearby waters have different levels.
                if(s.high-s.low>.01f||original<=s.high)continue;
                float t=Mathf.Clamp01((Mathf.Sqrt(s.distance)-half)/width);
                float weight=1-t*t*(3-2*t);
                if(clearance>0)weight*=Guard(pair.Key);
                if(weight>0)heights[pair.Key]=Mathf.Lerp(original,s.high,weight);
            }
            return heights;

            float Guard(int id)
            {
                var point=map.Cells[id];int row=id/map.Cols,col=id%map.Cols;
                float d2=(clearance+half)*(clearance+half);
                int cells=Mathf.CeilToInt((clearance+half)/(map.CellW*.8f))+1;
                for(int r=Mathf.Max(0,row-cells);r<=Mathf.Min(map.Rows-1,row+cells);r++)
                for(int c=Mathf.Max(0,col-cells);c<=Mathf.Min(map.Cols-1,col+cells);c++){
                    int n=r*map.Cols+c;var other=map.Cells[n];
                    if(!locked[n]||other.IsLake)continue;
                    float dx=other.X-point.X,dz=other.Z-point.Z;d2=Mathf.Min(d2,dx*dx+dz*dz);
                }
                float u=Mathf.Clamp01((Mathf.Sqrt(d2)-half)/clearance);
                return u*u*(3-2*u);
            }
        }
    }
}
