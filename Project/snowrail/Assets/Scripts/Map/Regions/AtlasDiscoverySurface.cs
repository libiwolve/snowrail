using UnityEngine;
namespace Snowrail.Map.Regions
{
    internal static class AtlasDiscoverySurface
    {
        // Only for background pixels where no rendered surface supplies depth.
        // Sample the saved natural framework without loading or discovering regions.
        internal static Texture2D Build(RegionAtlasPlan plan,Material material){
            int width=(plan.regionColumns*plan.cellColumns+1)/2,height=(plan.regionRows*plan.cellRows+1)/2;
            var values=new float[width*height];float low=float.PositiveInfinity,high=float.NegativeInfinity;
            for(int row=0;row<height;row++)for(int col=0;col<width;col++){
                var point=new Vector3(col*2*Mathf.Sqrt(3)*plan.hexRadius,0,row*3*plan.hexRadius);
                var cell=plan.nature.At(point);float y=cell.lake?cell.lakeSurface:plan.nature.Height(point);
                values[row*width+col]=y;low=Mathf.Min(low,y);high=Mathf.Max(high,y);
            }
            var texture=new Texture2D(width,height,TextureFormat.RFloat,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixelData(values,0);texture.Apply(false,true);
            material.SetTexture("_Elevation",texture);material.SetVector("_ElevGrid",new Vector4(width,height,low-2,high+2));return texture;
        }
    }
}
