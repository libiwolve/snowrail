using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterShoreUpgrade {
  const string Dest="Assets/LocalWinterApproach";
  public static void FromV04(PcgWorldPresentation p){
   var baseline=WinterCandidateGeneration.ScenePath;string before=PcgGenerationFingerprint.HashFile(baseline);
   if(Directory.Exists(Dest))throw new IOException("保留已有步道场景产物："+Dest);
   using(var lease=new PcgGenerationAssetLease(p)){
    var scene=EditorSceneManager.OpenScene(baseline);PcgSavedWorldScene.Verify(scene);
    var old=Object.FindObjectOfType<PcgThermalShoreLayer>();var parent=old.transform.parent;var ids=old.ventCells.ToArray();
    var normal=Object.FindObjectOfType<PcgTrainJourney>(true);var demo=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(WinterCandidateGeneration.Folder+"/ClassroomTiming.asset");
    if(!normal||normal.profile.useDemoTiming||!demo||!demo.useDemoTiming)throw new IOException("原两种行车配置不完整");
    var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
    // All edits occur in the newly saved scene. Never dirty the baseline on failure.
    Directory.CreateDirectory(Dest);AssetDatabase.Refresh();string name=Dest+"/G1cSnowJourney.unity";
    if(!EditorSceneManager.SaveScene(scene,name,true))throw new IOException("无法建立独立场景");
    scene=EditorSceneManager.OpenScene(name);old=Object.FindObjectOfType<PcgThermalShoreLayer>();parent=old.transform.parent;Object.DestroyImmediate(old.gameObject);
    var shore=PcgThermalShoreBuilder.BuildInto(parent,p,map,surface,Dest+"/ThermalShore");
    if(!ids.SequenceEqual(shore.GetComponent<PcgThermalShoreLayer>().ventCells)||!shore.transform.Find("风雪里的旧脚印"))throw new Exception("泉岸输出不完整");
    AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,name))throw new IOException("步道保存失败");
    demo=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(WinterCandidateGeneration.Folder+"/ClassroomTiming.asset");
    if(!demo||!demo.useDemoTiming)throw new IOException("重开副本后无法读取原课堂时长");
    var timing=Object.Instantiate(demo);AssetDatabase.CreateAsset(timing,Dest+"/ClassroomTiming.asset");Object.FindObjectOfType<PcgTrainJourney>(true).profile=timing;
    if(!EditorSceneManager.SaveScene(scene,Dest+"/G1cClassroomDemo.unity",true))throw new IOException("课堂版保存失败");
    scene=EditorSceneManager.OpenScene(name);PcgSavedWorldScene.Verify(scene);
    if(!Object.FindObjectOfType<PcgThermalShoreLayer>().profile.approach||!GameObject.Find("风雪里的旧脚印"))throw new Exception("场景重开后步道丢失");
    if(before!=PcgGenerationFingerprint.HashFile(baseline))throw new Exception("V04原场景改变");
   }
  }
  public static void Reproduce(){
   string dir=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
   try{
    var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterApproach/Presentation.asset");
    FromV04(p);File.Copy(Dest+"/ThermalShore/approach.json",Path.Combine(dir,"approach.json"));
    File.WriteAllText(Path.Combine(dir,"verified.txt"),"Rebuilt shore from real V04 saved world through the production shore builder. Both scenes saved; normal reopened. V04 original hash unchanged.");
    EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(dir,"failure.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
  }
 }
}
