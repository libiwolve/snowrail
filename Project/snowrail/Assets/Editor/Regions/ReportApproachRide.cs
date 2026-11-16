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
    [InitializeOnLoad] public static class ReportApproachRide
    {
        const string Key="Snowrail.ReportApproachRide";
        static bool Landslide=>SessionState.GetBool(Key+".landslide",false);
        static bool Dispatch=>SessionState.GetBool(Key+".dispatch",false);
        static string Output=>Landslide?"../../美术/地区远征-落石支线查阅":Dispatch?"../../美术/地区远征-核坑旧线去向":"../../美术/地区远征-岔口查阅实跑";
        static RegionAtlasJourney journey;static RegionAtlasView view;static AtlasReport report;
        static int stage,frame,decision,advances;static float near,end,previous;static double heartbeat;
        static readonly List<string> notes=new List<string>();
        static ReportApproachRide(){EditorApplication.update+=Tick;}
        public static void Run()=>Start(false);
        public static void RunWithInterface()=>Start(true);
        public static void CaptureReading(){SessionState.SetBool(Key+".captureOnly",true);Start(true);}
        public static void CaptureDispatch(){SessionState.SetBool(Key+".dispatch",true);CaptureReading();}
        public static void CaptureLandslide(){SessionState.SetBool(Key+".landslide",true);CaptureReading();}
        static void Start(bool interfaceCapture){
            if(!Application.isBatchMode&&!interfaceCapture)throw new InvalidOperationException("仅供隔离短程检查。");
            if(interfaceCapture){var game=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.Show();game.maximized=true;game.Focus();}
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;
            world.saveNamespace="-report-approach-"+Guid.NewGuid().ToString("N");Directory.CreateDirectory(Output);
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Setup(){
            var world=journey.world;var plan=world.Plan;view=Object.FindObjectOfType<RegionAtlasView>();
            if(world.persist)throw new InvalidDataException("不能使用用户存档。");
            report=Landslide?plan.reports.Single(r=>r.hazardEdgeId=="edge-25"):Dispatch?plan.reports.Single(r=>r.dispatchCabinet):plan.reports.Single(r=>r.hazardEdgeId=="edge-9");
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            var seen=new HashSet<string>();List<AtlasNetworkChoice> choices=null;
            while(queue.Count>0){var path=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,path,world.profile.routeRules.stopBeforeGap);
                if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();
                if(d.nodeId==report.junctionNodeId&&d.incomingEdgeId==report.approachEdgeId){choices=path;break;}
                if(seen.Add(d.nodeId+"/"+d.incomingEdgeId))foreach(string edge in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(path,d,edge));
            }
            if(choices==null)throw new InvalidDataException("记录前岔口不可达。");
            if(!journey.Paused)journey.TogglePause();journey.Convoy.SetProgress(6);
            for(int i=0;i<choices.Count;i++)if(!journey.Choose(i,Array.IndexOf(journey.NetworkRoute.decisions[i].options,choices[i].edgeId)))throw new InvalidDataException("前置选路失败。");
            decision=journey.NetworkRoute.decisions.Length-1;near=RegionAtlasPlan.ClosestArc(journey.NetworkRoute.points,report.railPosition);
            float begin=near-24;journey.Convoy.SetProgress(begin);journey.SetClassroom(false);world.Observe(journey.cars[0].position);
            previous=begin;frame=Time.frameCount;heartbeat=EditorApplication.timeSinceStartup;Time.captureDeltaTime=.05f;Application.runInBackground=true;
            notes.Add(plan.worldId);notes.Add("report="+report.id+" begin="+begin+" recordArc="+near+" junctionArc="+journey.NetworkRoute.decisions[decision].arc);
            if(SessionState.GetBool(Key+".captureOnly",false)){journey.Convoy.SetProgress(near);world.Observe(journey.cars[0].position);stage=3;}
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}Setup();return;}
                if(journey.world.Failure!=null)throw new InvalidDataException(journey.world.Failure);
                if(EditorApplication.timeSinceStartup-heartbeat>(Landslide?600:180))throw new TimeoutException("短程没有继续前进。");
                float arc=journey.Convoy.Progress;if(arc>previous+.00001f){advances++;previous=arc;heartbeat=EditorApplication.timeSinceStartup;}
                if(stage==0&&Time.frameCount>frame+12){
                    if(!journey.world.ReadyAt(journey.cars[0].position))return;
                    if(journey.VisibleRouteRecord!=null)throw new InvalidDataException("起点已在查阅范围。");
                    CheckUnknown();Photo("01-接近前");journey.TogglePause();stage=1;
                }else if(stage==1&&journey.VisibleRouteRecord?.id==report.id){
                    CheckUnknown();if(journey.ReadLocalReport())throw new InvalidDataException("行驶中读到了抄件。");
                    Photo("02-行驶中轻提示");stage=2;
                }else if(stage==2&&arc>=near){journey.TogglePause();frame=Time.frameCount;stage=3;
                }else if(stage==3&&Time.frameCount>frame+4){
                    if(Landslide&&(journey.world.Preparing||!journey.world.ReadyAt(journey.cars[0].position)))return;
                    if(journey.Convoy.enabled||journey.NearbyRouteRecord?.id!=report.id)throw new InvalidDataException("未在记录旁停车。");
                    CheckUnknown();Photo("03-停车可查阅");frame=Time.frameCount;stage=4;
                }else if(stage==4&&Time.frameCount>frame+4){
                    if(!journey.ReadLocalReport()||!journey.ReadLocalReport())throw new InvalidDataException("主动查阅失败。");
                    var memory=journey.world.Memory;
                    if(memory.knownNetworkEdges.Count!=1||memory.knownNetworkEdges[0]!=report.hazardEdgeId||memory.readNetworkReports.Count!=1)throw new InvalidDataException("没有仅揭示一条线路。");
                    var d=journey.NetworkRoute.decisions[decision];int known=0;
                    for(int i=0;i<d.options.Length;i++)if(journey.ChoiceStatus(decision,i)=="已知前方阻断")known++;
                    if(known!=1||!journey.RecordMatchesDecision(decision,report))throw new InvalidDataException("路线状态或正文归属错误。");
                    if(!journey.LastRouteRecord.Contains("驶入后需沿原轨退回。"))throw new InvalidDataException("记录缺少返程后果。 ");
                    if(Landslide&&!journey.LastRouteRecord.Contains("林业镇方向"))throw new InvalidDataException("落石支线目的地方向缺失。");
                    if(Dispatch){
                        var text=journey.LastRouteRecord;
                        if(!text.Contains("旧线站名：矿业镇 — 渔业村")||!AtlasNetworkNotes.Read(journey.world.Plan,memory).SequenceEqual(new[]{text}))
                            throw new InvalidDataException("抄件站名或保存笔记不符。");
                        var observed=JsonUtility.FromJson<AtlasJourneyMemory>(JsonUtility.ToJson(memory));
                        observed.readNetworkReports.Clear();
                        if(AtlasNetworkNotes.Read(journey.world.Plan,observed).Any(n=>n.Contains("旧线站名")))throw new InvalidDataException("仅观察断口时泄露了抄件。");
                    }
                    Photo("04-查阅后单线记录");notes.Add(journey.LastRouteRecord);frame=Time.frameCount;stage=5;
                }else if(stage==5&&Time.frameCount>frame+4){
                    if(SessionState.GetBool(Key+".captureOnly",false)){
                        File.WriteAllLines(Output+"/reading-capture.txt",notes);SessionState.SetBool(Key+".captureOnly",false);stage=7;frame=Time.frameCount;return;
                    }
                    var d=journey.NetworkRoute.decisions[decision];int choice=Array.FindIndex(d.options,e=>e!=report.outgoingEdgeId);
                    var position=journey.cars[0].position;
                    if(choice<0||!journey.Choose(decision,choice)||Vector3.Distance(position,journey.cars[0].position)>.01f)throw new InvalidDataException("选路失败或跳车。");
                    end=Mathf.Min(journey.NetworkRoute.decisions[decision].arc+12,journey.NetworkRoute.stopArc);
                    if(end<=arc+1)throw new InvalidDataException("选路后没有前进余量。");
                    notes.Add("selected="+d.options[choice]+" end="+end+" nextEnd="+journey.NetworkRoute.end);journey.TogglePause();stage=6;
                }else if(stage==6&&(arc>=end-.05f||journey.Convoy.Stopped)){
                    journey.TogglePause();Photo("05-通过岔口");
                    if(advances<50||journey.world.Memory.knownNetworkEdges.Count!=1)throw new InvalidDataException("没有实际短行驶或泄露其他方向。");
                    notes.Add("advancingFrames="+advances+" screen="+Screen.width+"x"+Screen.height+"; button handlers invoked directly, not mouse-click verification.");
                    File.WriteAllLines(Output+"/result.txt",notes);frame=Time.frameCount;stage=7;
                }else if(stage==7&&Time.frameCount>frame+8){Debug.Log("REPORT_APPROACH_RIDE_PASS");SessionState.SetBool(Key,false);
                    if(!Application.isBatchMode){var game=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.maximized=false;}EditorApplication.Exit(0);}
            }catch(Exception e){Debug.LogException(e);SessionState.SetBool(Key,false);EditorApplication.Exit(1);}
        }
        static void CheckUnknown(){
            if(journey.world.Memory.knownNetworkEdges.Count!=0||journey.world.Memory.readNetworkReports.Count!=0)throw new InvalidDataException("查阅前泄露知识。");
            for(int i=0;i<journey.ChoiceCount(decision);i++)if(journey.ChoiceStatus(decision,i)!="通行未核实")throw new InvalidDataException("未知路线状态不符。");
        }
        static void Photo(string name){
            int next=journey.FindDecision(out float remaining);notes.Add(name+" arc="+journey.Convoy.Progress+" paused="+journey.Paused+" remaining="+remaining+" expanded="+view.ShowApproach(next,remaining,journey.Convoy.speed)+" record="+journey.VisibleRouteRecord?.id);
            File.WriteAllLines(Output+"/progress.txt",notes);
            // ScreenCapture includes the actual OnGUI; the separate camera shot does not.
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Output+"/"+name+"-界面.png"));
            view.FrameSandbox(journey.world.Plan,journey.world.Field,journey.cars[0].position,view.nearSize,true);
            RegionSceneCapture.Capture(view.mapCamera,Output+"/"+name+"-地图.png");
        }
    }
}
