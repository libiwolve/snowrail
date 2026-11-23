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
    public static class NetworkNotesCheck
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台笔记核对。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var memory=new AtlasJourneyMemory();var notes=new List<string>{plan.worldId};
            Require(AtlasNetworkNotes.Read(plan,memory).Count==0,"尚未发现时泄漏地点。");
            foreach(var hazard in plan.railNetwork.hazards){
                memory=new AtlasJourneyMemory();memory.knownNetworkEdges.Add(hazard.edgeId);memory.witnessedNetworkHazards.Add(hazard.id);
                string before=JsonUtility.ToJson(memory),facts=JsonUtility.ToJson(plan);
                var read=AtlasNetworkNotes.Read(plan,memory);Require(read.Count==1,"观察一条线路却返回其他危险。");
                var edge=plan.railNetwork.edges.Single(e=>e.id==hazard.edgeId);
                var point=AtlasRailGeometry.At(edge.points,(hazard.fromArc+hazard.toArc)*.5f);plan.Coordinates(point,out int region,out _,out _);
                Require(read[0].StartsWith(plan.regions[region].name+" · 现场观察"),"错误使用边起点地区。");
                Require(!read[0].Contains("末班车"),"把抄件中的历史当成亲眼所见。");
                Require(before==JsonUtility.ToJson(memory)&&facts==JsonUtility.ToJson(plan),"读取笔记修改了知识或地图。");
                var restored=JsonUtility.FromJson<AtlasJourneyMemory>(before);
                Require(AtlasNetworkNotes.Read(plan,restored).SequenceEqual(read),"保存往返后笔记改变。");
                notes.Add(hazard.kind+"\n"+read[0]);
            }
            foreach(var report in plan.reports){
                memory=new AtlasJourneyMemory();memory.knownNetworkEdges.Add(report.hazardEdgeId);memory.readNetworkReports.Add(report.id);
                var read=AtlasNetworkNotes.Read(plan,memory);
                Require(read.Count==1&&read[0]==AtlasNetworkReports.Text(plan,report),"抄件来源被丢弃或重复。");
                notes.Add("Report\n"+read[0]);
            }
            var copy=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var first=copy.railNetwork.hazards[0];
            copy.railNetwork.hazards=copy.railNetwork.hazards.Append(JsonUtility.FromJson<AtlasNetworkHazard>(JsonUtility.ToJson(first))).ToArray();
            memory=new AtlasJourneyMemory();memory.knownNetworkEdges.Add(first.edgeId);
            Require(AtlasNetworkNotes.Read(copy,memory).Single().Contains("具体位置未记录"),"同一边的未知第二处危险被泄漏。");
            string output="../../美术/地区远征-路况笔记";Directory.CreateDirectory(output);
            File.WriteAllLines(output+"/result.txt",notes);Debug.Log("NETWORK_NOTES_PASS observations="+plan.railNetwork.hazards.Length+" reports="+plan.reports.Length);
        }
        static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
    }
}
