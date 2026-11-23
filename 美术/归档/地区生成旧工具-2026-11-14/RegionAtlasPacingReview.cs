using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    [InitializeOnLoad]
    public static class RegionAtlasPacingReview
    {
        const string Key="Snowrail.AtlasPacing";
        static double started;static float destination;static int frames;static bool captured;
        static RegionAtlasPacingReview(){EditorApplication.update+=Tick;}
        public static void Run()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            Object.FindObjectOfType<RegionAtlasWorld>().saveNamespace="-pacing-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                var journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy)return;
                var world=journey.world;if(world.Failure!=null)throw new InvalidOperationException(world.Failure);
                if(started==0){journey.SetClassroom(false);var line=journey.Convoy.Spline.Points;
                    journey.Convoy.SetProgress(RegionAtlasReview.Arc(line,world.Plan.sites[0].position));
                    destination=RegionAtlasReview.Arc(line,world.Plan.sites[1].position);started=EditorApplication.timeSinceStartup;
                    if(journey.Paused)journey.TogglePause();Object.FindObjectOfType<RegionAtlasView>().overview=false;}
                frames++;double elapsed=EditorApplication.timeSinceStartup-started;
                if(elapsed>210)throw new InvalidOperationException("正常两镇行车超过210秒，需报告真实等待。");
                if(!captured&&elapsed>100){var view=Object.FindObjectOfType<RegionAtlasView>();
                    RegionExpeditionScene.Capture(view.mapCamera,Path.Combine(RegionAtlasScene.Output,"06-近处跟车沙盘.png"));captured=true;}
                if(journey.Convoy.Progress<destination)return;
                if(elapsed<120||elapsed>180)throw new InvalidOperationException("正常行车不在2–3分钟内："+elapsed);
                File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"pacing-check.txt"),$"PASS: actual Unity Play start-town to forestry-town crossing, normal speed, timeScale=1, elapsed wall seconds={elapsed:F3}, frames={frames}. No manual pause; includes any region preparation wait. Towns are destinations passed along the route; no automatic station-service system implemented.\n");
                SessionState.SetBool(Key,false);EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }catch(Exception e){SessionState.SetBool(Key,false);File.WriteAllText(Path.Combine(RegionAtlasScene.Output,"pacing-failed.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(1);}
        }
    }
}
