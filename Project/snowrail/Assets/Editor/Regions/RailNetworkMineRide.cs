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
    [InitializeOnLoad] public static class RailNetworkMineRide
    {
        const string Key="Snowrail.NetworkMineRide";
        static RegionAtlasJourney journey;static string output;static int phase,frames;static float last;static double advance;
        static AtlasNetworkChoice[] mineChoices;static Vector3[] before;static int retreat;
        static RailNetworkMineRide(){EditorApplication.update+=Tick;}
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("网络试车仅用于后台制作。");
            output=RailNetworkCandidate.Output();SessionState.SetString(Key+".output",output);
            EditorSceneManager.OpenScene(File.ReadAllText(output+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.saveNamespace="-network-ride-"+Guid.NewGuid().ToString("N");
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){
                    journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}
                    if(!journey.NetworkMode||journey.world.persist||!journey.world.saveNamespace.StartsWith("-network-ride-"))throw new InvalidDataException("网络试车缺少隔离场景/存档。");
                    output=SessionState.GetString(Key+".output","");mineChoices=JsonUtility.FromJson<AtlasJourneyMemory>(File.ReadAllText(output+"/mine/choices.json")).networkChoices.ToArray();
                    Application.runInBackground=true;Time.captureDeltaTime=1f/30;phase=0;frames=0;advance=EditorApplication.timeSinceStartup;last=journey.Convoy.Progress;
                    if(journey.Paused)journey.TogglePause();return;
                }
                if(journey.world.Failure!=null)throw new InvalidOperationException(journey.world.Failure);
                if(EditorApplication.timeSinceStartup-advance>180)throw new TimeoutException("网络短程试车没有前进。");
                float progress=journey.Convoy.Progress;if(Mathf.Abs(progress-last)>.00001f){frames++;advance=EditorApplication.timeSinceStartup;last=progress;}
                if(!journey.Convoy.Stopped)return;
                if(phase==0){
                    if(journey.NetworkRoute.end!=AtlasNetworkEnd.Decision)throw new InvalidDataException("未知岔口未停车等待选择。");
                    before=journey.cars.Select(c=>c.position).ToArray();
                    for(int i=0;i<mineChoices.Length;i++){
                        var d=journey.NetworkRoute.decisions.Last();var choice=mineChoices[i];
                        if(d.nodeId!=choice.nodeId||!journey.Choose(d.index,Array.IndexOf(d.options,choice.edgeId)))throw new InvalidDataException("无法选择真实煤仓分支。");
                    }
                    for(int i=0;i<before.Length;i++)if(Vector3.Distance(before[i],journey.cars[i].position)>.02f)throw new InvalidDataException("选路导致车厢位置跳变。");
                    if(journey.NetworkRoute.end!=AtlasNetworkEnd.Terminus)throw new InvalidDataException("矿场支线没有正确的停车尽头。");
                    // Only skip the previously tested transit, then physically drive the final approach.
                    journey.Convoy.SetProgress(journey.NetworkRoute.stopArc-24);journey.world.Observe(journey.cars[0].position);
                    phase=1;last=journey.Convoy.Progress;advance=EditorApplication.timeSinceStartup;return;
                }
                if(phase==1){
                    if(Mathf.Abs(journey.Convoy.Progress-journey.NetworkRoute.stopArc)>.1f)throw new InvalidDataException("列车未停在网络装车台前。");
                    var cam=Object.FindObjectOfType<RegionAtlasView>().mapCamera;cam.cullingMask&=~(1<<31);RegionSceneCapture.Frame(cam,journey.cars[0].position,20);RegionSceneCapture.Capture(cam,output+"/mine/train-at-loader.png");
                    before=journey.cars.Select(c=>c.position).ToArray();journey.ReverseAtTerminal();
                    if(!journey.Returning||journey.RetreatDecision<0)throw new InvalidDataException("矿场尽头不能退回选择点。");retreat=journey.RetreatDecision;
                    if(before.Any(p=>!journey.cars.Any(c=>Vector3.Distance(c.position,p)<.04f)))throw new InvalidDataException("开始倒车时车厢跳变。");
                    var d=journey.NetworkRoute.decisions[retreat];float stop=journey.RouteLength-Mathf.Max(6,d.arc-journey.world.profile.routeRules.retreatClearance);
                    journey.Convoy.SetProgress(Mathf.Max(journey.Convoy.Progress,stop-24));if(journey.Paused)journey.TogglePause();
                    phase=2;last=journey.Convoy.Progress;advance=EditorApplication.timeSinceStartup;return;
                }
                if(phase==2){
                    before=journey.cars.Select(c=>c.position).ToArray();journey.ReverseAtTerminal();
                    if(journey.Returning||journey.NetworkRoute.end!=AtlasNetworkEnd.Decision||journey.NetworkRoute.decisions.Last().index!=retreat)throw new InvalidDataException("退回后没有恢复原岔口选择。");
                    if(before.Any(p=>!journey.cars.Any(c=>Vector3.Distance(c.position,p)<.04f)))throw new InvalidDataException("切回前进时车厢跳变。");
                    var d=journey.NetworkRoute.decisions.Last();var old=mineChoices[retreat].edgeId;int other=Array.FindIndex(d.options,e=>e!=old);
                    if(other<0||!journey.Choose(d.index,other))throw new InvalidDataException("退回后不能改选另一条支线。");
                    if(frames<30)throw new InvalidDataException("实际行车帧不足。");
                    File.WriteAllText(output+"/mine/ride.txt",journey.world.Plan.worldId+"\nNETWORK_MINE_RIDE_PASS frames="+frames+"\nActual TrainConvoy.Update: unknown fork stop, choose mine without car teleport, loader approach stop, reverse original track, return to mine switch and choose through line. Long intermediate travel skipped; not a full journey, not fatal fall gameplay.\n");
                    Debug.Log("NETWORK_MINE_RIDE_PASS");Finish(0);
                }
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Finish(int code){SessionState.SetBool(Key,false);Time.captureDeltaTime=0;EditorApplication.Exit(code);}
    }
}
