using System;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools {
 public static class PcgHighlandField {
  // The serialized result is an ordinary independently replaceable material texture.
  // Bake from the current prepared surface, never from a second elevation/noise map.
  public static Texture2D Bake(PcgWorldPresentation p,string folder,out Vector4 rect,out int coverage) {
   var m=p.world.LoadMapData();p.world.LoadFinalRail(m);var s=new MapProtectedSurface(m,p.sharedSurface);
   const float step=2;int w=Mathf.CeilToInt(m.Cols*m.CellW/step),h=Mathf.CeilToInt((m.Cells[(m.Rows-1)*m.Cols].Z-m.Cells[0].Z+1.5f)/step);
   var root=p.world.mapSource.RootOffset;float x0=m.Cells[0].X-step*.5f,z0=m.Cells[0].Z-step*.5f;
   rect=new Vector4(root.x+x0,root.z+z0,w*step,h*step);
   var heights=new float[w*h];var dry=new bool[w*h];
   for(int j=0;j<h;j++)for(int i=0;i<w;i++){
    int k=j*w+i;float x=x0+(i+.5f)*step,z=z0+(j+.5f)*step;var c=PcgWorldTerrainGeometry.SampleCell(m,x,z);
    if(!s.TrySample(x,z,out heights[k])){heights[k]=s.Centre(c.Index).y;continue;}
    dry[k]=!s.IsProtected(c.Index)&&!c.HasWater&&!c.IsLake&&!m.Layout.IsSettlementCell(c.Index);
   }
   int Key(int x,int z)=>Mathf.Clamp(z,0,h-1)*w+Mathf.Clamp(x,0,w-1);
   // Published heights can have bench-like steps. Take derivatives of the broad landform,
   // not of each step edge; this scale is visual only and is never used for grounding.
   var temp=new float[w*h];var kernel=new[]{1,4,6,4,1};
   foreach(int stride in new[]{1,2,3}){
    for(int j=0;j<h;j++)for(int i=0;i<w;i++){float sum=0;for(int k=-2;k<=2;k++)sum+=heights[Key(i+k*stride,j)]*kernel[k+2];temp[j*w+i]=sum/16;}
    for(int j=0;j<h;j++)for(int i=0;i<w;i++){float sum=0;for(int k=-2;k<=2;k++)sum+=temp[Key(i,j+k*stride)]*kernel[k+2];heights[j*w+i]=sum/16;}
   }
   float H(int x,int z)=>heights[Key(x,z)];var rgba=new Color32[w*h];coverage=0;
   for(int j=0;j<h;j++)for(int i=0;i<w;i++){
    float y=H(i,j);
    float Deriv(int u,int v)=>.66f*(H(i+2*u,j+2*v)-H(i-2*u,j-2*v))/(4*step)+.34f*(H(i+5*u,j+5*v)-H(i-5*u,j-5*v))/(10*step);
    float dx=Deriv(1,0),dz=Deriv(0,1);float shoulder=(y-.25f*(H(i-5,j)+H(i+5,j)+H(i,j-5)+H(i,j+5)))/1.8f;
    float relief=y-Mathf.Min(Mathf.Min(H(i-9,j),H(i+9,j)),Mathf.Min(H(i,j-9),H(i,j+9)));
    float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,15,y))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,3.7f,relief));
    for(int u=-1;u<=1;u++)for(int v=-1;v<=1;v++)if(!dry[Key(i+u,j+v)])weight=0;
    var c=(Color32)new Color(Mathf.Clamp01(.5f+dx/3.2f),Mathf.Clamp01(.5f+dz/3.2f),Mathf.Clamp01(.5f+.5f*shoulder),weight);
    rgba[j*w+i]=c;if(c.a>0)coverage++;
   }
   if(coverage==0||coverage==rgba.Length)throw new InvalidOperationException("山体地表遮罩无有效局部范围");
   var t=new Texture2D(w,h,TextureFormat.RGBA32,true,true){name="Published highland forms",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
   t.SetPixels32(rgba);t.Apply(true,true);AssetDatabase.CreateAsset(t,folder+"/Landform.asset");return t;
  }
 }
}
