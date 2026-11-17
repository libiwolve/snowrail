using System;
using UnityEngine;
using Snowrail.Core;
namespace Snowrail.Map.Regions {
 // The formal scene stays SandboxMap. Cached geography is content, never a second gameplay scene.
 [DefaultExecutionOrder(-1000)] public sealed class SandboxSceneEntry:MonoBehaviour {
  public const string ContentPath="SandboxLocalContent/World";
  public Transform tabletop;
  public UnityEngine.UI.Button startButton,stopButton;
  public GameObject disembarkButton;
  [Header("组员车窗视角")]
  [Tooltip("拖入组员控制的 Camera。沙盘仅设置右下窗口，不改其位置、朝向、镜头或近远裁面；留空使用占位镜头。")]
  public Camera windowCamera;
  public RegionAtlasJourney Journey{get;private set;}
  RegionAtlasView view;SandboxWindowCameraSlot windowSlot;Camera appliedWindow;
  public void SetWindowCamera(Camera camera){if(windowSlot!=null)windowSlot.Bind(camera);windowCamera=camera;appliedWindow=camera;}
  void ApplyWindowCamera(){if(windowSlot==null)return;windowSlot.Bind(windowCamera);appliedWindow=windowCamera;}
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
   if(tabletop){foreach(var t in tabletop.GetComponentsInChildren<Transform>())t.gameObject.layer=30;view.windowCamera.cullingMask&=~(1<<30);var renderers=tabletop.GetComponentsInChildren<Renderer>();if(renderers.Length>0){var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);var top=tabletop.Find("台面")?.GetComponent<Renderer>();if(top)bounds.center=new Vector3(bounds.center.x,top.bounds.max.y,bounds.center.z);view.tabletopBounds=bounds;}}
   if(startButton)startButton.onClick.AddListener(Drive);
   if(stopButton)stopButton.onClick.AddListener(Stop);
   windowSlot=new SandboxWindowCameraSlot(view);ApplyWindowCamera();
   if(!content.GetComponent<SandboxAtmosphere>())content.AddComponent<SandboxAtmosphere>();
  }
  void Drive()=>Journey.SetDriving(true);
  void Stop()=>Journey.SetDriving(false);
  void Update(){if(disembarkButton&&Journey)disembarkButton.SetActive(Journey.IsStationary);}
  void OnDestroy(){windowSlot?.Dispose();if(startButton)startButton.onClick.RemoveListener(Drive);if(stopButton)stopButton.onClick.RemoveListener(Stop);}
  void Start(){
   var atmosphere=Resources.Load<SandboxAtmosphereProfile>(SandboxAtmosphereProfile.ResourcePath);
   if(tabletop&&atmosphere&&atmosphere.weatherInstrument)InstallWeatherInstrument(tabletop,atmosphere.weatherInstrument);
   // Core owns scene identity, notification and UI lifecycle. Its same-scene branch does not reload.
   if(GameManager.Instance.State.CurrentScene!=GameSceneId.MainMap)Services.Director?.RequestSwitch(GameSceneId.MainMap,Color.black);
  }
  public static GameObject InstallWeatherInstrument(Transform table,GameObject prefab){
   Transform original=null;foreach(var child in table.GetComponentsInChildren<Transform>(true))if(child.name=="WeatherBall"){original=child;break;}
   if(!original)return null;
   var instrument=Instantiate(prefab,original.parent,false);instrument.name="WeatherBall · 当前天气";
   instrument.transform.localPosition=original.localPosition;instrument.transform.localRotation=original.localRotation;instrument.transform.localScale=original.localScale;
   // The sandbox prop has a different orientation from intro; local -Z must still fall vertically.
   var glass=instrument.transform.Find("weather_ball_glass")?.GetComponent<Renderer>();
   var motes=instrument.GetComponentInChildren<ParticleSystem>(true);
   if(glass&&motes){motes.transform.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward);motes.transform.position=glass.bounds.center+Vector3.up*glass.bounds.extents.y*.5f;}
   foreach(var child in instrument.GetComponentsInChildren<Transform>(true))child.gameObject.layer=30;
   original.gameObject.SetActive(false);
   var driver=instrument.GetComponent<Snowrail.Interior.WeatherBallDriver>();driver.UseGameWeather();driver.UseGameHour();return instrument;
  }
 }
}
