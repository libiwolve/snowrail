using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad]
    public static class RegionRouteConsequenceReview
    {
        const string Key="Snowrail.RouteConsequenceReview";
        static double started;static int step;static bool configured;
        static RegionRouteConsequenceReview(){EditorApplication.update+=Tick;}
        public static void Build(){RegionAtlasScene.Build();}
        public static void Run()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var w=Object.FindObjectOfType<RegionAtlasWorld>();w.saveNamespace="-route-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            SessionState.SetString(Key+"namespace",w.saveNamespace);SessionState.SetInt(Key,1);EditorApplication.EnterPlaymode();
        }
        static void Assert(bool result,string error){if(!result)throw new InvalidOperationException(error);}
        static void Tick()
        {
            int phase=SessionState.GetInt(Key,0);if(phase==0)return;
            if(!EditorApplication.isPlaying){if(phase==2&&!EditorApplication.isPlayingOrWillChangePlaymode){
                EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));Object.FindObjectOfType<RegionAtlasWorld>().saveNamespace=SessionState.GetString(Key+"namespace","");
                SessionState.SetInt(Key,3);EditorApplication.EnterPlaymode();}return;}
            try{
                var j=Object.FindObjectOfType<RegionAtlasJourney>();if(!j||!j.Convoy)return;var w=j.world;var plan=w.Plan;
                if(started==0)started=EditorApplication.timeSinceStartup;Assert(EditorApplication.timeSinceStartup-started<180,"断路检查超时");Assert(w.Failure==null,w.Failure);
                if(phase==3){Assert(w.Memory.returning&&w.Memory.retreatLeg==0&&w.KnowsRoute(0,1),"保存重开丢失折返目标或断轨情报");
                    Assert(Mathf.Abs(j.Convoy.Progress-SessionState.GetFloat(Key+"progress",-1))<.03f,"折返重开移动车厢");configured=true;step=1;SessionState.SetInt(Key,1);}
                if(!configured){
                    Assert(!w.KnowsRoute(0,0)&&!w.KnowsRoute(0,1),"未收集的信息提前泄漏");
                    var safe=plan.legs.Select(l=>l.End(0)==AtlasRouteEnd.Through?0:1).ToArray();
                    Assert(plan.TerminatedLeg(safe)<0&&Vector3.Distance(plan.Route(safe).Last(),plan.legs.Last().exit)<.01f,"没有保留到远征终点的通路");
                    Assert(w.LoadFacts(4).cells.Where(c=>c.water).All(c=>c.frozen),"冰湖数据仍标记为未冻");
                    Assert(j.Choose(0,1),"不能选择未知矿村线");configured=true;
                }
                Time.timeScale=8;j.Convoy.speed=60;j.Convoy.accel=150;j.Convoy.decel=150;
                if(j.Paused)j.TogglePause();
                Assert(!plan.InRailGap(j.cars[0].position),"列车进入了真实断轨缺口");
                if(!j.Convoy.Stopped)return;
                if(step==0){Assert(plan.TerminatedLeg(w.Memory.choices)==0,"断路没有截断行程");
                    var center=plan.legs[0].southBreakPosition;Assert(Vector3.Distance(j.cars[0].position,center)>plan.legs[0].gapLength*.5f,"停车越过断轨边界");
                    w.RecordRouteObservation(0,1);var view=Object.FindObjectOfType<RegionAtlasView>();RegionExpeditionScene.Frame(view.mapCamera,center,22);
                    RegionExpeditionScene.Capture(view.mapCamera,Path.Combine(RegionAtlasScene.Output,"10-列车停在断轨前.png"));
                    Reverse(j);j.Remember();w.Save();SessionState.SetFloat(Key+"progress",j.Convoy.Progress);
                    SessionState.SetInt(Key,2);EditorApplication.ExitPlaymode();return;
                }
                if(step==1){Assert(j.Returning&&w.Memory.retreatLeg==0,"未按原轨退回当前岔口");Reverse(j);
                    Assert(j.NextDecision==0,"退回后不能重选岔口");Assert(j.Choose(0,2),"无法改选旧货场支线");step=2;return;}
                if(step==2){Assert(!j.Returning&&plan.legs[0].End(w.Memory.choices[0])==AtlasRouteEnd.Terminus,"货场不是尽头");Reverse(j);step=3;return;}
                if(step==3){Reverse(j);Assert(j.NextDecision==0&&j.Choose(0,0),"退回后无法改选通行线路");
                    j.Convoy.SetProgress(RegionAtlasPlan.ClosestArc(j.Convoy.Spline.Points,plan.sites[0].position));
                    Assert(j.ReadLocalReport()&&w.KnowsRoute(0,0)&&w.KnowsRoute(0,1)&&w.KnowsRoute(0,2),"驿站记录未提供本段路况");
                    File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"route-consequence-check.txt"),$"PASS: unknown route selectable; broken track physically stops train; reversing preserves all car positions; retreat save/reload preserves target, knowledge, progress; return to fork unlocks another choice; depot spur stops at real terminus and returns; station report reveals local branch facts; at least one complete safe expedition path exists. Wrong first branch out-and-back distance estimated from route geometry is {2*(RegionAtlasPlan.Length(plan.legs[0].DriveLine(1))-2):F1} map units, excluding junction clearance. Accelerated functional check, not fuel/resource simulation.\n");
                    SessionState.SetInt(Key,0);EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
                }
            }catch(Exception e){SessionState.SetInt(Key,0);File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"route-check-failed.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Reverse(RegionAtlasJourney j)
        {var before=j.cars.Select(c=>c.position).ToArray();j.ReverseAtTerminal();for(int i=0;i<before.Length;i++)Assert(Vector3.Distance(before[before.Length-1-i],j.cars[i].position)<.05f,"掉头时车厢瞬移");}
    }
}
