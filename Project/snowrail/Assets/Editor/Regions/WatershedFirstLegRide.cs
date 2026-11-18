using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad] public static class WatershedFirstLegRide
    {
        const string Key="Snowrail.WatershedFirstLegRide";
        public const string Report=RegionAtlasScene.Local+"/WatershedStudy/first-leg-ride.json";
        static RegionAtlasJourney journey;
        static float target,startArc,startTime,lastArc,lastTime,waitTime;
        static double deadline;
        static bool began;
        [Serializable] public sealed class Result
        {
            public string worldId,scene,startSite,endSite;
            public float seconds,waitingSeconds,speed,distance;
        }
        static WatershedFirstLegRide(){EditorApplication.update+=Tick;}
        public static void Run(){
            if(EditorApplication.isPlaying)throw new InvalidOperationException("请先退出运行。");
            var scene=File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim();
            EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;
            world.saveNamespace="-first-leg-"+Guid.NewGuid().ToString("N");
            SessionState.SetString(Key,scene);EditorApplication.EnterPlaymode();
        }
        static void Tick(){
            if(SessionState.GetString(Key,"")==""||!EditorApplication.isPlaying)return;
            try{
                if(!began){
                    journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy)return;
                    if(journey.world.persist)throw new InvalidDataException("首段取样不得写入玩家存档。");
                    if(!journey.Choose(0,0))throw new InvalidDataException("首段不能选渔村线。");
                    journey.SetClassroom(false);var plan=journey.world.Plan;var leg=plan.legs[0];
                    var end=plan.sites.Single(s=>s.id==leg.northSiteId);
                    target=RegionAtlasPlan.Length(leg.approach)+RegionAtlasPlan.ClosestArc(leg.north,end.railPosition);
                    startArc=lastArc=journey.Convoy.Progress;startTime=lastTime=Time.time;waitTime=0;
                    if(target<=startArc||leg.northBreak>0&&target>RegionAtlasPlan.Length(leg.approach)+leg.northBreak-leg.gapLength*.5f)
                        throw new InvalidDataException("首段校准终点不在可通行前缀内。");
                    Time.captureDeltaTime=.1f;Application.runInBackground=true;deadline=EditorApplication.timeSinceStartup+240;
                    if(journey.Paused)journey.TogglePause();began=true;return;
                }
                if(journey.world.Failure!=null||EditorApplication.timeSinceStartup>deadline)
                    throw new InvalidDataException("首段未完成："+journey.world.Failure+" arc="+journey.Convoy.Progress);
                float now=Time.time,arc=journey.Convoy.Progress;
                if(journey.WaitingForRegion)waitTime+=now-lastTime;
                if(arc<target){lastArc=arc;lastTime=now;return;}
                float arrival=Mathf.Lerp(lastTime,now,Mathf.InverseLerp(lastArc,arc,target));
                var p=journey.world.Plan;var l=p.legs[0];
                var result=new Result{worldId=p.worldId,scene=SessionState.GetString(Key,""),startSite=l.startSiteId,endSite=l.northSiteId,
                    seconds=arrival-startTime,waitingSeconds=waitTime,speed=journey.NormalSpeed,distance=target-startArc};
                if(result.seconds-result.waitingSeconds<120||result.seconds-result.waitingSeconds>180)
                    throw new InvalidDataException("首段行车超出2–3分钟："+JsonUtility.ToJson(result));
                File.WriteAllText(Report,JsonUtility.ToJson(result,true));
                var view=Object.FindObjectOfType<RegionAtlasView>();var cam=view.mapCamera;int mask=cam.cullingMask;
                string folder="../../美术/地区远征-流域首段/"+p.worldId;Directory.CreateDirectory(folder);
                try{cam.cullingMask&=~(1<<31);RegionSceneCapture.Frame(cam,journey.cars[0].position,23);RegionSceneCapture.Capture(cam,folder+"/列车抵达渔村.png");}
                finally{cam.cullingMask=mask;}
                File.WriteAllText(folder+"/result.json",JsonUtility.ToJson(result,true));
                Debug.Log("WATERSHED_FIRST_LEG_PASS "+JsonUtility.ToJson(result));Finish(0);
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Finish(int code){Time.captureDeltaTime=0;SessionState.EraseString(Key);began=false;
            if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.ExitPlaymode();}
    }
}
