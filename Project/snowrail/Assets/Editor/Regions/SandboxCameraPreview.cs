using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Core;
using Snowrail.Intro;
using Snowrail.Map.Regions;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions {
 // The two real preview cameras belong to a disposable editor rig. Never save a baked world in SandboxMap.
 [InitializeOnLoad] public static class SandboxCameraPreview {
  const string Menu="Snowrail/沙盘/预览沙盘与车窗", Key="Snowrail.SandboxCameraPreview";
  static GameObject rig;static RegionAtlasView view;static RegionAtlasJourney journey;
  static SandboxLocalSnow snow;static double lastSnow;
  static SandboxWeatherView mapFog,windowFog;static TrainRailSpline track;static RenderTexture frame;static SandboxAtmosphereProfile profile;
  static readonly string[] WeatherNames={"晴朗","小雪","暴雪","暴风雪","冰雹","冰雾","极光","月夜"};
  static float zoom=3.5f;
  static bool window=true;static WeatherType weather=WeatherType.LightSnow;static float travel=4,position=-1,floor;static double next;
  static bool Available=>!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&
   SceneManager.GetActiveScene().path==PcgLocalSandbox.TemplatePath&&UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage()==null;
  static SandboxCameraPreview(){
   if(Application.isBatchMode)return;EditorApplication.update+=Tick;SceneView.duringSceneGui+=SceneGUI;
   AssemblyReloadEvents.beforeAssemblyReload+=Clear;EditorApplication.quitting+=Clear;
   EditorApplication.playModeStateChanged+=state=>Clear();EditorSceneManager.sceneClosing+=(s,x)=>{if(rig&&s==rig.scene)Clear();};
  }
  [MenuItem(Menu)] static void Open(){if(!Available)return;SessionState.SetBool(Key,true);Ensure();
   var sv=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();sv.Show();sv.Focus();if(view)sv.LookAt(journey.cars[0].position,view.mapCamera.transform.rotation,9);}
  static void Ensure(){
   if(rig||!Available)return;
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(SandboxSceneInstaller.Cache);if(!prefab)return;
   rig=new GameObject("沙盘相机预览（仅编辑器）"){hideFlags=HideFlags.DontSave};
   var content=Object.Instantiate(prefab,rig.transform,false);content.name="本机地图";
   // Cameras also feed Game in edit mode; gameplay scripts and audio stay disabled.
   foreach(var script in content.GetComponentsInChildren<MonoBehaviour>(true))if(script)script.enabled=false;
   foreach(var listener in content.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
   view=content.GetComponentInChildren<RegionAtlasView>();journey=view.journey;
   view.mapCamera.enabled=true;view.windowCamera.enabled=true;
   view.mapCamera.targetDisplay=0;view.windowCamera.targetDisplay=0;
   // A designer can select either camera directly in the hierarchy, without expanding the map.
   view.mapCamera.transform.SetParent(rig.transform,true);view.windowCamera.transform.SetParent(rig.transform,true);
   view.mapCamera.name="预览 · 沙盘相机";view.windowCamera.name="预览 · 车窗相机";
   var world=journey.world;world.persist=false;world.useLocalVisibility=true;world.Initialize();
   var plan=world.Plan;var route=AtlasNetworkNavigation.Build(plan.railNetwork,Array.Empty<AtlasNetworkChoice>(),world.profile.routeRules.stopBeforeGap);
   track=new TrainRailSpline(route.points,1,1,0,0,0);floor=Mathf.Min(-12,plan.nature.cells.Min(c=>c.bed-2));
   profile=content.GetComponent<SandboxAtmosphere>().profile;
   mapFog=new SandboxWeatherView(view.mapCamera,profile,world,false);windowFog=new SandboxWeatherView(view.windowCamera,profile,world,true);
   frame=new RenderTexture(576,324,24){name="沙盘相机实时预览",hideFlags=HideFlags.HideAndDontSave};
   snow=new SandboxLocalSnow(rig.transform,profile,view.mapCamera,view.windowCamera,world);lastSnow=EditorApplication.timeSinceStartup;position=-1;RenderSelected();
  }
  static void UpdateView(){
   var world=journey.world;
   float radius=profile.Radius(world.Plan.hexRadius,weather);
   float start=journey.spacing*(journey.cars.Length-1)+journey.bogieHalf+1;
   float distance=Mathf.Min(start+travel,track.Length-1);
   if(!Mathf.Approximately(position,distance)){
    for(int i=0;i<journey.cars.Length;i++){
     float arc=distance-i*journey.spacing;var dir=track.PositionAt(arc+journey.bogieHalf)-track.PositionAt(arc-journey.bogieHalf);
     journey.cars[i].SetPositionAndRotation(track.PositionAt(arc),Quaternion.LookRotation(dir));
    }
    // Sample the preview journey only, using exactly the same reveal rule. No live knowledge or disk writes.
    for(float arc=Mathf.Max(start,position);arc<=distance;arc+=.5f)world.Reveal((track.PositionAt(arc)+track.PositionAt(arc-(journey.cars.Length-1)*journey.spacing))*.5f,radius);
    position=distance;
   }
   var first=journey.cars[0];var center=(first.position+journey.cars[journey.cars.Length-1].position)*.5f;
   world.Reveal(center,radius);
   var rot=Quaternion.Euler(45,0,0);view.mapCamera.orthographicSize=zoom;view.mapCamera.transform.SetPositionAndRotation(center-rot*Vector3.forward*Mathf.Max(40,zoom*3),rot);
   RegionAtlasView.WindowPose(first.position,first.rotation,out var eye,out var dir2);view.windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(dir2));
   var haze=SandboxAtmosphere.HazeAt(profile,IntroLightingProfile.Evaluate(13),0);
   view.mapCamera.backgroundColor=view.windowCamera.backgroundColor=haze;
   mapFog.SetWeather(center,radius,haze,floor,weather);windowFog.SetWeather(center,radius,haze,floor,weather);
   view.UpdateCartography();
   view.Chart?.SetWeather(weather);
   double now=EditorApplication.timeSinceStartup;snow.SetWeather(center,first.forward,weather,0,Mathf.Clamp((float)(now-lastSnow),0,.2f));lastSnow=now;
  }
  static void Tick(){
   if(!Available){if(rig)Clear();return;}
   if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1.0/30;
   try{Ensure();if(!rig)return;var sv=SceneView.lastActiveSceneView;var focused=EditorWindow.focusedWindow;
    bool game=focused&&focused.GetType().Name=="GameView";
    if(game){UpdateView();EditorApplication.QueuePlayerLoopUpdate();focused.Repaint();}
    else if(sv&&(sv.hasFocus||focused==null)){if(SessionState.GetBool(Key,true))RenderSelected();else UpdateView();sv.Repaint();}
   }catch(Exception e){Clear();SessionState.SetBool(Key,false);Debug.LogException(e);}
  }
  static void RenderSelected(){
   UpdateView();var cam=window?view.windowCamera:view.mapCamera;var target=cam.targetTexture;var rect=cam.rect;
   try{cam.targetTexture=frame;cam.rect=new Rect(0,0,1,1);cam.Render();}finally{cam.targetTexture=target;cam.rect=rect;}
  }
  static void SceneGUI(SceneView sv){
   if(!Available)return;Handles.BeginGUI();
   GUILayout.BeginArea(new Rect(12,38,Mathf.Min(300,sv.position.width-24),246),EditorStyles.helpBox);
   if(!SessionState.GetBool(Key,true)){if(GUILayout.Button("显示沙盘相机预览"))Open();}
   else if(!view){GUILayout.Label("沙盘预览：等待本机地图缓存");}
   else{
    GUILayout.BeginHorizontal();GUILayout.Label("沙盘相机预览 · 编辑状态",EditorStyles.boldLabel);if(GUILayout.Button("收起",GUILayout.Width(48))){SessionState.SetBool(Key,false);}GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();if(GUILayout.Toggle(!window,"沙盘",EditorStyles.miniButtonLeft)&&window){window=false;Selection.activeGameObject=view.mapCamera.gameObject;RenderSelected();}
    if(GUILayout.Toggle(window,"车窗",EditorStyles.miniButtonRight)&&!window){window=true;Selection.activeGameObject=view.windowCamera.gameObject;RenderSelected();}
    var w=(WeatherType)EditorGUILayout.Popup((int)weather,WeatherNames,GUILayout.Width(72));if(w!=weather){weather=w;RenderSelected();}GUILayout.EndHorizontal();
    var rect=GUILayoutUtility.GetRect(230,139,GUILayout.ExpandWidth(true));if(frame)GUI.DrawTexture(rect,frame,ScaleMode.ScaleToFit,false);
    GUILayout.BeginHorizontal();GUILayout.Label("试走",GUILayout.Width(34));travel=GUILayout.HorizontalSlider(travel,0,25);GUILayout.Label(travel.ToString("0")+" m",GUILayout.Width(36));GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();if(GUILayout.Button("微缩近景")){zoom=3.5f;window=false;RenderSelected();}
    if(GUILayout.Button("行程纸图")){zoom=24;window=false;RenderSelected();}GUILayout.EndHorizontal();
   }
   GUILayout.EndArea();Handles.EndGUI();
  }
  static void Clear(){snow?.Dispose();snow=null;mapFog?.Dispose();windowFog?.Dispose();mapFog=windowFog=null;if(frame){frame.Release();Object.DestroyImmediate(frame);}if(rig)Object.DestroyImmediate(rig);frame=null;rig=null;view=null;journey=null;track=null;}
 }
}
