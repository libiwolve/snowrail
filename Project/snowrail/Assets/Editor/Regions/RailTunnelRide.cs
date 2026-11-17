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
    [InitializeOnLoad] public static class RailTunnelRide
    {
        const string Key="Snowrail.RailTunnelRide";
        static RegionAtlasJourney journey;static AtlasRailTunnel tunnel;static Vector3 entrance,outlet;
        static float end,last,minClearance;static int frames;static double lastAdvance;static bool started,photo;static string output;
        static RailTunnelRide(){EditorApplication.update+=Tick;}
        public static string CandidateOutput(){
            string current=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            var json=Path.Combine(Path.GetDirectoryName(current),"Atlas.json");var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(json));
            return "../../美术/地区远征-隧道接入/"+plan.worldId;
        }
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("隧道短程验证仅用于后台。");
            string folder=CandidateOutput();SessionState.SetString(Key+".output",folder);EditorSceneManager.OpenScene(File.ReadAllText(folder+"/candidate.txt").Trim());
            var w=Object.FindObjectOfType<RegionAtlasWorld>();w.persist=false;w.saveNamespace="-tunnel-ride-"+Guid.NewGuid().ToString("N");
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        public static void RunNetwork(){
            if(!Application.isBatchMode)throw new InvalidOperationException("网络隧道短程试车仅用于后台。");
            string output=RailNetworkCandidate.Output();SessionState.SetString(Key+".output",output+"/tunnel");
            EditorSceneManager.OpenScene(File.ReadAllText(output+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.saveNamespace="-tunnel-ride-"+Guid.NewGuid().ToString("N");
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){
                    journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}
                    var w=journey.world;if(w.persist||!w.saveNamespace.StartsWith("-tunnel-ride-"))throw new InvalidDataException("试车必须隔离存档。");
                    tunnel=w.Plan.tunnels.Single();output=SessionState.GetString(Key+".output","");
                    if(w.Plan.UsesRailNetwork){
                        var choices=JsonUtility.FromJson<AtlasJourneyMemory>(File.ReadAllText(output+"/choices.json")).networkChoices;
                        foreach(var choice in choices){
                            var d=journey.NetworkRoute.decisions.Last();
                            if(d.nodeId!=choice.nodeId||!journey.Choose(d.index,Array.IndexOf(d.options,choice.edgeId)))throw new InvalidDataException("无法选择网络隧道方向。");
                        }
                    }else{
                        var line=w.Plan.RailLines().ElementAt(tunnel.lineIndex);int leg=Array.FindIndex(w.Plan.legs,l=>ReferenceEquals(l.north,line)||ReferenceEquals(l.south,line));
                        if(leg<0||!journey.Choose(leg,ReferenceEquals(w.Plan.legs[leg].north,line)?0:1))throw new InvalidDataException("未能选择隧道方向。");
                    }
                    float a=journey.Convoy.Spline.Project(tunnel.start),b=journey.Convoy.Spline.Project(tunnel.end);
                    entrance=a<b?tunnel.start:tunnel.end;outlet=a<b?tunnel.end:tunnel.start;
                    float entry=Mathf.Min(a,b),exit=Mathf.Max(a,b);
                    if(exit<=entry||Vector3.Distance(journey.Convoy.Spline.PositionAt(entry),entrance)>.15f||Vector3.Distance(journey.Convoy.Spline.PositionAt(exit),outlet)>.15f)throw new InvalidDataException("实际路线未覆盖隧道。");
                    end=exit+w.profile.tunnels.rampLength+8;last=entry-w.profile.tunnels.rampLength-5;
                    journey.SetClassroom(false);journey.Convoy.SetProgress(last);w.Observe(journey.cars[0].position);
                    Application.runInBackground=true;Time.captureDeltaTime=1f/30;lastAdvance=EditorApplication.timeSinceStartup;frames=0;minClearance=float.PositiveInfinity;started=photo=false;return;
                }
                if(journey.world.Failure!=null)throw new InvalidOperationException(journey.world.Failure);
                if(EditorApplication.timeSinceStartup-lastAdvance>120)throw new TimeoutException("隧道短程试车无进展。");
                if(!started){if(!journey.world.ReadyAt(journey.cars[0].position))return;if(journey.Paused)journey.TogglePause();started=true;return;}
                float s=journey.Convoy.Progress;if(s<=last+.00001f)return;last=s;lastAdvance=EditorApplication.timeSinceStartup;frames++;
                foreach(var car in journey.cars)foreach(var filter in car.GetComponentsInChildren<MeshFilter>())foreach(var vertex in filter.sharedMesh.vertices){
                    var point=filter.transform.TransformPoint(vertex);
                    if(!AtlasTunnels.Nearest(tunnel,point,out var rail,out float distance)||distance>tunnel.halfWidth+1)continue;
                    float along=Vector3.Dot(point-tunnel.start,(tunnel.end-tunnel.start).normalized);if(along<0||along>Vector3.Distance(tunnel.start,tunnel.end))continue;
                    float height=point.y-rail.y;float width=height<=tunnel.wallSpring?tunnel.halfWidth:Mathf.Lerp(tunnel.halfWidth,tunnel.halfWidth*.57f,(height-tunnel.wallSpring)/(tunnel.clearance-tunnel.wallSpring));
                    float clearance=Mathf.Min(tunnel.clearance-height,width-distance);minClearance=Mathf.Min(minClearance,clearance);
                    if(clearance<.05f)throw new InvalidDataException("车厢碰到隧道内衬："+clearance);
                }
                if(!photo&&AtlasTunnels.InBore(tunnel,journey.cars[0].position)){
                    var cam=Object.FindObjectOfType<RegionAtlasView>().mapCamera;var dir=(outlet-entrance).normalized;cam.cullingMask&=~(1<<31);cam.orthographic=true;cam.orthographicSize=7;
                    cam.transform.position=entrance-dir*11+Vector3.Cross(Vector3.up,dir)*7+Vector3.up*6;cam.transform.LookAt(entrance+Vector3.up*.5f);
                    RegionSceneCapture.Capture(cam,output+"/04-实际列车入洞.png");photo=true;
                }
                if(s<end)return;if(frames<50||float.IsInfinity(minClearance)||!photo)throw new InvalidDataException("短程采样不完整。");
                if(journey.world.Plan.UsesRailNetwork){
                    var w=journey.world;var middle=tunnel.path[tunnel.path.Length/2];
                    if(!AtlasExplorationBundle.TryCapture(w,middle,10,Vector2.zero,Vector2.up,1,"network-tunnel",0,out var bundle,out var error)||!bundle.context.Area.Rejection.Split(',').Select(v=>v.Trim()).Contains("Tunnel")||bundle.context.MapEntrySuitable||bundle.tunnels.tunnels.Single().edgeId!=tunnel.edgeId)throw new InvalidDataException("网络隧道查询不一致："+error);
                    var cap=tunnel.caps.OrderBy(c=>AtlasTracePlanner.Horizontal(c.center,middle)).First();var roof=cap.center;roof.y=cap.surface;
                    if(!AtlasExplorationBundle.TryCapture(w,roof,2,Vector2.zero,Vector2.up,1,"network-roof",0,out var roofBundle,out error)||roofBundle.context.Area.Rejection.Split(',').Select(v=>v.Trim()).Contains("Tunnel"))throw new InvalidDataException("洞顶误判为洞内："+error);
                    File.WriteAllText(output+"/exploration.json",bundle.ToJson(true));AtlasExplorationBundle.FromJson(bundle.ToJson());
                    File.WriteAllText(output+"/handoff.txt",w.Plan.worldId+"\nNETWORK_TUNNEL_HANDOFF_PASS\nBore rejection and roof distinction; tunnel edge identity roundtrip. Other graph exploration adaptation remains pending.\n");
                }
                File.WriteAllText(output+"/ride.txt",journey.world.Plan.worldId+"\nTUNNEL_RIDE_PASS frames="+frames+" minimumBodyClearance="+minClearance+" end="+s+"\nExisting TrainConvoy.Update advanced the three-car consist through both ramps and the bore. No train code changed.\n");
                Debug.Log("TUNNEL_RIDE_PASS "+output);Finish(0);
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Finish(int code){SessionState.SetBool(Key,false);Time.captureDeltaTime=0;EditorApplication.Exit(code);}
    }
}
