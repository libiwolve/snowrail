using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterShoreApproachStudy {
  const string Kit="Assets/Art/WinterApproach",Saved="Assets/LocalWinterApproach",Scene=Saved+"/G1cSnowJourney.unity";
  static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
  [MenuItem("Snowrail/冬季泉岸步道/打开或首次生成")]
  public static void Open(){
   if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   if(!File.Exists(Scene)){var p=Recipe();if(File.Exists(WinterCandidateGeneration.ScenePath))WinterShoreUpgrade.FromV04(p);else PcgSourceWorldBuilder.Build(p,Saved,"WinterApproach",Debug.Log);}
   PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Scene));
   if(!File.Exists(Saved+"/G1cClassroomDemo.unity")||!GameObject.Find("风雪里的旧脚印")||!Object.FindObjectOfType<PcgThermalShoreLayer>().profile.approach)throw new IOException("步道输出未完成；请保留失败现场并检查生成日志。");
  }
  static PcgWorldPresentation Recipe(){
   if(Directory.Exists(Kit)){var ready=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");if(!ready||!ready.thermalShore||!ready.thermalShore.approach)throw new IOException("不覆盖不完整配方");return ready;}
   var previous=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterZoom/Presentation.asset");if(!previous)throw new IOException("缺少已验证的冬季素材");
   Directory.CreateDirectory(Kit);AssetDatabase.Refresh();var p=Object.Instantiate(previous);var s=Object.Instantiate(previous.thermalShore);
   var a=ScriptableObject.CreateInstance<PcgShoreApproachProfile>();a.startCell=385121;a.chooseConnectedStart=true;a.terrainRevision=p.world.mapSource.Revision;
   AssetDatabase.CreateAsset(a,Kit+"/DryApproach.asset");s.approach=a;AssetDatabase.CreateAsset(s,Kit+"/ThermalShore.asset");p.thermalShore=s;AssetDatabase.CreateAsset(p,Kit+"/Presentation.asset");AssetDatabase.SaveAssets();return p;
  }
  public static void Drive(){
   var scene=EditorSceneManager.OpenScene(Saved+"/G1cClassroomDemo.unity");PcgSavedWorldScene.Verify(scene);
   if(!Object.FindObjectOfType<PcgThermalShoreLayer>().profile.approach||!GameObject.Find("风雪里的旧脚印"))throw new Exception("课堂场景缺步道");
   EditorApplication.EnterPlaymode();
  }
  public static void Stage(){
   try {
    var p=Recipe();using(var lease=new PcgGenerationAssetLease(p)){
     string baseline=File.Exists(WinterCandidateGeneration.ScenePath)?WinterCandidateGeneration.ScenePath:WinterForestZoomStudy.ScenePath;
     string original=PcgGenerationFingerprint.HashFile(baseline);var scene=EditorSceneManager.OpenScene(baseline);PcgSavedWorldScene.Verify(scene);
     if(Directory.Exists(Saved))throw new IOException("保留已有试作；不覆盖");
     var old=Object.FindObjectOfType<PcgThermalShoreLayer>();var ids=old.ventCells.ToArray();var parent=old.transform.parent;
     var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
     var planned=PcgThermalShoreBuilder.Plan(p,map,surface);var path=new PcgShoreApproachPlanner(map,surface,p,parent,planned).Plan();
     if(!ids.SequenceEqual(planned.Select(v=>v.cell)))throw new Exception("实际泉眼发生变化");
     Directory.CreateDirectory(Saved);AssetDatabase.Refresh();old.profile=p.thermalShore;
     PcgShoreFootprints.Build(old.transform,path,surface,p.thermalShore,Saved);
     AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,Scene,true))throw new IOException("未保存");
     scene=EditorSceneManager.OpenScene(Scene);var journey=Object.FindObjectOfType<PcgTrainJourney>(true);
     var demo=Object.Instantiate(journey.profile);demo.useDemoTiming=true;demo.targetJourneySeconds=90;AssetDatabase.CreateAsset(demo,Saved+"/ClassroomTiming.asset");journey.profile=demo;
     if(!EditorSceneManager.SaveScene(scene,Saved+"/G1cClassroomDemo.unity",true))throw new IOException("未保存课堂场景");
     scene=EditorSceneManager.OpenScene(Scene);PcgSavedWorldScene.Verify(scene);
     if(!Object.FindObjectOfType<PcgThermalShoreLayer>().profile.approach||!GameObject.Find("风雪里的旧脚印"))throw new Exception("重开后步道失去引用");
     var cam=Camera.main;var offset=p.world.mapSource.RootOffset;var chunks=Object.FindObjectsOfType<MapStreamChunk>();var first=path.points[0]+offset;var last=path.points.Last()+offset;
     var middle=(first+last)*.5f;cam.orthographic=true;cam.orthographicSize=Mathf.Max(14,Vector3.Distance(first,last)*.8f);cam.transform.SetPositionAndRotation(middle+Vector3.up*100,Quaternion.LookRotation(Vector3.down,Vector3.forward));WinterTeamViews.Save(cam,"route-overview",1600,900);
     var endDir=(last-path.points[path.points.Length-3]-offset).normalized;
     WinterTeamViews.Close(cam,chunks,"arrival-shore",last-endDir*5+Vector3.up*2,last+endDir*3,55);
     var dir=(path.points[2]-path.points[0]).normalized;WinterTeamViews.Close(cam,chunks,"start-trail",first-dir*1.3f+Vector3.up*1.7f,first+dir*5,58);
     File.Copy(Saved+"/approach.json",Path.Combine(Output,"approach.json"));if(original!=PcgGenerationFingerprint.HashFile(baseline))throw new Exception("原场景改变");
     File.WriteAllText(Path.Combine(Output,"saved.txt"),"Normal and classroom independent scenes saved; normal reopened with footprints, source recipe and 14 existing vents. Original unchanged: "+original);
    }EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
  }
 }
}
