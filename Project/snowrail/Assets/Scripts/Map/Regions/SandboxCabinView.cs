using System.Linq;
using UnityEngine;
using Snowrail.CameraSystem;
using Snowrail.Facilities;
namespace Snowrail.Map.Regions {
 // Adapter for Evan's unchanged camera driver. The supplied external-camera slot still takes precedence.
 [DefaultExecutionOrder(150)] public sealed class SandboxCabinView:MonoBehaviour {
  public SandboxCabinProfile profile;
  public Transform Cabin{get;private set;}
  public Camera Camera{get;private set;}
  RegionAtlasJourney journey;SandboxSceneEntry entry;CameraModeSwitcher driver;
  Transform eye;
  public static SandboxCabinView Install(SandboxSceneEntry entry,RegionAtlasJourney journey){
   var profile=Resources.Load<SandboxCabinProfile>(SandboxCabinProfile.ResourcePath);
   if(entry.windowCamera||!profile||!profile.enabledCabin||!profile.cabinPrefab)return null;
   var bridge=CreatePresentation(journey,profile);bridge.entry=entry;var go=bridge.gameObject;
   bridge.driver=go.AddComponent<CameraModeSwitcher>();bridge.driver.targetCamera=bridge.Camera;bridge.driver.characterTarget=bridge.eye;bridge.driver.firstPersonAnchor=bridge.eye;
   bridge.driver.trainRoot=journey.transform;bridge.driver.focusCar=profile.focusCar;
   var table=bridge.Cabin.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.StartsWith("table_"));
   if(table&&!table.GetComponent<SandboxTableInteractable>())table.gameObject.AddComponent<SandboxTableInteractable>();
   go.SetActive(true);entry.SetWindowCamera(bridge.Camera);return bridge;
  }
  // Editor previews reuse the visual, scaled lights, lens and eye without starting Evan's input driver.
  public static SandboxCabinView CreatePreview(RegionAtlasJourney journey){
   if(Application.isPlaying)throw new System.InvalidOperationException("预览车厢仅供编辑状态使用。");
   var profile=Resources.Load<SandboxCabinProfile>(SandboxCabinProfile.ResourcePath);
   if(!profile||!profile.enabledCabin||!profile.cabinPrefab)return null;
   var bridge=CreatePresentation(journey,profile);bridge.enabled=false;bridge.gameObject.SetActive(true);bridge.UpdatePreviewPose();return bridge;
  }
  public void UpdatePreviewPose(){if(!Application.isPlaying&&eye&&Camera)Camera.transform.SetPositionAndRotation(eye.position,eye.rotation);}
  static SandboxCabinView CreatePresentation(RegionAtlasJourney journey,SandboxCabinProfile profile){
   var go=new GameObject("Evan车厢视角接入");go.SetActive(false);go.transform.SetParent(journey.transform,false);
   var bridge=go.AddComponent<SandboxCabinView>();bridge.profile=profile;bridge.journey=journey;
   var car=journey.cars[Mathf.Clamp(profile.focusCar,0,journey.cars.Length-1)];
   var visual=car.GetComponent<AtlasCarVisual>()??car.gameObject.AddComponent<AtlasCarVisual>();
   visual.Apply(new SandboxCarAppearance{prefab=profile.cabinPrefab,scale=Vector3.one*profile.modelScale});bridge.Cabin=visual.visualRoot;
   foreach(var light in bridge.Cabin.GetComponentsInChildren<Light>(true)){
    light.range*=profile.modelScale;
    if(light.type==LightType.Point)light.intensity*=profile.modelScale*profile.modelScale;
   }
   bridge.eye=bridge.Cabin.GetComponentsInChildren<Transform>(true).Single(t=>t.name==profile.eyeAnchor);
   var camera=new GameObject("Evan · 人物与车外相机").AddComponent<Camera>();camera.transform.SetParent(go.transform,false);
   camera.fieldOfView=profile.fieldOfView;camera.nearClipPlane=.012f;camera.farClipPlane=160;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.6f,.7f,.75f);bridge.Camera=camera;
   return bridge;
  }
  void Start(){
   driver.allowHotkey=false;driver.characterNearClip=.012f;driver.preferFirstPerson=true;
   driver.exteriorDistance=4;driver.exteriorHeight=2;driver.exteriorSide=-3;driver.exteriorLookHeight=.4f;
   driver.convoy=journey.Convoy;driver.Switch(CameraModeSwitcher.Mode.Character);
  }
  void Update(){if(driver)driver.convoy=journey.Convoy;}
  public void SetExterior(bool exterior)=>driver.Switch(exterior?CameraModeSwitcher.Mode.Exterior:CameraModeSwitcher.Mode.Character);
  internal void SetCameraOwnership(bool active){if(Camera)Camera.enabled=active;if(driver)driver.enabled=active;}
  void OnDestroy(){if(entry&&entry.windowCamera==Camera)entry.SetWindowCamera(null);}
 }
}
