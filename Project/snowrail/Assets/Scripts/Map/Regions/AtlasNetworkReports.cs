using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Knowledge is deliberately separate from the network's physical hazards.
    public static class AtlasNetworkReports
    {
        // Select has always saved the hazard identity in the report key; old read reports
        // therefore identify one obstruction even when several lie on the same edge.
        internal static string ReportId(string hazardId)=>"network-report-"+hazardId;
        internal static bool KnowsHazard(AtlasJourneyMemory memory,string hazardId,string reportId)=>
            memory.witnessedNetworkHazards?.Contains(hazardId)==true||memory.readNetworkReports?.Contains(reportId)==true;

        // Player-facing consumers get only confirmed knowledge; false means unverified, never clear.
        public static bool KnownObstruction(RegionAtlasWorld world,string nodeId,string outgoingEdgeId){
            var h=CorridorHazard(world.Plan.railNetwork,nodeId,outgoingEdgeId);
            return h!=null&&KnowsHazard(world.Memory,h.id,ReportId(h.id));
        }
        public static AtlasNetworkHazard CorridorHazard(AtlasRailNetwork network,string nodeId,string edgeId){
            var visited=new HashSet<string>();
            while(visited.Add(edgeId)){
                var edge=network.edges.Single(e=>e.id==edgeId);
                bool reverse=edge.toNodeId==nodeId;
                if(!reverse&&edge.fromNodeId!=nodeId)throw new ArgumentException("线路不属于此岔口。");
                var hazard=(network.hazards??Array.Empty<AtlasNetworkHazard>()).Where(h=>h.edgeId==edgeId)
                    .OrderBy(h=>reverse?-h.toArc:h.fromArc).FirstOrDefault();
                if(hazard!=null)return hazard;
                nodeId=reverse?edge.fromNodeId:edge.toNodeId;
                if(network.nodes.Any(n=>n.id==nodeId&&n.siteId==network.endSiteId))return null;
                var exits=network.edges.Where(e=>e.id!=edgeId&&(e.fromNodeId==nodeId||e.toNodeId==nodeId)).ToArray();
                if(exits.Length!=1)return null; // Never reveal what lies beyond another choice.
                edgeId=exits[0].id;
            }
            return null;
        }

        public static AtlasReport[] Select(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var result=new List<AtlasReport>();var covered=new HashSet<string>();
            var seen=new HashSet<string>();var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            var network=plan.railNetwork;var cfg=profile.reports;
            var original=plan.reports;
            try{
                plan.reports=Array.Empty<AtlasReport>();
                while(queue.Count>0){
                    var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(network,choices,profile.routeRules.stopBeforeGap);
                    if(route.end!=AtlasNetworkEnd.Decision)continue;
                    var decision=route.decisions.Last();
                    if(!seen.Add(decision.nodeId+"/"+decision.incomingEdgeId))continue;
                    foreach(string edgeId in decision.options){
                        queue.Enqueue(AtlasNetworkNavigation.Choose(choices,decision,edgeId));
                        var hazard=CorridorHazard(network,decision.nodeId,edgeId);
                        if(hazard==null||covered.Contains(hazard.id))continue;
                        // All preceding choices are physically reachable. Stay after the previous fork
                        // and far enough before this fork to read the record and still change direction.
                        float earliest=route.decisions.Length>1?route.decisions[route.decisions.Length-2].arc+5:5;
                        float back=Mathf.Max(cfg.readDistance+6,profile.routeRules.stopBeforeGap+6);
                        var field=new RegionAtlasField(plan,profile);AtlasReport report=null;
                        for(float before=back;before<=back+36;before+=6){
                            float arc=decision.arc-before;if(arc<earliest)break;
                            bool military=hazard.kind==AtlasNetworkHazardKind.NuclearGap&&cfg.militaryDispatchEnabled;
                            report=AtlasReportPlanner.FindOnBank(plan,field,cfg,null,-1,-1,AtlasRailGeometry.At(route.points,arc),military,!military);
                            if(report!=null)break;
                        }
                        if(report==null)continue;
                        report.id=ReportId(hazard.id);report.junctionNodeId=decision.nodeId;
                        report.approachEdgeId=decision.incomingEdgeId;report.outgoingEdgeId=edgeId;report.hazardEdgeId=hazard.edgeId;
                        report.siteId=network.nodes.Single(n=>n.id==decision.nodeId).siteId;
                        result.Add(report);covered.Add(hazard.id);plan.reports=result.ToArray();
                    }
                }
                return result.ToArray();
            }finally{plan.reports=original;}
        }

        public static string Description(AtlasNetworkHazardKind kind){
            switch(kind){
                case AtlasNetworkHazardKind.NuclearGap:return "旧基地坑沿钢轨断开，末班车曾原路退回";
                case AtlasNetworkHazardKind.CollapsedBridge:return "河上桥跨已坠落，两岸只剩残轨";
                case AtlasNetworkHazardKind.Landslide:return "山坡落石埋住轨道，线路不能穿越";
                default:return "前方路基坠入深谷，线路不能穿越";
            }
        }
        public static string Text(RegionAtlasPlan plan,AtlasReport report){
            var hazard=CorridorHazard(plan.railNetwork,report.junctionNodeId,report.outgoingEdgeId);
            if(hazard==null||hazard.edgeId!=report.hazardEdgeId)throw new InvalidOperationException("路况记录与保存线路不一致。");
            var decision=new AtlasNetworkDecision{nodeId=report.junctionNodeId};
            var junction=plan.railNetwork.nodes.Single(n=>n.id==report.junctionNodeId);
            if(!plan.Coordinates(junction.position,out int region,out _,out _))throw new InvalidOperationException("路况记录对应岔口不在地图内。");
            string service=report.dispatchCabinet&&hazard.kind==AtlasNetworkHazardKind.NuclearGap?FormerService(plan,report,hazard.edgeId):"";
            return plan.regions[region].name+" · "+report.source+service+"\n岔口"+AtlasNetworkNavigation.Direction(plan,decision,report.outgoingEdgeId)+
                "\n记录注明："+Description(hazard.kind)+"。\n驶入后需沿原轨退回。\n其余方向没有记录。";
        }
        // The dispatch copy names its own pre-war service. An unknown or shared line has no invented destination.
        static string FormerService(RegionAtlasPlan plan,AtlasReport report,string edgeId){
            var net=plan.railNetwork;var edge=net.edges.Single(e=>e.id==edgeId);
            var matches=(net.demands??Array.Empty<AtlasRailDemand>()).Where(d=>d.role==AtlasRailRole.Industrial&&
                (d.fromSiteId==report.siteId||d.toSiteId==report.siteId)&&d.edgeIds!=null&&d.edgeIds.Contains(edgeId)&&
                edge.demandIds!=null&&edge.demandIds.Contains(d.id)).Take(2).ToArray();
            if(matches.Length!=1)return "";
            var service=matches[0];var a=plan.sites.FirstOrDefault(s=>s.id==service.fromSiteId);
            var b=plan.sites.FirstOrDefault(s=>s.id==service.toSiteId);
            if(a==null||b==null||a==b||string.IsNullOrWhiteSpace(a.name)||string.IsNullOrWhiteSpace(b.name))return "";
            return "\n旧线站名："+a.name+" — "+b.name;
        }
        public static bool Read(RegionAtlasWorld world,AtlasReport report){
            var hazard=CorridorHazard(world.Plan.railNetwork,report.junctionNodeId,report.outgoingEdgeId);
            if(hazard==null||hazard.edgeId!=report.hazardEdgeId)return false;
            if(!world.Memory.knownNetworkEdges.Contains(hazard.edgeId))world.Memory.knownNetworkEdges.Add(hazard.edgeId);
            if(!world.Memory.readNetworkReports.Contains(report.id))world.Memory.readNetworkReports.Add(report.id);
            world.Save();return true;
        }
    }
}
