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
    public static class NetworkDirectionCheck
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台方向核对。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var network=plan.railNetwork;
            var withoutDamage=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);withoutDamage.railNetwork.hazards=Array.Empty<AtlasNetworkHazard>();
            var notes=new List<string>{plan.worldId};int arrows=0,changed=0;
            foreach(var turnout in plan.turnouts.Where(t=>!string.IsNullOrEmpty(t.nodeId))){
                var arms=AtlasRouteWayfinding.Arms(plan,turnout);
                var edges=network.edges.Where(e=>e.fromNodeId==turnout.nodeId||e.toNodeId==turnout.nodeId).OrderBy(e=>e.id,StringComparer.Ordinal).ToArray();
                if(arms.Length!=edges.Length)throw new InvalidDataException("路牌缺少有效出口。");
                var labels=new List<string>();
                for(int i=0;i<edges.Length;i++){
                    var edge=edges[i];bool forward=edge.fromNodeId==turnout.nodeId;float length=RegionAtlasPlan.Length(edge.points);
                    float distance=Mathf.Min(length*.5f,AtlasNetworkJunctions.Cut(network,turnout.nodeId)+4);
                    var oldArrow=AtlasRailGeometry.At(edge.points,forward?distance:length-distance)-turnout.split;oldArrow.y=0;
                    if((oldArrow.normalized-arms[i].direction).sqrMagnitude>.00000001f)throw new InvalidDataException("实体路牌方向被改变："+edge.id);
                    var decision=new AtlasNetworkDecision{nodeId=turnout.nodeId};
                    string label=AtlasNetworkNavigation.Direction(plan,decision,edge.id);
                    if(label!=AtlasNetworkNavigation.Direction(withoutDamage,decision,edge.id))throw new InvalidDataException("方向名称依赖隐藏灾害。");
                    string[] compass={"向北","向东北","向东","向东南","向南","向西南","向西","向西北"};
                    int index=Array.FindIndex(compass,c=>label.StartsWith(c+" ")||label.StartsWith(c+"的"));
                    var expected=Quaternion.Euler(0,index*45,0)*Vector3.forward;
                    if(index<0||Vector3.Angle(expected,arms[i].direction)>22.51f)throw new InvalidDataException("文字不在路牌对应方位内。");
                    var line=AtlasNetworkNavigation.Orient(edge,turnout.nodeId);
                    var far=AtlasRailGeometry.At(line,Mathf.Min(30,RegionAtlasPlan.Length(line)))-line[0];
                    string old=Mathf.Abs(far.x)>Mathf.Abs(far.z)?far.x>0?"向东":"向西":far.z>0?"向北":"向南";
                    if(!label.StartsWith(old+" ")&&!label.StartsWith(old+"的"))changed++;
                    labels.Add(label);notes.Add(turnout.nodeId+" / "+edge.id+" : "+old+" -> "+label);arrows++;
                }
                if(labels.Distinct().Count()!=labels.Count)throw new InvalidDataException("当前岔口有无法区分的方向名称。");
            }
            foreach(var report in plan.reports){
                string label=AtlasNetworkNavigation.Direction(plan,new AtlasNetworkDecision{nodeId=report.junctionNodeId},report.outgoingEdgeId);
                if(!AtlasNetworkReports.Text(plan,report).Contains(label))throw new InvalidDataException("路况记录与按钮方向不一致。");
            }
            notes.Add("arrows="+arrows+" changedLabels="+changed+" reports="+plan.reports.Length);
            notes.Add("Existing arrows preserved; labels agree with their compass sectors; no duplicate labels at current stands; removing hidden hazards does not alter labels. Saved scene/facts/knowledge untouched. No travel replay.");
            string output="../../美术/地区远征-岔口方向";Directory.CreateDirectory(output);File.WriteAllLines(output+"/result.txt",notes);
            Debug.Log("NETWORK_DIRECTION_PASS arrows="+arrows+" reports="+plan.reports.Length);
        }
    }
}
