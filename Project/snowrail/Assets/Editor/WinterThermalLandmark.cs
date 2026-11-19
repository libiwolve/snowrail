using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools {
 public static class WinterThermalLandmark {
  const string Kit="Assets/Art/WinterSettledStations",Local="Assets/LocalWinterSettledStations";
  const string Art=Kit+"/ThermalLandmark";
  static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
  static T Copy<T>(T source,string path)where T:ScriptableObject{var a=Object.Instantiate(source);AssetDatabase.CreateAsset(a,path);return a;}
  public static void Build(){try{
   var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
   using(var keep=new PcgGenerationAssetLease(p)){
    PcgThermalShoreProfile shore;
    if(Directory.Exists(Art)){
     shore=AssetDatabase.LoadAssetAtPath<PcgThermalShoreProfile>(Art+"/Shore.asset");
     if(!shore||Directory.Exists(Art+"/Geometry"))throw new IOException("保留已生成泉岸；仅恢复尚未生成几何的源配置。");
     shore.Validate();
    }else{
    Directory.CreateDirectory(Art);AssetDatabase.Refresh();
    shore=Copy(p.thermalShore,Art+"/Shore.asset");
    var steam=Copy(shore.steam,Art+"/Vapour.asset");
    var material=new Material(Shader.Find("Snowrail/Thermal Vapour"));
    material.SetTexture("_BaseMap",steam.steamMaterial.GetTexture("_BaseMap"));material.SetColor("_BaseColor",new Color(.91f,.95f,.96f,1));
    AssetDatabase.CreateAsset(material,Art+"/Vapour.mat");steam.steamMaterial=material;
    steam.steamSize=6.8f;steam.steamRadius=.65f;steam.steamRate=4;steam.steamLife=7;steam.steamRise=.18f;steam.steamLift=.2f;
    shore.steam=steam;shore.opacity=.48f;shore.steamVerticalScale=.43f;shore.steamDrift=new Vector2(.24f,.07f);
    shore.mineral=new Color(.24f,.29f,.24f);shore.crust=new Color(.49f,.44f,.31f);shore.fissure=new Color(.10f,.16f,.15f);
    var shelves=Copy(shore.shelves,Art+"/Minerals.asset");shelves.damp=new Color(.14f,.20f,.18f);shelves.lamina=new Color(.32f,.28f,.20f);shelves.rim=new Color(.60f,.56f,.43f);shore.shelves=shelves;
    var mineralMat=new Material(shore.groundMaterial);mineralMat.SetFloat("_TreeTintEnabled",0);mineralMat.SetFloat("_TreeInstancesEnabled",0);mineralMat.SetFloat("_ForestLodNearWeight",1);
    AssetDatabase.CreateAsset(mineralMat,Art+"/Minerals.mat");shore.groundMaterial=mineralMat;shore.Validate();
    foreach(var asset in new Object[]{shore,steam,shelves})EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();
    }
    p.thermalShore=shore;EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
    using(var keepShore=new PcgGenerationAssetLease(shore)){
    var scene=EditorSceneManager.OpenScene(Local+"/G1cSnowJourney.unity");
    var old=Object.FindObjectOfType<PcgThermalShoreLayer>();var ids=old.ventCells.ToArray();
    var position=old.transform.localPosition;var rotation=old.transform.localRotation;var parent=old.transform.parent;
    var map=p.world.LoadMapData();p.world.LoadFinalRail(map);var surface=new MapProtectedSurface(map,p.sharedSurface);
    var fresh=PcgThermalShoreBuilder.BuildInto(parent,p,map,surface,Art+"/Geometry");
    if(!fresh)throw new InvalidOperationException("泉岸配置被卸载或关闭，停止保存场景");
    if(!fresh.GetComponent<PcgThermalShoreLayer>().ventCells.SequenceEqual(ids))throw new InvalidOperationException("外观修改改变了泉口位置");
    fresh.transform.SetLocalPositionAndRotation(position,rotation);Object.DestroyImmediate(old.gameObject);
    var prefab=PrefabUtility.SaveAsPrefabAsset(fresh,Art+"/ThermalLandmark.prefab");if(!prefab)throw new IOException("泉区预制体保存失败");
    Object.DestroyImmediate(fresh);var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);instance.transform.SetLocalPositionAndRotation(position,rotation);
    if(!EditorSceneManager.SaveScene(scene))throw new IOException("正常场景保存失败");
    scene=EditorSceneManager.OpenScene(Local+"/G1cClassroomDemo.unity");old=Object.FindObjectOfType<PcgThermalShoreLayer>();
    instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,old.transform.parent);instance.transform.SetLocalPositionAndRotation(old.transform.localPosition,old.transform.localRotation);Object.DestroyImmediate(old.gameObject);
    if(!EditorSceneManager.SaveScene(scene))throw new IOException("课堂场景保存失败");
    foreach(string name in new[]{"G1cClassroomDemo","G1cSnowJourney"}){
     PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+"/"+name+".unity"));var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();
     if(layer.profile!=shore||!layer.ventCells.SequenceEqual(ids))throw new IOException("泉岸存盘接线不一致");
    }
    Capture(p);
    File.WriteAllText(Path.Combine(Output,"saved.txt"),"Same 14 vent cells. Independent source shore/steam/mineral assets connected to generator and both reopened scenes. Existing town buildings, tracks, terrain and water retained. Static particle samples; runtime verification separate.");
    }
   }EditorApplication.Exit(0);
  }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}}
  static void Capture(PcgWorldPresentation p){
   var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();var systems=layer.GetComponentsInChildren<ParticleSystem>();
   var path=JsonUtility.FromJson<PcgShoreApproachPlanner.PathData>(File.ReadAllText(Art+"/Geometry/approach.json"));
   var target=layer.transform.Find("泉岸气 "+path.vent).position-Vector3.up*p.thermalShore.steam.steamLift;
   var dir=path.points.Last()+layer.transform.position-target;dir.y=0;dir.Normalize();
   var chunks=Object.FindObjectsOfType<MapStreamChunk>();var cam=Camera.main;
   foreach(float time in new[]{3f,8f}){
    foreach(var ps in systems){ps.Simulate(time,true,true);ps.Pause();}
    WinterTeamViews.Close(cam,chunks,"spring-near-"+time,target+dir*3.2f+Vector3.up*1.5f,target+Vector3.up*.3f,58);
    WinterTeamViews.Close(cam,chunks,"spring-shore-"+time,target+dir*26+Vector3.up*13,target+Vector3.up*.3f,58);
   }
   File.WriteAllText(Path.Combine(Output,"particles.txt"),string.Join("\n",systems.Select(ps=>ps.name+" particles="+ps.particleCount+" size="+ps.main.startSizeX.constantMax)));
  }
  public static void TuneAndDrive(){try{
   var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
   using(var hold=new PcgGenerationAssetLease(p)){
    var shore=p.thermalShore;shore.opacity=.25f;EditorUtility.SetDirty(shore);AssetDatabase.SaveAssets();
    string path=Art+"/ThermalLandmark.prefab";var root=PrefabUtility.LoadPrefabContents(path);
    try{
     foreach(var ps in root.GetComponentsInChildren<ParticleSystem>()){
      var module=ps.colorOverLifetime;var old=module.color.gradient;var keys=old.alphaKeys;
      float peak=keys.Max(k=>k.alpha);if(peak<=0)throw new IOException("蒸汽透明度曲线为空");
      foreach(int i in Enumerable.Range(0,keys.Length))keys[i].alpha*=shore.opacity/peak;
      var gradient=new Gradient();gradient.SetKeys(old.colorKeys,keys);module.color=gradient;
     }
     PrefabUtility.SaveAsPrefabAsset(root,path);AssetDatabase.SaveAssets();
    }finally{PrefabUtility.UnloadPrefabContents(root);}
    foreach(string scene in new[]{"G1cClassroomDemo","G1cSnowJourney"}){
     PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+"/"+scene+".unity"));
     var layer=Object.FindObjectOfType<PcgThermalShoreLayer>();
     if(layer.profile!=shore||layer.GetComponentsInChildren<ParticleSystem>().Any(ps=>Mathf.Abs(ps.colorOverLifetime.color.gradient.alphaKeys.Max(k=>k.alpha)-shore.opacity)>.001f))
      throw new IOException("源浓度与场景粒子不一致");
    }
    Capture(p);
    PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Local+"/G1cClassroomDemo.unity"));
   }
   EditorApplication.EnterPlaymode();
  }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"tune-failure.txt"),e.ToString());EditorApplication.Exit(1);}}
 }
}
