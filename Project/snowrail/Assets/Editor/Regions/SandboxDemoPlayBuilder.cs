using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions {
 public static class SandboxDemoPlayBuilder {
  public const string Local="Assets/LocalSandboxDemo/Play";
  public const string Content=Local+"/World.prefab";
  const string Evidence="../../tmp/demo-journey-20261120";
  [MenuItem("Snowrail/沙盘/两站演示/生成可行车内容")]
  public static void Build(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   var source=SandboxSharedWorldSource.Read();
   var config=SandboxSharedWorldSource.Config;
   var cached=AssetDatabase.LoadAssetAtPath<GameObject>(SandboxSceneInstaller.Cache);
   var original=cached?cached.GetComponentInChildren<RegionAtlasWorld>(true):null;
   if(!original||!original.document||original.profile!=SandboxSharedWorldSource.Profile||
    JsonUtility.ToJson(JsonUtility.FromJson<RegionAtlasPlan>(original.document.text))!=JsonUtility.ToJson(source))
    throw new InvalidDataException("本机源缓存与共享地图不匹配。请运行 Snowrail/沙盘/两站演示/重新生成本机内容；不能直接使用旧沙盘缓存。");
   Directory.CreateDirectory(Evidence);Directory.CreateDirectory(Local+"/Meshes");AssetDatabase.Refresh();
   var plan=SandboxDemoRouteBuilder.Build(source,original.profile,config);
   plan.railNetwork.endSiteId=config.destinationSiteId;
   SandboxRepairShedPlanner.Apply(plan,original.profile,config);
   using(var hash=SHA256.Create())plan.worldId+="-journey-"+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)))).Replace("-","").Substring(0,8);
   plan.railNetwork.sourceWorldId=plan.worldId;
   var itinerary=SandboxDemoItinerary.Build(plan,config,original.profile.routeRules.stopBeforeGap);
   File.WriteAllText(Local+"/Atlas.json",JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(Local+"/Atlas.json");
   var content=PrefabUtility.LoadPrefabContents(SandboxSceneInstaller.Cache);
   try{
    var world=content.GetComponentInChildren<RegionAtlasWorld>(true);var journey=content.GetComponentInChildren<RegionAtlasJourney>(true);
    foreach(var entry in world.initialRegions)if(entry.visual)Object.DestroyImmediate(entry.visual);
    world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(Local+"/Atlas.json");world.persist=false;world.saveNamespace="-TwoStationDemo";
    if(config.opening){
     string profilePath=Local+"/OpeningWorld.asset";
     var localProfile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(profilePath);
     if(!localProfile){localProfile=Object.Instantiate(original.profile);AssetDatabase.CreateAsset(localProfile,profilePath);}
     else EditorUtility.CopySerialized(original.profile,localProfile);
     localProfile.openingArt=config.opening;EditorUtility.SetDirty(localProfile);AssetDatabase.SaveAssetIfDirty(localProfile);world.profile=localProfile;
    }
    var session=journey.GetComponent<SandboxPlaySession>();if(!session)throw new InvalidOperationException("原内容没有列车外观配置。");
    float span=session.setup.spacing*(journey.cars.Length-1)+session.setup.bogieHalf+1;
    if(itinerary.departureArc<=span)throw new InvalidOperationException("首站后方编组余量不足。");
    var regions=SandboxDemoPreload.Regions(plan,config,world.profile.routeRules.stopBeforeGap,span,
     Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath));
    var field=new RegionAtlasField(plan,world.profile);var initial=new List<AtlasInitialRegion>();int meshCount=0;
    foreach(int index in regions){
     var root=new GameObject(plan.regions[index].id);root.transform.SetParent(world.transform,false);
     var facts=field.Generate(index);string doc=Local+"/"+plan.regions[index].id+".json";
     File.WriteAllText(doc,JsonUtility.ToJson(facts));AssetDatabase.ImportAsset(doc);
     var build=RegionAtlasVisuals.Build(plan,world.profile,facts,field,root.transform);while(build.MoveNext()){}
     foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>(true)){
      // Authored prefab meshes are source assets, not newly generated cache meshes.
      if(!owner.transient)continue;
      var filter=owner.GetComponent<MeshFilter>();var mesh=filter.sharedMesh;string path=Local+"/Meshes/"+meshCount+++".asset";
      filter.sharedMesh=SandboxDemoMeshCache.Save(mesh,path);Object.DestroyImmediate(mesh);
      owner.transient=false;
     }
     initial.Add(new AtlasInitialRegion{index=index,document=AssetDatabase.LoadAssetAtPath<TextAsset>(doc),visual=root});
    }
    world.initialRegions=initial.ToArray();
    var demo=journey.gameObject.AddComponent<SandboxDemoJourney>();demo.config=config;demo.journey=journey;
    if(!PrefabUtility.SaveAsPrefabAsset(content,Content))throw new IOException("演示内容保存失败。");
    File.WriteAllText(Evidence+"/build.txt",$"BUILT world={plan.worldId}\nregions={string.Join(",",regions)} meshes={meshCount} cars={journey.cars.Length}\nstartArc={itinerary.departureArc} lakeArc={itinerary.lakeArc} stopArc={itinerary.route.stopArc}\ndriveDistance={itinerary.route.stopArc-itinerary.departureArc} cruise={config.cruiseSpeed}\nchoices={JsonUtility.ToJson(new ChoiceEvidence{choices=itinerary.choices})}\nStatic navigation only; actual Play proof follows.\n");
   }finally{PrefabUtility.UnloadPrefabContents(content);}
   SandboxSharedWorldSource.RecordCache();
   SandboxDefaultContentSetup.BindSavedDemo();
  }
  [Serializable] class ChoiceEvidence{public AtlasNetworkChoice[] choices;}
  [MenuItem("Snowrail/沙盘/两站演示/打开可行车演示（正式SandboxMap）")]
  public static void Open(){
   if(Application.isPlaying)throw new InvalidOperationException("请先退出 Play。");
   if(!File.Exists(Content))throw new InvalidOperationException("请先生成两站演示的可行车内容。");
   if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);
   var entry=Object.FindObjectOfType<SandboxSceneEntry>();if(!entry)throw new InvalidOperationException("缺少正式沙盘入口。");
   SandboxDefaultContentSetup.BindSavedDemo();
   entry.contentOverride=null;
   Selection.activeGameObject=entry.gameObject;
   Debug.Log("工业区是 SandboxMap 默认起点。点击 Play 等待发车；此入口尚不含首末站事件链。");
  }
  public static void Run(){try{Build();EditorApplication.Exit(0);}catch(Exception e){Directory.CreateDirectory(Evidence);File.WriteAllText(Evidence+"/FAIL.txt",e.ToString());EditorApplication.Exit(1);}}
 }
}
