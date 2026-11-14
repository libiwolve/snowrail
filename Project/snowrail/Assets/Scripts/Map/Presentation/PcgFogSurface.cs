using System;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    // Where an overview has no depth (sky/streaming gaps), intersect the camera ray with
    // a height field sampled from the same prepared surface instead of a flat train-height plane.
    internal static class PcgFogSurface
    {
        public static Texture2D Build(PcgMapSystem map, Material material)
        {
            const int stride=2;
            int w=(map.Cols+stride-1)/stride,h=(map.Rows+stride-1)/stride;
            float[] values=new float[w*h];float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            var prepared=map.Surface as MapProtectedSurface;
            for(int row=0;row<h;row++)for(int col=0;col<w;col++)
            {
                int id=row*stride*map.Cols+col*stride;
                var c=map.Data.Cells[id];float y;
                if(prepared!=null)y=prepared.Centre(id).y;
                else if(!map.TryGetLocalSurfaceHeight(c.X,c.Z,out y))throw new InvalidOperationException("探索视图无法采样共同地表："+id);
                values[row*w+col]=y;lo=Mathf.Min(lo,y);hi=Mathf.Max(hi,y);
            }
            var t=new Texture2D(w,h,TextureFormat.RFloat,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            t.SetPixelData(values,0);t.Apply(false,true);
            material.SetTexture("_Elevation",t);
            material.SetVector("_ElevGrid",new Vector4(w,h,lo-2,hi+2));
            return t;
        }
    }
}
