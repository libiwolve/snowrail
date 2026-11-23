using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    // Observes existing loading and journey state; does not prefetch or adjust speed.
    internal sealed class RegionApproachObservation
    {
        readonly RegionAtlasJourney journey;readonly float seam;readonly string output;readonly Vector3 target;
        readonly List<string> records=new List<string>();
        bool lastReady,lastWaiting;int lastRegion=-1,lastFrame=-1,movingFrames,waitingFrames,stage;
        float firstReadyArc=-1,waitingGameSeconds;double logAt;
        readonly float[] distances={45,20,8};
        public RegionApproachObservation(RegionAtlasJourney journey,float seam,string output){
            this.journey=journey;this.seam=seam;this.output=output;target=AtlasRailGeometry.At(journey.NetworkRoute.points,seam+4);
            records.Add("frame\tarc\ttoBoundary\tregion\ttargetVisualReady\twaitingForRegion\tpreparing\tresidentCount");
        }
        public void Tick(bool started){
            if(Time.frameCount==lastFrame)return;lastFrame=Time.frameCount;
            var world=journey.world;float arc=journey.Convoy.Progress;bool ready=world.ReadyAt(target),waiting=journey.WaitingForRegion;
            world.Plan.Coordinates(journey.cars[0].position,out int region,out _,out _);
            if(ready&&firstReadyArc<0)firstReadyArc=arc;
            if(started&&!journey.Paused){movingFrames++;if(waiting){waitingFrames++;waitingGameSeconds+=Time.deltaTime;}}
            if(lastRegion<0||region!=lastRegion||ready!=lastReady||waiting!=lastWaiting){
                string line=Time.frameCount+"\t"+arc.ToString("F3")+"\t"+(seam-arc).ToString("F3")+"\t"+region+"\t"+ready+"\t"+waiting+"\t"+world.Preparing+"\t"+world.ResidentCount;
                records.Add(line);File.WriteAllLines(output+"/loading.tsv",records);Debug.Log("APPROACH_STATE "+line);
            }
            if(EditorApplication.timeSinceStartup>=logAt){logAt=EditorApplication.timeSinceStartup+30;Debug.Log("APPROACH_PROGRESS arc="+arc+" toBoundary="+(seam-arc)+" ready="+ready+" waiting="+waiting);}
            if(started&&stage<distances.Length&&seam-arc<=distances[stage]){
                string name="距边界"+distances[stage];var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;
                int mask=camera.cullingMask;try{
                    RegionSceneCapture.Frame(camera,journey.cars[0].position,23);
                    camera.cullingMask=mask&~(1<<31);RegionSceneCapture.Capture(camera,output+"/warmup.png");RegionSceneCapture.Capture(camera,output+"/"+name+"-制作.png");
                    camera.cullingMask=mask|(1<<31);RegionSceneCapture.Capture(camera,output+"/"+name+"-保留迷雾.png");
                }finally{camera.cullingMask=mask;}
                records.Add("PHOTO "+name+" arc="+arc+" targetReady="+ready+" waiting="+waiting);stage++;
            }
            lastRegion=region;lastReady=ready;lastWaiting=waiting;
        }
        public void Save(){
            if(stage!=distances.Length||firstReadyArc<0)throw new InvalidDataException("缺少接近取景或目标地区从未就绪。");
            File.WriteAllLines(output+"/loading.tsv",records);
            File.WriteAllText(output+"/loading-result.txt","firstReadyArc="+firstReadyArc+" readyDistanceBeforeBoundary="+(seam-firstReadyArc)+"\nobservedUnpausedFrames="+movingFrames+" waitingFrames="+waitingFrames+" waitingGameSeconds="+waitingGameSeconds+"\nFixed simulation delta 0.05. Not a wall-time or performance benchmark. Started 70 units before this boundary; no ahead fact read at setup.\n");
        }
    }
}
