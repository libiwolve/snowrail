using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Snowrail.Train;

namespace Snowrail.Map.Regions
{
    [DefaultExecutionOrder(-100)]
    public sealed class RegionAtlasJourney : MonoBehaviour
    {
        public RegionAtlasWorld world;public Transform[] cars;public bool classroom;
        public float spacing=1.8f,bogieHalf=.6f;
        [Tooltip("仅独立演示可覆盖巡航速度；0 使用正常站间节奏。")]
        [Min(0)] public float cruiseSpeedOverride;
        [Header("驾驶手感（沙盘单位 / 秒²）")]
        [Min(.01f)] public float acceleration=.35f,braking=.55f;
        public TrainConvoy Convoy{get;private set;}
        public bool Paused{get;private set;}=true;
        public bool EventStopHeld{get;private set;}
        public bool WaitingForRegion{get;private set;}
        public bool IsStationary=>Convoy&&(Convoy.Stopped||Convoy.CurrentSpeed<=.001f);
        public bool Returning=>world.Memory.returning;
        public float RouteLength=>Convoy?Convoy.track.Length:0;
        AtlasPacingSegment pacing;RegionAtlasPlan pacingPlan;
        public float ReferenceDistance{
            get{
                if(!world.Plan.UsesRailNetwork)return world.Plan.ReferenceTravelDistance;
                if(pacing==null||pacingPlan!=world.Plan){pacing=AtlasNetworkPacing.Reference(world.Plan);pacingPlan=world.Plan;}
                return pacing.distance;
            }
        }
        public float NormalSpeed=>ReferenceDistance/world.profile.typicalStopSeconds;
        public float CruiseSpeed=>Speed();
        float saveAt;
        TrainRailSpline scannedTrack;float nextScan,safeUntil;int visualRevision=-1,scannedRegion=-1;bool brakingForRegion;
        const float ChoiceLockDistance=8;
        float[] decisionArcs;
        public AtlasNetworkRoute NetworkRoute{get;private set;}
        public bool NetworkMode=>world&&world.Plan!=null&&world.Plan.UsesRailNetwork;
        public int RetreatDecision=>NetworkMode?world.Memory.networkRetreatDecision:world.Memory.retreatLeg;
        AtlasMineVisit mine;
        float CarSpan=>spacing*(cars.Length-1);
        public MineVisitPhase MinePhase=>world.Memory.mineVisit;
        public bool AtMineLoader=>Convoy&&MinePhase==MineVisitPhase.IntoMine&&AtMineStop;
        bool AtMineStop=>Convoy.Stopped||Mathf.Abs(Convoy.Progress-mine.Stop(MinePhase))<.001f;
        public bool MayVisitMine=>Paused&&IsStationary&&NearMineTurnout;
        public bool NearMineTurnout=>Convoy&&mine!=null&&MinePhase==MineVisitPhase.Main&&!Returning&&
            Convoy.Progress>=mine.availableFrom&&Convoy.Progress<mine.splitAt&&!Convoy.Stopped;
        public int NextDecision=>FindDecision(out _);
        // The switch keeps a deterministic alignment. It does not know whether a route is safe.
        public string DefaultExit(AtlasNetworkDecision decision){
            var network=world.Plan.railNetwork;
            var heading=string.IsNullOrEmpty(decision.incomingEdgeId)?
                (network.entryLead.Last()-network.entryLead[network.entryLead.Length-2]).normalized:
                -AtlasNetworkNavigation.ExitDirection(network,decision.nodeId,decision.incomingEdgeId);
            return decision.options.OrderByDescending(id=>Vector3.Dot(heading,AtlasNetworkNavigation.ExitDirection(network,decision.nodeId,id)))
                .ThenBy(id=>id,StringComparer.Ordinal).First();
        }
        void PrepareDefaultExit(){
            if(!NetworkMode||Returning||NetworkRoute.end!=AtlasNetworkEnd.Decision)return;
            // Extend well before the mover's terminal braking zone and region prefetch boundary.
            float lead=Mathf.Max(60,Speed()*world.profile.regionLeadSeconds+20);
            if(NetworkRoute.stopArc-Convoy.Progress>lead)return;
            float at=Convoy.Progress;
            for(int n=0;n<16&&NetworkRoute.end==AtlasNetworkEnd.Decision&&NetworkRoute.stopArc-at<=lead;n++){
                var decision=NetworkRoute.decisions.Last();
                world.Memory.networkChoices=AtlasNetworkNavigation.Choose(world.Memory.networkChoices,decision,DefaultExit(decision));
                NetworkRoute=AtlasNetworkNavigation.Build(world.Plan.railNetwork,world.Memory.networkChoices,world.profile.routeRules.stopBeforeGap);
            }
            Install(at);world.Save();
        }
        public int FindDecision(out float distanceBeforeLock)
        {
            if(NetworkMode){
                distanceBeforeLock=0;if(!Convoy||Returning||NetworkRoute==null)return -1;
                var demo=GetComponent<SandboxDemoJourney>();
                var d=demo&&demo.SingleChoice?NetworkRoute.decisions.FirstOrDefault(v=>v.arc-3>=Convoy.Progress&&demo.Allows(v)):AtlasNetworkJunctions.Upcoming(NetworkRoute,Convoy.Progress);if(d==null)return -1;
                distanceBeforeLock=d.arc-3-Convoy.Progress;return d.index;
            }
            distanceBeforeLock=0;if(!Convoy||Returning||MinePhase!=MineVisitPhase.Main||decisionArcs==null)return -1;
            for(int i=0;i<decisionArcs.Length;i++){
                float left=decisionArcs[i]-ChoiceLockDistance-Convoy.Progress;
                if(float.IsInfinity(left)||left<=0)continue;
                distanceBeforeLock=left;return i;
            }
            return -1;
        }
        public bool RestoredJourney { get; private set; }
        void Start()
        {
            world.Initialize();var m=world.Memory;RestoredJourney=m.hasJourney;mine=NetworkMode?null:AtlasMineVisit.From(world.Plan,m.choices,CarSpan,bogieHalf,ChoiceLockDistance);
            if(m.mineVisit!=MineVisitPhase.Main&&(mine==null||m.progress>mine.Stop(m.mineVisit)+.1f))
                throw new InvalidDataException("此矿区行程不能按当前编组恢复。");
            if(m.returning||m.mineVisit==MineVisitPhase.IntoMine)Array.Reverse(cars);
            Install(m.hasJourney?m.progress:spacing*(cars.Length-1)+bogieHalf+1);
            world.Observe(cars[0].position);
        }
        void Install(float progress)
        {
            float initialSpeed=Convoy&&!Convoy.Stopped?Convoy.CurrentSpeed:0;
            bool local=MinePhase!=MineVisitPhase.Main;
            if(!local&&!NetworkMode)mine=AtlasMineVisit.From(world.Plan,world.Memory.choices,CarSpan,bogieHalf,ChoiceLockDistance);
            if(NetworkMode)NetworkRoute=AtlasNetworkNavigation.Build(world.Plan.railNetwork,world.Memory.networkChoices,world.profile.routeRules.stopBeforeGap);
            decisionArcs=local||NetworkMode?null:world.Plan.DecisionArcs(world.Memory.choices);
            var points=NetworkMode?(Vector3[])NetworkRoute.points.Clone():local?mine.Line(MinePhase):world.Plan.Route(world.Memory.choices);if(Returning)Array.Reverse(points);
            var prepared=new TrainRailSpline(points,1,1,0,0,0);var flat=new float[points.Length*3];var tangents=new float[points.Length*2];
            for(int i=0;i<points.Length;i++){flat[i*3]=points[i].x;flat[i*3+1]=points[i].y;flat[i*3+2]=points[i].z;
                var t=(points[Mathf.Min(points.Length-1,i+1)]-points[Mathf.Max(0,i-1)]).normalized;tangents[2*i]=t.x;tangents[2*i+1]=t.z;}
            var curve=new RailCurve{pathId="planned-route",p=flat,t=tangents,length=prepared.Length,step=prepared.Length/(points.Length-1)};
            var curves=new[]{curve};var file=new RailCurveFile{schemaVersion=2,map=world.Plan.worldId,cols=world.Plan.cellColumns*world.Plan.regionColumns,rows=world.Plan.cellRows*world.Plan.regionRows,rootOffset=new float[3],railTopOffset=RailCurveContract.RailTopOffset,curves=curves,pHash=RailCurveContract.HashPackage(curves)};
            string path=Path.Combine(world.SaveDirectory,"planned-route.json");RegionAtlasWorld.WriteAtomic(path,JsonUtility.ToJson(file));
            if(Convoy){Convoy.gameObject.SetActive(false);Destroy(Convoy.gameObject);}
            var go=new GameObject("远征列车 · 既有运动组件");go.SetActive(false);go.transform.SetParent(transform,false);
            var track=go.AddComponent<TrainRailTrack>();track.showLine=false;track.debugCurve=false;track.strictSignature=false;track.curveFileName=path;track.curvePathId=curve.pathId;track.Rebuild();
            if(track.Spline.Points.Length!=points.Length)throw new InvalidOperationException("远征列车轨道被重新采样。");
            var station=new GameObject("远征终点停车").AddComponent<TrainStation>();station.transform.SetParent(go.transform,false);station.terminal=true;station.dwell=0;
            float stopArc=NetworkMode&&!Returning?NetworkRoute.stopArc:local?mine.Stop(MinePhase):track.Length-2;
            if(NetworkMode&&Returning&&world.Memory.networkRetreatDecision>=0){
                float fork=NetworkRoute.decisions[world.Memory.networkRetreatDecision].arc;
                stopArc=track.Length-Mathf.Max(CarSpan+bogieHalf+1,fork-world.profile.routeRules.retreatClearance);
            }
            if(Returning&&world.Memory.retreatLeg>=0){float fork=world.Plan.DecisionArcs(world.Memory.choices)[world.Memory.retreatLeg];
                float forwardClearance=Mathf.Max(spacing*(cars.Length-1)+bogieHalf+1,fork-world.profile.routeRules.retreatClearance);
                stopArc=track.Length-forwardClearance;}
            station.transform.position=track.Spline.PositionAt(stopArc);
            if(local||NetworkMode)station.stopAhead=stopArc-track.Spline.Project(station.transform.position);
            Convoy=go.AddComponent<TrainConvoy>();Convoy.track=track;Convoy.cars=cars;Convoy.stations=new[]{station};Convoy.carSpacing=spacing;Convoy.bogieHalf=bogieHalf;
            Convoy.startOffset=Mathf.Clamp(progress,spacing*(cars.Length-1)+bogieHalf,track.Length-2);
            Convoy.speed=initialSpeed;Convoy.accel=acceleration;Convoy.decel=braking;
            go.SetActive(true);Convoy.enabled=false;Convoy.speed=Paused?0:Speed();Convoy.Place();Remember();
        }
        float Speed()
        {
            if(cruiseSpeedOverride>0)return cruiseSpeedOverride;
            if(!classroom)return NormalSpeed;
            if(NetworkMode)return ReferenceDistance/world.profile.landscape.classroomSeconds;
            var leg=world.Plan.legs[0];
            return (RegionAtlasPlan.Length(leg.approach)+RegionAtlasPlan.Length(leg.north)+RegionAtlasPlan.Length(leg.departure))/world.profile.landscape.classroomSeconds;
        }
        public bool Choose(int leg,bool north)
            =>Choose(leg,north?0:1);
        public bool Choose(int leg,int choice)
        {
            if(NetworkMode){
                if(!Convoy||Returning||NetworkRoute==null||leg<0||leg>=NetworkRoute.decisions.Length)return false;
                var d=NetworkRoute.decisions[leg];if(choice<0||choice>=d.options.Length||Convoy.Progress>d.arc-3)return false;
                var demo=GetComponent<SandboxDemoJourney>();if(demo&&demo.SingleChoice&&!demo.Allows(d))return false;
                if(d.selectedEdgeId==d.options[choice])return true;
                float at=Convoy.Progress;world.Memory.networkChoices=demo&&demo.SingleChoice?demo.Choose(d,d.options[choice]):AtlasNetworkNavigation.Choose(world.Memory.networkChoices,d,d.options[choice]);Install(at);world.Save();return true;
            }
            if(!Convoy||Returning||MinePhase!=MineVisitPhase.Main||choice<0||choice>2||leg<0||leg>=world.Plan.legs.Length)return false;
            float fork=decisionArcs[leg];if(float.IsInfinity(fork)||Convoy.Progress>=fork-ChoiceLockDistance)return false;
            if(world.Memory.choices[leg]==choice)return true;float progress=Convoy.Progress;world.Memory.choices[leg]=choice;Install(progress);world.Save();return true;
        }
        public bool VisitMine(){if(!MayVisitMine)return false;SetMinePhase(MineVisitPhase.ClearSwitch,Convoy.Progress,false);return true;}
        public bool LeaveMine(){if(!AtMineLoader)return false;SetMinePhase(MineVisitPhase.BackToMain,mine.StartOutbound(Convoy.Progress,CarSpan),true);return true;}
        void SetMinePhase(MineVisitPhase phase,float progress,bool reverse){
            if(reverse)Array.Reverse(cars);
            world.Memory.mineVisit=phase;Paused=phase==MineVisitPhase.Main;Install(progress);world.Save();
        }
        public void SetDriving(bool drive){if(!AtMineLoader&&(!drive||!EventStopHeld))Paused=!drive;}
        // Opening a place card commands normal braking, never freezes the mover.
        // Closing the card releases the hold, but departure stays a deliberate player action.
        public void SetEventStop(bool held){if(held&&!EventStopHeld)SetDriving(false);EventStopHeld=held;}
        public void TogglePause()=>SetDriving(Paused);
        public void SetClassroom(bool value){classroom=value;if(Convoy)Convoy.speed=Paused?0:Speed();}
        public void ReverseAtTerminal()
        {
            if(!Convoy||!Convoy.Stopped||MinePhase!=MineVisitPhase.Main)return;float progress=RouteLength-Convoy.Progress+spacing*(cars.Length-1);
            if(NetworkMode){
                if(!Returning)world.Memory.networkRetreatDecision=NetworkRoute.decisions.Where(d=>!string.IsNullOrEmpty(d.selectedEdgeId)&&d.arc<Convoy.Progress-3).Select(d=>d.index).DefaultIfEmpty(-1).Last();
                else{
                    int target=world.Memory.networkRetreatDecision;
                    if(target>=0)world.Memory.networkChoices=world.Memory.networkChoices.Take(target).ToList();
                    else world.Memory.networkChoices.Clear();
                    world.Memory.networkRetreatDecision=-1;
                }
                world.Memory.returning=!Returning;Array.Reverse(cars);Paused=true;Install(progress);world.Save();return;
            }
            if(!Returning)world.Memory.retreatLeg=world.Plan.TerminatedLeg(world.Memory.choices);
            else world.Memory.retreatLeg=-1;
            world.Memory.returning=!Returning;Array.Reverse(cars);Paused=true;Install(progress);world.Save();
        }
        public string TerminalMessage
        {
            get{if(Returning)return RetreatDecision>=0?"已退回岔口，可重新选路":"已返回出发地";
                if(NetworkMode&&NetworkRoute.end==AtlasNetworkEnd.Terminus){
                    var node=world.Plan.railNetwork.nodes.First(n=>n.id==NetworkRoute.endNodeId);
                    if(world.Plan.traces.Any(t=>t.id==node.placeId&&t.ruleId=="coal-town-yard"))return "抵达煤仓装车台，可沿原轨返回岔口";
                }
                if(NetworkMode)return NetworkRoute.end==AtlasNetworkEnd.Decision?"前方道岔，请选择去向":NetworkRoute.end==AtlasNetworkEnd.Destination?"抵达远征终点":NetworkRoute.end==AtlasNetworkEnd.Obstruction?"前方线路中断，可沿原轨退回":"此处为线路尽头，可停车探索或原路返回";
                int leg=world.Plan.TerminatedLeg(world.Memory.choices);return leg<0?"抵达远征终点":world.Plan.legs[leg].End(world.Memory.choices[leg])==AtlasRouteEnd.BrokenTrack?"前方断轨，必须退回岔口":"已到旧货场尽头，此线不通往下一地区";}
        }
        public AtlasReport VisibleRouteRecord=>world&&world.Plan!=null&&cars!=null&&cars.Length>0?AtlasRouteIntel.InReach(world,cars[0].position,Returning):null;
        // Call when the event system needs a new sample, including while moving. Uses the current leading car after reversal.
        public bool TryReadWayside(int radius,out AtlasWaysideReading reading,out string error){
            if(!world||cars==null||cars.Length==0||!cars[0]){reading=null;error="TrainPositionUnavailable";return false;}
            return AtlasWaysideReading.TryRead(world,cars[0].position,radius,out reading,out error);
        }
        public int ChoiceCount(int index)=>NetworkMode?NetworkRoute.decisions[index].options.Length:3;
        public bool ChoiceSelected(int index,int choice)=>NetworkMode?NetworkRoute.decisions[index].selectedEdgeId==NetworkRoute.decisions[index].options[choice]:world.Memory.choices[index]==choice;
        public string ChoiceName(int index,int choice){
            if(NetworkMode){var d=NetworkRoute.decisions[index];var demo=GetComponent<SandboxDemoJourney>();
                if(demo&&demo.SingleChoice&&demo.Allows(d))return d.options[choice]==SandboxDemoBranch.Main?"沿原线前行":"走外侧短线";
                return AtlasNetworkNavigation.Direction(world.Plan,d,d.options[choice]);}
            return AtlasRouteWayfinding.ChoiceName(world.Plan,index,choice);
        }
        public string ChoiceStatus(int index,int choice){
            var demo=GetComponent<SandboxDemoJourney>();if(NetworkMode&&demo&&demo.SingleChoice&&demo.Allows(NetworkRoute.decisions[index]))return "前方重新汇合，两条线均通往下一站";
            if(!NetworkMode)return world.KnowsRoute(index,choice)?AtlasRouteNotes.Status(world.Plan.legs[index].End(choice)):"通行未核实";
            var d=NetworkRoute.decisions[index];
            return AtlasNetworkReports.KnownObstruction(world,d.nodeId,d.options[choice])?"已知前方阻断":"通行未核实";
        }
        public AtlasReport NearbyRouteRecord=>IsStationary?VisibleRouteRecord:null;
        public int NearbyReport=>NearbyRouteRecord?.legIndex??-1;
        public string LastRouteRecord{get;private set;}="";
        public int LastRouteRecordLeg{get;private set;}=-1;
        public string LastRouteRecordNodeId{get;private set;}
        public bool RecordMatchesDecision(int index,AtlasReport nearby)=>NetworkMode?
            LastRouteRecordNodeId==(nearby!=null?nearby.junctionNodeId:index>=0&&index<NetworkRoute.decisions.Length?NetworkRoute.decisions[index].nodeId:null):
            LastRouteRecordLeg==(nearby!=null?nearby.legIndex:index);
        public bool ReadLocalReport(){
            var report=NearbyRouteRecord;if(report==null)return false;
            if(!AtlasRouteIntel.Read(world,report.id,cars[0].position,IsStationary,Returning))return false;
            LastRouteRecord=AtlasRouteIntel.Text(world.Plan,report);LastRouteRecordLeg=report.legIndex;LastRouteRecordNodeId=report.junctionNodeId;return true;
        }
        void Update()
        {
            if(!Convoy)return;
            PrepareDefaultExit();
            if(MinePhase!=MineVisitPhase.Main&&AtMineStop){
                if(MinePhase==MineVisitPhase.IntoMine){if(!Paused){Paused=true;Remember();world.Save();}}
                else if(!Paused&&MinePhase==MineVisitPhase.ClearSwitch)SetMinePhase(MineVisitPhase.IntoMine,mine.StartInbound(Convoy.Progress,CarSpan),true);
                else if(!Paused&&MinePhase==MineVisitPhase.BackToMain)SetMinePhase(MineVisitPhase.Main,mine.Rejoin(Convoy.Progress),false);
            }else if(MinePhase==MineVisitPhase.Main&&Convoy.Stopped&&!Returning){
                if(NetworkMode){
                    if(NetworkRoute.end==AtlasNetworkEnd.Obstruction&&!world.Memory.witnessedNetworkHazards.Contains(NetworkRoute.hazardId)){
                        world.Memory.witnessedNetworkHazards.Add(NetworkRoute.hazardId);
                        if(!world.Memory.knownNetworkEdges.Contains(NetworkRoute.blockedEdgeId))world.Memory.knownNetworkEdges.Add(NetworkRoute.blockedEdgeId);
                        world.Save();
                    }
                }
                else{int terminal=world.Plan.TerminatedLeg(world.Memory.choices);if(terminal>=0)world.RecordRouteObservation(terminal,world.Memory.choices[terminal]);}
            }
            world.Observe(cars[0].position);float speed=Speed();
            float margin=world.profile.regionStopMarginCells*Mathf.Sqrt(3)*world.Plan.hexRadius;
            // Allow room for the mover's largest possible integration step on a slow frame.
            float guard=Convoy.CurrentSpeed*.64f,stop=guard+margin+Convoy.CurrentSpeed*Convoy.CurrentSpeed/(2*Mathf.Max(.01f,braking));
            ScanAhead(Mathf.Max(world.profile.entryDistance,Mathf.Max(speed*world.profile.regionLeadSeconds,stop+margin)));
            float left=safeUntil-Convoy.Progress-margin;
            bool unsafeStep=world.Failure!=null||!world.ReadyAt(cars[0].position)||safeUntil-Convoy.Progress<=guard+.05f;
            if(left>margin)brakingForRegion=false;else if(left<=Mathf.Max(.15f,guard))brakingForRegion=true;
            WaitingForRegion=unsafeStep||brakingForRegion&&Convoy.CurrentSpeed<=.001f;
            // While there is safe track left, use the normal mover to slow down. Never write a new user command.
            float cap=Mathf.Sqrt(2*Mathf.Max(.01f,braking)*Mathf.Max(0,left-guard));
            Convoy.speed=Paused||brakingForRegion?0:Mathf.Min(speed,cap);Convoy.enabled=!unsafeStep;Remember();
            if(Time.unscaledTime>=saveAt){world.Save();saveAt=Time.unscaledTime+10;}
        }
        void ScanAhead(float horizon){
            var track=Convoy.Spline;
            if(track==scannedTrack&&Time.unscaledTime<nextScan&&scannedRegion==world.CurrentRegion&&visualRevision==world.VisualRevision)return;
            scannedTrack=track;scannedRegion=world.CurrentRegion;visualRevision=world.VisualRevision;nextScan=Time.unscaledTime+.2f;
            float last=Convoy.Progress,end=Mathf.Min(RouteLength,last+horizon),step=Mathf.Max(.4f,world.Plan.hexRadius*.75f);
            safeUntil=float.PositiveInfinity;Vector3 p=track.PositionAt(last);
            for(float at=last;;at=Mathf.Min(end,at+step)){
                p=track.PositionAt(at);if(!world.ReadyAt(p)){safeUntil=last;break;}
                last=at;if(at>=end)break;
            }
            world.Prioritize(p);
        }
        public void Remember(){if(!Convoy)return;world.Memory.hasJourney=true;world.Memory.progress=Convoy.Progress;}
        void OnDisable(){if(world&&world.Memory!=null){Remember();world.Save();}}
        void OnApplicationQuit(){Remember();world.Save();}
    }
}
