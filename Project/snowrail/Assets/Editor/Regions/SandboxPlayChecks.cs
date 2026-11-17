using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Focused behavioural check; no screenshots, regeneration or full expedition replay.
    [InitializeOnLoad] public static class SandboxPlayChecks
    {
        const string Key="Snowrail.SandboxPlayChecks";
        static RegionAtlasJourney journey;
        static int stage,frames;
        static float beforeBrake;
        static double deadline;
        static SandboxPlayChecks(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
        public static void Run(){
            SandboxPlayTools.InstallSaved();SessionState.SetBool(Key,true);SessionState.SetInt(Key+"cycle",0);
            EditorApplication.EnterPlaymode();
        }
        static void Changed(PlayModeStateChange state){
            if(!SessionState.GetBool(Key,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode){journey=null;stage=0;frames=0;deadline=EditorApplication.timeSinceStartup+180;}
            if(state==PlayModeStateChange.EnteredEditMode){
                if(SessionState.GetInt(Key+"cycle",0)==1)EditorApplication.delayCall+=()=>{CurrentSandbox.Open();EditorApplication.EnterPlaymode();};
                else{SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetInt(Key+"exit",0));}
            }
        }
        static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy)return;}
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("试玩局部检查超时 stage="+stage);
                if(journey.world.Failure!=null)throw new InvalidDataException(journey.world.Failure);
                // One fixed simulation step per rendered frame, only in this temporary test session.
                Time.captureDeltaTime=.05f;
                if(stage==0){
                    Require(journey.IsStationary&&journey.Paused,"开局未静止待命");
                    Require(!journey.world.persist&&journey.world.Memory.networkChoices.Count==0&&!journey.Returning,"试玩污染或读取旧行程");
                    float start=journey.spacing*(journey.cars.Length-1)+journey.bogieHalf+1;
                    Require(Mathf.Abs(journey.Convoy.Progress-start)<.001f,"未从起点开局");
                    if(SessionState.GetInt(Key+"cycle",0)==1){Finish();return;}
                    journey.SetDriving(true);stage=1;return;
                }
                if(stage==1&&journey.Convoy.CurrentSpeed>.25f){
                    Require(journey.Convoy.CurrentSpeed<journey.NormalSpeed,"没有渐进起步");
                    beforeBrake=journey.Convoy.Progress;journey.SetDriving(false);stage=2;frames=0;return;
                }
                if(stage==2){
                    if(++frames==2)Require(journey.Convoy.CurrentSpeed>0,"停车瞬停而非制动");
                    if(!journey.IsStationary)return;
                    Require(journey.Convoy.Progress>beforeBrake,"停车没有惯性位移");
                    journey.Convoy.SetProgress(journey.NetworkRoute.stopArc-3);journey.SetDriving(true);stage=3;return;
                }
                if(stage==3&&journey.Convoy.Stopped){
                    Require(journey.NetworkRoute.end==AtlasNetworkEnd.Decision,"未在未选岔口等待");
                    var positions=journey.cars.Select(c=>c.position).ToArray();
                    int choice=journey.NextDecision;Require(choice>=0&&journey.Choose(choice,0),"岔口选择不可用");
                    for(int i=0;i<positions.Length;i++)Require(Vector3.Distance(positions[i],journey.cars[i].position)<.01f,"改选线路瞬移了车厢");
                    Require(journey.Convoy.CurrentSpeed==0,"岔口重建后瞬间巡航");stage=4;return;
                }
                if(stage==4&&journey.Convoy.CurrentSpeed>.2f){journey.SetDriving(false);stage=5;return;}
                if(stage==5&&journey.IsStationary){
                    var car=journey.cars[0];var position=car.position;var front=car.Find("Bogie_F");var rear=car.Find("Bogie_R");
                    var prefab=new GameObject("检查用外观");
                    var visual=car.GetComponent<AtlasCarVisual>();visual.Apply(new SandboxCarAppearance{prefab=prefab});
                    Require(visual.visualRoot&&visual.visualRoot.parent==car,"真实模型挂接点错误");
                    Require(!car.Find("Body").gameObject.activeSelf&&!car.Find("覆雪车顶").gameObject.activeSelf,"占位外观没有隐藏");
                    Require(journey.cars[0]==car&&car.position==position&&front==car.Find("Bogie_F")&&rear==car.Find("Bogie_R"),"外观替换改变运动根或锚点");
                    Object.Destroy(prefab);
                    SessionState.SetInt(Key+"cycle",1);Time.captureDeltaTime=0;EditorApplication.ExitPlaymode();stage=6;
                }
            }catch(Exception e){Debug.LogException(e);SessionState.SetInt(Key+"exit",1);SessionState.SetInt(Key+"cycle",2);Time.captureDeltaTime=0;EditorApplication.ExitPlaymode();}
        }
        static void Finish(){
            Directory.CreateDirectory("../../tmp/sandbox-play");
            File.WriteAllText("../../tmp/sandbox-play/checks.txt","PASS: fresh start twice; gradual acceleration; coasting manual brake; stop before unresolved junction; choose without teleport; resume from zero; visual swap preserves car roots and bogie anchors. UI click/visual review delegated to user.");
            Debug.Log("SANDBOX_PLAY_CHECKS_PASS");SessionState.SetInt(Key+"cycle",2);SessionState.SetInt(Key+"exit",0);
            Time.captureDeltaTime=0;EditorApplication.ExitPlaymode();
        }
    }
}
