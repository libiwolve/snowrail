using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Core;
using Snowrail.Map.Regions;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions {
 // Preview cameras belong to a disposable editor rig. Never save a baked world in SandboxMap.
 [InitializeOnLoad] public static class SandboxCameraPreview {
  const string Menu="Snowrail/沙盘/预览沙盘与车窗", Key="Snowrail.SandboxCameraPreview";
  static GameObject rig;static RegionAtlasView view;static RegionAtlasJourney journey;
  static SandboxAtmosphere atmosphere;static SandboxCabinView cabin;static double lastSnow;
  static SandboxTablePreview table;
  static TrainRailSpline track;static RenderTexture frame;static SandboxAtmosphereProfile profile;
  static readonly string[] WeatherNames={"晴朗","小雪","暴雪","暴风雪","冰雹","冰雾","极光","月夜"};
  static float zoom=3.5f;
  static int cameraChoice=1;static WeatherType weather=WeatherType.LightSnow;static float hour=13,travel=4,position=-1;static double next;
  static bool Available=>!Application.isPlaying&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&
   SceneManager.GetActiveScene().path==PcgLocalSandbox.TemplatePath&&UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage()==null;
  static SandboxCameraPreview(){
   if(Application.isBatchMode)return;EditorApplication.update+=Tick;SceneView.duringSceneGui+=SceneGUI;
   AssemblyReloadEvents.beforeAssemblyReload+=Clear;EditorApplication.quitting+=Clear;
   EditorApplication.playModeStateChanged+=state=>Clear();EditorSceneManager.sceneClosing+=(s,x)=>{if(rig&&s==rig.scene)Clear();};
  }
  [MenuItem(Menu)] static void Open(){
   if(!Available){
    string reason=Application.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode?"请先退出 Play，再打开编辑预览。":
     EditorApplication.isCompiling?"Unity 正在编译，请完成后再打开预览。":
     UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage()!=null?"请先退出预制体编辑，回到 SandboxMap 场景。":
     "请先选择 Snowrail → 沙盘 → 打开当前沙盘，再打开预览。预览仅用于 SandboxMap 场景。";
    EditorUtility.DisplayDialog("沙盘预览暂不可用",reason,"知道了");return;
   }
   SessionState.SetBool(Key,true);Ensure();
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
   var setup=Resources.Load<SandboxTrainSetup>(SandboxTrainSetup.ResourcePath);
   if(setup){journey.spacing=setup.spacing;journey.bogieHalf=setup.bogieHalf;
    for(int i=0;i<journey.cars.Length&&i<setup.cars.Length;i++)if(setup.cars[i]!=null&&setup.cars[i].prefab){
     var visual=journey.cars[i].GetComponent<AtlasCarVisual>()??journey.cars[i].gameObject.AddComponent<AtlasCarVisual>();visual.Apply(setup.cars[i]);}}
   cabin=SandboxCabinView.CreatePreview(journey);
   if(cabin){var placeholder=view.windowCamera;placeholder.enabled=false;
    cabin.Camera.rect=placeholder.rect;cabin.Camera.depth=placeholder.depth;cabin.Camera.cullingMask&=~(1<<30);
    view.windowCamera=cabin.Camera;view.drivePlaceholderWindow=false;}
   view.mapCamera.enabled=true;view.windowCamera.enabled=true;
   view.mapCamera.targetDisplay=0;view.windowCamera.targetDisplay=0;
   // A designer can select either camera directly in the hierarchy, without expanding the map.
   view.mapCamera.transform.SetParent(rig.transform,true);view.windowCamera.transform.SetParent(rig.transform,true);
   view.mapCamera.name="预览 · 沙盘相机";view.windowCamera.name="预览 · 车窗相机";
   var world=journey.world;world.persist=false;world.useLocalVisibility=true;world.Initialize();
   var plan=world.Plan;var route=AtlasNetworkNavigation.Build(plan.railNetwork,Array.Empty<AtlasNetworkChoice>(),world.profile.routeRules.stopBeforeGap);
   // TrainRailTrack lifts the authoritative curve to rail top before placing the cars.
   track=new TrainRailSpline(route.points.Select(p=>p+Vector3.up*RailCurveContract.RailTopOffset).ToArray(),1,1,0,0,0);
   atmosphere=content.GetComponent<SandboxAtmosphere>();profile=atmosphere.profile;
   var entry=Object.FindObjectOfType<SandboxSceneEntry>();
   if(entry&&entry.tabletop){table=new SandboxTablePreview(rig.transform,entry.tabletop,profile.weatherInstrument);view.tabletopBounds=table.Bounds;}
   view.closeSize=profile.closeSize;
   frame=new RenderTexture(576,324,24){name="沙盘相机实时预览",hideFlags=HideFlags.HideAndDontSave};
   MarkPreview(rig);
   lastSnow=EditorApplication.timeSinceStartup;position=-1;RenderSelected();
  }
  static void UpdateView(){
   var world=journey.world;
   float radius=profile.Radius(world.Plan.hexRadius,weather);
   float start=journey.spacing*(journey.cars.Length-1)+journey.bogieHalf+1;
   float distance=Mathf.Min(start+travel,track.Length-1);
   if(!Mathf.Approximately(position,distance)){
    for(int i=0;i<journey.cars.Length;i++){
     float arc=track.Clamp(distance-i*journey.spacing);var front=track.PositionAt(track.Clamp(arc+journey.bogieHalf));var rear=track.PositionAt(track.Clamp(arc-journey.bogieHalf));
     // Same axle midpoint and slope as TrainConvoy.PlaceCar; no mover or file-backed route is started here.
     journey.cars[i].SetPositionAndRotation((front+rear)*.5f,Quaternion.LookRotation(front-rear));
     var bf=journey.cars[i].Find("Bogie_F");if(bf)bf.position=front;var br=journey.cars[i].Find("Bogie_R");if(br)br.position=rear;
    }
    // Sample the preview journey only, using exactly the same reveal rule. No live knowledge or disk writes.
    for(float arc=Mathf.Max(start,position);arc<=distance;arc+=.5f){var head=track.PositionAt(arc);var sampleCenter=(head+track.PositionAt(arc-(journey.cars.Length-1)*journey.spacing))*.5f;
     profile.RevealAroundTrain(world,sampleCenter,head,track.PositionAt(arc+.2f)-track.PositionAt(arc-.2f),radius);}
    position=distance;
   }
   var first=journey.cars[0];var center=(first.position+journey.cars[journey.cars.Length-1].position)*.5f;
   profile.RevealAroundTrain(world,center,first.position,first.forward,radius);
   // Moving the view to the table does not move the exploration sample above.
   center=Vector3.Lerp(center,view.tabletopBounds.center,Mathf.SmoothStep(0,1,Mathf.InverseLerp(view.MaximumSize*.5f,view.MaximumSize,zoom)));
   float pitch=Mathf.Lerp(42,76,Mathf.InverseLerp(profile.closeSize,view.MaximumSize,zoom));
   var rot=Quaternion.Euler(pitch,0,0);view.mapCamera.orthographicSize=zoom;view.mapCamera.transform.SetPositionAndRotation(center-rot*Vector3.forward*Mathf.Max(30,zoom*3),rot);
   view.mapCamera.farClipPlane=Mathf.Max(1000,zoom*8);
   if(cabin)cabin.UpdatePreviewPose();
   else{RegionAtlasView.WindowPose(first.position,first.rotation,out var eye,out var dir2);view.windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(dir2));}
   view.UpdateCartography();
   float transfer=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,.65f,view.Chart.Blend));
   view.mapCamera.transform.position+=Vector3.up*((view.Chart.PlaneHeight-center.y)*transfer);
   double now=EditorApplication.timeSinceStartup;float delta=Mathf.Clamp((float)(now-lastSnow),0,.2f);
   atmosphere.RefreshPreview(journey,view,hour,weather,delta);table?.Tick(weather,hour,delta);lastSnow=now;
  }
  static void Tick(){
   if(!Available){if(rig)Clear();return;}
   if(!SessionState.GetBool(Key,true)){if(rig)Clear();return;}
   if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+1.0/30;
   try{Ensure();if(!rig)return;var sv=SceneView.lastActiveSceneView;var focused=EditorWindow.focusedWindow;
    bool game=focused&&focused.GetType().Name=="GameView";
    if(game){UpdateView();EditorApplication.QueuePlayerLoopUpdate();focused.Repaint();}
    else if(sv&&(sv.hasFocus||focused==null)){if(SessionState.GetBool(Key,true))RenderSelected();else UpdateView();sv.Repaint();}
   }catch(Exception e){Clear();SessionState.SetBool(Key,false);Debug.LogException(e);}
  }
  static void RenderSelected(){
   UpdateView();var cam=cameraChoice==3&&table?.InstrumentCamera?table.InstrumentCamera:cameraChoice==1||cameraChoice==2?view.windowCamera:view.mapCamera;
   var target=cam.targetTexture;var rect=cam.rect;var pos=cam.transform.position;var rot=cam.transform.rotation;float fov=cam.fieldOfView;
   try{
    // Inspect the high sky outside the cabin, without altering Evan's runtime camera or anchor.
    if(cameraChoice==2){var direction=profile.nightSky?profile.nightSky.MoonDirection(0):new Vector3(.2f,.55f,1).normalized;
     cam.transform.SetPositionAndRotation(journey.cars[0].position+Vector3.up*4,Quaternion.LookRotation(direction));cam.fieldOfView=80;}
    cam.targetTexture=frame;cam.rect=new Rect(0,0,1,1);cam.Render();
   }finally{cam.targetTexture=target;cam.rect=rect;cam.transform.SetPositionAndRotation(pos,rot);cam.fieldOfView=fov;}
  }
  static void RefreshClouds(){
   if(!Available||!atmosphere)return;
   atmosphere.RebuildClouds();RenderSelected();
  }
  static void SceneGUI(SceneView sv){
   if(!Available)return;Handles.BeginGUI();
   GUILayout.BeginArea(new Rect(12,38,Mathf.Min(300,sv.position.width-24),326),EditorStyles.helpBox);
   if(!SessionState.GetBool(Key,true)){if(GUILayout.Button("显示沙盘相机预览"))Open();}
   else if(!view){EditorGUILayout.HelpBox("没有找到本机地图缓存。请使用 Snowrail → 沙盘 → 打开当前沙盘，完成加载后再预览。",MessageType.Info);}
   else{
    GUILayout.BeginHorizontal();GUILayout.Label("沙盘相机预览 · 编辑状态",EditorStyles.boldLabel);if(GUILayout.Button("收起",GUILayout.Width(48))){SessionState.SetBool(Key,false);Clear();}GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();int selected=GUILayout.Toolbar(cameraChoice,table?.InstrumentCamera?new[]{"沙盘","车窗","夜空","天气球"}:new[]{"沙盘","车窗","夜空"});
    if(selected!=cameraChoice){cameraChoice=selected;RenderSelected();}
    var w=(WeatherType)EditorGUILayout.Popup((int)weather,WeatherNames,GUILayout.Width(72));if(w!=weather){weather=w;RenderSelected();}GUILayout.EndHorizontal();
    var rect=GUILayoutUtility.GetRect(230,139,GUILayout.ExpandWidth(true));if(frame)GUI.DrawTexture(rect,frame,ScaleMode.ScaleToFit,false);
    GUILayout.BeginHorizontal();GUILayout.Label("时刻",GUILayout.Width(34));hour=GUILayout.HorizontalSlider(hour,0,23.99f);GUILayout.Label(Mathf.FloorToInt(hour).ToString("00")+":"+Mathf.FloorToInt(hour%1*60).ToString("00"),GUILayout.Width(42));GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();GUILayout.Label("试走",GUILayout.Width(34));travel=GUILayout.HorizontalSlider(travel,0,25);GUILayout.Label(travel.ToString("0")+" m",GUILayout.Width(36));GUILayout.EndHorizontal();
    GUILayout.BeginHorizontal();if(GUILayout.Button("微缩近景")){zoom=3.5f;cameraChoice=0;RenderSelected();}
    if(GUILayout.Button("行程纸图")){zoom=Resources.Load<SandboxChartProfile>(SandboxChartProfile.ResourcePath).paperOnly+2;cameraChoice=0;RenderSelected();}
    if(table!=null&&GUILayout.Button("整桌")){zoom=view.MaximumSize;cameraChoice=0;RenderSelected();}GUILayout.EndHorizontal();
    if(GUILayout.Button(new GUIContent("刷新云外观","重新读取云预制体与云池数量，保留当前试走位置、天气、时刻和探索记录。")))RefreshClouds();
    GUILayout.BeginHorizontal();
    if(GUILayout.Button("云与云影配置"))CurrentSandbox.ConfigureClouds();
    if(GUILayout.Button("风雪与视距配置"))CurrentSandbox.ConfigureAtmosphere();
    GUILayout.EndHorizontal();
   }
   GUILayout.EndArea();Handles.EndGUI();
  }
  static void MarkPreview(GameObject root){
   if(!root)return;
   foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t)t.gameObject.hideFlags=HideFlags.DontSave;
  }
  static void Clear(){table?.Dispose();table=null;if(view)view.ReleaseCartography();if(rig)foreach(var mesh in rig.GetComponentsInChildren<AtlasGeneratedMeshOwner>(true))mesh.Release();
   if(atmosphere)atmosphere.ReleasePresentation();atmosphere=null;if(frame){frame.Release();Object.DestroyImmediate(frame);}if(rig)Object.DestroyImmediate(rig);frame=null;rig=null;view=null;journey=null;track=null;cabin=null;}
 }
}
