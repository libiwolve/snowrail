using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Regions;
using Snowrail.Interior;
using Snowrail.Intro;

namespace Snowrail.ArtTools.Regions {
 // Explicit setup; never modifies the Intro scene or saves all dirty assets.
 public static class SandboxHandoffSetup {
  const string Desk="Assets/Art/SandboxDesk";
  [MenuItem("Snowrail/沙盘/交接/同步Intro三首轮播音乐")]
  public static void InstallMusic(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   var scene=SceneManager.GetSceneByPath("Assets/Scenes/intro-cabin.unity");bool existed=scene.IsValid(),opened=!existed||!scene.isLoaded;
   if(opened)scene=EditorSceneManager.OpenScene("Assets/Scenes/intro-cabin.unity",OpenSceneMode.Additive);
   var preview=EditorSceneManager.NewPreviewScene();
   try{var staging=new GameObject("Music export");SceneManager.MoveGameObjectToScene(staging,preview);
    ExportMusic(scene,staging.transform,Resources.Load<SandboxAudioProfile>(SandboxAudioProfile.ResourcePath));
   }finally{EditorSceneManager.ClosePreviewScene(preview);if(opened)EditorSceneManager.CloseScene(scene,!existed);}
  }
  static void ExportMusic(Scene scene,Transform staging,SandboxAudioProfile audio){
   var original=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MusicLoop>(true)).Single(m=>m.TrackCount>0);
   var go=new GameObject("Intro Music Rotation");go.transform.SetParent(staging,false);
   var source=go.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=false;source.spatialBlend=0;
   var loop=go.AddComponent<MusicLoop>();EditorUtility.CopySerialized(original,loop);loop.Source=source;loop.IsPlaying=true;
   if(original.Source)source.clip=original.Source.clip;
   Directory.CreateDirectory(Desk);audio.musicPlayer=PrefabUtility.SaveAsPrefabAsset(go,Desk+"/Music.prefab");
   if(!audio.musicPlayer||loop.TrackCount!=3)throw new Exception("Intro音乐导出应包含三首有效曲目。");
   EditorUtility.SetDirty(audio);AssetDatabase.SaveAssetIfDirty(audio);
  }
  [MenuItem("Snowrail/沙盘/交接/安装试听与桌面表现")]
  public static void Install(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   // Reuse an open Intro without saving or closing the user's scene.
   const string introPath="Assets/Scenes/intro-cabin.unity";
   var intro=SceneManager.GetSceneByPath(introPath);
   bool existed=intro.IsValid(),opened=!existed||!intro.isLoaded;
   if(opened)intro=EditorSceneManager.OpenScene(introPath,OpenSceneMode.Additive);
   var preview=EditorSceneManager.NewPreviewScene();
   try{
    var staging=new GameObject("Temporary desk export");SceneManager.MoveGameObjectToScene(staging,preview);
    Directory.CreateDirectory(Desk);AssetDatabase.Refresh();
    var all=intro.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
    var config=Resources.Load<SandboxTabletopProfile>(SandboxTabletopProfile.ResourcePath);
    config.clockPresentation=SaveModel(all,"Clock.fbx","Clock",staging.transform);
    config.thermometerPresentation=SaveModel(all,"Thermometer.fbx","Thermometer",staging.transform);
    config.lampPresentation=SaveModel(all,"Lamp.fbx","Lamp",staging.transform);
    if(!config.clockPresentation.GetComponentInChildren<ClockHandDriver>()||!config.thermometerPresentation.GetComponentInChildren<ThermometerDriver>())throw new Exception("Intro仪表绑定未保留。");
    EditorUtility.SetDirty(config);AssetDatabase.SaveAssetIfDirty(config);
    var audio=Resources.Load<SandboxAudioProfile>(SandboxAudioProfile.ResourcePath);
    if(!audio){audio=ScriptableObject.CreateInstance<SandboxAudioProfile>();AssetDatabase.CreateAsset(audio,"Assets/Resources/"+SandboxAudioProfile.ResourcePath+".asset");}
    audio.music=AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath("023e4b7370bf333488a480c908b6fdab"));
    audio.originalRail=AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath("67019b579121fb34a8cbf6666045a288"));
    audio.wind=Clip("SnowWindLoop");audio.rail=Clip("RailLoop");audio.lake=Clip("LakeAirLoop");
    if(!audio.music||!audio.wind||!audio.rail||!audio.lake)throw new Exception("试听素材不完整。");
    ExportMusic(intro,staging.transform,audio);
    EditorUtility.SetDirty(audio);AssetDatabase.SaveAssetIfDirty(audio);
    foreach(var path in Directory.GetFiles("Assets/Audio/SandboxDemo","*.wav")){
     var importer=(AudioImporter)AssetImporter.GetAtPath(path.Replace('\\','/'));if(!importer)continue;
     var settings=importer.defaultSampleSettings;settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.PCM;
     importer.defaultSampleSettings=settings;importer.forceToMono=true;importer.SaveAndReimport();
    }
    Debug.Log("沙盘声音与三件桌面表现安装完成；天气球沿用现有接入。Intro未保存。");
   }finally{EditorSceneManager.ClosePreviewScene(preview);if(opened)EditorSceneManager.CloseScene(intro,!existed);}
  }
  [MenuItem("Snowrail/沙盘/交接/更新演示湖岸模型（不重生成地区）")]
  public static void InstallLake(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   const string path="Assets/LocalSandboxDemo/Play/World.prefab";
   var prefab=PrefabUtility.LoadPrefabContents(path);
   try{
    var world=prefab.GetComponentInChildren<RegionAtlasWorld>(true);
    var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
    var profile=world.profile.iceFish;
    profile.bankGear=AssetDatabase.LoadAssetAtPath<GameObject>(SandboxStationModelBuilder.Folder+"/FishingWindbreak.prefab");
    if(!profile.bankGear)throw new Exception("先生成两站可复用模型。");
    EditorUtility.SetDirty(profile);AssetDatabase.SaveAssetIfDirty(profile);
    foreach(var f in plan.iceFishing){
     var region=world.initialRegions.SingleOrDefault(r=>r.index==f.regionIndex);if(region==null)continue;
     var old=region.visual.transform.Find("湖岸挡风架 ["+f.id+"]");if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
     AtlasIceFishView.BuildBank(plan,world.profile,f,region.visual.transform);
    }
    PrefabUtility.SaveAsPrefabAsset(prefab,path);
   }finally{PrefabUtility.UnloadPrefabContents(prefab);}
  }
  static AudioClip Clip(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SandboxDemo/"+name+".wav");
  static GameObject SaveModel(Transform[] all,string source,string name,Transform staging){
   var model=all.FirstOrDefault(t=>PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)&&Path.GetFileName(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject))==source);
   if(!model&&name=="Lamp")model=all.FirstOrDefault(t=>t.name.StartsWith("kerosene_lamp_",StringComparison.Ordinal));
   if(!model)throw new Exception("Intro缺少 "+source);
   // Parenting at creation keeps all temporary objects inside the preview scene.
   var copy=UnityEngine.Object.Instantiate(model.gameObject,staging,false);copy.name=name;
   try{
    if(name=="Lamp"){
     var sourceLight=all.FirstOrDefault(t=>t.name.StartsWith("LampLight",StringComparison.Ordinal)&&t.GetComponent<FlameFlicker>());
     if(!sourceLight)throw new Exception("Intro煤油灯火苗/光源缺失。");
     var glow=UnityEngine.Object.Instantiate(sourceLight.gameObject,copy.transform,false);glow.name="灯芯与局部暖光";
     glow.transform.localPosition=model.InverseTransformPoint(sourceLight.position);
     glow.transform.localRotation=Quaternion.Inverse(model.rotation)*sourceLight.rotation;
     glow.transform.localScale=Vector3.one;
    }
    // Keep authored pivots, flame, material overrides and internal reference bindings.
    copy.transform.SetParent(null);copy.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);copy.transform.localScale=Vector3.one;
    foreach(var component in copy.GetComponentsInChildren<MonoBehaviour>(true))if(component&&!(component is ClockHandDriver)&&!(component is ThermometerDriver)&&!(component is FlameFlicker))UnityEngine.Object.DestroyImmediate(component);
    foreach(var sourceAudio in copy.GetComponentsInChildren<AudioSource>(true))UnityEngine.Object.DestroyImmediate(sourceAudio);
    foreach(var light in copy.GetComponentsInChildren<Light>(true)){light.cullingMask=1<<30;light.range=.35f;light.intensity=.5f;}
    if(name=="Lamp")foreach(var flame in copy.GetComponentsInChildren<FlameFlicker>(true)){flame.Depth=.10f;flame.ShapeSpread=.25f;}
    var result=PrefabUtility.SaveAsPrefabAsset(copy,Desk+"/"+name+".prefab");
    Debug.Log("桌面模型 "+name+": "+string.Join(",",copy.GetComponentsInChildren<Transform>(true).Select(t=>t.name)));
    return result;
   }finally{UnityEngine.Object.DestroyImmediate(copy);}
  }
 }
}
