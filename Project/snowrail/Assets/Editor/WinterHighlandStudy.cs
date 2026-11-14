using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
 public static class WinterHighlandStudy {
  const string Baseline="Assets/LocalWinterApproach",Folder="Assets/LocalWinterHighlands",Kit="Assets/Art/WinterHighlands",Normal="/G1cSnowJourney.unity",Demo="/G1cClassroomDemo.unity";
  static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
  static PcgWorldPresentation Recipe(){
   string path=Kit+"/Presentation.asset";if(File.Exists(path)){var existing=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(path);CheckMat(existing);return existing;}
   if(Directory.Exists(Kit))throw new IOException("不覆盖未完成的山体源资产。");
   var old=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterApproach/Presentation.asset");
   if(!old||!old.thermalShore||!old.thermalShore.approach)throw new IOException("先安装泉岸扩展。");
   using(var lease=new PcgGenerationAssetLease(old)){
    string fieldFolder=Kit+"/Broad";Directory.CreateDirectory(fieldFolder);AssetDatabase.Refresh();
    var field=PcgHighlandField.Bake(old,fieldFolder,out var rect,out int count);
    var mat=new Material(old.terrainMaterial);mat.SetTexture("_RidgeField",field);mat.SetVector("_RidgeRect",rect);mat.SetFloat("_RidgeEnabled",1);mat.EnableKeyword("_RIDGE_FIELD");
    AssetDatabase.CreateAsset(mat,Kit+"/HighlandSnow.mat");var p=Object.Instantiate(old);p.terrainMaterial=mat;AssetDatabase.CreateAsset(p,path);AssetDatabase.SaveAssets();
    Debug.Log($"Highland exposure field: {count} nonzero texels of {field.width}x{field.height}; {rect}");CheckMat(p);return p;
   }
  }
  static void CheckMat(PcgWorldPresentation p){if(!p||!p.terrainMaterial||!p.terrainMaterial.IsKeywordEnabled("_RIDGE_FIELD")||!p.terrainMaterial.GetTexture("_RidgeField")||ShaderUtil.ShaderHasError(p.terrainMaterial.shader))throw new Exception("山体材质或坡向遮罩无效");}
  static MapStreamChunk[] Terrain()=>Object.FindObjectsOfType<MapStreamChunk>(true).Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
  static void Verify(string path,PcgWorldPresentation p){
   PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(path));var terrain=Terrain();
   if(terrain.Length!=836||terrain.Any(c=>c.material!=p.terrainMaterial||c.overview.sharedMaterial!=p.terrainMaterial)||!GameObject.Find("风雪里的旧脚印"))throw new Exception("重开场景的地形或泉岸引用缺失");
  }
  static void SavePair(PcgWorldPresentation p){
   if(Directory.Exists(Folder))throw new IOException("保留已有山体场景。");
   var old=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterApproach/Presentation.asset");
   Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
   foreach(string name in new[]{Normal,Demo}){
    string source=Baseline+name;string before=PcgGenerationFingerprint.HashFile(source);
    var scene=EditorSceneManager.OpenScene(source);PcgSavedWorldScene.Verify(scene);
    var terrain=Terrain();if(terrain.Length!=836||terrain.Any(c=>c.material!=old.terrainMaterial||c.overview.sharedMaterial!=old.terrainMaterial))throw new Exception("意外的基线地形配置");
    foreach(var c in terrain){c.material=p.terrainMaterial;c.overview.sharedMaterial=p.terrainMaterial;
     if(PrefabUtility.IsPartOfPrefabInstance(c)){PrefabUtility.RecordPrefabInstancePropertyModifications(c);PrefabUtility.RecordPrefabInstancePropertyModifications(c.overview);}}
    if(name==Demo){var j=Object.FindObjectOfType<PcgTrainJourney>(true);var timing=Object.Instantiate(j.profile);AssetDatabase.CreateAsset(timing,Folder+"/ClassroomTiming.asset");j.profile=timing;}
    if(!EditorSceneManager.SaveScene(scene,Folder+name,true))throw new IOException("无法另存");
    Verify(Folder+name,p);if(PcgGenerationFingerprint.HashFile(source)!=before)throw new Exception("原泉岸场景发生改变");
   }
  }
  [MenuItem("Snowrail/冬季山体/打开或首次生成")]
  public static void Open(){
   if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;var p=Recipe();
   if(!File.Exists(Folder+Normal)){if(File.Exists(Baseline+Normal)&&File.Exists(Baseline+Demo))SavePair(p);else PcgSourceWorldBuilder.Build(p,Folder,"WinterHighlands",Debug.Log);}
   if(!File.Exists(Folder+Demo))throw new IOException("缺少山体课堂场景，请保留原输出排查。");Verify(Folder+Normal,p);
  }
  public static void Stage(){
   try{var p=Recipe();using(var lease=new PcgGenerationAssetLease(p)){SavePair(p);Evidence(p);}EditorApplication.Exit(0);}
   catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
  }
  public static void Drive(){Verify(Folder+Demo,Recipe());EditorApplication.EnterPlaymode();}
  public static void SmoothStudy(){
   try{var p=Recipe();using(var lease=new PcgGenerationAssetLease(p)){
    string folder=Kit+"/Broad";if(Directory.Exists(folder))throw new IOException("保留已有坡向资产");
    Directory.CreateDirectory(folder);AssetDatabase.Refresh();var t=PcgHighlandField.Bake(p,folder,out var rect,out int count);
    p.terrainMaterial.SetTexture("_RidgeField",t);p.terrainMaterial.SetVector("_RidgeRect",rect);EditorUtility.SetDirty(p.terrainMaterial);AssetDatabase.SaveAssets();CheckMat(p);Evidence(p);
    File.WriteAllText(Path.Combine(Output,"field.txt"),$"{count} nonzero coverage samples of {t.width}x{t.height}. Three separable smoothing passes over sampled heights before estimating slope and curvature. Terrain heights unchanged.");
   }EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(Output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
  }
  public static void PrepareAndDrive(){
   var p=Recipe();using(var lease=new PcgGenerationAssetLease(p)){
    PcgGenerationFingerprint.SaveNew(Path.Combine(Output,"input-files.json"),PcgGenerationFingerprint.Capture(p,p.sharedSurface,p.groundForestOverviewMaterial,null));
    Drive();
   }
  }
  static void Evidence(PcgWorldPresentation p){
   var rail=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,p.world.curveFile))).curves.Single();
   Vector3 Rail(int i)=>new Vector3(rail.p[3*i],rail.p[3*i+1],rail.p[3*i+2]);var timing=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(Baseline+"/ClassroomTiming.asset");
   float sideOffset=timing.cars.width*.5f+.12f,eyeHeight=timing.cars.floorClearance+timing.cars.height*.65f;
   foreach(bool after in new[]{false,true}){
    string label=after?"new":"old";var scene=EditorSceneManager.OpenScene((after?Folder:Baseline)+Normal);PcgSavedWorldScene.Verify(scene);
    var cam=Camera.main;var chunks=Object.FindObjectsOfType<MapStreamChunk>();var ofs=p.world.mapSource.RootOffset;
    foreach(var v in new[]{("west",new Vector3(106,44,269),104),("central",new Vector3(578,30,280),1095),("east",new Vector3(1779,29,609),5025)}){
     var peak=v.Item2+ofs;int i=v.Item3;var f=(Rail(i+1)-Rail(i-1)).normalized;var side=Vector3.Cross(Vector3.up,f).normalized;if(Vector3.Dot(side,peak-Rail(i))<0)side=-side;
     var eye=Rail(i)+side*sideOffset+Vector3.up*eyeHeight;var look=side+f*.18f-Vector3.up*.035f;
     WinterTeamViews.Close(cam,chunks,label+"-"+v.Item1+"-window",eye,eye+look*50,64);
     var viewOff=new Vector3(54,88,-110);cam.orthographic=true;cam.orthographicSize=68;cam.transform.SetPositionAndRotation(peak+viewOff,Quaternion.LookRotation(-viewOff));WinterTeamViews.Save(cam,label+"-"+v.Item1+"-ridge",1600,900);
    }
   }
   Verify(Folder+Normal,p);File.WriteAllText(Path.Combine(Output,"saved.txt"),"Both highland scenes saved/reopened. 836 terrain chunks share near/far material; camera study on identical original geometry. Explicit train-side viewpoints from published rail indices 104/1095/5025. Static not running train.");
  }
 }
}
