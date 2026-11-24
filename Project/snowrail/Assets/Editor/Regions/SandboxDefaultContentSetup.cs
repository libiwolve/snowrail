using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions {
 [InitializeOnLoad] public static class SandboxDefaultContentSetup {
  public const string AssetPath="Assets/Resources/"+SandboxDefaultContent.ResourcePath+".asset";
  static bool preparing,needsPrepare,resumePlay;
  static string requestedScene;
  static SandboxDefaultContentSetup(){EditorApplication.playModeStateChanged+=OnPlay;EditorApplication.update+=ContinuePreparation;}
  static void ContinuePreparation(){
   if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||preparing)return;
   if(needsPrepare){needsPrepare=false;Prepare(true);}
   else if(resumePlay){resumePlay=false;EditorApplication.isPlaying=true;}
  }
  public static GameObject SavedDemo=>AssetDatabase.LoadAssetAtPath<GameObject>(SandboxDemoPlayBuilder.Content);
  public static bool Ready {
   get {var binding=AssetDatabase.LoadAssetAtPath<SandboxDefaultContent>(AssetPath);return binding&&binding.prefab&&binding.prefab==SavedDemo&&binding.prefab.GetComponentInChildren<SandboxDemoJourney>(true)&&SandboxSharedWorldSource.CacheMatches();}
  }
  public static void BindSavedDemo(){
   SandboxSharedWorldSource.RequireCache();
   var prefab=SavedDemo;
   var demo=prefab?prefab.GetComponentInChildren<SandboxDemoJourney>(true):null;
   if(!demo||!demo.config||!demo.journey||!demo.journey.world)throw new InvalidOperationException("工业区演示缓存缺失或行程绑定不完整。");
   var binding=AssetDatabase.LoadAssetAtPath<SandboxDefaultContent>(AssetPath);
   if(!binding){Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));AssetDatabase.Refresh();binding=ScriptableObject.CreateInstance<SandboxDefaultContent>();AssetDatabase.CreateAsset(binding,AssetPath);}
   if(binding.prefab!=prefab){binding.prefab=prefab;EditorUtility.SetDirty(binding);AssetDatabase.SaveAssetIfDirty(binding);}
  }
  [MenuItem("Snowrail/沙盘/准备工业区演示")]
  public static void Prepare(){Prepare(false);}
  [MenuItem("Snowrail/试玩/从开场开始")]
  public static void PlayFromIntro(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   requestedScene="Assets/Scenes/intro-cabin.unity";
   Prepare(true);
  }
  [MenuItem("Snowrail/沙盘/两站演示/重新生成本机内容")]
  public static void Rebuild(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   if(SavedDemo){
    string archive="../../tmp/demo-cache-backup-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".zip";
    Directory.CreateDirectory("../../tmp");
    System.IO.Compression.ZipFile.CreateFromDirectory(SandboxDemoPlayBuilder.Local,archive);
   }
   SandboxSharedWorldSource.Prepare(()=>{SandboxDemoPlayBuilder.Build();EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);});
  }
  static void Prepare(bool enterPlay){
   if(preparing)return;
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出 Play。");
   preparing=true;
   try{
    // Existing machines only bind the saved prefab: no world regeneration or scene rewrite.
    if(SavedDemo){SandboxSharedWorldSource.RequireCache();BindSavedDemo();Finish(enterPlay);return;}
    if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
    Debug.Log("首次准备工业区演示：正在生成本机地图缓存。完成后继续 Play；不需要选择旧起点或两站版本。");
    EditorUtility.DisplayProgressBar("准备工业区演示","首次生成本机地图内容，已有缓存会复用。",.1f);
    // Original geography remains a generation input, never the default runtime fallback.
    SandboxSharedWorldSource.Prepare(()=>{
     SandboxDemoPlayBuilder.Build();BindSavedDemo();
     EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);Finish(enterPlay);
    });
   }catch(Exception e){Debug.LogException(e);}
   finally{preparing=false;EditorUtility.ClearProgressBar();}
  }
  static void Finish(bool enterPlay){
   if(!Ready)throw new InvalidOperationException("工业区演示准备未完成，已阻止进入旧起点。");
   if(enterPlay&&!string.IsNullOrEmpty(requestedScene)&&EditorSceneManager.GetActiveScene().path!=requestedScene)
    EditorSceneManager.OpenScene(requestedScene);
   requestedScene=null;
   Debug.Log("工业区演示已就绪：SandboxMap 直接 Play，从工业区站台等待发车。");
   if(enterPlay)resumePlay=true;
  }
  static void OnPlay(PlayModeStateChange state){
   if(state!=PlayModeStateChange.ExitingEditMode||preparing)return;
   var entry=Object.FindObjectOfType<SandboxSceneEntry>();
   bool intro=EditorSceneManager.GetActiveScene().name=="intro-cabin";
   if(!intro && (entry?entry.contentOverride:!Object.FindObjectOfType<Snowrail.Exploration.ExpeditionStationEntry>()))return;
   try{if(Ready)return;}
   catch(Exception e){
    // Exceptions in an editor callback do not themselves cancel the Play transition.
    needsPrepare=resumePlay=false;requestedScene=null;
    EditorApplication.isPlaying=false;
    Debug.LogError("两站地图校验失败，已取消 Play。请核对共享地图和配方；不会加载旧缓存。\n"+e.Message);
    return;
   }
   requestedScene=EditorSceneManager.GetActiveScene().path;
   // Cancel this transition before any Awake runs; prepare once and then resume Play.
   needsPrepare=true;EditorApplication.isPlaying=false;
  }
 }
}
