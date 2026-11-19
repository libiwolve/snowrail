using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Snowrail.Map.Regions;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions {
 // Only migrate an unchanged authored forest. Shared source meshes are never overwritten.
 public static class SandboxForestCache {
 struct Signature {public long triangles;public ulong sum,xor;public override string ToString()=>triangles+":"+sum.ToString("X16")+":"+xor.ToString("X16");}
 const string Folder="Assets/Resources/SandboxLocalContent";
 public static bool GeometryMatches(MeshFilter[] left,MeshFilter[] right){
  var a=Read(left);var b=Read(right);return a.Count==b.Count&&a.All(p=>b.TryGetValue(p.Key,out var v)&&p.Value.ToString()==v.ToString());
 }
 public static int Refresh(RegionAtlasWorld world){
  var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
  int budget=Mathf.Max(16000,world.profile.forest.combineVertexBudget),span=world.profile.forest.BatchRows;
  string prefix=Folder+"/ForestSpatial-v1-"+span+"-"+budget+"-";
  var replacements=new List<(GameObject fresh,MeshFilter[] old,Transform parent,int region)>();
  string created=null;bool committed=false;
  try{
   foreach(var entry in world.initialRegions){
    var old=entry.visual.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name.StartsWith("地区群落林带 ")).ToArray();
    if(old.Length==0||old.All(f=>AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(prefix,StringComparison.Ordinal)))continue;
    if(old.Any(f=>!f.sharedMesh||f.transform.parent!=old[0].transform.parent||f.transform.localPosition!=Vector3.zero||f.transform.localRotation!=Quaternion.identity||f.transform.localScale!=Vector3.one))throw new InvalidOperationException("林带有手工变换或缺少网格，保留原缓存："+entry.index);
    var fresh=new GameObject("林带空间分组迁移");replacements.Add((fresh,old,old[0].transform.parent,entry.index));
    var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
    for(int row=0;row<plan.cellRows;row+=span){var task=AtlasForestView.BuildIncremental(plan,world.profile,data,row,fresh.transform,span);while(task.MoveNext()){} }
    if(!GeometryMatches(old,fresh.GetComponentsInChildren<MeshFilter>()))throw new InvalidOperationException("林带源与保存模型不一致，保留原缓存；地区 "+entry.index);
   }
   if(replacements.Count==0)return 0;
   if(!AssetDatabase.IsValidFolder(Folder))throw new DirectoryNotFoundException(Folder);
   var key=string.Join("|",replacements.SelectMany(r=>Read(r.old).OrderBy(p=>p.Key).Select(p=>r.region+":"+p.Key+":"+p.Value)));
   string path=prefix+Hash128.Compute(key)+".asset";
   var cache=AssetDatabase.LoadAssetAtPath<PcgLocalMeshCache>(path);
   if(!cache&&File.Exists(path))throw new InvalidDataException("缓存路径已被其他类型占用："+path);
   var saved=cache?cache.meshes.ToDictionary(m=>m.name):new Dictionary<string,Mesh>();
   var generated=new List<Mesh>();int count=0;
   foreach(var r in replacements){int index=0;foreach(var filter in r.fresh.GetComponentsInChildren<MeshFilter>()){
    var mesh=filter.sharedMesh;mesh.name="forest-"+r.region+"-"+index++;
    if(cache){if(!saved.TryGetValue(mesh.name,out var existing))throw new InvalidDataException("缓存网格缺失："+mesh.name);filter.sharedMesh=existing;Object.DestroyImmediate(mesh);}
    else generated.Add(mesh);
    var renderer=filter.GetComponent<MeshRenderer>();var materials=renderer.sharedMaterials;
    var source=r.old.First(f=>f.GetComponent<Renderer>().sharedMaterials.Contains(materials[0]));
    EditorUtility.CopySerialized(source.GetComponent<MeshRenderer>(),renderer);renderer.sharedMaterials=materials;filter.gameObject.layer=source.gameObject.layer;
    count++;
   }}
   if(cache){foreach(var r in replacements)if(!GeometryMatches(r.old,r.fresh.GetComponentsInChildren<MeshFilter>()))throw new InvalidDataException("复用缓存几何不匹配，保留原树林。");}
   else{
    cache=ScriptableObject.CreateInstance<PcgLocalMeshCache>();cache.meshes=generated.ToArray();
    // This existing container opts into binary serialization locally. Never change EditorSettings.
    created=path;AssetDatabase.CreateAsset(cache,path);foreach(var mesh in generated)AssetDatabase.AddObjectToAsset(mesh,cache);
    EditorUtility.SetDirty(cache);AssetDatabase.SaveAssetIfDirty(cache);
   }
   foreach(var r in replacements)foreach(var filter in r.fresh.GetComponentsInChildren<MeshFilter>())filter.GetComponent<AtlasGeneratedMeshOwner>().transient=false;
   // All geometry and disk writes have passed before replacing any original object.
   committed=true;
   foreach(var r in replacements){while(r.fresh.transform.childCount>0)r.fresh.transform.GetChild(0).SetParent(r.parent,false);foreach(var old in r.old)Object.DestroyImmediate(old.gameObject);}
   return count;
  }finally{
   foreach(var r in replacements)if(r.fresh)Object.DestroyImmediate(r.fresh);
   if(!committed&&created!=null&&File.Exists(created))AssetDatabase.DeleteAsset(created);
  }
 }
 static Dictionary<string,Signature> Read(MeshFilter[] filters){var output=new Dictionary<string,Signature>();foreach(var f in filters){
  var mesh=f.sharedMesh;
  for(int channel=1;channel<8;channel++)if(mesh.HasVertexAttribute((UnityEngine.Rendering.VertexAttribute)((int)UnityEngine.Rendering.VertexAttribute.TexCoord0+channel)))throw new InvalidOperationException("林带含额外UV，保留原缓存。");
  if(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendWeight)||mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendIndices)||mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0)>2)throw new InvalidOperationException("林带含未核对的顶点数据，保留原缓存。");
  var vertices=mesh.vertices;var normals=mesh.normals;var colors=mesh.colors;var uv=mesh.uv;var tangents=mesh.tangents;var hashes=new ulong[vertices.Length];
  for(int i=0;i<hashes.Length;i++){ulong h=1469598103934665603UL;void Add(float x){unchecked{h=(h^(uint)x.GetHashCode())*1099511628211UL;}}
   var p=vertices[i];Add(p.x);Add(p.y);Add(p.z);if(normals.Length>0){p=normals[i];Add(p.x);Add(p.y);Add(p.z);}if(colors.Length>0){var c=colors[i];Add(c.r);Add(c.g);Add(c.b);Add(c.a);}if(uv.Length>0){Add(uv[i].x);Add(uv[i].y);}if(tangents.Length>0){var t=tangents[i];Add(t.x);Add(t.y);Add(t.z);Add(t.w);}hashes[i]=h;
  }
  var materials=f.GetComponent<Renderer>().sharedMaterials;
  for(int sub=0;sub<mesh.subMeshCount;sub++){string key=AssetDatabase.GetAssetPath(materials[Math.Min(sub,materials.Length-1)]);output.TryGetValue(key,out var sig);var indices=mesh.GetIndices(sub);
   unchecked{for(int i=0;i<indices.Length;i+=3){ulong a=hashes[indices[i]],b=hashes[indices[i+1]],c=hashes[indices[i+2]];if(b<a&&b<=c){var t=a;a=b;b=c;c=t;}else if(c<a&&c<b){var t=a;a=c;c=b;b=t;}ulong hash=((a*1099511628211UL)^b)*1099511628211UL^c;sig.sum+=hash;sig.xor^=hash;sig.triangles++;}}
   output[key]=sig;
  }
 }return output;}
}
}
