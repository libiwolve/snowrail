using System;
using UnityEngine;
namespace Snowrail.Map.Regions {
 // Small derived shadow mask, built once per prefab mesh. The actual sky stays 3D.
 internal sealed class SandboxCloudFootprint:IDisposable {
  const int Size=64,Blur=3;
  public readonly Texture2D Texture;public readonly Mesh Quad;
  public SandboxCloudFootprint(Mesh source){
   var bounds=source.bounds;float padding=Mathf.Max(bounds.size.x,bounds.size.z)*.18f;
   float left=bounds.min.x-padding,bottom=bounds.min.z-padding,width=bounds.size.x+padding*2,depth=bounds.size.z+padding*2;
   var mask=new float[Size*Size];var vertices=source.vertices;var indices=source.triangles;
   for(int t=0;t<indices.Length;t+=3){
    Vector3 a=vertices[indices[t]],b=vertices[indices[t+1]],c=vertices[indices[t+2]];
    if(Vector3.Cross(b-a,c-a).y<=.0001f)continue;
    Vector2 p=Pixel(a),q=Pixel(b),r=Pixel(c);float area=Cross(q-p,r-p);if(Mathf.Abs(area)<.001f)continue;
    int minX=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p.x,Mathf.Min(q.x,r.x))),0,Size-1),maxX=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p.x,Mathf.Max(q.x,r.x))),0,Size-1);
    int minY=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p.y,Mathf.Min(q.y,r.y))),0,Size-1),maxY=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p.y,Mathf.Max(q.y,r.y))),0,Size-1);
    for(int y=minY;y<=maxY;y++)for(int x=minX;x<=maxX;x++){
     var v=new Vector2(x+.5f,y+.5f);float u=Cross(q-v,r-v)/area,w=Cross(r-v,p-v)/area;
     if(u>=0&&w>=0&&u+w<=1.00001f)mask[y*Size+x]=1;
    }
   }
   // Two separable triangular blur passes soften only the shadow boundary.
   var temp=new float[mask.Length];
   for(int pass=0;pass<2;pass++)for(int y=0;y<Size;y++)for(int x=0;x<Size;x++){
    float value=0,total=0;for(int offset=-Blur;offset<=Blur;offset++){
     int sx=pass==0?x+offset:x,sy=pass==1?y+offset:y;float weight=Blur+1-Mathf.Abs(offset);total+=weight;
     if(sx>=0&&sx<Size&&sy>=0&&sy<Size)value+=(pass==0?mask:temp)[sy*Size+sx]*weight;
    }
    (pass==0?temp:mask)[y*Size+x]=value/total;
   }
   var pixels=new Color32[mask.Length];for(int i=0;i<pixels.Length;i++){byte alpha=(byte)Mathf.RoundToInt(mask[i]*255);pixels[i]=new Color32(alpha,alpha,alpha,255);}
   Texture=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true){name="云预制体柔影",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};Texture.SetPixels32(pixels);Texture.Apply(false,true);
   Quad=new Mesh{name="纸面云影"};Quad.vertices=new[]{new Vector3(left,0,bottom),new Vector3(left+width,0,bottom),new Vector3(left+width,0,bottom+depth),new Vector3(left,0,bottom+depth)};
   Quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};Quad.triangles=new[]{0,1,2,0,2,3};Quad.RecalculateBounds();
   Vector2 Pixel(Vector3 p)=>new Vector2((p.x-left)/width*Size,(p.z-bottom)/depth*Size);
  }
  static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
  public void Dispose(){Release(Texture);Release(Quad);}
  static void Release(UnityEngine.Object o){if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
 }
}
