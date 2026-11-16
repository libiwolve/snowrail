using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    // The same authored stages used for the retained candidate, now available to ordinary generation.
    public static class AtlasNetworkAssembly
    {
        public static RegionAtlasPlan Build(RegionAtlasPlan source,RegionAtlasProfile profile){
            profile.Validate();
            if(!profile.enableRailNetwork||source.UsesRailNetwork)throw new InvalidOperationException("网络装配需要已启用的源配方与未装配的自然/聚落事实。");
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(source));
            var p=UnityEngine.Object.Instantiate(profile);
            try{
                Debug.Log("NETWORK_ASSEMBLY transport");
                plan.railNetwork=AtlasRailNetworkPlanner.Build(plan,p.routeRules,p.networkLayout);plan.railNetworkRevision=1;
                // Old line indices are not graph edges. Reattach these layers to the actual network.
                plan.turnouts=Array.Empty<AtlasTurnout>();plan.linePoles=Array.Empty<AtlasLinePole>();plan.reports=Array.Empty<AtlasReport>();
                plan.routeDamage=Array.Empty<AtlasRouteDamage>();plan.overpasses=Array.Empty<AtlasOverpass>();plan.tunnels=Array.Empty<AtlasRailTunnel>();plan.mineSidings=Array.Empty<AtlasMineSiding>();
                foreach(var s in plan.sites)s.supplementalRailLine=-1;
                plan.overpasses=AtlasOverpassPlanner.Select(plan,p.overpasses);
                Debug.Log("NETWORK_ASSEMBLY hazards");
                AtlasNetworkHazardPlanner.Populate(plan,p,p.networkHazards);
                AtlasNetworkJunctions.Populate(plan,p.networkLayout);
                plan.overpasses=AtlasOverpassPlanner.Select(plan,p.overpasses);plan.reports=AtlasReportPlanner.Select(plan,p);
                p.mineSiding=p.networkMineSiding;
                if(plan.traces.Any(t=>t.ruleId=="coal-town-yard"))AtlasNetworkMineConnection.Connect(plan,p);
                Debug.Log("NETWORK_ASSEMBLY furniture-and-tunnel");
                plan.turnouts=AtlasTurnouts.Select(plan,p);plan.linePoles=AtlasLinePoles.Select(plan,p);
                AtlasTunnelPlanner.Populate(plan,p);
                if(p.networkHazards.enableCliffFreight){
                    Debug.Log("NETWORK_ASSEMBLY cliff-freight");
                    RegionAtlasPlan selected=null;
                    foreach(var option in AtlasCliffFreight.Options(plan,p)){
                        var trial=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));
                        var hazard=AtlasCliffFreight.Connect(trial,p,option);
                        if(!trial.reports.Any(r=>r.hazardEdgeId==hazard.edgeId)||trial.reports.Length!=trial.railNetwork.hazards.Length||!Reachable(trial,p))continue;
                        selected=trial;break;
                    }
                    if(selected!=null)plan=selected;
                    else Debug.LogWarning("本地形没有兼顾提前路况和可达性的崖口货运线，未伪造断崖。");
                }
                // Run after mine/cliff connections, which can rebuild junctions, and after
                // tunnels/furniture so the final bends respect their retained positions.
                int stationBends=AtlasNetworkJunctions.RoundThroughStations(plan,p.networkLayout);
                Debug.Log("NETWORK_ASSEMBLY through-station-bends="+stationBends);
                Debug.Log("NETWORK_ASSEMBLY households");
                AtlasWildHouseholds.Populate(plan,p);
                if(p.networkLayout.timberCorridor&&p.networkLayout.timberCorridor.enabledLayer)
                    foreach(var cliff in plan.railNetwork.hazards.Where(h=>h.kind==AtlasNetworkHazardKind.Cliff))AtlasTimberCorridor.Apply(plan,p,cliff);
                if(!Reachable(plan,p))throw new InvalidOperationException("装配后的铁路缺少可达终点、已建矿场或危险分支。");
                Debug.Log("NETWORK_ASSEMBLY_COMPLETE");return plan;
            }finally{
                if(Application.isPlaying)UnityEngine.Object.Destroy(p);else UnityEngine.Object.DestroyImmediate(p);
            }
        }
        static bool Reachable(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            var seen=new HashSet<string>();var hits=new HashSet<string>();var terminals=new HashSet<string>();bool goal=false;
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                if(route.end==AtlasNetworkEnd.Obstruction)hits.Add(route.hazardId);
                if(route.end==AtlasNetworkEnd.Destination)goal=true;
                if(route.end==AtlasNetworkEnd.Terminus)terminals.Add(route.endNodeId);
                if(route.end!=AtlasNetworkEnd.Decision)continue;
                var d=route.decisions.Last();if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                foreach(var edge in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,edge));
            }
            return goal&&plan.railNetwork.hazards.All(h=>hits.Contains(h.id))&&
                plan.railNetwork.nodes.Where(n=>plan.traces.Any(t=>t.id==n.placeId&&t.ruleId=="coal-town-yard")).All(n=>terminals.Contains(n.id));
        }
    }
}
