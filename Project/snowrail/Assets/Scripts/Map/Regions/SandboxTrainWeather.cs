using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Bounds are measured once in each car's own space. Moving/turning cars and
 // stretching gangways then update their snow masks through their transforms.
 public static class SandboxTrainWeather {
  public static void Bind(Camera camera,Transform[] cars,Transform[] gangways){
   var environment=camera.GetComponent<SandboxWindowEnvironment>();
   var spaces=new List<SandboxSnowSpace>();
   foreach(var car in cars)Add(spaces,car,car.Find("Body")??car);
   if(gangways!=null)foreach(var link in gangways)if(link)Add(spaces,link,link);
   environment.snowSpaces=spaces.ToArray();
  }
  static void Add(List<SandboxSnowSpace> spaces,Transform root,Transform geometry){
   if(!TryMeasure(root,geometry,out var bounds)){Debug.LogWarning("列车避雪范围无法量测："+root.name);return;}
   spaces.Add(new SandboxSnowSpace{root=root,center=bounds.center,halfSize=bounds.extents});
  }
  public static bool TryMeasure(Transform root,Transform geometry,out Bounds bounds){
   bool found=false;bounds=new Bounds();
   foreach(var renderer in geometry.GetComponentsInChildren<MeshRenderer>(true)){
    if(!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
    var local=renderer.localBounds;var matrix=root.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
    for(int i=0;i<8;i++){
     var point=matrix.MultiplyPoint3x4(new Vector3((i&1)==0?local.min.x:local.max.x,(i&2)==0?local.min.y:local.max.y,(i&4)==0?local.min.z:local.max.z));
     if(!found){bounds=new Bounds(point,Vector3.zero);found=true;}else bounds.Encapsulate(point);
    }
   }
   return found&&bounds.size.x>0&&bounds.size.y>0&&bounds.size.z>0;
  }
 }
}
