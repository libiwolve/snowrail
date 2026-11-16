using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Snowrail.Map.Regions;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad] public static class WaysidePassageRide
    {
        const string Key="Snowrail.WaysidePassage",Output="../../美术/地区远征-列车经过林业住户",Home="site-n4793";
        const int Radius=8;
        static RegionAtlasJourney journey;static AtlasWaysideCursor cursor;static AtlasSite home;
        static float begin,closest,end,previous;static int advances,unchanged,entries,leaves,stage,lastCell;
        static bool ready,present;static double heartbeat;static string known;
        static readonly List<string> samples=new List<string>();
        static WaysidePassageRide(){EditorApplication.update+=Tick;}
        public static void Run()=>StartRide(false);
        public static void CaptureApproach()=>StartRide(true);
        static int settledFrames,lastFrame=-1;
        static void StartRide(bool approachOnly){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部行驶。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            world.persist=false;world.saveNamespace="-wayside-pass-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Output);SessionState.SetBool(Key+".approach",approachOnly);SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Setup(){
            var world=journey.world;var plan=world.Plan;
            if(world.persist||!plan.UsesRailNetwork||journey.cars.Length!=3)throw new InvalidDataException("没有隔离的三节车行程。");
            home=plan.sites.Single(s=>s.id==Home&&s.inhabitedHousehold);
            var selected=ForestryPass(plan,world.profile);
            if(!journey.Paused)journey.TogglePause();journey.Convoy.SetProgress(6);
            for(int i=0;i<selected.Count;i++){var d=journey.NetworkRoute.decisions[i];if(!journey.Choose(i,Array.IndexOf(d.options,selected[i].edgeId)))throw new InvalidDataException("前置选路失败。");}
            closest=RegionAtlasPlan.ClosestArc(journey.NetworkRoute.points,home.position);begin=closest-34;end=closest+34;
            journey.SetClassroom(false);journey.Convoy.SetProgress(begin);world.Observe(journey.cars[0].position);
            cursor=new AtlasWaysideCursor(Radius);previous=begin;heartbeat=EditorApplication.timeSinceStartup;lastCell=-1;
            known=Knowledge();samples.Clear();Time.captureDeltaTime=1f/20;Application.runInBackground=true;
        }
        internal static List<AtlasNetworkChoice> ForestryPass(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var home=plan.sites.Single(s=>s.id==Home&&s.inhabitedHousehold);
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            var visited=new HashSet<string>();List<AtlasNetworkChoice> selected=null;
            while(queue.Count>0){
                var path=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,path,profile.routeRules.stopBeforeGap);
                float arc=RegionAtlasPlan.ClosestArc(route.points,home.position);
                if(path.Any(c=>c.edgeId=="edge-8")&&Vector3.Distance(AtlasRailGeometry.At(route.points,arc),home.position)<14&&arc>42&&route.stopArc>arc+38){selected=path;break;}
                if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();
                if(visited.Add(d.nodeId+"/"+d.incomingEdgeId))foreach(var e in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(path,d,e));
            }
            if(selected==null)throw new InvalidDataException("没有可实际驶过林业住户的路线。");
            return selected;
        }
        static string Knowledge(){var m=journey.world.Memory;return string.Join("|",m.knownNetworkEdges)+";"+string.Join("|",m.readNetworkReports);}
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}Setup();return;}
                if(journey.world.Failure!=null)throw new InvalidDataException(journey.world.Failure);
                if(EditorApplication.timeSinceStartup-heartbeat>160)throw new TimeoutException("短程行驶没有前进。");
                if(!ready){if(!journey.world.ReadyAt(journey.cars[0].position))return;ready=true;}
                // The local review starts by positioning the convoy on a distant loaded section.
                // Settle the play camera there and warm the offscreen shader variants before the first photo.
                if(stage==0&&settledFrames<12){
                    if(Time.frameCount!=lastFrame){lastFrame=Time.frameCount;settledFrames++;}
                    if(settledFrames==1)Photo("取景预热");
                    return;
                }
                float arc=journey.Convoy.Progress;
                if(arc>previous+.00001f){advances++;heartbeat=EditorApplication.timeSinceStartup;if(arc-previous>.8f)throw new InvalidDataException("取样间距过大。");previous=arc;}
                var change=cursor.Poll(journey,out var r,out var error);
                if(change==AtlasWaysideChange.Unavailable)throw new InvalidDataException(error);
                if(change==AtlasWaysideChange.SameCell){unchanged++;if(r!=null)throw new InvalidDataException("重复返回区域。");}
                else{
                    int cell=r.area.CenterCell;if(cell==lastCell)throw new InvalidDataException("未跨格又重复取样。");lastCell=cell;
                    var center=r.area.Cells.Single(c=>c.CellId==cell);bool found=r.inhabitedHouseholds.Contains(journey.world.Plan.worldId+"/"+Home);
                    if(found&&!present)entries++;if(!found&&present)leaves++;present=found;
                    samples.Add(cell+"\t"+arc.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+"\t"+center.Terrain+"\t"+center.BiomeName+"\t"+(found?"yes":"no")+"\t"+r.area.Places.Count);
                }
                if(stage==0){Compare("01-接近",false);if(SessionState.GetBool(Key+".approach",false)){Debug.Log("WAYSIDE_APPROACH_RECAPTURED");Finish(0);return;}stage=1;journey.TogglePause();}
                else if(stage==1&&arc>=closest){if(!present)throw new InvalidDataException("车头最近处没有识别到住户。");journey.TogglePause();stage=2;}
                else if(stage==2&&!journey.Convoy.enabled){Compare("02-经过",true);journey.TogglePause();stage=3;}
                else if(stage==3&&arc>=end){
                    Compare("03-驶离",false);
                    if(entries!=1||leaves!=1||advances<50||samples.Count<12||unchanged<=samples.Count||known!=Knowledge())throw new InvalidDataException("沿途读数、路况知识或连续行驶不符。");
                    File.WriteAllLines(Output+"/cells.tsv",new[]{"centerCell\tarc\tterrain\tbiome\thouseholdInRange\tplaceCount"}.Concat(samples));
                    File.WriteAllLines(Output+"/ride.txt",new[]{journey.world.Plan.worldId,"radius="+Radius+" start="+begin+" closest="+closest+" end="+end,"movingFrames="+advances+" freshReads="+samples.Count+" sameCellPolls="+unchanged+" entries="+entries+" leaves="+leaves,"approach / passing paused / departed: exact wayside and exploration agree; no new knowledge"});
                    Debug.Log("WAYSIDE_PASSAGE_VERIFIED");Finish(0);
                }
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Compare(string name,bool expect){
            var world=journey.world;var pt=journey.cars[0].position;
            if(!journey.TryReadWayside(Radius,out var r,out var err)||!AtlasExplorationBundle.TryCapture(world,pt,Radius,Vector2.zero,Vector2.up,1,"wayside-passage",17,out var bundle,out err))throw new InvalidDataException(err);
            var stop=AtlasWaysideReading.FromArea(world,bundle.context.Area);
            if(JsonUtility.ToJson(stop)!=JsonUtility.ToJson(r)||present!=expect||r.area.CenterCell!=lastCell)throw new InvalidDataException("当前行车与探险的附近事实不一致："+name);
            var record=r.area.Places.FirstOrDefault(p=>p.PlaceId==world.Plan.worldId+"/"+Home);
            if((record!=null)!=expect||(expect&&(record.RouteConnected||record.DesignStatus!="InhabitedHouseholdInventoryUnknown")))throw new InvalidDataException("住户被误认为接轨或供给点。");
            if(expect)File.WriteAllText(Output+"/passing-bundle.json",bundle.ToJson(true));
            Photo(name);
        }
        static void Photo(string name){
            var pt=journey.cars[0].position;var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
            RegionSceneCapture.Frame(camera,pt,23);RegionSceneCapture.Capture(camera,Output+"/"+name+".png");
        }
        static void Finish(int code){SessionState.SetBool(Key,false);Time.captureDeltaTime=0;EditorApplication.Exit(code);}
    }
}
