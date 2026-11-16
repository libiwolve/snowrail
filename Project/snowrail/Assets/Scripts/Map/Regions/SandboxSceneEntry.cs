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
  public RegionAtlasJourney Journey{get;private set;}
  void Awake(){
   var prefab=Resources.Load<GameObject>(ContentPath);
   if(!prefab)throw new InvalidOperationException("缺少本机沙盘内容缓存。请运行 Snowrail/沙盘/安装正式入口；构建前也会检查此项。");
   var content=Instantiate(prefab);content.name="沙盘世界";
   Journey=content.GetComponentInChildren<RegionAtlasJourney>(true);
   var view=content.GetComponentInChildren<RegionAtlasView>(true);
   if(!Journey||!view)throw new InvalidOperationException("沙盘内容缺少列车或相机。");
   view.keepMapInFrame=false;view.startInOverview=false;
   view.weatherVisibility=true;view.nearSize=7;
   if(!view.windowCamera.GetComponent<AudioListener>())view.windowCamera.gameObject.AddComponent<AudioListener>();
   if(tabletop){foreach(var t in tabletop.GetComponentsInChildren<Transform>())t.gameObject.layer=30;view.windowCamera.cullingMask&=~(1<<30);var renderers=tabletop.GetComponentsInChildren<Renderer>();if(renderers.Length>0){var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);var top=tabletop.Find("台面")?.GetComponent<Renderer>();if(top)bounds.center=new Vector3(bounds.center.x,top.bounds.max.y,bounds.center.z);view.tabletopBounds=bounds;}}
   if(startButton)startButton.onClick.AddListener(Drive);
   if(stopButton)stopButton.onClick.AddListener(Stop);
   if(!content.GetComponent<SandboxAtmosphere>())content.AddComponent<SandboxAtmosphere>();
  }
  void Drive()=>Journey.SetDriving(true);
  void Stop()=>Journey.SetDriving(false);
  void Update(){if(disembarkButton&&Journey)disembarkButton.SetActive(Journey.IsStationary);}
  void OnDestroy(){if(startButton)startButton.onClick.RemoveListener(Drive);if(stopButton)stopButton.onClick.RemoveListener(Stop);}
  void Start(){
   // Core owns scene identity, notification and UI lifecycle. Its same-scene branch does not reload.
   if(GameManager.Instance.State.CurrentScene!=GameSceneId.MainMap)Services.Director?.RequestSwitch(GameSceneId.MainMap,Color.black);
  }
 }
}
