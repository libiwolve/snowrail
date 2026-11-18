using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    public static class RailNetworkNavigationCheck
    {
        public static void Run(){
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            string folder=RailNetworkStudy.Output+"/"+plan.worldId;
            var network=JsonUtility.FromJson<AtlasRailNetwork>(File.ReadAllText(folder+"/network.json"));
            var source=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(WatershedBaseline.ProfilePath);
            float lead=source.routeRules.retreatClearance,clearance=source.routeRules.stopBeforeGap;
            AtlasRailNetworkPlanner.SetEntry(plan,network,source.routeRules);
            plan.railNetworkRevision=1;plan.railNetwork=network;
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            var visited=new HashSet<string>();var found=new Dictionary<AtlasNetworkEnd,List<AtlasNetworkChoice>>();int branches=0;
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(network,choices,clearance);
                if(route.stopArc<6||route.stopArc>RegionAtlasPlan.Length(route.points)-1)throw new InvalidDataException("路线没有完整编组停车余量。");
                var saved=JsonUtility.FromJson<AtlasJourneyMemory>(JsonUtility.ToJson(new AtlasJourneyMemory{networkChoices=choices}));
                var restored=AtlasNetworkNavigation.Build(network,saved.networkChoices,clearance);
                if(!route.points.SequenceEqual(restored.points)||route.stopArc!=restored.stopArc)throw new InvalidDataException("选路读档改变了线路或停车点。");
                if(route.end!=AtlasNetworkEnd.Decision){if(!found.ContainsKey(route.end))found[route.end]=choices;continue;}
                var decision=route.decisions.Last();string state=decision.nodeId+"/"+decision.incomingEdgeId;
                if(!visited.Add(state))continue;
                foreach(string edge in decision.options){
                    var next=AtlasNetworkNavigation.Choose(choices,decision,edge);var extended=AtlasNetworkNavigation.Build(network,next,clearance);
                    // Deciding at a junction must preserve every point already under the train.
                    if(extended.points.Length<route.points.Length||!extended.points.Take(route.points.Length).SequenceEqual(route.points))throw new InvalidDataException("选路移动了列车下方的既有轨道。");
                    queue.Enqueue(next);branches++;
                }
            }
            if(!found.ContainsKey(AtlasNetworkEnd.Destination)||!found.ContainsKey(AtlasNetworkEnd.Obstruction)||!found.ContainsKey(AtlasNetworkEnd.Terminus))
                throw new InvalidDataException("未同时覆盖可达终点、阻断分支和普通尽头。");
            var failed=found[AtlasNetworkEnd.Obstruction];var blocked=AtlasNetworkNavigation.Build(network,failed,clearance);
            var last=blocked.decisions.Last(d=>d.selectedEdgeId!=null&&d.arc<blocked.stopArc-3);
            var back=new List<Vector3>(blocked.points);back.Reverse();
            float forwardStop=Mathf.Max(6,last.arc-lead),backStop=RegionAtlasPlan.Length(blocked.points)-forwardStop;
            if(Vector3.Distance(AtlasRailGeometry.At(back.ToArray(),backStop),AtlasRailGeometry.At(blocked.points,forwardStop))>.002f)throw new InvalidDataException("退回岔口的原轨位置不一致。");
            var retried=AtlasNetworkNavigation.Build(network,failed.Take(last.index).ToList(),clearance);
            if(retried.end!=AtlasNetworkEnd.Decision||retried.decisions.Last().nodeId!=last.nodeId)throw new InvalidDataException("退回后不能重新选择原岔路。");
            bool rejected=false;try{AtlasNetworkNavigation.Build(network,new[]{new AtlasNetworkChoice{nodeId="stale-node",edgeId="stale-edge"}},clearance);}catch(InvalidOperationException){rejected=true;}
            if(!rejected)throw new InvalidDataException("过期节点身份未拒绝。");
            var changed=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));
            if(!changed.UsesRailNetwork||changed.RailLines().Count()!=network.edges.Length+1)throw new InvalidDataException("保存后的实际地形与表现没有读取新网络。");
            File.WriteAllText(folder+"/navigation.txt",$"NETWORK_NAVIGATION_PASS\nsource={plan.worldId}\nreachableDecisionStates={visited.Count} selectableBranches={branches}\nGoal, obstruction and ordinary terminus found. Decision stops before unknown fork; choice preserves driven prefix; save/reload exact; physical original-track return position and retry passed; stale choices rejected. This is actual saved graph geometry, not a train play-mode ride.\n");
            File.WriteAllText(folder+"/goal-choices.json",JsonUtility.ToJson(new AtlasJourneyMemory{networkChoices=found[AtlasNetworkEnd.Destination]},true));
            File.WriteAllText(folder+"/blocked-choices.json",JsonUtility.ToJson(new AtlasJourneyMemory{networkChoices=failed},true));
            File.WriteAllText(folder+"/network.json",JsonUtility.ToJson(network,true));
            Debug.Log("NETWORK_NAVIGATION_PASS "+branches);
        }
    }
}
