using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Snowrail.Train;

namespace Snowrail.ArtTools.Regions
{
    public static class RegionExpeditionReview
    {
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        public static void Validate(RegionExpeditionPlan plan,RegionExpeditionProfile profile)
        {
            Require(JsonUtility.ToJson(plan)==JsonUtility.ToJson(new RegionExpeditionGenerator(profile).Generate()),"同一种子结果不一致");
            foreach(var gate in plan.gates){var incoming=plan.edges.Single(e=>e.to==(gate.id.EndsWith("north")?"north-gate":"south-gate"));
                var outgoing=plan.edges.Single(e=>e.from==incoming.to);
                Require(Vector3.Distance(incoming.points.Last(),outgoing.points.First())<.0001f,"跨区铁路接点不一致");
                Require(Vector3.Dot((incoming.points.Last()-incoming.points[incoming.points.Length-2]).normalized,(outgoing.points[1]-outgoing.points[0]).normalized)>.999f,"跨区铁路切线不一致");}
            foreach(var region in plan.regions)foreach(var cell in region.cells){
                var center=plan.CellPosition(region.index,cell.column,cell.row,cell.height);
                Require(plan.TryCell(center,out var found,out var other)&&found.index==region.index&&other.column==cell.column&&other.row==cell.row,"六边格身份往返错误");
                Require(!(cell.water&&cell.tree)&&!(!string.IsNullOrEmpty(cell.siteId)&&cell.tree),"植被与水体或聚落占地冲突");}
            foreach(var edge in plan.edges)foreach(var point in edge.points){Require(plan.TryCell(point,out _,out var cell)&&!cell.water&&Mathf.Abs(cell.height-point.y)<.01f,"铁路未落在同源旱地上");}
            var n=new TrainRailSpline(plan.Route(true),1,1,0,0,0);var s=new TrainRailSpline(plan.Route(false),1,1,0,0,0);
            File.WriteAllText(Path.Combine(RegionExpeditionScene.Output,"data-check.txt"),$"PASS: deterministic plan, two exact gates with shared tangents, every hex identity round trip, occupancy, entire rail dry/surface agreement.\nNorth={n.Length:F2}; South={s.Length:F2}; cells={plan.columns*plan.rows*2}; full normal drive={n.Length/profile.normalSpeed:F1}s (not adjacent-stop calibration).\n");
        }
        [MenuItem("Snowrail/地区远征第二版/记录当前场景截图")]
        public static void CaptureCurrent()
        {
            Directory.CreateDirectory(RegionExpeditionScene.Output);var camera=Camera.main;
            if(!camera)throw new InvalidOperationException("没有沙盘相机。");
            RegionExpeditionScene.Capture(camera,Path.Combine(RegionExpeditionScene.Output,"current.png"));
        }
    }
}
