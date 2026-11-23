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
    [InitializeOnLoad] public static class ThroughStationRide
    {
        const string Key="Snowrail.ThroughStationRide";
        static RegionAtlasJourney journey;
        static string[] nodes;static int stage,frames,stageFrames;static float from,to,last,maxAngle,maxStep;
        static Vector3[] positions;static Quaternion[] rotations;static double advanced;static bool ready,photo;
        static readonly List<string> results=new List<string>();
        static ThroughStationRide(){EditorApplication.update+=Tick;}
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("通过站短程试车仅供后台制作。");
            EditorSceneManager.OpenScene(File.ReadAllText(ThroughStationMigration.Output+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.saveNamespace="-station-ride-"+Guid.NewGuid().ToString("N");
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static List<AtlasNetworkChoice> PathTo(string node){
            var network=journey.world.Plan.railNetwork;var curve=network.junctions.Single(j=>j.nodeId==node).turns.Single().points;
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();
            while(queue.Count>0){var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(network,choices,journey.world.profile.routeRules.stopBeforeGap);
                if(Range(route.points,curve,out float a,out float b)&&route.stopArc>b+10){from=a-8;to=b+10;return choices;}
                if(route.end!=AtlasNetworkEnd.Decision)continue;var decision=route.decisions.Last();
                if(!seen.Add(decision.nodeId+"/"+decision.incomingEdgeId))continue;
                foreach(var edge in decision.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,decision,edge));
            }
            throw new InvalidDataException("通过站没有足够长的可行车路线："+node);
        }
        static bool Range(Vector3[] points,Vector3[] curve,out float fromArc,out float toArc){
            fromArc=toArc=-1;float arc=0;bool middle=false;
            for(int i=0;i<points.Length;i++){
                if(i>0)arc+=Vector3.Distance(points[i-1],points[i]);
                if(Vector3.Distance(points[i],curve[0])<.001f||Vector3.Distance(points[i],curve.Last())<.001f){
                    if(fromArc<0)fromArc=arc;else if(toArc<0)toArc=arc;
                }
                if(Vector3.Distance(points[i],curve[curve.Length/2])<.001f)middle=true;
            }
            return middle&&fromArc>=0&&toArc>fromArc;
        }
        static void Prepare(){
            if(!journey.Paused)journey.TogglePause();journey.Convoy.SetProgress(6);
            var path=PathTo(nodes[stage]);
            for(int i=0;i<path.Count;i++){
                var d=journey.NetworkRoute.decisions[i];
                if(d.nodeId!=path[i].nodeId||!journey.Choose(i,Array.IndexOf(d.options,path[i].edgeId)))throw new InvalidDataException("试车前置选路失败。");
            }
            var curve=journey.world.Plan.railNetwork.junctions.Single(j=>j.nodeId==nodes[stage]).turns.Single().points;
            if(!Range(journey.NetworkRoute.points,curve,out var a,out var b)||journey.NetworkRoute.stopArc<b+10)
                throw new InvalidDataException("实际列车路线没有覆盖完整通过站。");
            from=a-8;to=b+10;journey.SetClassroom(false);journey.Convoy.SetProgress(from);journey.world.Observe(journey.cars[0].position);
            last=from;positions=journey.cars.Select(c=>c.position).ToArray();rotations=journey.cars.Select(c=>c.rotation).ToArray();
            ready=photo=false;stageFrames=0;advanced=EditorApplication.timeSinceStartup;
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){
                    journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}
                    if(journey.world.persist||!journey.NetworkMode)throw new InvalidDataException("试车存档未隔离。");
                    nodes=File.ReadAllLines(ThroughStationMigration.Output+"/nodes.txt").Where(n=>!string.IsNullOrWhiteSpace(n)).ToArray();
                    Application.runInBackground=true;Time.captureDeltaTime=1f/30;frames=stage=0;maxAngle=maxStep=0;results.Clear();Prepare();return;
                }
                if(journey.world.Failure!=null)throw new InvalidOperationException(journey.world.Failure);
                if(EditorApplication.timeSinceStartup-advanced>150)throw new TimeoutException("通过站试车没有前进。");
                if(!ready){if(!journey.world.ReadyAt(journey.cars[0].position))return;ready=true;if(journey.Paused)journey.TogglePause();return;}
                float progress=journey.Convoy.Progress;
                if(progress>last+.00001f){
                    frames++;stageFrames++;advanced=EditorApplication.timeSinceStartup;
                    for(int i=0;i<journey.cars.Length;i++){
                        float step=Vector3.Distance(positions[i],journey.cars[i].position),angle=Quaternion.Angle(rotations[i],journey.cars[i].rotation);
                        maxStep=Mathf.Max(maxStep,step);maxAngle=Mathf.Max(maxAngle,angle);
                        if(step>progress-last+.08f||angle>35)throw new InvalidDataException("车厢通过站线时出现跳变。");
                    }
                    last=progress;positions=journey.cars.Select(c=>c.position).ToArray();rotations=journey.cars.Select(c=>c.rotation).ToArray();
                }
                if(!photo&&progress>(from+to)*.5f){
                    var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
                    RegionSceneCapture.Frame(camera,journey.cars[1].position,12);
                    RegionSceneCapture.Capture(camera,ThroughStationMigration.Output+"/ride-"+stage+".png");photo=true;
                    if(!journey.TryReadWayside(3,out var reading,out var error))throw new InvalidDataException("沿途同源查询失败："+error);
                }
                if(progress<to)return;
                if(stageFrames<50||!photo)throw new InvalidDataException("通过站动态采样不足。");
                results.Add(nodes[stage]+" frames="+stageFrames);Debug.Log("THROUGH_STATION_RIDE_STAGE "+stage+" frames="+stageFrames);
                stage++;if(stage<nodes.Length){Prepare();return;}
                File.WriteAllText(ThroughStationMigration.Output+"/ride.txt",journey.world.Plan.worldId+
                    "\nTHROUGH_STATION_RIDE_PASS frames="+frames+" maxFrameAngle="+maxAngle+" maxFrameDisplacement="+maxStep+
                    "\n"+string.Join("\n",results)+"\nActual original three-car convoy through every added station bend. Long transit skipped. Isolated journey state; source Train/Core unchanged. No full journey or performance test.\n");
                Debug.Log("THROUGH_STATION_RIDE_PASS");Finish(0);
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Finish(int code){SessionState.SetBool(Key,false);Time.captureDeltaTime=0;EditorApplication.Exit(code);}
    }
}
