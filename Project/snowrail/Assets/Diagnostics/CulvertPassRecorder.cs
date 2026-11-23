#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Snowrail.Map.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Opt-in Editor Play recording. The train is never sought, paused or accelerated.
[DefaultExecutionOrder(11000)]
public sealed class CulvertPassRecorder : MonoBehaviour
{
    string output; PcgTrainJourney journey;PcgTrainJourneyCamera rig;Camera map,window;
    MapStreamController[] layers;MapStreamChunk[] changed;
    int frames,mapDraws,windowDraws,index;float first,last;double started;bool done;
    int maxMapFar,maxWindowNear;readonly float[] poses={101,112,121,125.75f,137,154};
    readonly List<string> shots=new List<string>();StreamWriter trace;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested(){
        if(Application.isBatchMode&&Environment.GetEnvironmentVariable("P1_BANK_PASS")=="1"&&(SceneManager.GetActiveScene().name=="CulvertPass"||SceneManager.GetActiveScene().name=="NaturalWaterWorld"||SceneManager.GetActiveScene().name=="NaturalWaterAngleForest"||SceneManager.GetActiveScene().name=="BiomeJourney"||SceneManager.GetActiveScene().name=="SnowGroveJourney"))
            new GameObject("Culvert pass recording").AddComponent<CulvertPassRecorder>();
    }
    void Start(){
        output=Environment.GetEnvironmentVariable("P1_BANK_DRIVE");
        try{
            rig=FindObjectOfType<PcgTrainJourneyCamera>();journey=FindObjectOfType<PcgTrainJourney>();
            if(!journey||!journey.world.IsReady||!journey.Convoy||!rig)throw new Exception("Verified train failed to start");
            rig.allowInput=false;map=rig.observer;window=new GameObject("Window test camera").AddComponent<Camera>();window.CopyFrom(map);
            window.orthographic=false;window.fieldOfView=64;window.nearClipPlane=.06f;window.farClipPlane=950;window.enabled=true;
            foreach(var c in new[]{map,window}){c.targetTexture=new RenderTexture(960,540,24);c.targetTexture.Create();c.aspect=960f/540;}
            layers=FindObjectsOfType<MapStreamController>();
            foreach(var l in layers)l.detail.observers=new[]{map,window};
            bool snowGrove=SceneManager.GetActiveScene().name=="SnowGroveJourney";
            bool angleForest=SceneManager.GetActiveScene().name=="NaturalWaterAngleForest"||SceneManager.GetActiveScene().name=="BiomeJourney"||snowGrove;
            bool completeWater=SceneManager.GetActiveScene().name=="NaturalWaterWorld"||angleForest;
            changed=layers.SelectMany(l=>l.chunks).Where(c=>c.relativeFile.StartsWith(completeWater?"P1NaturalWaterV2/":"P1CulvertPass/")).ToArray();
            if(angleForest)changed=layers.SelectMany(l=>l.chunks).Where(c=>Path.GetFileName(c.relativeFile).StartsWith("Forest",StringComparison.Ordinal)).ToArray();
            if(angleForest && (changed.Length!=(snowGrove?420:424)||changed.Any(c=>c.overview.sharedMaterial.shader.name!="Snowrail/Journey Forest Angle Atlas")))throw new Exception("Forest atlas not connected");
            if(layers.Length!=4||changed.Length==0||(!completeWater&&changed.Length!=18))throw new Exception("Wrong layers or local chunks");
            trace=new StreamWriter(Path.Combine(output,"pass.csv"));trace.WriteLine("seconds,arc,zoomSize,patchResident,mapFar,windowNear,mapDraws,windowDraws");
            RenderPipelineManager.endCameraRendering+=End;first=last=journey.Convoy.Progress;started=Time.realtimeSinceStartupAsDouble;
        }catch(Exception e){Fail(e);}
    }
    void End(ScriptableRenderContext ctx,Camera c){if(c==map)mapDraws++;if(c==window)windowDraws++;}
    void LateUpdate(){
        if(done)return;
        try{
            float s=journey.Convoy.Progress;double seconds=Time.realtimeSinceStartupAsDouble-started;
            if(s+.001f<last||Time.timeScale!=1||seconds>130||layers.Any(l=>l.Errors>0))throw new Exception("Drive stalled, reversed, or lost chunks");
            last=s;rig.zoom=Mathf.SmoothStep(0,1,Mathf.InverseLerp(100,120,s))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(130,150,s)));
            var car=journey.Convoy.cars[0];var spec=journey.profile.cars;
            window.transform.position=car.position+car.right*(spec.width*.5f+.12f)+Vector3.up*(spec.floorClearance+spec.height*.65f);
            window.transform.rotation=Quaternion.LookRotation((car.right+car.forward*.35f-Vector3.up*.13f).normalized,Vector3.up);
            int m=mapDraws,w=windowDraws;map.Render();int far=changed.Count(c=>c.overview.enabled);window.Render();int near=changed.Count(c=>c.NearVisible);
            if(mapDraws!=m+1||windowDraws!=w+1)throw new Exception("Missing camera render callback");
            foreach(var l in layers)if(l.AccountedCount>l.profile.maxResidentChunks||l.AccountedBytes>l.profile.maxMeshMiB*1048576L)throw new Exception("Layer exceeds budget "+l.name);
            if(s>=116&&s<=132){maxMapFar=Mathf.Max(maxMapFar,far);maxWindowNear=Mathf.Max(maxWindowNear,near);}
            trace.WriteLine(FormattableString.Invariant($"{seconds:F4},{s:F4},{map.orthographicSize:F3},{changed.Count(c=>c.Resident)},{far},{near},{mapDraws},{windowDraws}"));
            if(index<poses.Length&&s>=poses[index]){
                string label=index.ToString("D2");Capture(map,"map-"+label);Capture(window,"window-"+label);shots.Add(FormattableString.Invariant($"{label}: arc {s:F3}, ortho {map.orthographicSize:F2}, far {far}, near {near}"));index++;
            }
            frames++;
            if(s>=158){
                if(first>30||index!=poses.Length||maxMapFar==0||maxWindowNear==0)throw new Exception($"Missing crossing coverage first={first}, pictures={index}, far={maxMapFar}, near={maxWindowNear}");
                done=true;trace.Dispose();File.WriteAllLines(Path.Combine(output,"poses.txt"),shots);
                File.WriteAllText(Path.Combine(output,"drive.txt"),FormattableString.Invariant($"Real Editor Play convoy {first:F2} to {s:F2}, in {seconds:F3}s, speed setting {journey.profile.speed}, timeScale=1, no seek. {frames} updates, {mapDraws}/{windowDraws} rendered map/window callbacks. Crossing peak changed far {maxMapFar}, near {maxWindowNear}. All four layer budgets checked each update. Two views of the same world. Not standalone performance or arrival proof."));EditorApplication.Exit(0);
            }
        }catch(Exception e){Fail(e);}
    }
    void Capture(Camera c,string name){
        var old=RenderTexture.active;var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
        try{RenderTexture.active=c.targetTexture;tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),tex.EncodeToPNG());}
        finally{RenderTexture.active=old;Destroy(tex);}
    }
    void Fail(Exception e){done=true;trace?.Dispose();Debug.LogException(e);File.WriteAllText(Path.Combine(output,"drive-failed.txt"),e.ToString());EditorApplication.Exit(1);}
    void OnDestroy(){RenderPipelineManager.endCameraRendering-=End;}
}
#endif


