using System;
using UnityEditor;
using UnityEngine;
using Snowrail.Core;
using Snowrail.Interior;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions {
 // Own only disposable copies. Never edit the table, instrument prefab or shared materials.
 internal sealed class SandboxTablePreview:IDisposable {
  GameObject root;WeatherBallDriver driver;ParticleSystem motes;Material crystal;
  float gain;float[] rates,falls;WeatherType? lastWeather;float lastHour=-1;
  public Bounds Bounds{get;private set;}
  public Camera InstrumentCamera{get;private set;}
  public SandboxTablePreview(Transform parent,Transform source,GameObject instrument){
   if(!source)return;
   root=new GameObject("桌面预览（不保存）"){hideFlags=HideFlags.DontSave};root.transform.SetParent(parent,false);root.SetActive(false);
   var table=Object.Instantiate(source.gameObject,root.transform,true).transform;
   foreach(var script in table.GetComponentsInChildren<MonoBehaviour>(true))if(script)script.enabled=false;
   root.SetActive(true);
   var layout=Resources.Load<SandboxTabletopProfile>(SandboxTabletopProfile.ResourcePath);bool layoutApplied=layout&&layout.Apply(table);
   Bounds=SandboxSceneEntry.MeasureTabletop(table);
   if(instrument){
    var ball=SandboxSceneEntry.InstallWeatherInstrument(table,instrument,!layoutApplied);
    if(ball){
     driver=ball.GetComponent<WeatherBallDriver>();driver.enabled=false;
     using(var serialized=new SerializedObject(driver)){
      var renderer=serialized.FindProperty("_glowRenderer").objectReferenceValue as Renderer;
      gain=serialized.FindProperty("_glowGain").floatValue;
      motes=serialized.FindProperty("_motes").objectReferenceValue as ParticleSystem;
      rates=ReadArray(serialized.FindProperty("_moteRateByWeather"));falls=ReadArray(serialized.FindProperty("_moteVelocityZByWeather"));
      if(renderer&&renderer.sharedMaterial){crystal=new Material(renderer.sharedMaterial){hideFlags=HideFlags.HideAndDontSave};crystal.EnableKeyword("_EMISSION");renderer.sharedMaterial=crystal;}
     }
     var meshes=ball.GetComponentsInChildren<MeshRenderer>();
     if(meshes.Length>0){
      var bounds=meshes[0].bounds;foreach(var mesh in meshes)bounds.Encapsulate(mesh.bounds);
      InstrumentCamera=new GameObject("预览 · 天气球相机").AddComponent<Camera>();InstrumentCamera.transform.SetParent(root.transform,false);
      InstrumentCamera.enabled=false;InstrumentCamera.orthographic=true;InstrumentCamera.orthographicSize=Mathf.Max(.01f,bounds.extents.magnitude*1.15f);
      InstrumentCamera.cullingMask=1<<30;InstrumentCamera.nearClipPlane=.001f;InstrumentCamera.farClipPlane=InstrumentCamera.orthographicSize*6;
      InstrumentCamera.clearFlags=CameraClearFlags.SolidColor;InstrumentCamera.backgroundColor=new Color(.08f,.1f,.14f);
      var rotation=Quaternion.Euler(12,0,0);InstrumentCamera.transform.SetPositionAndRotation(bounds.center-rotation*Vector3.forward*(InstrumentCamera.orthographicSize*3),rotation);
     }
    }
   }
   foreach(var child in root.GetComponentsInChildren<Transform>(true)){child.gameObject.layer=30;child.gameObject.hideFlags|=HideFlags.DontSave;}
   foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
   foreach(var camera in root.GetComponentsInChildren<Camera>(true))camera.enabled=false;
   root.SetActive(true);
   // The real scene table remains selectable in Scene; only game cameras need this duplicate.
   SceneVisibilityManager.instance.Hide(root,true);
  }
  static float[] ReadArray(SerializedProperty array){var result=new float[array.arraySize];for(int i=0;i<result.Length;i++)result[i]=array.GetArrayElementAtIndex(i).floatValue;return result;}
  public void Tick(WeatherType weather,float hour,float delta){
   if(!driver)return;
   bool weatherChanged=lastWeather!=weather;
   if(weatherChanged){driver.SetManualWeather(weather);lastWeather=weather;}
   if(lastHour!=hour){driver.SetManualHour(hour);lastHour=hour;}
   var glow=driver.CurrentGlow;if(crystal)crystal.SetColor("_EmissionColor",glow*gain);
   if(!motes)return;
   if(weatherChanged){
    int index=(int)weather;float rate=index>=0&&index<rates.Length?Mathf.Max(0,rates[index]):0;
    var emission=motes.emission;emission.rateOverTime=rate;emission.enabled=rate>.0001f;
    var velocity=motes.velocityOverLifetime;if(velocity.enabled&&index>=0&&index<falls.Length)velocity.z=falls[index];
    var main=motes.main;main.startColor=glow;
   }
   motes.Simulate(Mathf.Clamp(delta,0,.2f),true,false,false);
  }
  public void Dispose(){if(root)Object.DestroyImmediate(root);if(crystal)Object.DestroyImmediate(crystal);root=null;crystal=null;}
 }
}
