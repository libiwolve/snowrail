using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class AtlasTraceReview
    {
        public static void BuildAndReview(){RegionAtlasScene.Build();VerifyCurrent();}
        public static void VerifyCurrent()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;var rules=world.profile.traces;var report=new StringBuilder();
            report.AppendLine("world="+plan.worldId+"; traces="+plan.traces.Length);
            Require(plan.traces.Select(t=>t.id).Distinct().Count()==plan.traces.Length,"重复身份");
            var repeat=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));
            repeat.traces=Array.Empty<AtlasTrace>();AtlasTracePlanner.Populate(repeat,world.profile);
            Require(JsonUtility.ToJson(repeat)==JsonUtility.ToJson(plan),"同一框架重算痕迹不一致");
            var disabled=Object.Instantiate(rules);disabled.enabled=false;var profile=Object.Instantiate(world.profile);profile.traces=disabled;
            AtlasTracePlanner.Populate(repeat,profile);Require(repeat.traces.Length==0,"关闭痕迹层失败");Object.DestroyImmediate(profile);Object.DestroyImmediate(disabled);
            foreach(var region in plan.regions)Require(plan.traces.Count(t=>t.regionIndex==region.index)<=rules.maximumPerRegion,"超过地区上限");
            foreach(var trace in plan.traces){
                var rule=rules.rules.Single(r=>r.id==trace.ruleId);
                Require(trace.railDistance>=rule.railDistance.x&&trace.railDistance<=rule.railDistance.y,"铁路条件错误");
                Require(trace.settlementDistance>=rule.settlementDistance.x&&trace.settlementDistance<=rule.settlementDistance.y,"聚落条件错误");
                if(rule.condition==AtlasTraceCondition.ForestWorksite){
                    int wood=Array.IndexOf(plan.nature.resourceIds,"wood");
                    Require(trace.resourceSourceCell>=0&&wood>=0&&(plan.nature.cells[trace.resourceSourceCell].resources&(1<<wood))!=0,"运材遗迹没有真实木材来源");
                }
                if(rule.condition==AtlasTraceCondition.WaterIntake)
                    Require(trace.waterSourceCell>=0&&plan.nature.cells[trace.waterSourceCell].Wet&&
                        plan.sites.Single(s=>s.id==trace.relatedSiteId).waterSource==trace.waterSourceCell,"泵房未关联聚落实际水源");
                foreach(var other in plan.traces)if(other.id!=trace.id)Require(AtlasTracePlanner.Horizontal(other.position,trace.position)>=rules.minimumSpacing,"间距错误");
                foreach(int id in trace.footprintCells){
                    int width=plan.regionColumns*plan.cellColumns,gr=id/width,gc=id%width;
                    int ri=gr/plan.cellRows*plan.regionColumns+gc/plan.cellColumns;
                    var cell=world.Field.Sample(ri,gc%plan.cellColumns,gr%plan.cellRows);
                    Require(!cell.water&&!cell.tree&&string.IsNullOrEmpty(cell.siteId)&&cell.traceId==trace.id,"占地/树林/水面不一致");
                }
                report.AppendLine(trace.id+"; region="+trace.regionIndex+"; rail="+trace.railDistance.ToString("F1")+"; settlement="+trace.settlementDistance.ToString("F1")+"; uphill="+trace.uphillRelief.ToString("F1"));
            }
            foreach(var trace in plan.traces.Where(t=>t.regionIndex==0||t.regionIndex==1||t.regionIndex==plan.regionColumns||t.regionIndex==plan.regionColumns+1)){
                Require(RegionAtlasExploration.TryCapture(world,trace.position,4,Vector2.zero,Vector2.up,1,"trace-review-v1",trace.contentSeed,out var area,out string error),error);
                PcgExplorationContext.FromJson(area.ToJson());
                var payload=AtlasTraceContext.Capture(world,area);
                Require(payload.traces.Any(t=>t.id==trace.id),"探险快照缺少同源痕迹");
                var visual=world.initialRegions.Single(r=>r.index==trace.regionIndex).visual.transform.Find(trace.name+" ["+trace.id+"]");
                Require(visual&&Vector3.Distance(visual.localPosition,trace.position)<.001f,"地区外观未接入");
                File.WriteAllText(Path.Combine(RegionAtlasScene.Output,trace.id+"-area.json"),area.ToJson(true));
                File.WriteAllText(Path.Combine(RegionAtlasScene.Output,trace.id+"-hooks.json"),JsonUtility.ToJson(payload,true));
            }
            report.AppendLine("PASS: deterministic selection, disabled layer, unique identities, budgets, spacing, shared footprint/water/tree clearance, saved visual placement and v1 + companion hook JSON.");
            report.AppendLine("No history simulation, rewards, radiation generation, quest popup or exploration consumer implemented. No performance or cold-import run.");
            File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"trace-check.txt"),report.ToString());
        }
        static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    }
}
