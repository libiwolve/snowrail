using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    // Produces consumer examples from the current retained world, without saving player progress.
    public static class WaysideKnowledgeExamples
    {
        const string Output="../../美术/地区远征-事实与路况交接";
        [Serializable] sealed class Choice {
            public string outgoingEdgeId,playerStatus;
        }
        [Serializable] sealed class Knowledge {
            public string example="Consumer example only; not an additional runtime protocol";
            public string worldId,junctionNodeId,incomingEdgeId;
            public Choice[] choices;
            public string[] notebook;
        }
        public static void Export(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台导出真实样例。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;var memory=world.Memory;
            Require(memory.knownNetworkEdges.Count==0&&memory.readNetworkReports.Count==0,"样例必须从隔离的未知状态开始。");
            var hazard=plan.railNetwork.hazards.Single(h=>h.kind==AtlasNetworkHazardKind.CollapsedBridge);
            var report=plan.reports.Single(r=>r.hazardEdgeId==hazard.edgeId);
            var edge=plan.railNetwork.edges.Single(e=>e.id==hazard.edgeId);
            var site=AtlasRailGeometry.At(edge.points,(hazard.fromArc+hazard.toArc)*.5f);
            string initialMemory=JsonUtility.ToJson(memory);
            string knowledgeBefore=ReadKnowledge();
            var physicalBefore=Capture(site,"bridge-before-reading.json");
            Require(physicalBefore.networkDamage.damage.Any(d=>d.id==hazard.id),"现场包缺少断桥事实。");
            var localBefore=Capture(report.railPosition,"record-before-reading.json");
            Require(localBefore.networkDamage.damage.Length==0,"记录亭附近查询混入远方断桥。");
            Require(JsonUtility.ToJson(memory)==initialMemory&&ReadKnowledge()==knowledgeBefore,"查询改变玩家发现或知识。");
            File.WriteAllText(Output+"/knowledge-before.json",knowledgeBefore);
            Require(!AtlasRouteIntel.Read(world,report.id,report.railPosition,false,false),"行驶状态读取了记录。");
            Require(JsonUtility.ToJson(memory)==initialMemory,"失败的查阅改了知识。");
            Require(AtlasRouteIntel.Read(world,report.id,report.railPosition,true,false),"停车主动查阅失败。");
            Require(memory.knownNetworkEdges.SequenceEqual(new[]{hazard.edgeId})&&memory.readNetworkReports.SequenceEqual(new[]{report.id}),"一份记录没有只改变对应知识。");
            string afterMemory=JsonUtility.ToJson(memory);
            var localAfter=Capture(report.railPosition,"record-after-reading.json");
            var physicalAfter=Capture(site,"bridge-after-reading.json");
            Require(localBefore.ToJson()==localAfter.ToJson()&&physicalBefore.ToJson()==physicalAfter.ToJson(),"查阅改变了地理事实。");
            Require(JsonUtility.ToJson(memory)==afterMemory,"已读后的查询又改变了知识。");
            File.WriteAllText(Output+"/knowledge-after.json",ReadKnowledge());
            // Reusing the existing stop bundle yields the exact same local reading as the train adapter.
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();var savedHead=journey.cars[0].position;
            try{
                journey.cars[0].position=report.railPosition;
                Require(journey.TryReadWayside(3,out var along,out var error),error);
                var atStop=AtlasWaysideReading.FromArea(world,localAfter.context.Area);
                Require(JsonUtility.ToJson(along)==JsonUtility.ToJson(atStop),"列车与停车包没有共读同一现场。");
                Require(along.railDamage.Length==0,"记录亭被误标成断口。");
            }finally{journey.cars[0].position=savedHead;}
            var notes=new List<string>{plan.worldId,"report="+report.id,"reportedEdge="+report.outgoingEdgeId+" blockedEdge="+hazard.edgeId,
                "recordPoint="+report.railPosition.ToString("F5"),"damagePoint="+site.ToString("F5"),
                "physical queries preserve all discovery/route memory; bridge physically present while player knowledge is unverified",
                "moving read rejected; paused explicit read confirms one edge and one source only",
                "record and bridge geography bundles byte-identical before/after read; train adapter equals stop reading",
                "persist=false; no scene, player file or source configuration saved; no train ride or UI click test"};
            File.WriteAllLines(Output+"/result.txt",notes);
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
            RegionSceneCapture.Frame(camera,report.position,10);RegionSceneCapture.Capture(camera,Output+"/warmup.png");
            RegionSceneCapture.Capture(camera,Output+"/记录亭实景.png");
            Debug.Log("WAYSIDE_KNOWLEDGE_EXAMPLES_PASS");

            AtlasExplorationBundle Capture(Vector3 point,string name){
                Require(AtlasExplorationBundle.TryCapture(world,point,3,Vector2.zero,Vector2.up,1,"knowledge-example",0,out var bundle,out var error),error);
                var json=bundle.ToJson(true);AtlasExplorationBundle.FromJson(json);File.WriteAllText(Output+"/"+name,json);return bundle;
            }
            string ReadKnowledge(){
                var options=plan.railNetwork.edges.Where(e=>e.id!=report.approachEdgeId&&(e.fromNodeId==report.junctionNodeId||e.toNodeId==report.junctionNodeId)).Select(e=>e.id).ToArray();
                return JsonUtility.ToJson(new Knowledge{worldId=plan.worldId,junctionNodeId=report.junctionNodeId,incomingEdgeId=report.approachEdgeId,
                    choices=options.Select(id=>new Choice{outgoingEdgeId=id,playerStatus=AtlasNetworkReports.KnownObstruction(world,report.junctionNodeId,id)?"ConfirmedObstruction":"Unverified"}).ToArray(),
                    notebook=AtlasNetworkNotes.Read(plan,memory).ToArray()},true);
            }
        }
        static void Require(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    }
}
