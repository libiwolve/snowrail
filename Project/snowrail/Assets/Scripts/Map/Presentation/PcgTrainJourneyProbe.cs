using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.PCG;

namespace Snowrail.Map.Presentation
{
    /// <summary>Opt-in rendered standalone journey evidence; observes the real convoy without seeking or accelerating it.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class PcgTrainJourneyProbe : MonoBehaviour
    {
        PcgTrainJourney journey;PcgTrainJourneyCamera view;MapStreamController[] streams;
        RenderTexture target;StreamWriter csv;string folder;
        MapFrameTiming engineTiming;
        double started,arrived=-1,releasing=-1;int renders,rows;bool complete;
        readonly List<double> frames=new List<double>();readonly List<string> errors=new List<string>();
        double peakUpload;string peakStage;long peakBytes;int peakChunks;
        bool startShot,farShot,midShot;double nextProgress=30;
        double cruiseStart=-1,cruiseEnd,cruiseStartS,cruiseEndS;
        float cruiseMinS,cruiseMaxS;
        int targetFps=60;
        double profileSeconds;
        double reviewSeconds;
        bool continuousZoom,captureImages=true;int zoomShot;
        bool profiling;
        MapProbeCostCapture cost;
        MapNativeJourneyAudit nativeAudit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Requested()
        {
            if(Environment.GetCommandLineArgs().Contains("-p1TrainProbe"))new GameObject("P1 train journey evidence").AddComponent<PcgTrainJourneyProbe>();
        }
        void Start()
        {
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-journeyReport");
            folder=index>=0 && index+1<args.Length?args[index+1]:Path.Combine(Application.persistentDataPath,"P1TrainJourneyProbe");
            Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            try
            {
                journey=FindObjectOfType<PcgTrainJourney>();view=FindObjectOfType<PcgTrainJourneyCamera>();
                var bootstrap=FindObjectOfType<PcgWorldBootstrap>();
                int review=Array.IndexOf(args,"-p1ReviewSeconds");
                continuousZoom=args.Contains("-p1ContinuousZoom");
                captureImages=!args.Contains("-p1NoScreenshots");
                if(continuousZoom&&review<0)throw new Exception("Continuous zoom diagnostic requires a bounded short review.");
                if(review>=0&&(review+1>=args.Length||!double.TryParse(args[review+1],NumberStyles.Float,CultureInfo.InvariantCulture,out reviewSeconds)||reviewSeconds<95||reviewSeconds>180))
                    throw new Exception("Short runtime review must be 95..180 seconds and includes existing zoom checks.");
                if(!bootstrap || !bootstrap.IsReady || !journey || !journey.Convoy || !string.IsNullOrEmpty(journey.Failure) || !view)
                    throw new InvalidOperationException("World/train startup failed: "+(bootstrap?bootstrap.Failure:"missing world")+" / "+(journey?journey.Failure:"missing train"));
                if(Time.timeScale!=1 || journey.Convoy.speed!=journey.profile.speed || journey.Convoy.cars.Length!=journey.profile.cars.carCount)
                    throw new InvalidOperationException("Unexpected time scale, speed or convoy size.");
                float margin=Mathf.Max(100,journey.profile.speed*journey.profile.speed/
                    (2*Mathf.Max(.01f,Mathf.Min(journey.profile.acceleration,journey.profile.deceleration)))+journey.profile.speed);
                cruiseMinS=journey.Departure.StopS+margin;cruiseMaxS=journey.Arrival.StopS-margin;
                view.allowInput=false;streams=FindObjectsOfType<MapStreamController>();
                if(args.Contains("-p1NativeAudit"))nativeAudit=new MapNativeJourneyAudit(streams,folder,journey);
                bool engineering=args.Contains("-p1EngineeringProbe");
                if(streams.Length!=(engineering?4:3)||streams.Count(s=>s.GetComponent<PcgRailEngineeringLayer>())!=(engineering?1:0))
                    throw new InvalidOperationException("Unexpected terrain/forest/rail/engineering stream composition.");
                if(args.Contains("-p1ResidencyAudit"))MapResidencyAudit.Run(folder);
                bool sharedSurface=streams.Any(s=>s.chunks.Any(c=>c&&c.relativeFile.StartsWith("P1SharedSurface/Terrain",StringComparison.Ordinal)));
                foreach(string prefix in new[]{sharedSurface?"P1SharedSurface/Terrain":"P1TerrainLocal/",sharedSurface?"P1SharedSurface/Forest/":"P1ForestLocal/","P1RailSurfaceLocal/"})
                    if(streams.Count(s=>s.chunks.Length>0&&s.chunks.All(c=>c&&c.relativeFile.StartsWith(prefix,StringComparison.Ordinal)))!=1)
                        throw new InvalidOperationException("Missing or duplicate base stream: "+prefix);
                File.WriteAllText(Path.Combine(folder,"streams.txt"),string.Join("\n",streams.Select(s=>s.name+": chunks="+s.chunks.Length+"; budgetChunks="+s.profile.maxResidentChunks+"; budgetMiB="+s.profile.maxMeshMiB)));
                target=new RenderTexture(1280,720,24);target.Create();view.observer.targetTexture=target;
                RenderPipelineManager.endCameraRendering+=Rendered;
                int rate=Array.IndexOf(args,"-p1TargetFps");
                if(rate>=0 && (rate+1>=args.Length || !int.TryParse(args[rate+1],out targetFps) || targetFps<10 || targetFps>240))throw new Exception("Diagnostic frame rate must be 10..240.");
                Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=targetFps;
                csv=new StreamWriter(Path.Combine(folder,"frames.csv"));csv.WriteLine("seconds,headS,frameMs,renderMs,uploadMs,residentChunks,residentBytes,uploadStage,orthographicSize");
                if(args.Contains("-p1FrameTiming"))engineTiming=new MapFrameTiming(folder);
                if(args.Contains("-p1ProbeCost")){
                    if(engineTiming==null)throw new Exception("Probe-cost comparison requires frame timing.");
                    cost=new MapProbeCostCapture(args.Contains("-p1CostReverse"));
                }
                int duration=Array.IndexOf(args,"-p1ProfileSeconds");
                if(duration>=0)
                {
                    if(duration+1>=args.Length || !double.TryParse(args[duration+1],NumberStyles.Float,CultureInfo.InvariantCulture,out profileSeconds) || profileSeconds<=0 || profileSeconds>600)
                        throw new Exception("Diagnostic profiling duration must be 0..600 seconds.");
#if UNITY_2020_2_OR_NEWER
                    UnityEngine.Profiling.Profiler.logFile=Path.Combine(folder,"journey.raw");
                    UnityEngine.Profiling.Profiler.enableBinaryLog=true;UnityEngine.Profiling.Profiler.enabled=true;profiling=true;
#else
                    throw new Exception("Binary profiling is unavailable in this build.");
#endif
                }
                started=Time.realtimeSinceStartupAsDouble;
                File.WriteAllText(Path.Combine(folder,"started.txt"),DateTime.UtcNow.ToString("O")+"\ncurve="+bootstrap.expectedCurveHash+"\nstation="+bootstrap.expectedStationHash+"\nnormalSpeed="+journey.profile.speed+"\nTargetFps="+targetFps+"\nProfileSeconds="+profileSeconds+"\nContinuousZoom="+continuousZoom+"\nCaptureImages="+captureImages);
            }
            catch(Exception error){Finish(error.ToString());}
        }
        void Rendered(ScriptableRenderContext context,Camera camera){if(view && camera==view.observer)renders++;}
        void Log(string message,string trace,LogType type)
        {if((type==LogType.Error || type==LogType.Exception || type==LogType.Assert)&&errors.Count<12)errors.Add(message);}
        void LateUpdate()
        {
            if(complete || !journey || !journey.Convoy)return;
            try
            {
                double elapsed=Time.realtimeSinceStartupAsDouble-started;
                if(profiling && elapsed>=profileSeconds)StopProfiler();
                if(errors.Count>0)throw new Exception(string.Join("\n",errors));
                if(reviewSeconds>0&&elapsed>=reviewSeconds)
                {
                    if(!farShot||!File.Exists(Path.Combine(folder,"camera-representations.txt")))throw new Exception("Short review missed camera checks.");
                    complete=true;StopProfiler();csv.Dispose();engineTiming?.Dispose();nativeAudit?.Dispose();frames.Sort();
                    File.WriteAllText(Path.Combine(folder,"partial-review.txt"),$"CAPTURED: {elapsed:F3}s actual rendered journey prefix, near/far/independent camera checks and active streaming budgets. Not arrival, release, full journey or historical stall acceptance.\nFrames={rows}\nFrameP95Ms={frames[(int)((frames.Count-1)*.95)]:F4}\nFrameMaxMs={frames[frames.Count-1]:F4}\nPeakUploadMs={peakUpload:F4}\n");
                    Application.logMessageReceived-=Log;RenderPipelineManager.endCameraRendering-=Rendered;Application.Quit(0);return;
                }
                double watchdog=Math.Max(540,3*(journey.Arrival.StopS-journey.Departure.StopS)/journey.profile.speed+120);
                if(elapsed>watchdog)throw new Exception("Diagnostic watchdog expired before arrival; this is not a journey-duration design limit.");
                if(Time.timeScale!=1)throw new Exception("Time scale changed.");
                float position=journey.Convoy.Progress;
                if(cost!=null&&!cost.Begin(Time.frameCount,position,MapProbeCostCapture.Now()))
                {
                    cost.Save(folder);complete=true;csv.Dispose();engineTiming.Dispose();
                    Application.logMessageReceived-=Log;RenderPipelineManager.endCameraRendering-=Rendered;
                    Application.Quit(0);return;
                }
                if(position>=cruiseMinS && position<=cruiseMaxS)
                {
                    if(cruiseStart<0){cruiseStart=elapsed;cruiseStartS=position;}
                    cruiseEnd=elapsed;cruiseEndS=position;
                }
                var timer=System.Diagnostics.Stopwatch.StartNew();view.observer.Render();timer.Stop();
                if(elapsed>3 && renders==0)throw new Exception("No rendered camera frames.");
                nativeAudit?.ObserveDraw();
                long auditStart=cost!=null?MapProbeCostCapture.Now():0,scanEnd=0;
                int chunks=0;long bytes=0;double upload=0;string uploadStage="";
                if(cost==null||cost.Full){
                foreach(var stream in streams)
                {
                    chunks+=stream.ResidentCount;bytes+=stream.ResidentBytes;
                    if(stream.LastUploadStepMilliseconds>upload){upload=stream.LastUploadStepMilliseconds;uploadStage=stream.LastUploadStepDescription;}
                    if(stream.PeakUploadStepMilliseconds>peakUpload){peakUpload=stream.PeakUploadStepMilliseconds;peakStage=stream.PeakUploadStepDescription;}
                    if(stream.Errors>0 || stream.ResidentCount>stream.profile.maxResidentChunks || stream.ResidentBytes>stream.profile.maxMeshMiB*1048576L)
                        throw new Exception("Streaming failure or configured residency budget exceeded: "+stream.name);
                    if(stream.AccountedCount>stream.profile.maxResidentChunks||stream.AccountedBytes>stream.profile.maxMeshMiB*1048576L)
                        throw new Exception("Native pending read/unload accounting exceeded: "+stream.name);
                    if(stream.chunks.Any(c=>c.WantsNear&&!c.Resident&&!c.overview.enabled))throw new Exception("Missing loading overview: "+stream.name);
                }
                if(cost!=null)scanEnd=MapProbeCostCapture.Now();
                peakBytes=Math.Max(peakBytes,bytes);peakChunks=Math.Max(peakChunks,chunks);
                if(elapsed>3)frames.Add(Time.unscaledDeltaTime*1000);
                engineTiming?.Record(elapsed,Time.unscaledDeltaTime*1000,streams,upload,timer.Elapsed.TotalMilliseconds);
                csv.WriteLine(string.Join(",",new[]{elapsed,journey.Convoy.Progress,Time.unscaledDeltaTime*1000,timer.Elapsed.TotalMilliseconds,upload,chunks,bytes}.Select(v=>v.ToString("F4",CultureInfo.InvariantCulture)))+","+(uploadStage??"").Replace(',',';')+","+view.observer.orthographicSize.ToString("F5",CultureInfo.InvariantCulture));rows++;
                if(elapsed>=nextProgress)
                {
                    csv.Flush();File.WriteAllText(Path.Combine(folder,"progress.txt"),$"seconds={elapsed:F2}; headS={journey.Convoy.Progress:F3}; renders={renders}; resident={chunks}; bytes={bytes}; peakUploadMs={peakUpload:F3}");nextProgress+=30;
                }
                }
                if(cost!=null)
                {
                    long end=MapProbeCostCapture.Now();
                    double highest=0;foreach(var stream in streams)highest=Math.Max(highest,stream.LastUploadStepMilliseconds);
                    cost.End(MapProbeCostCapture.Milliseconds(end-auditStart),cost.Full?MapProbeCostCapture.Milliseconds(scanEnd-auditStart):0,
                        timer.Elapsed.TotalMilliseconds,highest,renders);
                    return;
                }
                if(!startShot && elapsed>8){Capture("departure.png");startShot=true;}
                if(arrived<0)
                {
                    view.zoom=continuousZoom
                        ? elapsed<40?Mathf.Clamp01((float)(elapsed-10)/30):elapsed<55?1:Mathf.Clamp01(1-(float)(elapsed-55)/30)
                        : elapsed>=40 && elapsed<65?1:elapsed>=65 && elapsed<90?.4f:0;
                    if(continuousZoom&&zoomShot<4&&elapsed>=(zoomShot==0?25:zoomShot==1?40:zoomShot==2?70:85))
                    {
                        string name="continuous-zoom-"+zoomShot+".png";
                        Capture(name);zoomShot++;
                    }
                    if(!farShot && elapsed>50)
                    {
                        File.WriteAllText(Path.Combine(folder,"far-focus-counts.txt"),string.Join("\n",streams.Select(s=>s.name+": nearby="+s.chunks.Count(c=>c.WorldBounds.SqrDistance(journey.detailFocus.position)<=s.detail.profile.focusRadius*s.detail.profile.focusRadius)+"; resident nearby="+s.chunks.Count(c=>c.Resident&&c.WorldBounds.SqrDistance(journey.detailFocus.position)<=s.detail.profile.focusRadius*s.detail.profile.focusRadius))));
                        if(streams.Any(s=>s.chunks.Any(c=>c.WorldBounds.SqrDistance(journey.detailFocus.position)<=s.detail.profile.focusRadius*s.detail.profile.focusRadius) && !s.chunks.Any(c=>c.Resident&&c.WorldBounds.SqrDistance(journey.detailFocus.position)<=s.detail.profile.focusRadius*s.detail.profile.focusRadius)))
                            throw new Exception("Train focus detail was not retained at far zoom.");
                        VerifyCameraRepresentations();Capture("far-focus.png");farShot=true;
                    }
                    if(!midShot && elapsed>170){Capture("wilderness.png");midShot=true;}
                    if(journey.Convoy.Stopped)
                    {
                        if(Mathf.Abs(journey.Convoy.Progress-journey.Arrival.StopS)>.001f)throw new Exception($"Stopped away from destination station: actual {journey.Convoy.Progress:F5}, expected {journey.Arrival.StopS:F5}.");
                        arrived=elapsed;Capture("arrival.png");
                    }
                    return;
                }
                if(!journey.Convoy.Stopped || Mathf.Abs(journey.Convoy.Progress-journey.Arrival.StopS)>.001f)throw new Exception("Terminal train did not hold its stop.");
                if(releasing<0 && elapsed-arrived>=10)
                {
                    foreach(var stream in streams){stream.detail.observers=new Camera[0];stream.detail.detailFoci=new Transform[0];}
                    releasing=elapsed;
                }
                if(releasing>=0)
                {
                    if(chunks==0&&(nativeAudit==null||nativeAudit.AllClosed)){nativeAudit?.Verify();Finish(null);}
                    else if(elapsed-releasing>30)throw new Exception("Unused detail did not release within 30 seconds.");
                }
            }
            catch(Exception error){Finish(error.ToString());}
        }
        void Capture(string name)
        {Capture(name,target);}
        void VerifyCameraRepresentations()
        {
            if(streams.Any(s=>s.chunks.Any(c=>c.NearVisible)))throw new Exception("Far overview still exposes loaded train-focus detail.");
            var nearObject=new GameObject("Independent detail observer diagnostic");var near=nearObject.AddComponent<Camera>();
            var nearTarget=new RenderTexture(1280,720,24);nearTarget.Create();
            try
            {
                near.CopyFrom(view.observer);near.targetTexture=nearTarget;near.orthographicSize=12;
                near.transform.position=journey.detailFocus.position+new Vector3(0,24,-20);near.transform.LookAt(journey.detailFocus.position);
                foreach(var stream in streams)stream.detail.observers=new[]{view.observer,near};
                near.Render();
                var rail=streams.Single(s=>s.chunks.Any(c=>c.relativeFile.StartsWith("P1RailSurfaceLocal/")));
                if(!rail.chunks.Any(c=>c.NearVisible))throw new Exception("Independent near observer cannot see loaded rail detail.");
                Capture("near-observer-same-position.png",nearTarget);
                view.observer.Render();
                if(streams.Any(s=>s.chunks.Any(c=>c.NearVisible)))throw new Exception("Returning to far observer did not restore overview rendering.");
                File.WriteAllText(Path.Combine(folder,"camera-representations.txt"),"PASS: same world and same train position; far camera shows overview while focus detail remains resident; independent near camera renders rail detail; far render restored after near render. No UI created.\n");
            }
            finally
            {
                foreach(var stream in streams)stream.detail.observers=new[]{view.observer};
                near.targetTexture=null;nearTarget.Release();Destroy(nearTarget);Destroy(nearObject);
            }
        }
        void Capture(string name,RenderTexture texture)
        {
            if(!captureImages)return;
            double start=Time.realtimeSinceStartupAsDouble-started;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var previous=RenderTexture.active;var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=texture;image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name),image.EncodeToPNG());}
            finally
            {
                RenderTexture.active=previous;Destroy(image);watch.Stop();
                File.AppendAllText(Path.Combine(folder,"capture-durations.csv"),start.ToString("F5",CultureInfo.InvariantCulture)+","+name+","+watch.Elapsed.TotalMilliseconds.ToString("F5",CultureInfo.InvariantCulture)+"\n");
            }
        }
        void Finish(string failure)
        {
            if(complete)return;complete=true;StopProfiler();csv?.Dispose();engineTiming?.Dispose();
            nativeAudit?.Dispose();
            double cruiseSeconds=cruiseStart<0?0:cruiseEnd-cruiseStart;
            double effectiveSpeed=cruiseSeconds>0?(cruiseEndS-cruiseStartS)/cruiseSeconds:double.NaN;
            double speedRatio=journey?effectiveSpeed/journey.profile.speed:double.NaN;
            // Timing is a design observation, not a pass/fail gate. Motion defects are tracked separately.
            frames.Sort();double p95=frames.Count==0?0:frames[(int)((frames.Count-1)*.95)];
            File.WriteAllText(Path.Combine(folder,"verified.txt"),(failure==null?"PASS: actual shared TrainConvoy at configured speed, joined rendered environment, terminal holding, far train focus, fallback, residency budgets and release. Journey duration and effective speed are observations, not pass/fail gates.":"FAIL\n"+failure)+
                $"\nJourneySeconds={arrived:F4}\nCruiseSeconds={cruiseSeconds:F4}\nEffectiveCruiseSpeed={effectiveSpeed:F5}\nCruiseSpeedRatio={speedRatio:F5}\nFrames={rows}\nCameraRenders={renders}\nFrameSummaryFilter=seconds > 3 (includes screenshot and zoom checks)\nFrameP95Ms={p95:F4}\nFrameMaxMs={(frames.Count==0?0:frames[frames.Count-1]):F4}\nPeakUploadMs={peakUpload:F4}\nPeakUploadStage={peakStage}\nPeakResidentChunks={peakChunks}\nPeakResidentBytes={peakBytes}\nNot acceptance of bridge supports, mountain diversity or historical upload-stall resolution.\n");
            Application.logMessageReceived-=Log;RenderPipelineManager.endCameraRendering-=Rendered;
            Application.Quit(failure==null?0:1);
        }
        void StopProfiler()
        {
            if(!profiling)return;profiling=false;
#if UNITY_2020_2_OR_NEWER
            UnityEngine.Profiling.Profiler.enabled=false;UnityEngine.Profiling.Profiler.enableBinaryLog=false;UnityEngine.Profiling.Profiler.logFile="";
#endif
            File.WriteAllText(Path.Combine(folder,"profile.txt"),"Actual binary profiling; adds overhead. Do not treat these frame times as an unprofiled performance baseline. Requested seconds="+profileSeconds);
        }
    }
}
