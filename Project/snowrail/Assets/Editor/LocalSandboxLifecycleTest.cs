using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.ArtTools;
using Snowrail.Map.PCG;
[InitializeOnLoad]
public static class LocalSandboxLifecycleTest {
 const string Key="LocalSandboxTest.";
 static int frames;
 static LocalSandboxLifecycleTest(){if(SessionState.GetBool(Key+"running",false))Attach();}
 public static void Run(){
 try{
 var scene=EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);
 PcgLocalSandbox.BuildLocal(scene);
 EditorSceneManager.OpenScene(PcgLocalSandbox.LocalPath);
 SessionState.SetInt(Key+"meshes",Count());SessionState.SetInt(Key+"cycles",0);
 SessionState.SetInt(Key+"generations",0);SessionState.SetString(Key+"errors","");
 SessionState.SetFloat(Key+"started",(float)EditorApplication.timeSinceStartup);
 SessionState.SetBool(Key+"running",true);Attach();EditorApplication.isPlaying=true;
 }catch(Exception e){Finish(e.ToString());}
 }
 static void Attach(){EditorApplication.playModeStateChanged-=State;EditorApplication.playModeStateChanged+=State;EditorApplication.update-=Tick;EditorApplication.update+=Tick;Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;}
 static void Log(string message,string stack,LogType type){
 if(message.StartsWith("[PCG] 总装完成"))SessionState.SetInt(Key+"generations",SessionState.GetInt(Key+"generations",0)+1);
 if(type==LogType.Exception||type==LogType.Error||type==LogType.Assert)SessionState.SetString(Key+"errors",SessionState.GetString(Key+"errors","")+message+"\n");
 }
 static int Count(){
 var scene=SceneManager.GetActiveScene();var b=PcgSceneDeliveryTools.FindBootstrap(scene);
 if(!b.IsReady)throw new Exception("Missing persisted map");
 var scatter=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<HexTreeScatter>()).Single();
 if(scatter.generateOnLoad||scatter.transform.childCount==0)throw new Exception("Trees not persisted");
 var filters=b.GeneratedRoot.GetComponentsInChildren<MeshFilter>().Concat(scatter.GetComponentsInChildren<MeshFilter>()).ToArray();
 if(filters.Any(f=>!f.sharedMesh))throw new Exception("Missing mesh after save/Play");
 return filters.Length;
 }
 static void Check(){if(Count()!=SessionState.GetInt(Key+"meshes",-1))throw new Exception("Mesh count changed across Play");}
 static void State(PlayModeStateChange state){
 try{
 if(state==PlayModeStateChange.EnteredPlayMode){Check();frames=0;}
 if(state==PlayModeStateChange.EnteredEditMode){Check();int cycle=SessionState.GetInt(Key+"cycles",0)+1;SessionState.SetInt(Key+"cycles",cycle);
 EditorApplication.delayCall+=()=>{try{if(cycle<2)EditorApplication.isPlaying=true;else Complete();}catch(Exception e){Finish(e.ToString());}};
 }
 }catch(Exception e){Finish(e.ToString());}
 }
 static void Tick(){
 if(!SessionState.GetBool(Key+"running",false))return;
 if(EditorApplication.timeSinceStartup-SessionState.GetFloat(Key+"started",0)>240){Finish("Timeout");return;}
 if(EditorApplication.isPlaying&&!EditorApplication.isCompiling&&++frames==40)EditorApplication.isPlaying=false;
 }
 static void Complete(){
 Check();if(SessionState.GetInt(Key+"generations",0)!=0)throw new Exception("Map regenerated during Play");
 string errors=SessionState.GetString(Key+"errors","");if(errors.Length>0)throw new Exception(errors);
 PcgLocalSandbox.ExportTemplate();
 long localSize=new FileInfo(PcgLocalSandbox.LocalPath).Length;
 EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);
 if(PcgSceneDeliveryTools.FindBootstrap(SceneManager.GetActiveScene()).IsReady)throw new Exception("Export retained generated map");
 if(AssetDatabase.GetDependencies(PcgLocalSandbox.TemplatePath,true).Any(p=>p.StartsWith(PcgLocalSandbox.CacheFolder)))throw new Exception("Template references local cache"); if(new FileInfo(PcgLocalSandbox.TemplatePath).Length>10*1024*1024)throw new Exception("Template too large");
 EditorSceneManager.OpenScene(PcgLocalSandbox.LocalPath);Check();
 Finish(null,"localBytes="+localSize+"; templateBytes="+new FileInfo(PcgLocalSandbox.TemplatePath).Length+"; meshes="+Count());
 }
 static void Finish(string error,string detail=""){
 SessionState.SetBool(Key+"running",false);Directory.CreateDirectory("Library/SandboxDelivery");
 File.WriteAllText("Library/SandboxDelivery/local-lifecycle.txt",(error==null?"PASS: save/reopen, two Play enter/exit cycles without regeneration, meshes intact, lightweight export/local reopen. "+detail:error));
 EditorApplication.Exit(error==null?0:1);
 }
}

