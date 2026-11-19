#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

// Observes the current main-scene journey; never seeks, changes speed, or implements movement.
[DefaultExecutionOrder(31000)]
public sealed class PacingLegReview:MonoBehaviour
{
    public const string Key="Snowrail.PacingLegReview";
    string folder;PcgTrainJourney journey;Camera window;RenderTexture windowTarget;
    double start,next;float initial;bool done,captured,priorBackground;
    readonly List<string> rows=new List<string>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested(){if(!string.IsNullOrEmpty(SessionState.GetString(Key,"")))new GameObject("站间节奏观察").AddComponent<PacingLegReview>();}
    void Start()
    {
        folder=SessionState.GetString(Key,"");
        priorBackground=Application.runInBackground;
        try
        {
            journey=FindObjectOfType<PcgTrainJourney>();
            if(!journey||!journey.world.IsReady||!journey.Convoy||!journey.profile.departureStop||!journey.profile.arrivalStop||journey.profile.useDemoTiming||Time.timeScale!=1)
                throw new InvalidOperationException("当前主场景尚未运行两镇正常行车样段。");
            initial=journey.Convoy.Progress;start=Time.realtimeSinceStartupAsDouble;next=30;
            window=new GameObject("临时车旁观察镜头").AddComponent<Camera>();window.CopyFrom(Camera.main);
            window.tag="Untagged";window.orthographic=false;window.fieldOfView=65;window.nearClipPlane=.06f;
            windowTarget=new RenderTexture(1280,720,24);windowTarget.Create();window.targetTexture=windowTarget;window.enabled=true;
            window.gameObject.AddComponent<MapEnvironmentObserver>().Bind(Camera.main);
            Application.runInBackground=true;
            File.WriteAllText(folder+"/started.txt",$"departure={journey.Departure.StationId}; arrival={journey.Arrival.StationId}; from={initial:F4}; target={journey.Arrival.StopS:F4}; cruise={journey.Convoy.speed}; realtime scale={Time.timeScale}\n");
        }
        catch(Exception e){Finish(e.ToString());}
    }
    void LateUpdate()
    {
        if(done||!journey||!journey.Convoy)return;
        try
        {
            double seconds=Time.realtimeSinceStartupAsDouble-start;
            var car=journey.Convoy.cars[1];window.transform.SetPositionAndRotation(car.TransformPoint(new Vector3(.65f,.8f,.25f)),car.rotation*Quaternion.Euler(0,72,0));
            if(!captured&&seconds>4){Capture("departure");captured=true;}
            if(seconds>=next){rows.Add($"{seconds:F3},{journey.Convoy.Progress:F4}");File.WriteAllLines(folder+"/progress.csv",rows);next+=30;}
            if(journey.Convoy.Stopped)
            {
                float error=Mathf.Abs(journey.Convoy.Progress-journey.Arrival.StopS);
                File.WriteAllText(folder+"/arrival.txt",$"realtimeSeconds={seconds:F3}\nfromArc={initial:F4}\ntoArc={journey.Convoy.Progress:F4}\nstopError={error:F5}\nnormalSpeed={journey.Convoy.speed}\nNo exploration or dwell counted. This is one settlement leg, not a full expedition.\n");
                Capture("arrival");Finish(error>.1f?"列车未停在配置点。":null);
            }
            else if(seconds>420)Finish("本站间运行超过420秒，保留实测进度检查原因。");
        }
        catch(Exception e){Finish(e.ToString());}
    }
    void Capture(string label){Save(Camera.main,label+"-map");Save(window,label+"-window");}
    void Save(Camera camera,string name)
    {
        var rt=RenderTexture.GetTemporary(1280,720,24);var previous=RenderTexture.active;var target=camera.targetTexture;float aspect=camera.aspect;
        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try{camera.targetTexture=rt;camera.aspect=16f/9;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());}
        finally{camera.targetTexture=target;camera.aspect=aspect;RenderTexture.active=previous;Destroy(image);RenderTexture.ReleaseTemporary(rt);}
    }
    void Finish(string failure)
    {
        if(done)return;done=true;
        File.WriteAllText(folder+(failure==null?"/complete.txt":"/failure.txt"),failure??"One normal settlement leg completed; shared TrainConvoy and original scene used.");
        SessionState.EraseString(Key);EditorApplication.delayCall+=()=>{if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();};
    }
    void OnDestroy(){Application.runInBackground=priorBackground;if(window)Destroy(window.gameObject);if(windowTarget){windowTarget.Release();Destroy(windowTarget);}}
}
#endif
