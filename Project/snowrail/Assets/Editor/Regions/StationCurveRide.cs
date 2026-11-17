using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Two short runs in the retained world. Seek only to the start of each approach;
    // during observation, gameplay (TrainConvoy.Update) alone advances the consist.
    [InitializeOnLoad] public static class StationCurveRide
    {
        const string Key="Snowrail.StationCurveRide";
        static int section,frames;
        static float start,end,last,photoAt,maxStep,maxOffset,minGap,maxAngle;
        static bool running,photographed;
        static double lastAdvance;
        static string folder;
        static readonly List<string> results=new List<string>();
        static RegionAtlasJourney journey;
        static Vector3[] route;static float[] arcs;
        static StationCurveRide(){EditorApplication.update+=Tick;}
        public static void Run(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var w=Object.FindObjectOfType<RegionAtlasWorld>();
            w.persist=false;w.saveNamespace="-bend-ride-"+Guid.NewGuid().ToString("N");
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void Tick(){
            if(!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying)return;
            try{
                if(!journey){
                    journey=Object.FindObjectOfType<RegionAtlasJourney>();if(!journey||!journey.Convoy){journey=null;return;}
                    if(journey.world.persist||!journey.world.saveNamespace.StartsWith("-bend-ride-")||journey.cars.Length!=3)throw new InvalidOperationException("需要隔离的三节车运行场景");
                    var w=journey.world;
                    if(w.Memory.choices[0]!=0||w.Memory.choices[1]!=0)throw new InvalidOperationException("需要北线正常通行路线");
                    folder="../../美术/地区远征-三节车过弯/"+w.Plan.worldId;Directory.CreateDirectory(folder);
                    route=w.Plan.Route(w.Memory.choices);arcs=new float[route.Length];for(int i=1;i<arcs.Length;i++)arcs[i]=arcs[i-1]+Vector3.Distance(route[i-1],route[i]);
                    journey.SetClassroom(false);Time.captureDeltaTime=1f/30;Application.runInBackground=true;
                    results.Clear();section=0;Begin();return;
                }
                var j=journey;if(j.world.Failure!=null)throw new InvalidOperationException(j.world.Failure);
                if(EditorApplication.timeSinceStartup-lastAdvance>120)throw new TimeoutException("局部试车两分钟没有进展: "+section+" @ "+j.Convoy.Progress);
                if(!running){
                    if(!j.world.ReadyAt(j.cars[0].position))return;
                    if(j.Paused)j.TogglePause();running=true;return;
                }
                float s=j.Convoy.Progress;if(s<=last+.00001f)return;
                frames++;maxStep=Mathf.Max(maxStep,s-last);last=s;lastAdvance=EditorApplication.timeSinceStartup;
                for(int i=0;i<j.cars.Length;i++){
                    var car=j.cars[i];float at=s-i*j.spacing;
                    maxOffset=Mathf.Max(maxOffset,Offset(car.position,at),Offset(car.Find("Bogie_F").position,at+j.bogieHalf),Offset(car.Find("Bogie_R").position,at-j.bogieHalf));
                    for(int k=0;k<i;k++)minGap=Mathf.Min(minGap,Gap(car,j.cars[k]));
                    if(i>0)maxAngle=Mathf.Max(maxAngle,Vector3.Angle(car.forward,j.cars[i-1].forward));
                }
                if(!photographed&&s>=photoAt){
                    var cam=Object.FindObjectOfType<RegionAtlasView>().mapCamera;
                    var mid=j.cars[1].position;RegionSceneCapture.Frame(cam,mid,5);
                    RegionSceneCapture.Capture(cam,folder+"/"+section+"-近景.png");RegionSceneCapture.Frame(cam,mid,17);
                    RegionSceneCapture.Capture(cam,folder+"/"+section+"-沿线.png");photographed=true;
                }
                if(s<end)return;
                if(!j.Paused)j.TogglePause();
                results.Add($"section={section} start={start:F3} end={s:F3} frames={frames} maxArcStep={maxStep:F4} maxPlanOffset={maxOffset:F4} minEnvelopeSeparation={minGap:F4} maxAdjacentAngle={maxAngle:F2}");
                File.WriteAllLines(folder+"/ride.txt",results);
                if(!photographed||frames<20||maxStep>.35f)throw new InvalidDataException("采样不完整："+results.Last());
                // Save both observations even if the first bend fails the clearance threshold.
                if(minGap<=0||maxOffset>.64f)results.Add("CLEARANCE_FAIL section="+section);
                if(++section<2){Begin();return;}
                File.WriteAllLines(folder+"/ride.txt",results);
                if(results.Any(l=>l.StartsWith("CLEARANCE_FAIL")))throw new InvalidDataException("过弯净空不足："+string.Join("; ",results));
                Debug.Log("STATION_CURVE_RIDE_PASS "+folder);Finish(0);
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        static void Begin(){
            var j=journey;var p=j.world.Plan;var l=p.legs[1];var locks=p.DecisionArcs(j.world.Memory.choices);
            float center=section==0?locks[1]+RegionAtlasPlan.ClosestArc(l.north,p.sites.Single(s=>s.id==l.northSiteId).railPosition):locks[2]-RegionAtlasPlan.Length(p.legs[2].approach);
            start=center-50;end=center+(section==0?50:12);
            if(float.IsInfinity(center)||start<0||end>j.Convoy.Spline.Length)throw new InvalidDataException("运行路线没有覆盖测试区段");
            float best=-1;photoAt=center;
            for(float d=start+5;d<end-2;d+=.1f){
                var sp=j.Convoy.Spline;Vector3 Direction(float a)=>sp.PositionAt(a+j.bogieHalf)-sp.PositionAt(a-j.bogieHalf);
                float angle=Vector3.Angle(Direction(d),Direction(d-j.spacing));
                if(angle>best){best=angle;photoAt=d;}
            }
            j.Convoy.SetProgress(start);j.world.Observe(j.cars[0].position);
            frames=0;maxAngle=maxStep=maxOffset=0;minGap=float.PositiveInfinity;running=photographed=false;last=start;lastAdvance=EditorApplication.timeSinceStartup;
            Debug.Log("STATION_CURVE_ENTER "+section+" arc="+start+".."+end);
        }
        // Compare with the intended local segment of the actual map polyline, not a neighbouring track.
        static float Offset(Vector3 point,float arc){
            int i=Array.BinarySearch(arcs,arc-2);if(i<0)i=~i;i=Mathf.Max(1,i);
            float best=float.PositiveInfinity;
            for(;i<route.Length&&arcs[i-1]<=arc+2;i++){
                var a=route[i-1];var u=route[i]-a;var v=point-a;u.y=v.y=0;
                var delta=v-u*Mathf.Clamp01(Vector3.Dot(u,v)/Mathf.Max(u.sqrMagnitude,.0000001f));best=Mathf.Min(best,delta.magnitude);
            }return best;
        }
        // Conservative projected envelope of Body and snow roof together. Positive separation
        // along any horizontal separating axis rules out car-to-car overlap at that sample.
        static float Gap(Transform a,Transform b){
            Bounds BoundsOf(Transform t){
                var box=t.Find("Body").GetComponent<MeshFilter>().sharedMesh.bounds;
                box.Encapsulate(t.Find("覆雪车顶").GetComponent<MeshFilter>().sharedMesh.bounds);return box;
            }
            var aa=BoundsOf(a);var bb=BoundsOf(b);var delta=b.TransformPoint(bb.center)-a.TransformPoint(aa.center);
            float Radius(Transform t,Vector3 e,Vector3 n)=>Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.right*e.x),n))+Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.up*e.y),n))+Mathf.Abs(Vector3.Dot(t.TransformVector(Vector3.forward*e.z),n));
            float best=float.NegativeInfinity;
            foreach(var t in new[]{a,b})foreach(var dir in new[]{t.right,t.forward,t.up}){
                var n=Vector3.Cross(Vector3.up,dir);if(n.sqrMagnitude<.000001f)continue;n.Normalize();
                best=Mathf.Max(best,Mathf.Abs(Vector3.Dot(delta,n))-Radius(a,aa.extents,n)-Radius(b,bb.extents,n));
            }return best;
        }
        static void Finish(int code){SessionState.SetBool(Key,false);Time.captureDeltaTime=0;if(Application.isBatchMode)EditorApplication.Exit(code);else EditorApplication.ExitPlaymode();}
    }
}
