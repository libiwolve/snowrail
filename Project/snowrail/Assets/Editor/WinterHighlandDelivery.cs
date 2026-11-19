using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterHighlandDelivery {
  const string Kit="Assets/Art/WinterHighlands/Presentation.asset",Folder="Assets/LocalWinterHighlands";
  public static void BuildFromSource(){
   string dir=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
   try{
    var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit);if(!p||!p.thermalShore.approach||!p.terrainMaterial.IsKeywordEnabled("_RIDGE_FIELD")||!p.terrainMaterial.GetTexture("_RidgeField"))throw new Exception("源配置不完整");
    if(AssetDatabase.GetDependencies(Kit,true).Any(s=>s.StartsWith("Assets/Local",StringComparison.Ordinal)))throw new Exception("源配方引用本机缓存");
    PcgSourceWorldBuilder.Build(p,Folder,"WinterHighlands",note=>File.WriteAllText(Path.Combine(dir,"progress.txt"),note));
    foreach(var name in new[]{"G1cClassroomDemo","G1cSnowJourney"}){
     PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Folder+"/"+name+".unity"));
     var chunks=Object.FindObjectsOfType<MapStreamChunk>(true);var terrain=chunks.Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
     if(chunks.Length!=1661||terrain.Length!=836||terrain.Any(c=>c.material!=p.terrainMaterial||c.overview.sharedMaterial!=p.terrainMaterial)||!GameObject.Find("风雪里的旧脚印"))throw new Exception("源生成场景丢失地形或泉岸");
    }
    File.WriteAllText(Path.Combine(dir,"generated.txt"),"Complete from-source terrain/forest/rail/engineering/shore generation and both saved scenes reopened. No external generated content used.");EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(dir,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
  }
 }
}
