using System;
using UnityEngine;

namespace Snowrail.Map.Regions {
 // Validate the authored industrial overlay against the saved railway, including junction curves.
 public static class SandboxOpeningClearance {
  public static void RequireRailSpace(RegionAtlasPlan plan,SandboxOpeningAnchor anchor,GameObject prefab,float corridor){
   if(float.IsNaN(corridor)||float.IsInfinity(corridor)||corridor<=0)
    throw new InvalidOperationException("工业区列车净空必须大于零，请检查开头两片区配置。");
   float radius=anchor.radius;
   foreach(var mesh in prefab.GetComponentsInChildren<MeshFilter>(true)){
    if(!mesh.sharedMesh)continue;
    var bounds=mesh.sharedMesh.bounds;
    var relative=prefab.transform.worldToLocalMatrix*mesh.transform.localToWorldMatrix;
    for(int i=0;i<8;i++){
     var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
     var point=Vector3.Scale(relative.MultiplyPoint3x4(corner),prefab.transform.localScale);
     radius=Mathf.Max(radius,new Vector2(point.x,point.z).magnitude);
    }
   }
   float closest=float.PositiveInfinity;
   foreach(var line in plan.RailLines())for(int i=1;i<line.Length;i++)
    closest=Mathf.Min(closest,SandboxDemoRouteBuilder.Distance(anchor.position,line[i-1],line[i]));
   if(float.IsInfinity(closest))throw new InvalidOperationException("工业区净空检查缺少铁路数据。");
   if(closest<radius+corridor)
    throw new InvalidOperationException($"工业区建筑侵入列车净空：{anchor.id}，距轨道 {closest:F2}，模型包络与列车通道至少需要 {radius+corridor:F2}。请调整 DemoRoute 的工业区中心偏移；不要移动本地缓存中的建筑。");
  }
 }
}
