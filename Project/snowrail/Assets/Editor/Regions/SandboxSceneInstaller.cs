using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions {
 // Source scene and meshes stay in the existing ignored geography cache. Only the entry is shared.
 public sealed class SandboxSceneInstaller:IPreprocessBuildWithReport {
  public const string Cache="Assets/Resources/SandboxLocalContent/World.prefab";
  public const string Profile="Assets/Resources/Sandbox/Atmosphere.asset";
  public static bool Ready=>File.Exists(Cache)&&Object.FindObjectOfType<SandboxSceneEntry>();
  public int callbackOrder=>0;
  public void OnPreprocessBuild(BuildReport report){
   if(!SandboxDefaultContentSetup.Ready){
    if(SandboxDefaultContentSetup.SavedDemo)SandboxDefaultContentSetup.BindSavedDemo();
    else throw new BuildFailedException("请先打开 SandboxMap 并点击 Play，完成工业区演示首次准备后再构建。");
   }
  }
  public static void Prepare(Action ready){if(File.Exists(Cache)){Open();ready?.Invoke();}else if(File.Exists(CurrentSandbox.Local+"/latest.txt")){Install();ready?.Invoke();}else CurrentSandbox.GenerateForEntry(()=>{Install();ready?.Invoke();});}
  public static void Open(){
   if(!File.Exists(Cache)){Prepare(null);return;}
   EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);
   if(!Object.FindObjectOfType<SandboxSceneEntry>())Install();
  }
  [MenuItem("Snowrail/沙盘/安装正式入口")]
  public static void Install(){
   if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
   if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   string backup="../../tmp/sandbox-atmosphere/entry-before-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity";
   Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(PcgLocalSandbox.TemplatePath,backup);
   if(!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("本机尚无统一网络地图，请先运行 Snowrail/沙盘/重新生成，再安装正式入口。");
   CurrentSandbox.Open();
   SaveCurrentWorldCache();
   var plan=JsonUtility.FromJson<RegionAtlasPlan>(AssetDatabase.LoadAssetAtPath<GameObject>(Cache).GetComponentInChildren<RegionAtlasWorld>(true).document.text);
   EditorSceneManager.OpenScene(PcgLocalSandbox.TemplatePath);
   var scene=EditorSceneManager.GetActiveScene();
   // Named obsolete map/camera roots only; preserve authored UI, audio and table props.
   string[] obsolete={"CabinShake","Directional Light","Manager","Hex_25_20","月光","[CabinShake]","GameObject","MapSystem","[PCG]","[列车]"};
   foreach(var root in scene.GetRootGameObjects())if(obsolete.Contains(root.name))Object.DestroyImmediate(root);
   var entry=Object.FindObjectOfType<SandboxSceneEntry>();if(!entry)entry=new GameObject("沙盘正式入口").AddComponent<SandboxSceneEntry>();
   var table=scene.GetRootGameObjects().FirstOrDefault(r=>r.name=="沙盘布设");
   if(table){entry.tabletop=table.transform;FitTable(table.transform,plan);}
   var canvas=scene.GetRootGameObjects().FirstOrDefault(r=>r.name=="Canvas");
   if(canvas){
    entry.startButton=canvas.transform.Find("start")?.GetComponent<Button>();entry.stopButton=canvas.transform.Find("stop")?.GetComponent<Button>();
    foreach(var button in new[]{entry.startButton,entry.stopButton})if(button){var so=new SerializedObject(button);so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls").ClearArray();so.ApplyModifiedPropertiesWithoutUndo();button.gameObject.SetActive(false);}
    // Existing IMGUI driving panel already provides inertia controls. Keep designer buttons for later UI integration.
    var disembark=canvas.GetComponentInChildren<Snowrail.UI.DisembarkButtonView>(true);if(disembark){if(disembark.transform.childCount>0)entry.disembarkButton=disembark.transform.GetChild(0).gameObject;Object.DestroyImmediate(disembark);}
   }
   AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("正式沙盘入口保存失败。");
   Debug.Log("SANDBOX_FORMAL_INSTALLED scene="+scene.name+" world="+plan.worldId);
  }
  public static void SaveCurrentWorldCache(bool updateWindowShapes=true){
   var scene=EditorSceneManager.GetActiveScene();var roots=scene.GetRootGameObjects();
   var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
   var holder=new GameObject("沙盘世界");foreach(var root in roots)root.transform.SetParent(holder.transform,true);
   world.useLocalVisibility=true;
   var view=holder.GetComponentInChildren<RegionAtlasView>();view.weatherVisibility=true;view.keepMapInFrame=false;
   var atmosphere=holder.AddComponent<SandboxAtmosphere>();
   var profile=AssetDatabase.LoadAssetAtPath<SandboxAtmosphereProfile>(Profile);
   if(!profile){profile=ScriptableObject.CreateInstance<SandboxAtmosphereProfile>();Directory.CreateDirectory(Path.GetDirectoryName(Profile));AssetDatabase.CreateAsset(profile,Profile);
    // These explicit source IDs approve lamps only at inhabited station approaches, never whole wilderness lines.
    var nodes=plan.railNetwork.nodes.Where(n=>plan.sites.Any(s=>s.id==n.siteId&&(s.scale=="Town"||s.scale=="City"||s.scale=="Village"))).Select(n=>n.id).ToArray();
    profile.maintainedEdgeIds=plan.railNetwork.edges.Where(e=>nodes.Contains(e.fromNodeId)||nodes.Contains(e.toNodeId)).Select(e=>e.id).ToArray();
   }
   if(updateWindowShapes){
    profile.visibilityShader=Shader.Find("Snowrail/SandboxVisibility");profile.particleShader=Shader.Find("Snowrail/SandboxSnow");profile.lampShader=Shader.Find("Universal Render Pipeline/Unlit");profile.cottageWindows=AssetDatabase.LoadAssetAtPath<AtlasCottageWearProfile>("Assets/Art/RegionAtlasV02/CottageWear/Settings.asset");profile.buildingWindows=AssetDatabase.LoadAssetAtPath<AtlasBuildingWearProfile>("Assets/Art/RegionAtlasV02/BuildingWear/Settings.asset");SandboxWindowBake.Build(profile,world.profile,plan);EditorUtility.SetDirty(profile);
   }
   profile.Validate();atmosphere.profile=profile;
   Directory.CreateDirectory(Path.GetDirectoryName(Cache));AssetDatabase.Refresh();
   SandboxForestCache.Refresh(world);
   if(!PrefabUtility.SaveAsPrefabAsset(holder,Cache))throw new IOException("沙盘本地缓存保存失败。");
  }
  static void FitTable(Transform table,RegionAtlasPlan plan){
   var top=table.Find("台面");if(!top)return;var renderers=top.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return;
   var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
   float factor=Mathf.Max((plan.Width*plan.regionColumns+100)/bounds.size.x,(plan.Depth*plan.regionRows+100)/bounds.size.z);
   table.localScale*=factor;
   bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
   float floor=Mathf.Min(-14,plan.nature.cells.Min(c=>c.bed)-4);
   table.position+=new Vector3(plan.Width*plan.regionColumns*.5f-bounds.center.x,floor-bounds.max.y,plan.Depth*plan.regionRows*.5f-bounds.center.z);
   string[] names={"WeatherBall","Clock","Lamp","Thermometer"};
   for(int i=0;i<names.Length;i++){var prop=table.Find(names[i]);if(!prop)continue;
    var rr=prop.GetComponentsInChildren<Renderer>();if(rr.Length==0)continue;var box=rr[0].bounds;foreach(var r in rr)box.Encapsulate(r.bounds);
    prop.localScale*=32/Mathf.Max(box.size.x,box.size.y,box.size.z);box=rr[0].bounds;foreach(var r in rr)box.Encapsulate(r.bounds);
    var destination=new Vector3(plan.Width*plan.regionColumns*(.2f+.2f*i),floor+1,plan.Depth*plan.regionRows+25);
    prop.position+=destination-new Vector3(box.center.x,box.min.y,box.center.z);
   }
  }
 }
}
