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
    public static class RegionJourneyReview
    {
        const string Key="Snowrail.RegionJourneyReview";
        static int leg,frames;static bool left,right,captured;static double started;static float maxDeviation;
        static RegionJourneyReview(){EditorApplication.update+=Tick;}
        public static void Run()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionExpeditionScene.Local+"/latest.txt"));
            Object.FindObjectOfType<RegionExpeditionWorld>().persistJourney=false;
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(started==0)started=EditorApplication.timeSinceStartup;
                if(EditorApplication.timeSinceStartup-started>150)throw new InvalidOperationException("地区往返检查超时。");
                var journey=Object.FindObjectOfType<RegionJourneyAdapter>();if(!journey||!journey.Convoy)return;
                var convoy=journey.Convoy;frames++;
                // This checks geometry and routing at accelerated speed; it is not a performance or pacing benchmark.
                convoy.speed=65;convoy.accel=100;convoy.decel=100;
                if(journey.Paused)journey.TogglePause();
                float x=journey.cars[0].position.x;left|=x<journey.world.Plan.Width;right|=x>journey.world.Plan.Width;
                foreach(var car in journey.cars){float error=PolylineDistance(car.position,convoy.Spline.Points);maxDeviation=Mathf.Max(maxDeviation,error);
                    if(error>.15f)throw new InvalidOperationException("车厢偏离实际铺轨："+error+" position="+car.position+" arc="+convoy.Progress);}
                if(!captured&&convoy.Progress>120){
                    var view=Object.FindObjectOfType<RegionJourneyView>();view.overview=false;view.follow=true;
                    RegionExpeditionScene.Capture(view.windowCamera,Path.Combine(RegionExpeditionScene.Output,"05-同世界车窗.png"));captured=true;
                }
                if(!convoy.Stopped)return;
                if(!left||!right)throw new InvalidOperationException("本趟未实际跨越两个地区。");
                if(leg==3){
                    var saved=JsonUtility.ToJson(journey.world.Memory,true);var memory=JsonUtility.FromJson<RegionJourneyMemory>(saved);
                    if(!memory.visited.All(v=>v))throw new InvalidOperationException("地区探索状态未保存。");
                    File.WriteAllText(Path.Combine(RegionExpeditionScene.Output,"journey-memory-sample.json"),saved);
                    File.WriteAllText(Path.Combine(RegionExpeditionScene.Output,"journey-check.txt"),$"PASS: north out/return and south out/return, all four legs cross both regions; existing TrainConvoy and shared prepared rails. Frames={frames}, max car center projection deviation={maxDeviation:F5}. Accelerated geometry check, not normal travel-time/performance validation. State JSON round trip preserves visited regions.\n");
                    SessionState.SetBool(Key,false);EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);return;
                }
                var before=journey.cars.Select(c=>c.position).ToArray();journey.ReverseAtTerminal();
                for(int i=0;i<journey.cars.Length;i++)if(Vector3.Distance(before[before.Length-1-i],journey.cars[i].position)>.03f)
                    throw new InvalidOperationException("返程切换移动了列车。");
                leg++;left=right=false;
                if(leg==2){journey.Choose(false);if(journey.north)throw new InvalidOperationException("未切到南线。");}
            }catch(Exception e){File.WriteAllText(Path.Combine(RegionExpeditionScene.Output,"journey-failed.txt"),e.ToString());SessionState.SetBool(Key,false);Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static float PolylineDistance(Vector3 p,Vector3[] line)
        {
            float distance=float.MaxValue;
            for(int i=1;i<line.Length;i++){var ab=line[i]-line[i-1];float t=Mathf.Clamp01(Vector3.Dot(p-line[i-1],ab)/Mathf.Max(ab.sqrMagnitude,.000001f));
                distance=Mathf.Min(distance,(p-(line[i-1]+t*ab)).sqrMagnitude);}
            return Mathf.Sqrt(distance);
        }
    }
}
