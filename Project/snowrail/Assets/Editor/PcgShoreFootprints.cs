using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;
namespace Snowrail.ArtTools {
 public static class PcgShoreFootprints {
  // Only two broken tracks of snow impressions. No road, colliders, click target or reservation.
  public static GameObject Build(Transform parent,PcgShoreApproachPlanner.PathData path,MapProtectedSurface surface,PcgThermalShoreProfile shore,string folder){
   var b=new JourneyArtGeometry.Builder();var rng=new System.Random(path.cells[0]);float travel=0,next=.5f;int foot=0;
   var style=shore.approach;
   for(int i=1;i<path.points.Length;i++){var a=path.points[i-1];var d=path.points[i]-a;d.y=0;float len=d.magnitude;var f=d/len;var r=new Vector3(f.z,0,-f.x);
    while(next<travel+len){float t=next-travel;var c=a+f*t+r*((foot%2==0?1:-1)*style.halfWidth*.30f);
     if(rng.NextDouble()>.12){
      float angle=(float)(rng.NextDouble()-.5)*.30f;var along=(f+r*angle).normalized;var across=new Vector3(along.z,0,-along.x);
      Vector3 P(float u,float v,float lift){var p=c+across*u+along*v;if(!surface.TrySample(p.x,p.z,out float h))throw new InvalidOperationException("足迹顶点无地表");p.y=h+lift;return p;}
      float w=Mathf.Min(.095f,style.halfWidth*.22f),l=.17f;
      var centre=P(0,0,.011f);var tint=Color.Lerp(style.compactSnow,style.snowLip,(float)rng.NextDouble()*.34f);
      for(int j=0;j<7;j++){float u=j*2*Mathf.PI/7,v=(j+1)*2*Mathf.PI/7;
       var s=P(Mathf.Cos(u)*w,Mathf.Sin(u)*l,.014f);var e=P(Mathf.Cos(v)*w,Mathf.Sin(v)*l,.014f);
       b.Triangle(centre,e,s,tint);
       if(j<3){var lip=P(Mathf.Cos(u)*w*1.23f,Mathf.Sin(u)*l*1.06f,.022f);b.Triangle(s,e,lip,style.snowLip);}
      }
     }
     foot++;next+=.54f+(float)rng.NextDouble()*.13f;
    }travel+=len;
   }
   var mesh=b.Mesh("DryShoreFootprints");if(mesh.vertexCount==0)throw new InvalidOperationException("步道没有可见足迹");
   AssetDatabase.CreateAsset(mesh,folder+"/Footprints.asset");var go=new GameObject("风雪里的旧脚印");go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=shore.groundMaterial;
   File.WriteAllText(folder+"/approach.json",JsonUtility.ToJson(path,true));return go;
  }
 }
}
