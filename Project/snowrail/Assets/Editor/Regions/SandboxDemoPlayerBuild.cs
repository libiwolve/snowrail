using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Regions;
using Snowrail.Core;

namespace Snowrail.ArtTools.Regions {
 // Select demo content only in Unity's build copy of the registered SandboxMap scene.
 public sealed class SandboxDemoPlayerBuild:IProcessSceneWithReport {
  const string OutputKey="Snowrail.TwoStationBuild.Output",CountKey="Snowrail.TwoStationBuild.SceneCount";
  public int callbackOrder=>1000;

  [MenuItem("Snowrail/沙盘/两站演示/导出Windows演示（从Intro开始）")]
  static void Export(){
   ValidateEditor();
   var scenes=OpeningScenes(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray());
   string path=EditorUtility.SaveFilePanel("导出两站演示", "", "SnowrailDemo", "exe");
   if(string.IsNullOrEmpty(path))return;
   Build(path,scenes);
  }

  // Reorder the build copy only. Keep the team's other enabled scenes and settings intact.
  public static string[] OpeningScenes(string[] scenes){
   ValidateScenes(scenes);
   string opening=null;
   foreach(var id in new[]{GameSceneId.IntroCabin,GameSceneId.Exploration,GameSceneId.MainMap,GameSceneId.InteriorCutaway}){
    if(!GameSceneCatalog.TryGetSceneName(id,out var name))throw new BuildFailedException("演示场景尚未登记："+id);
    var matches=scenes.Where(s=>Path.GetFileNameWithoutExtension(s)==name).ToArray();
    if(matches.Length!=1)throw new BuildFailedException("演示需要启用且唯一的场景："+name+"。请检查Build Settings。");
    if(id==GameSceneId.IntroCabin)opening=matches[0];
   }
   return new[]{opening}.Concat(scenes.Where(s=>s!=opening)).ToArray();
  }

  // Existing team build automation can pass its complete scene list here.
  public static BuildReport Build(string output,string[] scenes){
   ValidateEditor();ValidateScenes(scenes);LoadContent();
   if(string.IsNullOrEmpty(output)||!output.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new BuildFailedException("请选择Windows .exe输出路径。");
   output=Path.GetFullPath(output);
   string project=Path.GetFullPath(".")+Path.DirectorySeparatorChar;
   if(output.StartsWith(Path.Combine(project,"Assets")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new BuildFailedException("运行程序不能导出到Assets中。");
   Directory.CreateDirectory(Path.GetDirectoryName(output));
   string before=SceneHash(),settings=SceneList();
   SessionState.SetString(OutputKey,output);SessionState.SetInt(CountKey,0);
   try{
    var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.CompressWithLz4});
    if(report.summary.result!=BuildResult.Succeeded)throw new BuildFailedException("两站演示导出失败，请查看Build Report。");
    if(SessionState.GetInt(CountKey,0)!=1)throw new BuildFailedException("构建未恰好处理一次正式SandboxMap，不能确认两站内容。");
    if(before!=SceneHash()||settings!=SceneList())throw new BuildFailedException("构建期间正式场景或构建列表发生变化，请检查并保留自己的编辑。");
    Debug.Log("两站内容已写入构建副本；正式SandboxMap和构建列表保持。仍需在运行程序中验证完整演示流程。");
    return report;
   }finally{SessionState.EraseString(OutputKey);SessionState.EraseInt(CountKey);}
  }

  public void OnProcessScene(Scene scene,BuildReport report){
   if(report==null||!BuildPipeline.isBuildingPlayer||scene.path!=PcgLocalSandbox.TemplatePath)return;
   string selected=SessionState.GetString(OutputKey,"");
   if(string.IsNullOrEmpty(selected))return;
   if(string.IsNullOrEmpty(report.summary.outputPath)||!string.Equals(Path.GetFullPath(report.summary.outputPath),selected,StringComparison.OrdinalIgnoreCase))throw new BuildFailedException("两站内容选择与当前构建输出不匹配。");
   ApplyContent(scene,LoadContent());
   SessionState.SetInt(CountKey,SessionState.GetInt(CountKey,0)+1);
  }

  static void ValidateEditor(){
   if(EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer)throw new BuildFailedException("请先结束Play或当前构建。");
   if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64)throw new BuildFailedException("请在团队构建设置中选择Windows 64位；本入口不切换项目平台。");
   for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new BuildFailedException("请先保存或自行处理未保存的场景，再导出演示。");
   if(!string.IsNullOrEmpty(SessionState.GetString(OutputKey,"")))throw new BuildFailedException("两站构建上下文尚未释放。");
  }
  static void ValidateScenes(string[] scenes){
   if(scenes==null||scenes.Length==0||scenes.Any(s=>string.IsNullOrEmpty(s)||!File.Exists(s))||scenes.Distinct().Count()!=scenes.Length)throw new BuildFailedException("构建场景列表为空、重复或包含缺失文件。");
   if(scenes.Count(s=>s==PcgLocalSandbox.TemplatePath)!=1)throw new BuildFailedException("构建场景列表必须包含一次正式SandboxMap。");
  }
  static GameObject LoadContent(){
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(SandboxDemoPlayBuilder.Content);
   var demo=prefab?prefab.GetComponentInChildren<SandboxDemoJourney>(true):null;
   if(!demo||!demo.config||!demo.journey||!demo.journey.world||!demo.journey.world.document||!demo.journey.world.profile)throw new BuildFailedException("缺少完整的两站内容。请先生成可行车内容；已有缓存无需重新生成。");
   return prefab;
  }
  static void ApplyContent(Scene scene,GameObject content){
   var entries=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<SandboxSceneEntry>(true)).ToArray();
   if(entries.Length!=1)throw new BuildFailedException("正式SandboxMap必须有且只有一个沙盘入口。");
   entries[0].contentOverride=content;
  }
  static string SceneList()=>string.Join("\n",EditorBuildSettings.scenes.Select(s=>s.path+"|"+s.enabled));
  static string SceneHash(){using(var file=File.OpenRead(PcgLocalSandbox.TemplatePath))using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(file));}
 }
}
