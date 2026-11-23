using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions {
 public static class SandboxDemoPreview {
  const string Local="Assets/LocalSandboxDemo";
  const string Evidence="../../tmp/demo-route-build-20261120";
  [MenuItem("Snowrail/沙盘/两站演示/生成绕坑与湖岸局部预览")]
  public static void Build(){
   if(Application.isPlaying)throw new InvalidOperationException("请先退出 Play。");
   if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   Directory.CreateDirectory(Evidence);
   var config=AssetDatabase.LoadAssetAtPath<SandboxDemoRouteProfile>(SandboxDemoRouteProfile.AssetPath);
   if(!config){config=ScriptableObject.CreateInstance<SandboxDemoRouteProfile>();AssetDatabase.CreateAsset(config,SandboxDemoRouteProfile.AssetPath);AssetDatabase.SaveAssets();}
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(SandboxSceneInstaller.Cache);if(!prefab)throw new InvalidOperationException("缺少本机原沙盘缓存。");
   var original=prefab.GetComponentInChildren<RegionAtlasWorld>(true);string source=original.document.text;string profilePath=AssetDatabase.GetAssetPath(original.profile);
   var plan=SandboxDemoRouteBuilder.Build(JsonUtility.FromJson<RegionAtlasPlan>(source),original.profile,config);
   if(source!=original.document.text)throw new InvalidOperationException("源数据被修改。");
   Directory.CreateDirectory(Local+"/Meshes");AssetDatabase.Refresh();
   File.WriteAllText(Local+"/Atlas.json",JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(Local+"/Atlas.json");
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   // NewScene unloads dependencies not held by a scene; reacquire the asset graph afterwards.
   var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(profilePath);
   var root=new GameObject("两站演示 · 局部地形预览（非正式开局）");
   var field=new RegionAtlasField(plan,profile);int region=plan.impacts.Single(i=>i.id==config.impactId).regionIndex;
   foreach(int index in new[]{region,region+1}){
    var regionRoot=new GameObject(plan.regions[index].id);regionRoot.transform.SetParent(root.transform,false);
    var data=field.Generate(index);var build=RegionAtlasVisuals.Build(plan,profile,data,field,regionRoot.transform);while(build.MoveNext()){}
   }
   int meshCount=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
    var filter=owner.GetComponent<MeshFilter>();var mesh=filter.sharedMesh;string path=Local+"/Meshes/"+meshCount+++".asset";
    var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);filter.sharedMesh=old;EditorUtility.SetDirty(old);}else AssetDatabase.CreateAsset(mesh,path);owner.transient=false;
   }
   var sun=new GameObject("预览日光").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.05f;sun.shadows=LightShadows.Soft;sun.transform.rotation=Quaternion.Euler(48,-35,0);
   RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.63f,.70f,.76f);RenderSettings.fog=false;
   var camera=new GameObject("局部预览相机").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.nearClipPlane=.1f;camera.farClipPlane=1500;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.35f,.42f,.47f);
   Frame(camera,new Vector3(131.6f,30,250),75);Capture(camera,Evidence+"/crater.png");
   var fish=plan.iceFishing.Single(f=>f.id==SandboxDemoRouteBuilder.FishingId);Frame(camera,fish.position,8);Capture(camera,Evidence+"/lake.png");
   Frame(camera,new Vector3(131.6f,30,250),75);
   AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),Local+"/Preview.unity");
   var route=plan.railNetwork.edges.Single(e=>e.id==SandboxDemoRouteBuilder.EdgeId);float maxGrade=0,minRadius=float.PositiveInfinity;
   for(int i=1;i<route.points.Length;i++)maxGrade=Mathf.Max(maxGrade,Mathf.Abs(route.points[i].y-route.points[i-1].y)/Mathf.Max(.0001f,SandboxDemoRouteBuilder.Flat(route.points[i],route.points[i-1])));
   minRadius=SandboxDemoRailCurve.MinimumRadius(route.points);
   File.WriteAllText(Evidence+"/result.txt",$"GENERATED world={plan.worldId} region={region} meshes={meshCount}\nrouteLength={RegionAtlasPlan.Length(route.points)} maxGrade={maxGrade} estimatedMinRadius={minRadius}\nscene={Local}/Preview.unity\nSource cache unchanged. Local preview only; not a driving or gameplay-loop acceptance.\n");
  }
  public static void Run(){try{Build();EditorApplication.Exit(0);}catch(Exception e){Directory.CreateDirectory(Evidence);File.WriteAllText(Evidence+"/FAIL.txt",e.ToString());EditorApplication.Exit(1);}}
  static void Frame(Camera c,Vector3 center,float size){c.orthographicSize=size;c.transform.rotation=Quaternion.Euler(58,0,0);c.transform.position=center-c.transform.forward*Mathf.Max(100,size*3);}
  static void Capture(Camera c,string path){var rt=new RenderTexture(1440,900,24);var tex=new Texture2D(1440,900,TextureFormat.RGB24,false);var active=RenderTexture.active;c.targetTexture=rt;c.aspect=1.6f;c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1440,900),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());c.targetTexture=null;RenderTexture.active=active;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);}
 }
}
