using System;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // Reconnect the existing yard to the saved graph. Keep the yard, coal source and buildings.
    public static class AtlasNetworkMineConnection
    {
        public static void Connect(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var network=plan.railNetwork;var yard=plan.traces.Single(t=>t.ruleId=="coal-town-yard");
            if(network.nodes.Any(n=>n.placeId==yard.id))throw new InvalidOperationException("采装场已接入路网，不重复铺设。");
            var rule=profile.traces.rules.Single(r=>r.id==yard.ruleId);var cfg=profile.mineSiding;cfg.Validate();
            var rotation=Quaternion.Euler(0,yard.yaw,0);var end=yard.position+rotation*rule.loadingEnd;
            var heading=rotation*new Vector3(cfg.arrivalHeading.x,0,cfg.arrivalHeading.y).normalized;
            var bounds=AtlasSettlementEdges.ModuleBounds(new CompactSiteModule{prefab=rule.variants[yard.variant],scale=1,yaw=yard.yaw});
            foreach(var edge in network.edges.Where(e=>e.points.Any(p=>AtlasTracePlanner.Horizontal(p,yard.position)<yard.radius+3))){
                if(network.hazards.Any(h=>h.edgeId==edge.id))throw new InvalidOperationException("采装场避让涉及原灾害线路，需明确迁移阻断位置。");
                edge.points=AtlasTransportPlanner.NetworkAvoidingPlace(plan,profile.routeRules,edge.points,yard.position,yard.radius+5);
            }
            AtlasNetworkJunctions.Populate(plan,profile.networkLayout);
            var field=new RegionAtlasField(plan,profile);AtlasMineSiding selected=null;AtlasRailEdge parent=null;
            var rejects=new System.Collections.Generic.Dictionary<string,int>();
            void Rejected(string why){if(!rejects.ContainsKey(why))rejects[why]=0;rejects[why]++;}
            foreach(var edge in network.edges.OrderBy(e=>e.points.Min(p=>AtlasTracePlanner.Horizontal(p,yard.position)))){
                var access=edge.points.OrderBy(p=>AtlasTracePlanner.Horizontal(p,yard.position)).First();
                if(AtlasTracePlanner.Horizontal(access,yard.position)>rule.railDistance.y)continue;
                var candidate=AtlasMineSidings.Find(plan,profile,field,edge.points,-1,access,end,heading,yard.position,yard.radius,new[]{bounds},yard.relatedSiteId,false,edge.points.Length,yard.id,Rejected);
                if(candidate==null)continue;
                float split=RegionAtlasPlan.Length(edge.points.Take(candidate.sourceVertex+1).ToArray());
                if(network.hazards.Any(h=>h.edgeId==edge.id&&split>=h.fromArc-profile.routeRules.stopBeforeGap-12&&split<=h.toArc+profile.routeRules.stopBeforeGap+12))continue;
                if(candidate.points.Any(p=>AtlasTracePlanner.Horizontal(p,yard.position)<yard.radius&&p.y<yard.position.y+.12f))continue;
                if(selected==null||RegionAtlasPlan.Length(candidate.points)<RegionAtlasPlan.Length(selected.points)){selected=candidate;parent=edge;}
            }
            if(selected==null)throw new InvalidOperationException("原采装场没有满足净空与坡度的接轨位置，保留场地不搬迁。"+string.Join(",",rejects.Select(p=>p.Key+"="+p.Value)));
            int vertex=selected.sourceVertex;float cut=RegionAtlasPlan.Length(parent.points.Take(vertex+1).ToArray());
            string joinId="mine-switch-"+yard.id,endId="mine-loader-"+yard.id,tailId=parent.id+"-after-mine",spurId="mine-rail-"+yard.id,demandId="mine-freight-"+yard.id;
            var tail=new AtlasRailEdge{id=tailId,fromNodeId=joinId,toNodeId=parent.toNodeId,role=parent.role,demandIds=(string[])parent.demandIds.Clone(),points=parent.points.Skip(vertex).ToArray()};
            parent.toNodeId=joinId;parent.points=parent.points.Take(vertex+1).ToArray();
            var spur=new AtlasRailEdge{id=spurId,fromNodeId=joinId,toNodeId=endId,role=AtlasRailRole.Industrial,demandIds=new[]{demandId},points=selected.points};
            foreach(var hazard in network.hazards.Where(h=>h.edgeId==parent.id&&h.fromArc>cut)){
                hazard.edgeId=tailId;hazard.fromArc-=cut;hazard.toArc-=cut;
            }
            foreach(var demand in network.demands)if(demand.edgeIds.Contains(parent.id))demand.edgeIds=demand.edgeIds.SelectMany(id=>id==parent.id?new[]{id,tailId}:new[]{id}).ToArray();
            network.nodes=network.nodes.Concat(new[]{new AtlasRailNode{id=joinId,position=selected.points[0]},new AtlasRailNode{id=endId,position=end,placeId=yard.id}}).ToArray();
            network.edges=network.edges.Concat(new[]{tail,spur}).ToArray();
            network.demands=network.demands.Append(new AtlasRailDemand{id=demandId,fromSiteId=yard.relatedSiteId,toPlaceId=yard.id,reason="原矿镇采装场的运煤装车线",role=AtlasRailRole.Industrial,length=RegionAtlasPlan.Length(spur.points),edgeIds=new[]{spur.id}}).ToArray();
            selected.sourceLine=-1;plan.mineSidings=new[]{selected};
            AtlasNetworkJunctions.Populate(plan,profile.networkLayout);
            plan.overpasses=AtlasOverpassPlanner.Select(plan,profile.overpasses);plan.reports=AtlasReportPlanner.Select(plan,profile);
        }
    }
}
