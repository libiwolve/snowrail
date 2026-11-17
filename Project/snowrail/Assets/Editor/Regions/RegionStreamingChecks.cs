namespace Snowrail.ArtTools.Regions {
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Snowrail.ArtTools.Regions;
// Batch-only check of the saved sandbox: two new neighbours, priority and frame responsiveness.
[InitializeOnLoad] public static class RegionStreamingChecks {
 const string Key="Snowrail.RegionStreamingChecks";
 static RegionAtlasWorld world;static int stage,frames;static double start,previous,maxFrame;
 static RegionStreamingChecks(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
 public static void Run(){if(!Application.isBatchMode)throw new InvalidOperationException("Run this check in a separate batch session after saving and closing the editor.");CurrentSandbox.Open();SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();}
 static void Changed(PlayModeStateChange s){if(!SessionState.GetBool(Key,false))return;
  if(s==PlayModeStateChange.EnteredPlayMode){stage=0;frames=0;start=previous=EditorApplication.timeSinceStartup;maxFrame=0;}
  if(s==PlayModeStateChange.EnteredEditMode){SessionState.SetBool(Key,false);EditorApplication.Exit(SessionState.GetInt(Key+"exit",0));}}
 static void Tick(){if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||stage==3)return;
  try{
   double now=EditorApplication.timeSinceStartup;
   if(now-start>120)throw new Exception("Region loading timeout");
   if(stage==0){if(++frames<10)return;var j=UnityEngine.Object.FindObjectOfType<RegionAtlasJourney>();if(!j||!j.Convoy)return;
    world=j.world;j.enabled=false;j.Convoy.enabled=false;
    if(world.persist)throw new Exception("Probe must not write user saves");
    world.Observe(world.Plan.CellPosition(1,10,10,0));world.Prioritize(world.Plan.CellPosition(6,10,10,0));
    if(world.ReadyAt(world.Plan.CellPosition(6,10,10,0)))throw new Exception("Target already baked; invalid test");
    start=previous=now;stage=1;return;
   }
   maxFrame=Math.Max(maxFrame,(now-previous)*1000);previous=now;
   if(world.Failure!=null)throw new Exception(world.Failure);
   bool a=world.ReadyAt(world.Plan.CellPosition(6,10,10,0)),b=world.ReadyAt(world.Plan.CellPosition(2,10,10,0));
   if(stage==1){if(b&&!a)throw new Exception("Approaching region did not receive priority");if(a){Debug.Log("STREAM_PRIORITY_READY seconds="+(now-start));stage=2;}}
   if(stage==2&&a&&b&&!world.Preparing){
    string report="STREAM_PLAY_PASS seconds="+(now-start)+" maxEditorFrameMs="+maxFrame+" resident="+world.ResidentCount;
    Directory.CreateDirectory("../../tmp/region-load");File.WriteAllText("../../tmp/region-load/play.txt",report);if(maxFrame>500)throw new Exception("Region streaming blocked the editor for more than 500 ms: "+maxFrame);Debug.Log(report);Finish(0);
   }
  }catch(Exception e){Debug.LogException(e);Finish(1);}
 }
 static void Finish(int code){stage=3;SessionState.SetInt(Key+"exit",code);EditorApplication.ExitPlaymode();}
}

}
