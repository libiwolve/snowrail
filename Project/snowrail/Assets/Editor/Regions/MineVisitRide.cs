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
    // A short live ride in the retained world, using a private save and one actual reload at the loader.
    [InitializeOnLoad] public static class MineVisitRide
    {
        const string Key="Snowrail.MineVisitRide";
        static RegionAtlasJourney j;static bool began,reloading,bridgeShot;
        static double deadline;static string folder;
        static MineVisitPhase lastPhase;
        static bool Watershed=>SessionState.GetBool(Key+"watershed",false);
        static int Choice=>Watershed?2:1;
        static MineVisitRide(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Change;}
        public static void RunWatershed(){SessionState.SetBool(Key+"watershed",true);Begin();}
        public static void Run(){SessionState.SetBool(Key+"watershed",false);Begin();}
        static void Begin(){
            SessionState.SetString(Key,"-mine-visit-"+Guid.NewGuid().ToString("N"));SessionState.SetBool(Key+"reload",false);
            Open();
        }
        static void Open(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+(Watershed?"/WatershedStudy/latest.txt":"/latest.txt")).Trim());
            var w=Object.FindObjectOfType<RegionAtlasWorld>();w.saveNamespace=SessionState.GetString(Key,"");w.persist=true;
            EditorApplication.EnterPlaymode();
        }
        static void Change(PlayModeStateChange state){
            if(state==PlayModeStateChange.EnteredPlayMode){began=false;reloading=false;bridgeShot=false;}
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetString(Key,"")!=""&&SessionState.GetBool(Key+"reload",false))
                EditorApplication.delayCall+=Open;
        }
        static void Tick(){
            if(SessionState.GetString(Key,"")==""||!EditorApplication.isPlaying||reloading)return;
            try{
                if(!began){
                    j=Object.FindObjectOfType<RegionAtlasJourney>();if(!j||!j.Convoy)return;
                    if(j.world.saveNamespace!=SessionState.GetString(Key,"")||!j.world.persist)throw new InvalidDataException("需要隔离的矿区存档");
                    began=true;deadline=EditorApplication.timeSinceStartup+180;Application.runInBackground=true;Time.captureDeltaTime=.15f;
                    folder="../../美术/地区远征-运煤支线/"+j.world.Plan.worldId+"/调车";Directory.CreateDirectory(folder);
                    if(SessionState.GetBool(Key+"reload",false)){
                        if(!j.AtMineLoader||!j.Paused||j.world.Memory.choices[0]!=Choice||j.world.Memory.knownRoutes.Count!=0)throw new InvalidDataException("矿场停车状态恢复失败");
                        var saved=JsonUtility.FromJson<PoseSample>(File.ReadAllText(folder+"/loader.json"));CheckPose(saved);
                        var before=Pose();if(!j.LeaveMine())throw new InvalidDataException("装车台不能返回");CheckPose(before);
                    }else{
                        if(Watershed){
                            if(j.MayVisitMine)throw new InvalidDataException("错误路线出现矿场入口");
                            if(!j.Choose(0,Choice)||j.MayVisitMine)throw new InvalidDataException("矿场入口应接近岔口后才显示");
                            var route=j.world.Plan.Route(j.world.Memory.choices);
                            var turnout=j.world.Plan.mineSidings.Single().points[0];
                            j.Convoy.SetProgress(RegionAtlasPlan.ClosestArc(route,turnout)-12);
                        }else if(!j.Choose(0,Choice))throw new InvalidDataException("出发站矿区选路失败");
                        var before=Pose();
                        if(!j.MayVisitMine||!j.VisitMine())throw new InvalidDataException("矿区支线选择失败");CheckPose(before);
                    }
                    lastPhase=j.MinePhase;Debug.Log("MINE_RIDE_STAGE "+lastPhase);return;
                }
                if(j.world.Failure!=null||EditorApplication.timeSinceStartup>deadline)throw new InvalidDataException("矿区实跑未能推进："+j.world.Failure+" "+j.MinePhase+" "+j.Convoy.Progress);
                if(j.MinePhase!=lastPhase){Debug.Log("MINE_RIDE_STAGE "+j.MinePhase);lastPhase=j.MinePhase;}
                if(j.MinePhase!=MineVisitPhase.Main&&(j.NextDecision!=-1||j.Choose(0,0)))throw new InvalidDataException("调车期间干扰主线选路");
                if(j.MinePhase==MineVisitPhase.IntoMine&&!bridgeShot&&j.Convoy.Progress>j.RouteLength*.48f){
                    Shot("矿区支线上",j.cars[1].position,12);bridgeShot=true;
                }
                if(j.AtMineLoader&&!SessionState.GetBool(Key+"reload",false)){
                    if(!j.Paused)return;
                    var end=j.world.Plan.mineSidings.Single().points.Last();
                    if(!bridgeShot||Vector3.Distance(end,j.cars[0].position)>2.2f||j.world.Memory.choices[0]!=Choice||j.world.Memory.knownRoutes.Count!=0)throw new InvalidDataException("未在矿场装车台正确停车");
                    Shot("三节车抵达煤仓",end+new Vector3(1,0,3),9);
                    File.WriteAllText(folder+"/loader.json",JsonUtility.ToJson(Pose()));j.Remember();j.world.Save();
                    SessionState.SetBool(Key+"reload",true);reloading=true;Time.captureDeltaTime=0;EditorApplication.ExitPlaymode();return;
                }
                if(j.MinePhase!=MineVisitPhase.Main||!SessionState.GetBool(Key+"reload",false))return;
                var main=j.world.Plan.Route(j.world.Memory.choices);var split=j.world.Plan.mineSidings[0];
                if(!j.Paused||j.Returning||j.world.Memory.knownRoutes.Count!=0||j.world.Memory.choices[0]!=Choice||
                    j.Convoy.Progress<=RegionAtlasPlan.ClosestArc(main,split.points[0])+j.spacing*(j.cars.Length-1)||
                    Vector3.Distance(AtlasRailGeometry.At(main,j.Convoy.Progress),j.cars[0].position)>.08f||(Watershed?j.Choose(0,0):!j.Choose(0,0)))
                    throw new InvalidDataException("返回主线后位置、原有情报或选路不正确");
                if(Watershed&&(j.world.Plan.TerminatedLeg(j.world.Memory.choices)!=0||j.world.Plan.legs[0].End(Choice)!=AtlasRouteEnd.BrokenTrack||j.MayVisitMine))
                    throw new InvalidDataException("矿场返回后断轨或岔口状态改变");
                Debug.Log("MINE_VISIT_RIDE_PASS world="+j.world.Plan.worldId+" loader stop, reload, three car positions, return and choice guards; mainArc="+j.Convoy.Progress);
                Finish(0);
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        [Serializable] sealed class PoseSample{public Vector3[] positions;public string[] names;}
        static PoseSample Pose()=>new PoseSample{positions=j.cars.Select(t=>t.position).ToArray(),names=j.cars.Select(t=>t.name).ToArray()};
        static void CheckPose(PoseSample pose){
            if(pose.names.Length!=3||j.cars.Length!=3)throw new InvalidDataException("编组不是三节车");
            for(int i=0;i<3;i++)if(Vector3.Distance(j.cars.Single(t=>t.name==pose.names[i]).position,pose.positions[i])>.08f)
                throw new InvalidDataException("调车读档或换向使车厢跳位："+pose.names[i]);
        }
        static void Shot(string name,Vector3 focus,float size){
            var cam=Object.FindObjectOfType<RegionAtlasView>().mapCamera;cam.orthographic=true;cam.orthographicSize=size;
            cam.transform.position=focus+new Vector3(.35f,1,-.95f)*size*2.3f;cam.transform.LookAt(focus);RegionSceneCapture.Capture(cam,folder+"/"+name+".png");
        }
        static void Finish(int code){Time.captureDeltaTime=0;SessionState.EraseString(Key);SessionState.SetBool(Key+"reload",false);
            if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.ExitPlaymode();}
    }
}
