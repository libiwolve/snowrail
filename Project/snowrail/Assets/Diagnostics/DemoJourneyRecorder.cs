#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;
[DefaultExecutionOrder(12000)]
public sealed class DemoJourneyRecorder:MonoBehaviour
{
    PcgTrainJourney j;PcgTrainJourneyCamera rig;MapStreamController[] layers;Camera camera;
    string output;double start,arrived=-1;int frames,renders;float previous,first;StreamWriter csv;bool done;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested(){
        if(Application.isBatchMode&&SceneManager.GetActiveScene().name=="DemoJourney"&&!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("P1_DEMO_REPORT")))
            new GameObject("Demo journey verification").AddComponent<DemoJourneyRecorder>();
    }
    void Start(){
        output=Environment.GetEnvironmentVariable("P1_DEMO_REPORT");
        try{
            j=FindObjectOfType<PcgTrainJourney>();rig=FindObjectOfType<PcgTrainJourneyCamera>();layers=FindObjectsOfType<MapStreamController>();
            if(!j||!j.Convoy||!j.profile.useDemoTiming||layers.Length!=4)throw new Exception("Demo startup failed");
            camera=rig.observer;camera.targetTexture=new RenderTexture(960,540,24);camera.targetTexture.Create();rig.allowInput=false;
            j.profile.ResolveMotion(j.Arrival.StopS-j.Departure.StopS,out float v,out float a,out float d);
            if(j.Convoy.speed!=v||j.Convoy.accel!=a||j.Convoy.decel!=d)throw new Exception("Resolved speed not in actual convoy");
            RenderPipelineManager.endCameraRendering+=Rendered;
            first=previous=j.Convoy.Progress;start=Time.realtimeSinceStartupAsDouble;
            csv=new StreamWriter(Path.Combine(output,"frames.csv"));csv.WriteLine("seconds,arc,stopped,resident,renderCount");
        }catch(Exception e){Fail(e);}
    }
    void Rendered(ScriptableRenderContext c,Camera view){if(view==camera)renders++;}
    void LateUpdate(){
        if(done)return;
        try{
            double sec=Time.realtimeSinceStartupAsDouble-start;float arc=j.Convoy.Progress;
            if(Time.timeScale!=1||arc<previous-.001f||layers.Any(l=>l.Errors>0)||sec>j.profile.targetJourneySeconds+40)throw new Exception("Demo stalled, changed time or failed streaming");
            previous=arc;
            rig.zoom=Mathf.SmoothStep(0,1,Mathf.InverseLerp(10,28,(float)sec))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(44,65,(float)sec)));
            int before=renders;camera.Render();if(renders!=before+1)throw new Exception("Camera did not render");
            foreach(var l in layers)if(l.AccountedCount>l.profile.maxResidentChunks||l.AccountedBytes>l.profile.maxMeshMiB*1048576L)throw new Exception("Budget exceeded");
            csv.WriteLine(FormattableString.Invariant($"{sec:F4},{arc:F4},{j.Convoy.Stopped},{layers.Sum(l=>l.AccountedCount)},{renders}"));frames++;
            if(j.Convoy.Stopped){
                if(Math.Abs(arc-j.Arrival.StopS)>.001f)throw new Exception("Wrong station");
                if(arrived<0)arrived=sec;
                if(sec-arrived>=5){
                    if(first-j.Departure.StopS>.01f||frames<100||Math.Abs(arrived-j.profile.targetJourneySeconds)>10)throw new Exception("Incomplete or inaccurate timed trip");
                    done=true;csv.Dispose();
                    File.WriteAllText(Path.Combine(output,"verified.txt"),FormattableString.Invariant($"PASS: actual shared TrainConvoy, {first:F3} to {arc:F3}; target {j.profile.targetJourneySeconds:F1}s, observed {arrived:F3}s (excluding world loading), cruise {j.Convoy.speed:F3}m/s. timeScale=1, no seek; terminal held 5s; {frames} updates, {renders} rendered callbacks; four stream budgets and zero load errors. Demonstration timing only, not normal-speed performance acceptance."));EditorApplication.Exit(0);
                }
            }
        }catch(Exception e){Fail(e);}
    }
    void Fail(Exception e){done=true;csv?.Dispose();Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
    void OnDestroy(){RenderPipelineManager.endCameraRendering-=Rendered;}
}
#endif
