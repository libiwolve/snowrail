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
    public static class AtlasEventCandidateChecks
    {
        public static void Run(){
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var rules=AtlasEventRules.Load();var memory=JsonUtility.ToJson(world.Memory);var visited=(bool[])world.Memory.visited.Clone();var knownEdges=world.Memory.knownNetworkEdges.ToArray();var witnessed=world.Memory.witnessedNetworkHazards.ToArray();
            const string output="../../Docs/Examples/AtlasSandboxEvents";Directory.CreateDirectory(output);
            // Current remote library has exactly these two implemented stories. Others are proposals, not executable stories.
            var loaded=new HashSet<string>{"EVS-bush","EVS-stones"};int assertions=0;
            void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);assertions++;}
            try{
                var trace=world.Plan.traces.First(t=>t.ruleId=="logging-sled");
                Array.Clear(world.Memory.visited,0,world.Memory.visited.Length);
                var unknown=Read(trace.position,null);var u=unknown.decisions.Single(d=>d.storyId=="EVS-loggingrelic");
                Check(u.evidence.Length>0&&u.evidence.All(e=>e.knowledge=="Unrevealed"),"未知地物没有保留未知状态");
                Check(u.status=="StoryNotLoaded"&&u.evidence.All(e=>!e.HasUsableStory),"未实现的剧情不得可发布");
                File.WriteAllText(output+"/unrevealed.json",JsonUtility.ToJson(unknown,true));
                var known=new HashSet<string>{world.Plan.worldId+"/"+trace.id};
                var reported=Read(trace.position,known);var k=reported.decisions.Single(d=>d.storyId=="EVS-loggingrelic");
                Check(k.evidence.Any(e=>e.placeId==known.Single()&&e.knowledge=="ConfirmedPlace"),"情报地点未独立确认");
                Check(world.Memory.visited.All(v=>!v),"查询情报时不应揭开地区");
                Check(k.evidence.Select(e=>e.placeId).SequenceEqual(u.evidence.Select(e=>e.placeId)),"知识改变了物理事实");
                File.WriteAllText(output+"/confirmed-place.json",JsonUtility.ToJson(reported,true));
                world.Memory.visited[trace.regionIndex]=true;var revealed=Read(trace.position,null);
                Check(revealed.decisions.Single(d=>d.storyId=="EVS-loggingrelic").evidence.Any(e=>e.knowledge=="RevealedArea"),"已开迷雾未识别");
                File.WriteAllText(output+"/revealed-area.json",JsonUtility.ToJson(revealed,true));
                // Simulated library availability exercises the gate; it does not install a proposed story.
                loaded.Add("EVS-loggingrelic");Check(Read(trace.position,null).decisions.Single(d=>d.storyId=="EVS-loggingrelic").evidence.Single().HasUsableStory,"已加载且相符的剧情被错误拒绝");loaded.Remove("EVS-loggingrelic");
                var initial=world.LoadFacts(0);var stone=initial.cells.First(c=>{var accent=AtlasSceneryView.At(world.Plan,world.profile,initial,world.Field,c);return accent==AtlasAccent.RidgeStone||accent==AtlasAccent.RiverGravel;});
                var stonePoint=world.Plan.CellPosition(0,stone.column,stone.row,stone.height);
                if(!AtlasEventCandidates.TryRead(world,stonePoint,0,rules,null,loaded,out var stoneResult,out var stoneError))throw new InvalidDataException(stoneError);
                Check(stoneResult.decisions.Single(d=>d.storyId=="EVS-stones").evidence.Single().HasUsableStory,"真实石堆没有匹配现有石堆剧情");
                Check(stoneResult.decisions.Single(d=>d.storyId=="EVS-loggingrelic").status=="NoLocalEvidence","地点不在范围也被开放");
                File.WriteAllText(output+"/actual-stones.json",JsonUtility.ToJson(stoneResult,true));
                foreach(string forbidden in new[]{"EVS-wreck","EVS-crevasse","EVS-thinice","EVS-trackbreak","EVS-tunnelcave","EVS-bearcave"})
                    Check(revealed.decisions.Single(d=>d.storyId==forbidden).evidence.Length==0,"没有依据的事件被开放："+forbidden);
                foreach(var sample in new[]{("abandoned-cart","EVS-emptycart","EVS-wreck"),("unnamed-graves","EVS-grave","EVS-corpse"),("evacuation-camp","EVS-camp","EVS-ember")}){
                    var t=world.Plan.traces.First(v=>v.ruleId==sample.Item1);var result=Read(t.position,null);
                    Check(result.decisions.Single(d=>d.storyId==sample.Item2).evidence.Any(),"真实地点遗漏");
                    Check(!result.decisions.Single(d=>d.storyId==sample.Item3).evidence.Any(),"相似地物误配");
                    File.WriteAllText(output+"/"+sample.Item1+".json",JsonUtility.ToJson(result,true));
                }
                var bridge=world.Plan.railNetwork.hazards.Single(h=>h.kind==AtlasNetworkHazardKind.CollapsedBridge);
                var edge=world.Plan.railNetwork.edges.Single(e=>e.id==bridge.edgeId);
                var bridgePoint=AtlasRailGeometry.At(edge.points,(bridge.fromArc+bridge.toArc)*.5f);
                var atBridge=Read(bridgePoint,null);var b=atBridge.decisions.Single(d=>d.storyId=="EVS-bridge");
                Check(b.evidence.Length==1&&b.status=="NeedsStoryRevision","断桥应绑定现场并阻止旧钢索卡面发布");
                Check(b.evidence.Single().sourceKey=="CollapsedBridge","断桥不能匹配核坑/落石");
                loaded.Add("EVS-bridge");Check(!Read(bridgePoint,null).decisions.Single(d=>d.storyId=="EVS-bridge").evidence.Single().HasUsableStory,"已加载也不能绕过卡面修订");loaded.Remove("EVS-bridge");
                File.WriteAllText(output+"/collapsed-bridge.json",JsonUtility.ToJson(atBridge,true));
                Array.Clear(world.Memory.visited,0,world.Memory.visited.Length);world.Memory.knownNetworkEdges.Add(bridge.edgeId);
                Check(Read(bridgePoint,null).decisions.Single(d=>d.storyId=="EVS-bridge").evidence.Single().knowledge=="Unrevealed","仅有线路编号不能推断具体断桥");
                world.Memory.witnessedNetworkHazards.Add(bridge.id);
                Check(Read(bridgePoint,null).decisions.Single(d=>d.storyId=="EVS-bridge").evidence.Single().knowledge=="KnownRoute","已获线路情报没有参与地点知识");
                Check(world.Memory.visited.All(v=>!v),"线路情报揭开了地区迷雾");
                var wrongWorld=new HashSet<string>{"other-world/"+trace.id};
                Array.Clear(world.Memory.visited,0,world.Memory.visited.Length);
                Check(Read(trace.position,wrongWorld).decisions.Single(d=>d.storyId=="EVS-loggingrelic").evidence.All(e=>e.knowledge=="Unrevealed"),"跨世界地点ID被当作已知");
                var before=JsonUtility.ToJson(world.Memory);Read(trace.position,known);Check(JsonUtility.ToJson(world.Memory)==before,"读取修改玩家知识");
                Check(!AtlasEventCandidates.TryRead(world,new Vector3(-999,0,-999),3,rules,null,loaded,out _,out _),"地图外查询应失败");
            }finally{Array.Copy(visited,world.Memory.visited,visited.Length);world.Memory.knownNetworkEdges.Clear();world.Memory.knownNetworkEdges.AddRange(knownEdges);world.Memory.witnessedNetworkHazards.Clear();world.Memory.witnessedNetworkHazards.AddRange(witnessed);}
            Check(JsonUtility.ToJson(world.Memory)==memory,"检查未恢复隔离内存");
            File.WriteAllText(output+"/result.txt","World="+world.Plan.worldId+"\nAssertions="+assertions+"\nMap candidate rules only; no event roll, card UI, exploration visit or save.\n");
            Debug.Log("ATLAS_SANDBOX_EVENT_CANDIDATES_PASS "+assertions);
            AtlasEventCandidateSnapshot Read(Vector3 point,ISet<string> known){
                if(!AtlasEventCandidates.TryRead(world,point,3,rules,known,loaded,out var snapshot,out var error))throw new InvalidDataException(error);return snapshot;
            }
        }
    }
}
