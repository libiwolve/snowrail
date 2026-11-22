using System;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Exploration;
using Snowrail.Interaction;
namespace Snowrail.Map.Regions {
 // The formal scene stays SandboxMap. Cached geography is content, never a second gameplay scene.
 [DefaultExecutionOrder(-1000)] public sealed class SandboxSceneEntry:MonoBehaviour {
  public const string ContentPath="SandboxLocalContent/World";
  static bool returnToCabinOnNextSandbox;
  public static void RequestCabinOnNextSandbox()=>returnToCabinOnNextSandbox=true;
  public static bool ConsumeCabinIntent(){bool value=returnToCabinOnNextSandbox;returnToCabinOnNextSandbox=false;return value;}
  public Transform tabletop;
  public UnityEngine.UI.Button startButton,stopButton;
  public GameObject disembarkButton;
  [Header("组员车窗视角")]
  [Tooltip("拖入组员控制的 Camera。沙盘仅设置右下窗口；留空按 Cabin 配置接 Evan 车厢视角，关闭 Cabin 后用占位镜头。")]
  public Camera windowCamera;
  public RegionAtlasJourney Journey{get;private set;}
  public bool CabinPrimary=>windowSlot!=null&&windowSlot.CabinPrimary;
  public event Action<bool> CabinFocusChanged;
  RegionAtlasView view;SandboxWindowCameraSlot windowSlot;Camera appliedWindow;bool deskLayoutApplied;
  InteractableTimeline doorTimeline;bool disembarking;bool doorBindWarned;float doorBindStart;
  public void SetWindowCamera(Camera camera){
   if(windowSlot!=null)windowSlot.Bind(camera);windowCamera=camera;appliedWindow=camera;
   var fallback=Journey?Journey.GetComponentInChildren<SandboxCabinView>():null;
   if(fallback)fallback.SetCameraOwnership(camera==fallback.Camera);
  }
  public void SetWindowCamera(Camera camera,bool sharedSky){
   if(camera){var environment=camera.GetComponent<SandboxWindowEnvironment>()??camera.gameObject.AddComponent<SandboxWindowEnvironment>();environment.sharedSky=sharedSky;environment.enabled=true;}
   SetWindowCamera(camera);
  }
  // Layout and input focus only. Both cameras and the journey keep updating.
  public void SetCabinPrimary(bool value){if(windowSlot==null||CabinPrimary==value)return;windowSlot.SetCabinPrimary(value);CabinFocusChanged?.Invoke(value);}
  public void TogglePrimaryView()=>SetCabinPrimary(!CabinPrimary);
  void OnGUI(){
   if(windowSlot==null||!view||view.EventTableOpen)return;
   var inset=windowSlot.InsetPixels;var rect=new Rect(inset.x,Screen.height-inset.yMax,inset.width,inset.height);
   int oldDepth=GUI.depth;GUI.depth=-1000;
   if(GUI.Button(rect,GUIContent.none,GUIStyle.none))TogglePrimaryView();
   GUI.Box(new Rect(rect.x,rect.y,rect.width,24),CabinPrimary?"沙盘 · 点击切回主画面":"车内 · 点击放大");
   GUI.depth=oldDepth;
  }
  void ApplyWindowCamera(){if(windowSlot!=null)SetWindowCamera(windowCamera);}
  void LateUpdate(){if(windowSlot!=null&&(appliedWindow!=windowCamera||!view.windowCamera))ApplyWindowCamera();}
  void Awake(){
   var prefab=Resources.Load<GameObject>(ContentPath);
   if(!prefab)throw new InvalidOperationException("缺少本机沙盘内容缓存。请运行 Snowrail/沙盘/安装正式入口；构建前也会检查此项。");
   var content=Instantiate(prefab);content.name="沙盘世界";
   Journey=content.GetComponentInChildren<RegionAtlasJourney>(true);
   view=content.GetComponentInChildren<RegionAtlasView>(true);
   if(!Journey||!view)throw new InvalidOperationException("沙盘内容缺少列车或相机。");
   view.keepMapInFrame=false;view.startInOverview=false;
   view.weatherVisibility=true;view.nearSize=3.5f;
   if(!view.windowCamera.GetComponent<AudioListener>())view.windowCamera.gameObject.AddComponent<AudioListener>();
   if(tabletop){var layout=Resources.Load<SandboxTabletopProfile>(SandboxTabletopProfile.ResourcePath);deskLayoutApplied=layout&&layout.Apply(tabletop);
    foreach(var t in tabletop.GetComponentsInChildren<Transform>())t.gameObject.layer=30;view.windowCamera.cullingMask&=~(1<<30);view.tabletopBounds=MeasureTabletop(tabletop);}
   if(startButton)startButton.onClick.AddListener(Drive);
   if(stopButton)stopButton.onClick.AddListener(Stop);
   windowSlot=new SandboxWindowCameraSlot(view);ApplyWindowCamera();
   if(!content.GetComponent<SandboxAtmosphere>())content.AddComponent<SandboxAtmosphere>();
   doorBindStart=Time.unscaledTime;
  }
  void Drive()=>Journey.SetDriving(true);
  void Stop()=>Journey.SetDriving(false);
  void Update(){
   if(disembarkButton&&Journey)disembarkButton.SetActive(Journey.IsStationary);
   BindDoorTimeline();
  }
  void OnDestroy(){
   if(doorTimeline!=null)doorTimeline.finished-=OnDoorTimelineFinished;
   windowSlot?.Dispose();
   if(startButton)startButton.onClick.RemoveListener(Drive);
   if(stopButton)stopButton.onClick.RemoveListener(Stop);
  }
  void Start(){
   SandboxCabinView.Install(this,Journey);
   SandboxDiscoveries.Install(this,Journey,view);
   var atmosphere=Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);
   if(tabletop&&atmosphere&&atmosphere.weatherInstrument)InstallWeatherInstrument(tabletop,atmosphere.weatherInstrument,!deskLayoutApplied);
   // Core owns scene identity, notification and UI lifecycle. Its same-scene branch does not reload.
   if(GameManager.Instance.State.CurrentScene!=GameSceneId.MainMap)Services.Director?.RequestSwitch(GameSceneId.MainMap,Color.black);
  }
  void BindDoorTimeline(){
   if(doorTimeline!=null||disembarking)return;
   var all=FindObjectsOfType<InteractableTimeline>(true);
   for(int i=0;i<all.Length;i++){
    if(!all[i]||all[i].gameObject.name!="maindoor")continue;
    doorTimeline=all[i];doorTimeline.finished+=OnDoorTimelineFinished;return;
   }
   if(!doorBindWarned&&Time.unscaledTime-doorBindStart>8f){
    doorBindWarned=true;
    Debug.LogWarning("[沙盘] 8 秒内没有找到 maindoor 的 InteractableTimeline，门下车动画不会触发。",this);
   }
  }
  void OnDoorTimelineFinished(InteractableTimeline _)=>TryDisembark();
  public bool TryDisembark(){
   if(disembarking)return false;
   if(!Journey||!Journey.world||Journey.cars==null||Journey.cars.Length==0||!Journey.cars[0]){
    Debug.LogError("[沙盘] 下车失败：沙盘列车尚未生成。",this);return false;
   }
   if(!Journey.IsStationary){
    Debug.LogWarning("[沙盘] 下车失败：列车还没有停稳。",this);return false;
   }
   int radius=ExpeditionDeparture.DefaultRadiusCells;
   float cellWidth=Mathf.Sqrt(3f)*Journey.world.Plan.hexRadius;
   float paperUnits=25.46f/Mathf.Max(1f,(2*radius+1)*cellWidth);
   // 优先从门的位置下车；车头中心可能落在陡坎/站台边缘，容易 GroundDiscontinuity。
   var landing=doorTimeline!=null?doorTimeline.transform.position:Journey.cars[0].position;
   AtlasExplorationBundle bundle=null;string error=null;
   try{
    if(!AtlasExplorationBundle.TryCapture(Journey.world,landing,radius,Vector2.zero,Vector2.up,
      paperUnits,ExpeditionDeparture.ContentRevision,Environment.TickCount&0x7FFFFFFF,out bundle,out error)){
     Debug.LogError("[沙盘] 下车失败：无法捕获地点上下文 —— "+error,this);return false;
    }
   }catch(Exception ex){
    Debug.LogError("[沙盘] 下车失败：地点上下文异常 —— "+ex.Message,this);return false;
   }
   if(bundle==null||bundle.context==null||!bundle.context.MapEntrySuitable){
    Debug.LogError("[沙盘] 下车失败：该地点不适合进入探险 —— "+
      (bundle!=null&&bundle.context!=null&&bundle.context.Area!=null?bundle.context.Area.Rejection:"缺少上下文"),this);
    return false;
   }
   disembarking=true;
   ExpeditionContextSlot.Set(bundle,landing,"sandbox-maindoor");
   Debug.Log("[沙盘] 下车上下文已捕获：world="+bundle.worldId+" area="+bundle.areaId+
     " landing="+landing.ToString("0.0")+" → 切换 ExpeditionDiorama。",this);
   var director=Services.Director;
   if(director==null){
    disembarking=false;
    ExpeditionContextSlot.Clear();
    Debug.LogError("[沙盘] 下车失败：SceneFlowManager 不可用。",this);return false;
   }
   director.RequestSwitch(GameSceneId.Exploration,Color.black);
   return true;
  }
  public static Bounds MeasureTabletop(Transform table){
   var renderers=table.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return default;
   var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
   var top=table.Find("台面")?.GetComponent<Renderer>();if(top)bounds.center=new Vector3(bounds.center.x,top.bounds.max.y,bounds.center.z);
   return bounds;
  }
  public static GameObject InstallWeatherInstrument(Transform table,GameObject prefab,bool legacyZUpPlaceholder=true){
   Transform original=null;foreach(var child in table.GetComponentsInChildren<Transform>(true))if(child.name=="WeatherBall"){original=child;break;}
   if(!original)return null;
   var instrument=Instantiate(prefab,original.parent,false);instrument.name="WeatherBall · 当前天气";
   instrument.transform.localPosition=original.localPosition;instrument.transform.localRotation=original.localRotation*(legacyZUpPlaceholder?Quaternion.Euler(-90,0,0):Quaternion.identity);instrument.transform.localScale=original.localScale;
   // The instrument is authored Z-up in Intro. Keep its sandbox footprint/scale but stand its base on the table.
   var foot=instrument.transform.Find("weather_ball_base")?.GetComponent<Renderer>();var tabletop=table.Find("台面")?.GetComponent<Renderer>();
   if(foot&&tabletop)instrument.transform.position+=Vector3.up*(tabletop.bounds.max.y-foot.bounds.min.y);
   // The sandbox prop has a different orientation from intro; local -Z must still fall vertically.
   var glass=instrument.transform.Find("weather_ball_glass")?.GetComponent<Renderer>();
   var motes=instrument.GetComponentInChildren<ParticleSystem>(true);
   if(glass&&motes){motes.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);motes.transform.position=glass.bounds.center+Vector3.up*glass.bounds.extents.y*.5f;
    var main=motes.main;main.scalingMode=ParticleSystemScalingMode.Hierarchy;}
   foreach(var child in instrument.GetComponentsInChildren<Transform>(true))child.gameObject.layer=30;
   original.gameObject.SetActive(false);
   var driver=instrument.GetComponent<Snowrail.Interior.WeatherBallDriver>();driver.UseGameWeather();driver.UseGameHour();return instrument;
  }
 }
}
