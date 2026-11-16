using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad] public static class WaysideSeamRide
    {
        const string Key="Snowrail.WaysideSeam";
        static bool LongApproach=>SessionState.GetBool(Key+".long",false);
        static string Output=>LongApproach?"../../美术/地区远征-连续驶近区界":"../../美术/地区远征-跨区沿途读取";
        static RegionApproachObservation observation;
        const int Radius=4;
        static RegionAtlasJourney journey;static AtlasWaysideCursor cursor;
        static float begin,seam,end,previous;static int origin,destination,lastCell=-1,stage,advances,same,transitions,priorRegion=-1,settled,lastFrame=-1;
        static double heartbeat;static string knowledge;static bool started;
        static readonly List<string> cells=new List<string>();static readonly List<string> notes=new List<string>();
        static WaysideSeamRide(){EditorApplication.update+=Tick;}
        public static void Run(){SessionState.SetBool(Key+".long",false);Start();}
        public static void RunLongApproach(){SessionState.SetBool(Key+".long",true);Start();}
        static void Start(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供隔离局部行车。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;
            world.saveNamespace="-wayside-seam-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(Output);
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Setup(){
            var world=journey.world;var plan=world.Plan;
            if(world.persist||journey.cars.Length!=3)throw new InvalidDataException("需要隔离的三节车。");
            var choices=WaysidePassageRide.ForestryPass(plan,world.profile);
            var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,world.profile.routeRules.stopBeforeGap);
            // Extend the known authoring route past the woodland junction, without reading hazards to choose it.
            if(route.end==AtlasNetworkEnd.Decision&&route.decisions.Last().options.Contains("edge-12"))
                choices=AtlasNetworkNavigation.Choose(choices,route.decisions.Last(),"edge-12");
            route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,world.profile.routeRules.stopBeforeGap);
            seam=-1;int prior=-1;
            for(float arc=80;arc<route.stopArc-24;arc+=.2f){
                if(!plan.Coordinates(AtlasRailGeometry.At(route.points,arc),out int ri,out _,out _))continue;
                if(prior>=0&&ri!=prior&&world.initialRegions.Any(e=>e.index==prior)&&!world.initialRegions.Any(e=>e.index==ri)){
                    seam=arc;origin=prior;destination=ri;break;
                }prior=ri;
            }
            if(seam<0)throw new InvalidDataException("没有初始区进入后续区且留足停车距离的样段。");
            if(!journey.Paused)journey.TogglePause();journey.Convoy.SetProgress(6);
            for(int i=0;i<choices.Count;i++){var d=journey.NetworkRoute.decisions[i];if(!journey.Choose(i,Array.IndexOf(d.options,choices[i].edgeId)))throw new InvalidDataException("选路失败。");}
            begin=seam-(LongApproach?70:20);end=seam+20;journey.SetClassroom(false);journey.Convoy.SetProgress(begin);world.Observe(journey.cars[0].position);
            previous=begin;cursor=new AtlasWaysideCursor(Radius);knowledge=Knowledge();heartbeat=EditorApplication.timeSinceStartup;
            Time.captureDeltaTime=1f/20;Application.runInBackground=true;notes.Clear();cells.Clear();
            notes.Add(plan.worldId);notes.Add("radius="+Radius+" start="+begin+" seam="+seam+" end="+end+" regions="+origin+"->"+destination);
            // Facts may be read before their rendered region is ready, without revealing fog or route knowledge.
            if(LongApproach){observation=new RegionApproachObservation(journey,seam,Output);notes.Add("No ahead fact query during setup; observe ordinary region preparation while approaching from 70 units away.");}
            else{
            var ahead=AtlasRailGeometry.At(route.points,seam+4);bool ready=world.ReadyAt(ahead);var visited=(bool[])world.Memory.visited.Clone();
            if(!AtlasWaysideReading.TryRead(world,ahead,Radius,out var read,out var error))throw new InvalidDataException(error);
            Validate(read);if(!visited.SequenceEqual(world.Memory.visited)||knowledge!=Knowledge())throw new InvalidDataException("只读查询改变了发现状态。");
            notes.Add("ahead read before ride: visualReady="+ready+" cells="+read.area.Cells.Count+" fog/knowledge unchanged");
            }
            Debug.Log("WAYSIDE_SEAM_SETUP "+notes[1]);
        }
        static string Knowledge(){var m=journey.world.Memory;return string.Join("|",m.knownNetworkEdges)+";"+string.Join("|",m.readNetworkReports);}
        static void Validate(AtlasWaysideReading r){
            if(r.area.Cells.Count!=61||r.area.Cells.Select(c=>c.CellId).Distinct().Count()!=61)throw new InvalidDataException("跨区范围缺格或重复格。");
            if(r.area.TerrainRevision!=journey.world.Plan.worldId)throw new InvalidDataException("读到了不同世界。");
            foreach(var c in r.area.Cells){if(!journey.world.TryCell(c.MapLocalCenter,out _,out var cell))throw new InvalidDataException("附近格没有源事实。");}
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}Setup();return;}
                if(journey.world.Failure!=null)throw new InvalidDataException(journey.world.Failure);
                if(EditorApplication.timeSinceStartup-heartbeat>240)throw new TimeoutException("跨区样段长时间未前进。");
                float arc=journey.Convoy.Progress;
                observation?.Tick(started);
                if(!started){
                    if(!journey.world.ReadyAt(journey.cars[0].position)||journey.WaitingForRegion)return;
                    if(Time.frameCount!=lastFrame){lastFrame=Time.frameCount;settled++;}
                    if(settled<10)return;
                    started=true;Compare("01-跨区前");journey.TogglePause();
                }
                if(arc>previous+.00001f){if(arc-previous>.8f)throw new InvalidDataException("不是连续局部行驶。");advances++;previous=arc;heartbeat=EditorApplication.timeSinceStartup;}
                var change=cursor.Poll(journey,out var r,out var error);
                if(change==AtlasWaysideChange.Unavailable)throw new InvalidDataException(error);
                if(change==AtlasWaysideChange.SameCell){same++;if(r!=null)throw new InvalidDataException("同格有重复快照。");}
                else{
                    Validate(r);if(r.area.CenterCell==lastCell)throw new InvalidDataException("同格重复新样本。");lastCell=r.area.CenterCell;
                    journey.world.Plan.Coordinates(journey.cars[0].position,out int ri,out _,out _);
                    if(priorRegion>=0&&priorRegion!=ri)transitions++;priorRegion=ri;
                    var regions=r.area.Cells.Select(c=>{journey.world.Plan.Coordinates(c.MapLocalCenter,out int region,out _,out _);return region;}).Distinct().OrderBy(i=>i).ToArray();
                    cells.Add(lastCell+"\t"+arc.ToString("F3")+"\t"+ri+"\t"+string.Join(",",regions)+"\t"+r.area.Cells.Count);
                }
                if(stage==0&&arc>=seam+.5f){journey.TogglePause();stage=1;}
                else if(stage==1&&!journey.Convoy.enabled){Compare("02-跨区后停车");journey.TogglePause();stage=2;}
                else if(stage==2&&arc>=end){journey.TogglePause();stage=3;}
                else if(stage==3&&!journey.Convoy.enabled){
                    Compare("03-继续驶入后");
                    if(transitions!=1||priorRegion!=destination||advances<100||cells.Count<15||knowledge!=Knowledge())throw new InvalidDataException("跨区行驶或知识状态不符。");
                    observation?.Save();
                    notes.Add("movingFrames="+advances+" freshReads="+cells.Count+" sameCellPolls="+same+" regionTransitions="+transitions);
                    notes.Add("All 61-cell samples unique and complete; exact wayside/exploration agree at three actual positions; no route knowledge changed.");
                    File.WriteAllLines(Output+"/ride.txt",notes);File.WriteAllLines(Output+"/cells.tsv",new[]{"cell\tarc\tcenterRegion\tcoveredRegions\tcount"}.Concat(cells));
                    Debug.Log("WAYSIDE_SEAM_VERIFIED");Finish(0);
                }
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Compare(string name){
            var world=journey.world;var position=journey.cars[0].position;var visited=(bool[])world.Memory.visited.Clone();
            if(!journey.TryReadWayside(Radius,out var along,out var error)||!AtlasExplorationBundle.TryCapture(world,position,Radius,Vector2.zero,Vector2.up,1,"wayside-seam",27,out var bundle,out error))throw new InvalidDataException(error);
            Validate(along);if(JsonUtility.ToJson(along)!=JsonUtility.ToJson(AtlasWaysideReading.FromArea(world,bundle.context.Area)))throw new InvalidDataException("停车探险与沿途读取不一致。");
            if(!visited.SequenceEqual(world.Memory.visited)||knowledge!=Knowledge())throw new InvalidDataException("读取改变知识或发现。");
            notes.Add(name+" position="+position.ToString("F4")+" center="+along.area.CenterCell+" ready="+world.ReadyAt(position));
            File.WriteAllText(Output+"/"+name+"-bundle.json",bundle.ToJson(true));
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);RegionSceneCapture.Frame(camera,position,23);
            RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+name+".png");
        }
        static void Finish(int code){SessionState.SetBool(Key,false);Time.captureDeltaTime=0;EditorApplication.Exit(code);}
    }
}
