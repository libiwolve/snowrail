using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Regions;
namespace Snowrail.ArtTools.Regions {
 // Extract once in the editor. Runtime never enables Read/Write on all building meshes.
 public static class SandboxWindowBake {
  public static void Build(SandboxAtmosphereProfile cfg,RegionAtlasProfile source,RegionAtlasPlan plan){
   var prefabs=plan.sites.SelectMany(s=>source.Modules(s).Select(m=>source.supplyArt.Resolve(plan,s,m.prefab))).Distinct();
   var shapes=new List<SandboxWindowShape>();
   foreach(var prefab in prefabs){
    var triangles=new List<Vector3>();var lights=new List<Vector3>();
    bool cottage=cfg.cottageWindows.entries.Any(e=>e.source==prefab||e.variants.Contains(prefab));
    foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>()){
     var materials=filter.GetComponent<Renderer>().sharedMaterials;var mesh=filter.sharedMesh;
     var matrix=prefab.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
     for(int sub=0;sub<mesh.subMeshCount;sub++){
      var mat=materials[Mathf.Min(sub,materials.Length-1)];bool whole=mat==cfg.buildingWindows.warmGlass;
      if(!whole&&!(cottage&&sub==0))continue;
      var vertices=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;var indices=mesh.GetTriangles(sub);
      if(!whole&&uv.Length!=vertices.Length)continue;
      Vector3 center=Vector3.zero;int count=0;
      for(int t=0;t<indices.Length;t+=3){
       if(!whole&&Enumerable.Range(0,3).Any(k=>(uv[indices[t+k]]-cfg.cottageWindows.windowPaletteUV).sqrMagnitude>cfg.cottageWindows.uvTolerance*cfg.cottageWindows.uvTolerance))continue;
       for(int k=0;k<3;k++){int i=indices[t+k];var p=matrix.MultiplyPoint3x4(vertices[i]+(normals.Length==vertices.Length?normals[i]*.008f:Vector3.zero));triangles.Add(p);center+=p;count++;}
      }
      if(count>0)lights.Add(center/count);
     }
    }
    if(triangles.Count>0)shapes.Add(new SandboxWindowShape{prefab=prefab,triangles=triangles.ToArray(),lights=lights.ToArray()});
   }
   if(shapes.Count==0)throw new System.InvalidOperationException("没有识别到有人建筑的原窗面，请检查窗户配方。");
   cfg.windowShapes=shapes.ToArray();
  }
 }
}
