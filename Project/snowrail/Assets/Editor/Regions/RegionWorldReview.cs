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
    [InitializeOnLoad]
    public static class RegionWorldReview
    {
        const string Key="Snowrail.NatureReview";
        static double started;static int stage;static bool configured;static float referenceEnd;static float driveTime;
        static RegionWorldReview(){EditorApplication.update+=Tick;}
        public static void BuildAndReview()
        {
            RegionAtlasScene.Build();var world=Object.FindObjectOfType<RegionAtlasWorld>();world.saveNamespace="-nature-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            SessionState.SetString(Key+"namespace",world.saveNamespace);world.Initialize();Data(world);SessionState.SetInt(Key,1);EditorApplication.EnterPlaymode();
        }
        public static void ReviewJourney()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));var w=Object.FindObjectOfType<RegionAtlasWorld>();
            w.saveNamespace="-nature-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");SessionState.SetString(Key+"namespace",w.saveNamespace);SessionState.SetInt(Key,1);EditorApplication.EnterPlaymode();
        }
        static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static void Data(RegionAtlasWorld world)
        {
            var plan=world.Plan;var nature=plan.nature;var report=new StringBuilder();
            report.AppendLine("world="+plan.worldId+"; whole-expedition coarse facts="+nature.cells.Length+"; detail cells per region="+plan.cellColumns*plan.cellRows);
            Require(nature.cells.Any(c=>c.lake)&&nature.cells.Any(c=>c.river),"没有生成自然河湖。");
            foreach(var c in nature.cells){if(c.downstream>=0)Require(nature.cells[c.downstream].waterLevel<=c.waterLevel+.0001f,"水流越过更高溢出面。");
                int i=c.id;for(int k=0;i>=0;k++){Require(k<nature.cells.Length,"下游环路。");i=nature.cells[i].downstream;}}
            foreach(var site in plan.sites){var c=nature.cells[site.natureCell];Require(!c.Wet&&site.waterSource>=0&&nature.cells[site.waterSource].Wet,"聚落缺少实际水源。");
                Require(site.resourceSources.All(i=>nature.cells[i].resources!=0),"聚落引用不存在的资源。");
                if(site.livelihood=="coal"){int coal=Array.IndexOf(nature.resourceIds,"coal");Require(coal>=0&&site.resourceSources.Any(i=>(nature.cells[i].resources&(1<<coal))!=0),"矿业地点没有煤资源。");}
                report.AppendLine($"{site.id}: {site.name}/{site.scale}, natural cell={site.natureCell}, water={site.waterSource}, resources={string.Join(",",site.resourceSources)}, suitability={site.suitability:F3}, support={site.supplyPotential:F3}");}
            var safe=plan.legs.Select(l=>l.End(0)==AtlasRouteEnd.Through?0:1).ToArray();Require(plan.TerminatedLeg(safe)<0,"全程没有可靠通路。");
            foreach(var line in plan.RailLines())foreach(var point in line)Require(plan.Coordinates(point,out _,out _,out _),"线路越出地图。");
            var field=new RegionAtlasField(plan,world.profile);var old=field.Sample(0,30,30);field.Generate(1);var revisit=field.Sample(0,30,30);
            Require(JsonUtility.ToJson(old)==JsonUtility.ToJson(revisit),"局部生成顺序改变了已定事实。");
            foreach(var site in plan.sites.Take(2)){
                Require(RegionAtlasExploration.TryCapture(world,site.position,4,Vector2.zero,Vector2.up,1,"nature-review-v1",0,out var context,out var error),error);
                PcgExplorationContext.FromJson(context.ToJson());File.WriteAllText(Path.Combine(RegionAtlasScene.Output,site.id+"-exploration.json"),context.ToJson(true));}
            // Resources remain potential with unknown per-detail-cell yields, avoiding duplicated coarse abundance.
            foreach(int region in new[]{0,1,plan.regionColumns,plan.regionColumns+1})foreach(var c in world.LoadFacts(region).cells){
                var source=nature.cells[c.natureCell];Require(c.resources==source.resources&&c.ice==source.ice,"局部细节改写了框架资源或冰档。");}
            report.AppendLine("PASS: downhill drainage, real site water/resource evidence, safe complete route, all rail points in bounds, order-independent local facts, v1 exploration JSON round trip; no per-cell loot amounts invented.");
            File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"natural-framework-check.txt"),report.ToString());
        }
        static void Tick()
        {
            int phase=SessionState.GetInt(Key,0);if(phase==0)return;
            if(!EditorApplication.isPlaying){if(phase==2&&!EditorApplication.isPlayingOrWillChangePlaymode){EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
                Object.FindObjectOfType<RegionAtlasWorld>().saveNamespace=SessionState.GetString(Key+"namespace","");SessionState.SetInt(Key,3);EditorApplication.EnterPlaymode();}return;}
            try{
                var j=Object.FindObjectOfType<RegionAtlasJourney>();if(!j||!j.Convoy)return;var w=j.world;var plan=w.Plan;
                if(started==0)started=EditorApplication.timeSinceStartup;Require(EditorApplication.timeSinceStartup-started<240,"自然框架行车检查超时。");Require(w.Failure==null,w.Failure);
                if(phase==3){Require(j.Returning&&w.Memory.retreatLeg==0&&Mathf.Abs(j.Convoy.Progress-SessionState.GetFloat(Key+"progress",-1))<.04f,"折返重开状态不一致。");
                    stage=2;configured=true;SessionState.SetInt(Key,1);}
                if(!configured){Require(j.ReadLocalReport(),"无法在出发聚落查阅信息。");Require(j.Choose(0,0),"无法选择首段。");
                    var start=plan.sites.First(s=>s.id==plan.legs[0].startSiteId);var stop=plan.sites.First(s=>s.id==plan.legs[0].northSiteId);
                    j.Convoy.SetProgress(RegionAtlasPlan.ClosestArc(j.Convoy.Spline.Points,start.railPosition));referenceEnd=RegionAtlasPlan.ClosestArc(j.Convoy.Spline.Points,stop.railPosition);configured=true;}
                Time.timeScale=8;
                if(stage==0){if(j.Paused)j.TogglePause();if(!j.WaitingForRegion)driveTime+=Time.deltaTime;
                    if(j.Convoy.Progress<referenceEnd)return;Require(driveTime>=120&&driveTime<=180,"首段行车时间异常："+driveTime);
                    File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"travel-time.txt"),$"Normal convoy speed, accelerated game clock, first adjacent route destination crossing: {driveTime:F2} simulated seconds. Not a wall-clock or FPS benchmark.\n");
                    j.Convoy.SetProgress(7);if(!j.Paused)j.TogglePause();Require(j.Choose(0,1),"无法切换到阻断路线。");stage=1;}
                j.Convoy.speed=60;j.Convoy.accel=200;j.Convoy.decel=200;if(j.Paused)j.TogglePause();
                Require(!plan.InRailGap(j.cars[0].position),"列车跨入断轨缺口。");if(!j.Convoy.Stopped)return;
                if(stage==1){Require(plan.TerminatedLeg(w.Memory.choices)==0,"首段预期断轨未生成。");Reverse(j);j.Remember();w.Save();SessionState.SetFloat(Key+"progress",j.Convoy.Progress);SessionState.SetInt(Key,2);EditorApplication.ExitPlaymode();return;}
                if(stage==2){Reverse(j);Require(j.NextDecision==0&&j.Choose(0,2),"回岔口不能改选支线。");stage=3;return;}
                if(stage==3){Reverse(j);stage=4;return;}
                if(stage==4){Reverse(j);Require(j.Choose(0,0),"不能回到可通路线。");
                    File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"journey-check.txt"),"world="+plan.worldId+"\nPASS: naturally placed destinations use existing convoy; ordinary reference timing in travel-time.txt; blocked alternative halts; retreat save/reload restores position; fork re-selection works; terminus spur returns without teleporting. No fuel/resource depletion simulated.\n");
                    SessionState.SetInt(Key,0);EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);}
            }catch(Exception e){SessionState.SetInt(Key,0);File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"review-failed.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Reverse(RegionAtlasJourney j){var before=j.cars.Select(c=>c.position).ToArray();j.ReverseAtTerminal();for(int i=0;i<before.Length;i++)Require(Vector3.Distance(before[before.Length-1-i],j.cars[i].position)<.08f,"反向改变车厢位置。");}
    }
}
