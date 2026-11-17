using System;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // A small elevation panorama, sampled exclusively from the shared coarse natural field.
 // The horizon contains no buildings, sites, rail damage, route records or forest meshes.
 internal sealed class SandboxWindowHorizon:IDisposable {
  const int Bearings=96;
  readonly RegionAtlasPlan plan;
  readonly Color32[] profile=new Color32[Bearings];readonly Vector3[] directions=new Vector3[Bearings];
  Vector3 lastEye;float lastFar=-1;
  public Texture2D Texture{get;}
  public SandboxWindowHorizon(RegionAtlasPlan plan){
   this.plan=plan;Texture=new Texture2D(Bearings,1,TextureFormat.RGBA32,false,true){name="车窗自然山脊轮廓",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
   for(int i=0;i<Bearings;i++){float a=2*Mathf.PI*i/Bearings;directions[i]=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));}
  }
  public void Update(Vector3 eye,float far){
   if((eye-lastEye).sqrMagnitude<4&&Mathf.Abs(far-lastFar)<2)return;
   lastEye=eye;lastFar=far;
   for(int i=0;i<Bearings;i++){
    float near=-.3f,distant=-.3f;
    for(float range=Mathf.Max(8,far*.76f);range<=320;range*=1.28f){
     var p=eye+directions[i]*range;
     if(!plan.Coordinates(p,out _,out _,out _))break;
     float slope=(plan.nature.Height(p)-eye.y)/range;
     if(range<80)near=Mathf.Max(near,slope);else distant=Mathf.Max(distant,slope);
    }
    profile[i]=new Color32(Encode(near),Encode(distant),0,255);
   }
   Texture.SetPixels32(profile);Texture.Apply(false);
  }
  static byte Encode(float slope)=>(byte)Mathf.RoundToInt(Mathf.InverseLerp(-.3f,1,slope)*255);
  public void Dispose(){if(Application.isPlaying)UnityEngine.Object.Destroy(Texture);else UnityEngine.Object.DestroyImmediate(Texture);}
 }
}
