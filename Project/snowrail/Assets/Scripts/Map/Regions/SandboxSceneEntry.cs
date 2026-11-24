using System;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Exploration;
using Snowrail.Interaction;
using Snowrail.UI;
namespace Snowrail.Map.Regions {
 // The formal scene stays SandboxMap. Cached geography is content, never a second gameplay scene.
 [DefaultExecutionOrder(-1000)] public sealed class SandboxSceneEntry:MonoBehaviour {
  public const string ContentPath="SandboxLocalContent/World";
  [Tooltip("仅制作调试时覆盖内容。留空使用工业区起点的两站演示；场景身份仍为 SandboxMap。")]
  public GameObject contentOverride;
  static GameObject sessionContent;
  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
  static void ResetSessionContent(){sessionContent=null;returnToCabinOnNextSandbox=false;}
  static bool returnToCabinOnNextSandbox;
  public static void RequestCabinOnNextSandbox()=>returnToCabinOnNextSandbox=true;
  public static bool ConsumeCabinIntent(){bool value=returnToCabinOnNextSandbox;returnToCabinOnNextSandbox=false;return value;}
  public Transform tabletop;
  public UnityEngine.UI.Button startButton,stopButton;
  [Header("组员车窗视角")]
  [Tooltip("拖入组员控制的 Camera。沙盘仅设置右下窗口；留空按 Cabin 配置接 Evan 车厢视角，关闭 Cabin 后用占位镜头。")]
  public Camera windowCamera;
  public RegionAtlasJourney Journey{get;private set;}
  public bool CabinPrimary=>windowSlot!=null&&windowSlot.CabinPrimary;
  public event Action<bool> CabinFocusChanged;
  RegionAtlasView view;SandboxWindowCameraSlot windowSlot;Camera appliedWindow;bool deskLayoutApplied;bool externalCameraLayout;
  InteractableTimeline doorTimeline;bool disembarking;bool doorBindWarned;float doorBindStart;
  ExpeditionDeparture.PreparedDeparture _prepared;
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
  public void UseExternalCameraLayout(Camera camera){
   windowSlot?.Dispose();windowSlot=null;externalCameraLayout=true;
   var placeholder=view.windowCamera;
   if(placeholder&&placeholder!=camera){placeholder.enabled=false;var listener=placeholder.GetComponent<AudioListener>();if(listener)listener.enabled=false;}
   windowCamera=appliedWindow=camera;view.windowCamera=camera;view.drivePlaceholderWindow=false;
   var fallback=Journey?Journey.GetComponentInChildren<SandboxCabinView>():null;
   if(fallback)fallback.SetCameraOwnership(false);
  }
  void OnGUI(){
   if(externalCameraLayout)return;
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
   if(contentOverride)sessionContent=contentOverride;
   var prefab=sessionContent?sessionContent:SandboxDefaultContent.Load();
   if(!prefab)throw new InvalidOperationException("缺少工业区演示内容。请在编辑器打开 SandboxMap 并点击 Play，或运行 Snowrail/沙盘/准备工业区演示；构建前也会检查此项。");
   var content=Instantiate(prefab);content.name="沙盘世界";
   Journey=content.GetComponentInChildren<RegionAtlasJourney>(true);
   view=content.GetComponentInChildren<RegionAtlasView>(true);
   if(!Journey||!view)throw new InvalidOperationException("沙盘内容缺少列车或相机。");
   view.keepMapInFrame=false;view.startInOverview=false;
   view.weatherVisibility=true;view.nearSize=3.5f;
   var demo=Journey.GetComponent<SandboxDemoJourney>();
   if(demo){
    if(!demo.config||demo.config.initialMapSize<=0)throw new InvalidOperationException("两站演示缺少初始取景配置。");
    view.nearSize=demo.config.initialMapSize;
   }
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
   SandboxJourneyAudio.Install(this,Journey,view);
   SandboxDeskGeiger.Install(this,Journey,view);
   var atmosphere=Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);
   if(tabletop&&atmosphere&&atmosphere.weatherInstrument)InstallWeatherInstrument(tabletop,atmosphere.weatherInstrument,!deskLayoutApplied);
   if(tabletop)SandboxDeskAnimation.Install(tabletop,Resources.Load<SandboxTabletopProfile>(SandboxTabletopProfile.ResourcePath));
   // Core owns scene identity, notification and UI lifecycle. Its same-scene branch does not reload.
   if(GameManager.Instance.State.CurrentScene!=GameSceneId.MainMap)Services.Director?.RequestSwitch(GameSceneId.MainMap,Color.black);
  }
  void BindDoorTimeline(){
   if(doorTimeline!=null||disembarking)return;
   var all=FindObjectsOfType<InteractableTimeline>(true);
   for(int i=0;i<all.Length;i++){
    if(!all[i]||all[i].gameObject.name!="maindoor")continue;
    doorTimeline=all[i];
    var door=doorTimeline.GetComponent<SandboxDoorInteractable>();
    if(!door){
     doorTimeline.notShowOutline=true;
     Debug.LogError("[沙盘] maindoor 没有 SandboxDoorInteractable，门已禁用交互。请迁移 [列车] prefab 上的组件。",this);
     return;
    }
    door.Bind(this);
    doorTimeline.finished+=OnDoorTimelineFinished;return;
   }
   if(!doorBindWarned&&Time.unscaledTime-doorBindStart>8f){
    doorBindWarned=true;
    Debug.LogWarning("[沙盘] 8 秒内没有找到 maindoor 的 InteractableTimeline，门下车动画不会触发。",this);
   }
  }
  void OnDoorTimelineFinished(InteractableTimeline _){
   if(disembarking)return;
   if(!CommitDisembark(out string reason)){
    ShowPrompt("无法下车",reason);return;
   }
   var director=Services.Director;
   if(director==null){
    ShowPrompt("无法返回探险","场景切换服务不可用。");return;
   }
   director.RequestSwitch(GameSceneId.Exploration,Color.black);
  }
  public bool TryBeginDisembark(out string reason){
   reason=null;
   if(disembarking){reason="正在下车。";return false;}
   CancelDisembark();
   var director=Services.Director;
   if(director==null){reason="场景切换服务不可用。";return false;}
   if(director.IsTransitioning){reason="正在切换场景。";return false;}
   if(!Journey||!Journey.world||Journey.cars==null||Journey.cars.Length==0||!Journey.cars[0]){
    reason="沙盘列车尚未生成。";return false;
   }
   if(!Journey.IsStationary){reason="列车还没有停稳。";return false;}
   if(Journey.EventStopHeld){reason="当前事件还没结束。";return false;}
   if(Services.Events!=null&&Services.Events.InChain){reason="事件链还在进行中。";return false;}
   var landing=doorTimeline?doorTimeline.transform.position:Journey.cars[0].position;
   if(!ExpeditionDeparture.TryPrepare(landing,out _prepared,out reason))return false;
   return true;
  }
  public bool CommitDisembark(out string reason){
   reason=null;
   if(_prepared==null){reason="下车地点还没有准备好。";return false;}
   try{
    ExpeditionDeparture.Commit(_prepared);
    Journey.Remember();Journey.world.Save();
   }catch(Exception error){
    _prepared=null;
    reason="保存下车地点失败："+error.Message;return false;
   }
   _prepared=null;disembarking=true;return true;
  }
  public void CancelDisembark(){_prepared=null;}
  public void ShowDisembarkPrompt(string message)=>ShowPrompt("无法下车",message);
  void ShowPrompt(string title,string message){
   var prompt=FindObjectOfType<UiPromptWindowView>(true);
   if(prompt)prompt.Show(title,message);
   else Debug.LogWarning("[沙盘] "+title+"："+message,this);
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
   var driver=instrument.GetComponent<Snowrail.Interior.WeatherBallDriver>();driver.UseGameWeather();driver.UseGameHour();
   if(Application.isPlaying)instrument.AddComponent<SandboxWeatherGlow>().Initialize(Mathf.Abs(prefab.transform.lossyScale.x));
   return instrument;
  }
 }
}
