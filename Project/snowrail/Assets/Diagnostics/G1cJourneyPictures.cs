#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;

// Captures a normal-speed trip without seeking, speeding up, or modifying the saved scene.
[DefaultExecutionOrder(11000)]
public sealed class G1cJourneyPictures : MonoBehaviour
{
    string output;PcgTrainJourney journey;PcgTrainJourneyCamera rig;Camera window,map;
    MapStreamController[] streams;float[] shots;float last,first,holdStart=-1;int shot;
    double start,nextNote;float side;bool done;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested(){
        if(Application.isBatchMode && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("P1_G1C_DRIVE")) &&
           (SceneManager.GetActiveScene().name=="G1cSnowJourney"||SceneManager.GetActiveScene().name=="G1cClassroomDemo"))new GameObject("G1c journey pictures").AddComponent<G1cJourneyPictures>();
    }
    void Start(){
        output=Environment.GetEnvironmentVariable("P1_G1C_DRIVE");
        try{
            journey=FindObjectOfType<PcgTrainJourney>();rig=FindObjectOfType<PcgTrainJourneyCamera>();
            if(!journey||!journey.world.IsReady||!journey.Convoy||journey.Convoy.cars.Length!=3||!rig)throw new Exception("G1c three-car world did not start");
            if(journey.world.world.mapSource.Revision!="p1-terrain-e0d104fed6fff10d" || journey.profile.useDemoTiming!=(SceneManager.GetActiveScene().name=="G1cClassroomDemo"))throw new Exception("Wrong world or trip mode");
            rig.allowInput=false;rig.zoom=.35f;map=rig.observer;
            window=new GameObject("Actual moving window").AddComponent<Camera>();window.CopyFrom(map);
            window.orthographic=false;window.fieldOfView=64;window.nearClipPlane=.06f;window.farClipPlane=1200;
            foreach(var camera in new[]{map,window}){camera.targetTexture=new RenderTexture(1280,720,24);camera.targetTexture.Create();camera.aspect=16f/9;}
            streams=FindObjectsOfType<MapStreamController>();foreach(var stream in streams)stream.detail.observers=new[]{map,window};
            var spline=journey.Convoy.track.Spline;
            float ridge=spline.Project(new Vector3(1833.1396f,7.9114f,535.7837f));
            var tangent=(spline.PositionAt(ridge+1)-spline.PositionAt(ridge-1)).normalized;
            side=Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up,tangent),new Vector3(1800,13,565)-spline.PositionAt(ridge)));
            shots=new[]{ridge-130,ridge-65,ridge,ridge+55,ridge+115}.Where(s=>s>journey.Departure.StopS&&s<journey.Arrival.StopS).ToArray();
            first=last=journey.Convoy.Progress;start=Time.realtimeSinceStartupAsDouble;nextNote=start+45;
            File.WriteAllText(Path.Combine(output,"started.txt"),"Cruise "+journey.Convoy.speed+"; demo "+journey.profile.useDemoTiming+"; target "+journey.profile.targetJourneySeconds+"; ridge arc "+ridge+"; initial "+first+"; arrival "+journey.Arrival.StopS);
        }catch(Exception e){Fail(e);}
    }
    void LateUpdate(){
        if(done||!journey)return;
        try{
            float s=journey.Convoy.Progress;double now=Time.realtimeSinceStartupAsDouble;
            if(s+.001f<last||Time.timeScale!=1||streams.Any(l=>l.Errors>0)||now-start>700)throw new Exception("Journey reversed, lost a chunk, changed time, or did not finish");
            last=s;var car=journey.Convoy.cars[0];var spec=journey.profile.cars;
            var lateral=car.right*side;
            window.transform.position=car.position+lateral*(spec.width*.5f+.12f)+Vector3.up*(spec.floorClearance+spec.height*.65f);
            window.transform.rotation=Quaternion.LookRotation((lateral+car.forward*.18f-Vector3.up*.035f).normalized);
            if(now>=nextNote){File.WriteAllText(Path.Combine(output,"progress.txt"),"Arc "+s+" / "+journey.Arrival.StopS+"; elapsed "+(now-start));nextNote=now+45;}
            if(shot<shots.Length&&s>=shots[shot]){
                map.Render();Capture(map,"map-"+shot);window.Render();Capture(window,"window-"+shot);
                File.AppendAllText(Path.Combine(output,"poses.txt"),shot+": arc "+s+"; head "+car.position+"; window "+window.transform.position+Environment.NewLine);shot++;
            }
            if(journey.Convoy.Stopped&&Mathf.Abs(s-journey.Arrival.StopS)<.1f){
                if(holdStart<0)holdStart=Time.time;
                if(Time.time-holdStart<3)return;
                if(first>journey.Departure.StopS+2||shot!=shots.Length)throw new Exception("Trip did not cover departure or eastern pictures");
                map.Render();Capture(map,"arrival");done=true;
                File.WriteAllText(Path.Combine(output,"arrived.txt"),"G1c "+journey.world.world.mapSource.Revision+" three cars; no seek; timeScale=1; cruise "+journey.profile.speed+
                    "; effective cruise "+journey.Convoy.speed+"; demo "+journey.profile.useDemoTiming+"; target seconds "+journey.profile.targetJourneySeconds+
                    "; first arc "+first+"; stopped arc "+s+"; goal "+journey.Arrival.StopS+"; wall seconds "+(now-start)+" incl 3s terminal hold; photos "+shot+"; no chunk errors. Editor Play, no performance claim.");
                EditorApplication.Exit(0);
            }
        }catch(Exception e){Fail(e);}
    }
    void Capture(Camera camera,string name){
        var before=RenderTexture.active;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try{RenderTexture.active=camera.targetTexture;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());}
        finally{RenderTexture.active=before;Destroy(tex);}
    }
    void Fail(Exception e){done=true;Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
}
#endif
