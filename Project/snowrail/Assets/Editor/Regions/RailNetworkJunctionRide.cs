using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad] public static class RailNetworkJunctionRide
    {
        const string Key="Snowrail.NetworkJunctionRide";
        static RegionAtlasJourney journey;static string output;static int frames,stage;static float from,to,last,maxAngle,maxStep;
        static Vector3[] positions;static Quaternion[] rotations;static double advanced;
        static readonly string[] Nodes={"225167,10138,269500","633931,11153,294000"};
        static RailNetworkJunctionRide(){EditorApplication.update+=Tick;}
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("岔口局部试车仅供后台制作。");
            output=RailNetworkCandidate.Output();SessionState.SetString(Key+".output",output);
            EditorSceneManager.OpenScene(File.ReadAllText(output+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.saveNamespace="-junction-ride-"+Guid.NewGuid().ToString("N");
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static List<AtlasNetworkChoice> PathTo(string target){
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(journey.world.Plan.railNetwork,choices,journey.world.profile.routeRules.stopBeforeGap);
                if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();
                if(d.nodeId==target)return choices;
                if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                foreach(var e in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,e));
            }
            throw new InvalidDataException("试车岔口不可达。");
        }
        static void Prepare(){
            // Install the actual choices while still at departure, then skip only the long transit.
            journey.Convoy.SetProgress(6);if(!journey.Paused)journey.TogglePause();
            var target=PathTo(Nodes[stage]);
            for(int i=0;i<target.Count;i++){
                var d=journey.NetworkRoute.decisions[i];if(!journey.Choose(i,Array.IndexOf(d.options,target[i].edgeId)))throw new InvalidDataException("前置选路失败。");
            }
            var decision=journey.NetworkRoute.decisions[target.Count];var n=journey.world.Plan.railNetwork;
            var chosen=decision.options.OrderByDescending(e=>{
                var curve=AtlasNetworkJunctions.Turn(n,decision.nodeId,decision.incomingEdgeId,e);
                return Vector3.Angle(curve[1]-curve[0],curve.Last()-curve[curve.Length-2]);
            }).First();
            if(!journey.Choose(decision.index,Array.IndexOf(decision.options,chosen)))throw new InvalidDataException("目标选路失败。");
            from=decision.arc-8;to=decision.arc+RegionAtlasPlan.Length(AtlasNetworkJunctions.Turn(n,decision.nodeId,decision.incomingEdgeId,chosen))+9;
            for(int i=0;i<8&&journey.NetworkRoute.end==AtlasNetworkEnd.Decision&&journey.NetworkRoute.stopArc<to+3;i++){
                var d=journey.NetworkRoute.decisions.Last();if(!journey.Choose(d.index,0))throw new InvalidDataException("连续岔口不能预先选路。");
            }
            if(journey.NetworkRoute.stopArc<to)throw new InvalidDataException("目标局部试车范围被阻断。");
            journey.Convoy.SetProgress(from);journey.world.Observe(journey.cars[0].position);
            last=from;positions=journey.cars.Select(c=>c.position).ToArray();rotations=journey.cars.Select(c=>c.rotation).ToArray();advanced=EditorApplication.timeSinceStartup;
            if(journey.Paused)journey.TogglePause();
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){
                    journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}
                    if(journey.world.persist||!journey.NetworkMode)throw new InvalidDataException("试车没有隔离存档。");
                    output=SessionState.GetString(Key+".output","");Application.runInBackground=true;Time.captureDeltaTime=1f/30;
                    frames=stage=0;maxAngle=maxStep=0;Prepare();return;
                }
                if(journey.world.Failure!=null)throw new InvalidOperationException(journey.world.Failure);
                if(EditorApplication.timeSinceStartup-advanced>150)throw new TimeoutException("岔口局部试车未前进。");
                float progress=journey.Convoy.Progress;
                if(progress>last+.00001f){
                    frames++;advanced=EditorApplication.timeSinceStartup;
                    for(int i=0;i<journey.cars.Length;i++){
                        float step=Vector3.Distance(positions[i],journey.cars[i].position),angle=Quaternion.Angle(rotations[i],journey.cars[i].rotation);
                        maxStep=Mathf.Max(maxStep,step);maxAngle=Mathf.Max(maxAngle,angle);
                        if(step>progress-last+.08f||angle>35)throw new InvalidDataException("实际车厢过岔出现位置或朝向突跳。");
                    }
                    last=progress;positions=journey.cars.Select(c=>c.position).ToArray();rotations=journey.cars.Select(c=>c.rotation).ToArray();
                }
                if(progress<to)return;
                var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
                RegionSceneCapture.Frame(camera,journey.cars[1].position,14);RegionSceneCapture.Capture(camera,output+"/junctions/ride-"+stage+".png");
                stage++;if(stage<Nodes.Length){Prepare();return;}
                File.WriteAllText(output+"/junctions/ride.txt",journey.world.Plan.worldId+"\nJUNCTION_RIDE_PASS frames="+frames+" maxFrameAngle="+maxAngle+" maxFrameDisplacement="+maxStep+"\nActual three-car TrainConvoy.Update through broad town junction and short wood-village junction. Long intervening travel skipped; no full journey or performance test.\n");
                Debug.Log("JUNCTION_RIDE_PASS");Finish(0);
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Finish(int code){SessionState.SetBool(Key,false);Time.captureDeltaTime=0;EditorApplication.Exit(code);}
    }
}
