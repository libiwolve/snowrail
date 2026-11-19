using System;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace Snowrail.Map.Regions {
 // A small elevation panorama, sampled exclusively from the shared coarse natural field.
 // The horizon contains no buildings, sites, rail damage, route records or forest meshes.
 internal sealed class SandboxWindowHorizon:IDisposable {
  const int Bearings=96;
  readonly RegionAtlasPlan plan;
  readonly Color32[] profile=new Color32[Bearings];readonly Vector3[] directions=new Vector3[Bearings];
  Vector3 lastEye;float lastFar=-1;
  const int Rings=20;
  readonly Mesh[] relief=new Mesh[Rings];
  readonly Vector3[,] samples=new Vector3[Rings+1,Bearings];
  readonly Vector3[,] normals=new Vector3[Rings+1,Bearings];
  readonly bool[,] valid=new bool[Rings+1,Bearings];
  public Texture2D Texture{get;}
  public SandboxWindowHorizon(RegionAtlasPlan plan){
   this.plan=plan;Texture=new Texture2D(Bearings,1,TextureFormat.RGBA32,false,true){name="车窗自然山脊轮廓",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
   for(int i=0;i<Bearings;i++){float a=2*Mathf.PI*i/Bearings;directions[i]=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));}
   for(int i=0;i<Rings;i++)relief[i]=new Mesh{name="自然远景坡面 "+i};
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
   BuildRelief(eye,far);
  }
  void BuildRelief(Vector3 eye,float far){
   float start=Mathf.Max(8,far*.76f);
   for(int ring=0;ring<=Rings;ring++){
    float range=start*Mathf.Pow(320/start,(float)ring/Rings);
    for(int bearing=0;bearing<Bearings;bearing++){
     var p=eye+directions[bearing]*range;valid[ring,bearing]=plan.Coordinates(p,out _,out _,out _);
     if(valid[ring,bearing])p.y=plan.nature.Height(p);samples[ring,bearing]=p;normals[ring,bearing]=Vector3.zero;
    }
   }
   // Adjacent radial strips must share surface normals. RecalculateNormals on each
   // unshared triangle turns the sampling rings into visible lighting bands.
   for(int ring=0;ring<Rings;ring++)for(int bearing=0;bearing<Bearings;bearing++){
    int next=(bearing+1)%Bearings;if(!QuadValid(ring,bearing,next))continue;
    var a=samples[ring,bearing];var b=samples[ring,next];var c=samples[ring+1,next];var d=samples[ring+1,bearing];
    var first=Vector3.Cross(b-a,c-a);var second=Vector3.Cross(c-a,d-a);
    if(first.y<0)first=-first;if(second.y<0)second=-second;
    normals[ring,bearing]+=first+second;normals[ring,next]+=first;
    normals[ring+1,next]+=first+second;normals[ring+1,bearing]+=second;
   }
   for(int ring=0;ring<=Rings;ring++)for(int bearing=0;bearing<Bearings;bearing++)
    normals[ring,bearing]=normals[ring,bearing].sqrMagnitude>.000001f?normals[ring,bearing].normalized:Vector3.up;
   var vertices=new List<Vector3>(Bearings*6);var vertexNormals=new List<Vector3>(Bearings*6);var triangles=new List<int>(Bearings*6);
   for(int ring=0;ring<Rings;ring++){
    vertices.Clear();vertexNormals.Clear();triangles.Clear();
    for(int bearing=0;bearing<Bearings;bearing++){
     int next=(bearing+1)%Bearings;
     if(!QuadValid(ring,bearing,next))continue;
     var a=samples[ring,bearing];var b=samples[ring,next];var c=samples[ring+1,next];var d=samples[ring+1,bearing];
     int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(a);vertices.Add(c);vertices.Add(d);
     vertexNormals.Add(normals[ring,bearing]);vertexNormals.Add(normals[ring,next]);vertexNormals.Add(normals[ring+1,next]);
     vertexNormals.Add(normals[ring,bearing]);vertexNormals.Add(normals[ring+1,next]);vertexNormals.Add(normals[ring+1,bearing]);
     for(int i=0;i<6;i++)triangles.Add(n+i);
    }
    relief[ring].Clear();relief[ring].SetVertices(vertices);relief[ring].SetTriangles(triangles,0);relief[ring].SetNormals(vertexNormals);relief[ring].RecalculateBounds();
   }
  }
  bool QuadValid(int ring,int bearing,int next)=>valid[ring,bearing]&&valid[ring,next]&&valid[ring+1,bearing]&&valid[ring+1,next];
  public void DrawRelief(CommandBuffer command,Material material,string passName="TerrainRelief"){
   // Back to front radial strips share the actual natural heights, not invented scenery.
   int pass=material.FindPass(passName);
   for(int ring=Rings-1;ring>=0;ring--)if(relief[ring].vertexCount>0)command.DrawMesh(relief[ring],Matrix4x4.identity,material,0,pass);
  }
  static byte Encode(float slope)=>(byte)Mathf.RoundToInt(Mathf.InverseLerp(-.3f,1,slope)*255);
  public void Dispose(){Release(Texture);foreach(var mesh in relief)Release(mesh);}
  static void Release(UnityEngine.Object o){if(Application.isPlaying)UnityEngine.Object.Destroy(o);else UnityEngine.Object.DestroyImmediate(o);}
 }
}
