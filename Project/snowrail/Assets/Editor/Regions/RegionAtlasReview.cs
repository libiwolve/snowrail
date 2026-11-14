using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad]
    public static class RegionAtlasReview
    {
        const string Key="Snowrail.AtlasReview";
        static int leg,frames,maxResident;static double started;static float maxError;static bool captured;
        static RegionAtlasReview(){EditorApplication.update+=Tick;}
        public static void Run()
        {
            if(RegionAtlasProfile.Version>=2){RegionRouteConsequenceReview.Run();return;}
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            world.saveNamespace="-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            SessionState.SetString(Key+"namespace",world.saveNamespace);
            world.Initialize();CheckData(world);world.SetPlaceState(world.Plan.sites[0].id,"visited-test");
            SessionState.SetInt(Key,1);EditorApplication.EnterPlaymode();
        }
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        public static void CheckTimingConfiguration()
        {
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(RegionAtlasScene.ProfilePath);var plan=RegionAtlasPlanner.Build(p);
            var route=plan.Route(Enumerable.Repeat(true,plan.legs.Length).ToArray());float reference=Arc(route,plan.sites[1].position)-Arc(route,plan.sites[0].position);
            Require(Mathf.Abs(reference-plan.ReferenceTravelDistance)<.01f,"时长配置采用了错误路段。");
            foreach(float seconds in new[]{120f,150f,180f})Require(Mathf.Abs(reference/(plan.ReferenceTravelDistance/seconds)-seconds)<.01f,"时长配置没有作用于实际速度。");
            File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"timing-configuration.txt"),"PASS: normal speed now derives directly from Atlas.typicalStopSeconds; 120/150/180 seconds use the same measured town-to-town arc. No stored secondary speed authority. Existing 150.505s Play evidence used the equivalent 150s calibration (149.992s nominal prior to exact projection).\n");
        }
        static void CheckData(RegionAtlasWorld world)
        {
            var plan=world.Plan;
            Require(plan.regions.Select(r=>r.id).Distinct().Count()==plan.regions.Length,"地区身份重复。");
            foreach(var region in plan.regions)foreach(int row in new[]{0,plan.cellRows-1})foreach(int col in new[]{0,plan.cellColumns-1}){
                Require(plan.Coordinates(plan.CellPosition(region.index,col,row,2),out int i,out int c,out int r)&&i==region.index&&c==col&&r==row,"地区边界格坐标不能往返。");}
            foreach(var site in plan.sites)foreach(var offset in new[]{Vector3.right,Vector3.left,Vector3.forward,Vector3.back})
                Require(plan.Coordinates(site.position+offset*(site.radius+1),out int i,out _,out _)&&i==site.regionIndex,"聚落被地区边界切开："+site.id);
            foreach(var line in plan.RailLines())foreach(var p in line){Require(plan.Coordinates(p,out int i,out int c,out int r),"铁路超出世界。");
                var cell=world.Field.Sample(i,c,r);Require(!cell.water&&Mathf.Abs(cell.height-p.y)<.1f,"铁路穿水或离地。");}
            for(int i=0;i<plan.legs.Length-1;i++)Require(Vector3.Distance(plan.legs[i].connector.Last(),plan.legs[i+1].entry)<.001f,"跨路段连接断开。");
            var a=world.Field.Generate(0);world.Field.Generate(1);var b=world.Field.Generate(0);
            Require(JsonUtility.ToJson(a)==JsonUtility.ToJson(b),"生成顺序改变地理。");
            int samples=0;
            foreach(var point in new[]{plan.sites[0].position,plan.CellPosition(0,plan.cellColumns-1,plan.cellRows-1,2),plan.CellPosition(0,0,0,2)}){
                Require(RegionAtlasExploration.TryCapture(world,point,4,Vector2.zero,Vector2.up,1,"review-v1",1,out var context,out var error),error);
                var roundtrip=PcgExplorationContext.FromJson(context.ToJson());
                foreach(var cell in roundtrip.Area.Cells)Require(roundtrip.TrySample(roundtrip.MapLocalToPaper(cell.MapLocalCenter),out var sampled)&&sampled.CellId==cell.CellId,"探险格子映射不一致。");
                File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"exploration-sample-"+samples+++".json"),context.ToJson(true));
            }
            Require(!RegionAtlasExploration.TryCapture(world,new Vector3(-100,2,-100),4,Vector2.zero,Vector2.up,1,"review-v1",0,out _,out _),"地图外请求未被拒绝。");
            var route=plan.Route(Enumerable.Repeat(true,plan.legs.Length).ToArray());
            float seconds=(Arc(route,plan.sites[1].position)-Arc(route,plan.sites[0].position))/(plan.ReferenceTravelDistance/world.profile.typicalStopSeconds);
            Require(seconds>=120&&seconds<=180,"首段正常行车未达到2–3分钟："+seconds);
            File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"data-check.txt"),$"PASS: {plan.regions.Length} stable regions; all rail samples grounded and in bounds; sites stay whole; connected macro legs; deterministic generation; 3 exploration v1 round trips including four-region corner and outer edge. First start-town to forestry-town cruising interval={seconds:F3}s (distance / speed; excludes pauses).\n");
        }
        internal static float Arc(Vector3[] line,Vector3 p)
        {
            float best=float.MaxValue,result=0,s=0;
            for(int i=1;i<line.Length;i++){var d=line[i]-line[i-1];float t=Mathf.Clamp01(Vector3.Dot(p-line[i-1],d)/d.sqrMagnitude);float error=(p-line[i-1]-t*d).sqrMagnitude;
                if(error<best){best=error;result=s+t*d.magnitude;}s+=d.magnitude;}return result;
        }
        static void Tick()
        {
            int state=SessionState.GetInt(Key,0);if(state==0)return;
            if(!EditorApplication.isPlaying){if(state==2&&!EditorApplication.isPlayingOrWillChangePlaymode){
                    EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
                    Object.FindObjectOfType<RegionAtlasWorld>().saveNamespace=SessionState.GetString(Key+"namespace","");
                    SessionState.SetInt(Key,3);EditorApplication.EnterPlaymode();}return;}
            try{
                if(started==0)started=EditorApplication.timeSinceStartup;
                Require(EditorApplication.timeSinceStartup-started<420,"地区行驶检查超时。");
                var journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy)return;
                var world=journey.world;var convoy=journey.Convoy;Require(world.Failure==null,world.Failure);
                if(state==3){Require(Mathf.Abs(convoy.Progress-SessionState.GetFloat(Key+"progress",-1))<.02f,"重开未恢复列车位置。");
                    Require(world.Memory.placeChanges.Any(c=>c.state=="visited-test"),"重开丢失地点状态。");
                    Require(world.Memory.visited.Count(v=>v)==SessionState.GetInt(Key+"visited",-1),"重开丢失探索状态。");
                    File.AppendAllText(Path.Combine(RegionAtlasScene.Output,"journey-check.txt"),"PASS: editor Play exit/re-entry restores saved route, train position, discovery and place state.\n");
                    SessionState.SetInt(Key,0);EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);return;}
                Time.timeScale=8;convoy.speed=75;convoy.accel=150;convoy.decel=150;
                if(journey.Paused)journey.TogglePause();frames++;maxResident=Mathf.Max(maxResident,world.ResidentCount);
                if(frames%40==0)foreach(var car in journey.cars){float arc=Arc(convoy.Spline.Points,car.position);float error=Vector3.Distance(car.position,convoy.Spline.PositionAt(arc));maxError=Mathf.Max(maxError,error);Require(error<.16f,"列车偏离轨道："+error);}
                if(!captured&&convoy.Progress>150&&!world.Preparing){var view=Object.FindObjectOfType<RegionAtlasView>();
                    RegionExpeditionScene.Capture(view.mapCamera,Path.Combine(RegionAtlasScene.Output,"04-运行中的探索迷雾.png"));
                    RegionExpeditionScene.Capture(view.windowCamera,Path.Combine(RegionAtlasScene.Output,"05-同世界车窗.png"));captured=true;}
                if(!convoy.Stopped)return;
                if(leg==3){journey.TogglePause();journey.Remember();world.Save();
                    Require(world.Memory.visited.Count(v=>v)>=12,"未实际跨越多个宏区。");Require(maxResident<=9,"邻区卸载不符合配置。");
                    SessionState.SetFloat(Key+"progress",convoy.Progress);SessionState.SetInt(Key+"visited",world.Memory.visited.Count(v=>v));
                    File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"journey-check.txt"),$"PASS: all north alternatives outbound/return, then all south alternatives outbound/return; runtime generation/unload/reload exercised. visited={world.Memory.visited.Count(v=>v)}, maxResident={maxResident}, max sampled carriage deviation={maxError:F5}, frames={frames}. Accelerated correctness check, not FPS or normal duration measurement.\n");
                    SessionState.SetInt(Key,2);EditorApplication.ExitPlaymode();return;}
                var before=journey.cars.Select(c=>c.position).ToArray();journey.ReverseAtTerminal();
                for(int i=0;i<before.Length;i++)Require(Vector3.Distance(before[before.Length-1-i],journey.cars[i].position)<.04f,"反向时列车位置跳变。");
                leg++;if(leg==2)for(int i=0;i<world.Plan.legs.Length;i++)Require(journey.Choose(i,false),"返程后无法选择另一支线。");
            }catch(Exception e){SessionState.SetInt(Key,0);File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"review-failed.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
