using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Core;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions {
 [InitializeOnLoad] public static class SandboxAtmosphereChecks {
  const string Key="Snowrail.AtmosphereChecks",Output="../../tmp/sandbox-atmosphere";
  static string runtimeError;static int stage,frames,managerId,known;static double deadline,start,previous,maxFrame;static float radius,progress,brake;static Vector3[] carPositions;
  static RegionAtlasJourney journey;static RegionAtlasView view;static SandboxAtmosphere weather;
  static SandboxAtmosphereChecks(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;Application.logMessageReceived+=(message,stack,type)=>{if(SessionState.GetBool(Key,false)&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))runtimeError=message;};}
  public static void Run(){if(!Application.isBatchMode)throw new InvalidOperationException("此检查仅用于关闭编辑器后的批处理。");CurrentSandbox.OpenFormal();SessionState.SetBool(Key,true);SessionState.SetInt(Key+"exit",0);if(File.Exists(Output+"/checks.txt"))File.Delete(Output+"/checks.txt");EditorApplication.EnterPlaymode();}
  static void Changed(PlayModeStateChange state){if(!SessionState.GetBool(Key,false))return;if(state==PlayModeStateChange.EnteredPlayMode){runtimeError=null;stage=frames=0;deadline=EditorApplication.timeSinceStartup+240;}
   if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetInt(Key+"exit",0));}}
  static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
  static void Tick(){if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||stage==99)return;
   try{
    Require(runtimeError==null,"运行时错误："+runtimeError);Require(EditorApplication.timeSinceStartup<deadline,"测试超时 stage="+stage);Time.captureDeltaTime=.05f;
    if(stage==0){if(++frames<12)return;journey=Object.FindObjectOfType<RegionAtlasJourney>();view=Object.FindObjectOfType<RegionAtlasView>();weather=Object.FindObjectOfType<SandboxAtmosphere>();if(!journey||!journey.Convoy||!weather)return;
     Require(SceneManager.GetActiveScene().name=="SandboxMap"&&GameManager.Instance.State.CurrentScene==GameSceneId.MainMap,"正式场景身份错误");
     Require(journey.IsStationary&&journey.Paused&&!journey.world.persist,"起点待命或存档隔离失败");
     managerId=GameManager.Instance.GetInstanceID();GameManager.Instance.SetAuto(false,"SandboxAtmosphereChecks");Hour(13);GameManager.Instance.SetWeather(WeatherType.LightSnow);weather.Refresh(true);radius=weather.VisibilityRadius;
     Require(Mathf.Abs(radius-Mathf.Sqrt(3)*journey.world.Plan.hexRadius*2)<.001f,"两格视距错误");view.nearSize=5;stage=1;frames=0;return;
    }
    if(stage==1&&++frames>8){CaptureComposite();Require(Object.FindObjectsOfType<AudioListener>().Length==1,"沙盘听音位置重复或缺失");Capture("day-map",view.mapCamera);Capture("day-window",view.windowCamera);known=journey.world.Memory.knownCells.Count;Require(known>0&&known<100,"把整区当作已知或未揭示附近格");GameManager.Instance.SetWeather(WeatherType.Blizzard);weather.Refresh(true);Require(weather.VisibilityRadius<radius*.6f,"暴雪未缩短视距");Require(journey.world.Memory.knownCells.Count>=known,"天气删除已知信息");Hour(22);weather.Refresh(true);stage=2;frames=0;return;}
    if(stage==2&&++frames>12){Capture("night-blizzard-map",view.mapCamera);Capture("night-blizzard-window",view.windowCamera);var particles=weather.GetComponentsInChildren<ParticleSystem>().Where(p=>p.name=="列车附近降雪（固定粒子预算）").ToArray();Require(particles.Length==1&&particles[0].main.maxParticles<=1600,"降雪预算失控");Require(weather.Night>.9f,"夜间灯光没有切换");view.Zoom(100);Require(Mathf.Abs(view.nearSize-view.closeSize)<.001f,"最近缩放错误");view.Zoom(-100);Require(Mathf.Abs(view.nearSize-view.MaximumSize)<.001f&&view.MaximumSize>300,"桌面最远缩放错误");Hour(13);GameManager.Instance.SetWeather(WeatherType.LightSnow);weather.Refresh(true);stage=3;frames=0;return;}
    if(stage==3&&++frames>4){Capture("table",view.mapCamera);view.nearSize=5;journey.SetDriving(true);stage=4;return;}
    if(stage==4&&journey.Convoy.CurrentSpeed>.3f){brake=journey.Convoy.Progress;journey.SetDriving(false);stage=5;frames=0;return;}
    if(stage==5){if(++frames==2)Require(journey.Convoy.CurrentSpeed>0,"停车缺少惯性");if(!journey.IsStationary)return;Require(journey.Convoy.Progress>brake,"没有制动距离");journey.enabled=false;journey.Convoy.enabled=false;carPositions=journey.cars.Select(c=>c.position).ToArray();var site=journey.world.Plan.sites.First(s=>s.scale=="Town"&&s.regionIndex==0);var offset=site.position-weather.Center;foreach(var car in journey.cars)car.position+=offset;Hour(22);GameManager.Instance.SetWeather(WeatherType.LightSnow);weather.Refresh(true);stage=50;frames=0;return;}
    if(stage==50&&++frames>20){Capture("settlement-night",view.mapCamera);Require(weather.GetComponentsInChildren<Light>().Any(l=>l.type==LightType.Point&&l.enabled),"附近聚落没有夜灯");for(int i=0;i<carPositions.Length;i++)journey.cars[i].position=carPositions[i];var world=journey.world;world.Observe(world.Plan.CellPosition(1,10,10,0));world.Prioritize(world.Plan.CellPosition(6,10,10,0));start=previous=EditorApplication.timeSinceStartup;maxFrame=0;stage=6;return;}
    if(stage==6){var now=EditorApplication.timeSinceStartup;maxFrame=Math.Max(maxFrame,(now-previous)*1000);previous=now;var world=journey.world;Require(world.Failure==null,"地区加载失败 "+world.Failure);if(!world.ReadyAt(world.Plan.CellPosition(6,10,10,0))||world.Preparing)return;
     File.WriteAllText(Output+"/streaming.txt","new neighbours seconds="+(now-start)+" maxEditorFrameMs="+maxFrame);Require(maxFrame<500,"地区加载冻结超过500ms");journey.enabled=true;progress=journey.Convoy.Progress;journey.Remember();world.Save();Services.Director.RequestSwitch(GameSceneId.InteriorCutaway,Color.black);stage=7;return;
    }
    if(stage==7&&SceneManager.GetActiveScene().name=="Interior"&&GameManager.Instance.State.CurrentScene==GameSceneId.InteriorCutaway){if(Services.Director is SceneFlowManager flow&&flow.IsTransitioning)return;Services.Director.RequestSwitch(GameSceneId.MainMap,Color.black);stage=8;return;}
    if(stage==8&&SceneManager.GetActiveScene().name=="SandboxMap"&&GameManager.Instance.State.CurrentScene==GameSceneId.MainMap){journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy)return;Require(GameManager.Instance.GetInstanceID()==managerId,"场景往返重建了全局状态");Require(Mathf.Abs(journey.Convoy.Progress-progress)<.01f,"场景往返丢失旅程");Require(journey.world.Memory.knownCells.Count>=known,"场景往返丢失已知格");Require(journey.IsStationary,"返回后未安全停稳");File.WriteAllText(Output+"/checks.txt","PASS: formal SandboxMap/MainMap; stationary fresh start; two-cell weather radius; blizzard contracts; knowledge persists; bounded snow; near/table zoom; brake inertia; new-region streaming; Core Interior/MainMap roundtrip preserves GameManager, progress and knowledge.\n"+File.ReadAllText(Output+"/streaming.txt"));Debug.Log("SANDBOX_ATMOSPHERE_PASS");Finish(0);}
   }catch(Exception e){Debug.LogException(e);Finish(1);}
  }
  static void Hour(float hour){float delta=(hour-GameManager.Instance.State.World.HourOfDay+24)%24;GameManager.Instance.AdvanceMinutes(Mathf.CeilToInt(delta*60f));}
  static void CaptureComposite(){
   var rt=new RenderTexture(1280,720,24);var image=new Texture2D(1280,720,TextureFormat.RGB24,false);var previous=RenderTexture.active;var mapTarget=view.mapCamera.targetTexture;var windowTarget=view.windowCamera.targetTexture;
   try{view.mapCamera.targetTexture=rt;view.windowCamera.targetTexture=rt;view.mapCamera.Render();view.windowCamera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Output+"/dual-view.png",image.EncodeToPNG());}
   finally{view.mapCamera.targetTexture=mapTarget;view.windowCamera.targetTexture=windowTarget;RenderTexture.active=previous;Object.Destroy(rt);Object.Destroy(image);}
  }
  static void Capture(string name,Camera camera){Directory.CreateDirectory(Output);var rect=camera.rect;var target=camera.targetTexture;var active=RenderTexture.active;var rt=new RenderTexture(1280,720,24);var image=new Texture2D(1280,720,TextureFormat.RGB24,false);try{camera.rect=new Rect(0,0,1,1);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(Output+"/"+name+".png",image.EncodeToPNG());}finally{camera.targetTexture=target;camera.rect=rect;RenderTexture.active=active;Object.Destroy(rt);Object.Destroy(image);}}
  static void Finish(int code){stage=99;Time.captureDeltaTime=0;SessionState.SetInt(Key+"exit",code);EditorApplication.ExitPlaymode();}
 }
}
