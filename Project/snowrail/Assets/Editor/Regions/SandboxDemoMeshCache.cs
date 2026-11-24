using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Snowrail.ArtTools.Regions {
 // Native binary is for disposable generated meshes only, not editable source assets.
 // The caller must bind the returned asset: native serialization assigns a new local ID.
 public static class SandboxDemoMeshCache {
  public static Mesh Save(Mesh generated,string path){
   path=path?.Replace('\\','/');
   if(!generated||EditorUtility.IsPersistent(generated)||string.IsNullOrEmpty(path)||!path.StartsWith(SandboxDemoPlayBuilder.Local+"/Meshes/",StringComparison.Ordinal)||path.Contains(".."))
    throw new ArgumentException("只接受演示缓存中的新生成网格。");
   string temp="Library/SnowrailDemoMesh-"+Guid.NewGuid().ToString("N")+".asset";
   try{
    InternalEditorUtility.SaveToSerializedFileAndForget(new UnityEngine.Object[]{generated},temp,false);
    using(var input=File.OpenRead(temp))if(input.ReadByte()=='%')throw new IOException("网格没有保存为二进制。");
    File.Copy(temp,path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
    var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
    if(!saved||saved.vertexCount!=generated.vertexCount||saved.subMeshCount!=generated.subMeshCount)throw new IOException("网格缓存回读失败。");
    return saved;
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }
}
