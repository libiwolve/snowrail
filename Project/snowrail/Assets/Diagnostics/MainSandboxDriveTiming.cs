#if UNITY_EDITOR || DEVELOPMENT_BUILD || SNOWRAIL_DRIVE_OBSERVATION
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;

// Temporary observer of the actual main scene; no seek, speed or world writes.
[DefaultExecutionOrder(31000)]
public sealed class MainSandboxDriveTiming : MonoBehaviour
{
    public const string Key = "Snowrail.MainSandboxDriveTiming";
    public const string FullRouteKey = Key + ".FullRoute";
    public const string BaselineKey = Key + ".Baseline";
    public const string BaselineFile = "Snowrail-drive-baseline.json";
    [Serializable]
    public sealed class Baseline
    {
        public int schema = 1, layers, chunks;
        public float normalSpeed;
        public string sceneName, sceneSha256;
    }
    string folder;
    PcgTrainJourney journey;
    MapStreamController[] layers;
    Camera map, window;
    RenderTexture mapTarget, windowTarget, priorTarget;
    bool priorBackground, capturedViewState, done, observing, fullRoute;
    MainSandboxFrameMarkers engineMarkers;
    MainSandboxThreadTrace threadTrace;
    double started, previous, releasing = -1, nextBudget, nextProgress;
    int mapRenders, windowRenders, frames;
    int lastMapFrame = -1, lastWindowFrame = -1;
    float initialArc, priorAspect, normalSpeed;
    readonly List<string> rows = new List<string>(12000);
    readonly List<string> uploads = new List<string>();
    readonly List<string> budgets = new List<string>();
    static string RequestedFolder()
    {
#if UNITY_EDITOR
        return SessionState.GetString(Key, "");
#else
        var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-snowrail-drive-timing");
        return index>=0&&index+1<args.Length?Path.GetFullPath(args[index+1]):"";
#endif
    }
    static string EnvironmentLabel=>Application.isEditor?"Unity Editor":Debug.isDebugBuild?"Standalone development player":"Standalone non-development player with lightweight drive observation";
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested()
    {
        if (!string.IsNullOrEmpty(RequestedFolder()))
            new GameObject("Main sandbox short drive observation").AddComponent<MainSandboxDriveTiming>();
    }
    void Start()
    {
        folder = RequestedFolder();Directory.CreateDirectory(folder);
#if UNITY_EDITOR
        fullRoute = SessionState.GetBool(FullRouteKey, false);
#else
        fullRoute = Array.IndexOf(Environment.GetCommandLineArgs(), "-snowrail-full-route") >= 0;
#endif
        try
        {
            Baseline baseline;
#if UNITY_EDITOR
            baseline = JsonUtility.FromJson<Baseline>(SessionState.GetString(BaselineKey, ""));
#else
            string baselinePath = Path.Combine(Path.GetDirectoryName(Application.dataPath), BaselineFile);
            if (!File.Exists(baselinePath)) throw new Exception("Missing saved-scene diagnostic baseline beside the player: " + baselinePath);
            baseline = JsonUtility.FromJson<Baseline>(File.ReadAllText(baselinePath));
#endif
            if (baseline == null || baseline.schema != 1 || baseline.layers <= 0 || baseline.chunks <= 0 ||
                !(baseline.normalSpeed > 0) || float.IsInfinity(baseline.normalSpeed) ||
                string.IsNullOrEmpty(baseline.sceneSha256) || baseline.sceneName != UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)
                throw new Exception("Invalid or mismatched saved-scene diagnostic baseline.");
            normalSpeed = baseline.normalSpeed;
            journey = FindObjectOfType<PcgTrainJourney>();
            if (!journey || !journey.world.IsReady || !journey.Convoy || journey.Convoy.cars.Length != 3 ||
                journey.profile.useDemoTiming || journey.profile.speed != normalSpeed || journey.Convoy.speed != normalSpeed || Time.timeScale != 1)
                throw new Exception("Expected ready world and actual three-car normal journey.");
            layers = FindObjectsOfType<MapStreamController>();
            if (layers.Length != baseline.layers || layers.Sum(s => s.chunks.Length) != baseline.chunks ||
                layers.Any(s => !s.profile || !s.detail || s.chunks.Any(c => !c)) ||
                layers.SelectMany(s => s.chunks).Distinct().Count() != baseline.chunks)
                throw new Exception("Runtime layers differ from the saved scene before Play.");
            File.WriteAllText(folder + "/scene-baseline.json", JsonUtility.ToJson(baseline, true));
            map = Camera.main;
            if (!map) throw new Exception("The saved scene has no main camera.");
            priorTarget = map.targetTexture; priorAspect = map.aspect;
            priorBackground = Application.runInBackground; capturedViewState = true;
            mapTarget = new RenderTexture(1280, 720, 24); mapTarget.Create(); map.targetTexture = mapTarget; map.aspect = 16f / 9f;
            window = new GameObject("Temporary same-world window observer").AddComponent<Camera>();
            window.CopyFrom(map); window.tag = "Untagged"; window.orthographic = false; window.fieldOfView = 65; window.nearClipPlane = .06f;
            windowTarget = new RenderTexture(1280, 720, 24); windowTarget.Create(); window.targetTexture = windowTarget;
            window.gameObject.AddComponent<MapEnvironmentObserver>().Bind(map);
            Application.runInBackground = true;
            RenderPipelineManager.endCameraRendering += Rendered;
            if (Debug.isDebugBuild) engineMarkers = new MainSandboxFrameMarkers(folder);
#if UNITY_EDITOR
            bool traceRequested = SessionState.GetBool(MainSandboxThreadTrace.Key, false);
            float traceStart = .9f;
#else
            bool traceRequested = Array.IndexOf(Environment.GetCommandLineArgs(), "-snowrail-thread-trace") >= 0;
            float traceStart = .8f; // Include the observed Player stall near arc 1023.
            if (traceRequested && !fullRoute) throw new Exception("Player trace requires -snowrail-full-route to reach the capture interval.");
#endif
            if (traceRequested && !Debug.isDebugBuild) throw new Exception("Detailed thread trace requires a development build.");
            if (traceRequested) threadTrace = new MainSandboxThreadTrace(folder,
                Mathf.Lerp(journey.Departure.StopS,journey.Arrival.StopS,traceStart),
                Mathf.Lerp(journey.Departure.StopS,journey.Arrival.StopS,.99f));
            started = previous = Time.realtimeSinceStartupAsDouble; initialArc = journey.Convoy.Progress;
            rows.Add("frame,seconds,arc,entryMs,streamMs,detailMs,selectionMs,releaseMs,transferMs,uploadMaxMs,deltaTime,gc0,mapRenders,windowRenders,lastMapFrame,lastWindowFrame,refreshHits,previousCameraHits,selectionPasses,selectionReuses");
            uploads.Add("frame,layer,ms,description"); budgets.Add("seconds,layer,residentChunks,payloadBytes,loads,releases,errors");
            File.WriteAllText(folder + "/started.txt", $"{EnvironmentLabel}; current main scene, {layers.Length} layers/{layers.Sum(s=>s.chunks.Length)} chunks, three cars normal speed {normalSpeed}, initial arc {initialArc}. Automatic 1280x720 cameras only; no explicit per-frame Render. Exact completed camera frame IDs recorded, preceding current LateUpdate. Drive observation overhead is included; developmentBuild={Debug.isDebugBuild}; engineRecorders={engineMarkers!=null}; binaryTrace={threadTrace!=null}. Screen {Screen.width}x{Screen.height}; vSync={QualitySettings.vSyncCount}; targetFrameRate={Application.targetFrameRate}; graphics={SystemInfo.graphicsDeviceName}; quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}.\n");
        }
        catch (Exception error) { Fail(error); }
    }
    void Rendered(ScriptableRenderContext context, Camera camera)
    {
        if (camera == map) { mapRenders++; lastMapFrame = Time.frameCount; }
        if (camera == window) { windowRenders++; lastWindowFrame = Time.frameCount; }
    }
    void LateUpdate()
    {
        if (done) return;
        try
        {
#if UNITY_EDITOR
            EditorApplication.QueuePlayerLoopUpdate();
#endif
            double now = Time.realtimeSinceStartupAsDouble, elapsed = now - started, entry = (now - previous) * 1000; previous = now;
            if (observing && releasing < 0) threadTrace?.Record(now, journey.Convoy.Progress);
            if(!observing){
                // A standalone application can already update scripts behind the Unity splash.
                // Begin the measured drive only after both real cameras completed the same frame.
                if(lastMapFrame!=Time.frameCount-1||lastWindowFrame!=Time.frameCount-1||mapRenders==0||windowRenders==0){
                    if(elapsed>15)throw new Exception($"No paired automatic rendering after {elapsed:F1}s: map={mapRenders}, window={windowRenders}, splashFinished={UnityEngine.Rendering.SplashScreen.isFinished}, focused={Application.isFocused}.");
                    return;
                }
                File.WriteAllText(folder+"/warmup.txt",$"First paired automatic frame {lastMapFrame}; startup wait {elapsed:F3}s; starting measured drive at arc {journey.Convoy.Progress:F3}. No startup samples included.");
                observing=true;started=previous=now;initialArc=journey.Convoy.Progress;mapRenders=windowRenders=0;return;
            }
            if (releasing >= 0)
            {
                if (elapsed - releasing < 2) return;
                if (layers.Any(s => s.Loading || s.ResidentCount != 0 || s.ResidentBytes != 0 || s.AccountedCount != 0 || s.AccountedBytes != 0))
                    throw new Exception("Streaming payload or pending load survived disable.");
                File.WriteAllText(folder + "/released.txt", $"All {layers.Length} layers have zero resident/pending/accounted payload after disable. Engine/process memory is not this counter.");
                Finish(); return;
            }
            var car = journey.Convoy.cars[1];
            window.transform.SetPositionAndRotation(car.TransformPoint(new Vector3(.56f, 1.16f, -.3f)), Quaternion.LookRotation(car.right * .74f + car.forward * .68f));
            if (frames > 5 && (lastMapFrame < Time.frameCount - 1 || lastWindowFrame < Time.frameCount - 1))
                throw new Exception("Automatic cameras did not render the preceding frame.");
            double upload = layers.Max(s => s.LastUploadStepMilliseconds);
            rows.Add(FormattableString.Invariant($"{Time.frameCount},{elapsed:F5},{journey.Convoy.Progress:F4},{entry:F5},{layers.Sum(s => s.LastTickMilliseconds):F5},{layers.Sum(s => s.LastDetailMilliseconds):F5},{layers.Sum(s => s.LastSelectionMilliseconds):F5},{layers.Sum(s => s.LastReleaseMilliseconds):F5},{layers.Sum(s => s.LastTransferMilliseconds):F5},{upload:F5},{Time.deltaTime:F6},{GC.CollectionCount(0)},{mapRenders},{windowRenders},{lastMapFrame},{lastWindowFrame},{layers.Sum(s=>s.detail.LastRefreshProjectionCacheHits)},{layers.Sum(s=>s.detail.LastCameraProjectionCacheHits)},{layers.Sum(s=>s.SelectionPasses)},{layers.Sum(s=>s.SelectionReuses)}"));
            foreach (var s in layers) if (s.LastUploadStepMilliseconds > 0)
                uploads.Add(FormattableString.Invariant($"{Time.frameCount},{s.name},{s.LastUploadStepMilliseconds:F5},\"{s.LastUploadStepDescription?.Replace("\"", "\"\"")}\""));
            frames++;
            engineMarkers?.Record();
            if (elapsed >= nextBudget)
            {
                nextBudget = elapsed + 1;
                foreach (var s in layers)
                {
                    if (s.Errors != 0 || s.AccountedCount > s.profile.maxResidentChunks || s.AccountedBytes > s.profile.maxMeshMiB * 1048576L)
                        throw new Exception($"Streaming error or payload budget exceeded: {s.name}; errors={s.Errors}; chunks={s.AccountedCount}/{s.profile.maxResidentChunks}; bytes={s.AccountedBytes}/{s.profile.maxMeshMiB * 1048576L}");
                    budgets.Add(FormattableString.Invariant($"{elapsed:F3},{s.name},{s.ResidentCount},{s.ResidentBytes},{s.Loads},{s.Releases},{s.Errors}"));
                }
            }
            if (elapsed >= nextProgress)
            {
                nextProgress = elapsed + 10;
                File.WriteAllText(folder + "/progress.txt", FormattableString.Invariant($"frame={Time.frameCount}; seconds={elapsed:F3}; arc={journey.Convoy.Progress:F3}; target={journey.Arrival.StopS:F3}; cameras={mapRenders}/{windowRenders}; fullRoute={fullRoute}"));
            }
            if (elapsed > (fullRoute ? 600 : 180)) throw new Exception("Actual drive did not reach its observation target within the timeout.");
            if (fullRoute)
            {
                if (!journey.Convoy.Stopped) return;
                if (Mathf.Abs(journey.Convoy.Progress - journey.Arrival.StopS) > .25f)
                    throw new Exception("Train stopped outside the authoritative arrival station.");
            }
            // Keep the original 108-second observation and 100 seconds of cruise
            // distance, using this saved journey's speed. A short route may end
            // earlier; it must actually stop at its authoritative destination.
            else
            {
                float target = Mathf.Min(journey.Arrival.StopS, initialArc + normalSpeed * 100);
                if (elapsed < 108 || journey.Convoy.Progress < target - .25f) return;
                if (target == journey.Arrival.StopS && (!journey.Convoy.Stopped || Mathf.Abs(journey.Convoy.Progress - target) > .25f)) return;
            }
            if (mapRenders < frames - 1 || windowRenders < frames - 1 ||
                !layers.Any(s => s.chunks.Any(c => c.forestInstances && c.Resident))) throw new Exception("Insufficient actual motion, rendering or forest load.");
            File.WriteAllLines(folder + "/frames.csv", rows); File.WriteAllLines(folder + "/uploads.csv", uploads); File.WriteAllLines(folder + "/budgets.csv", budgets);
            File.WriteAllText(folder + "/drive.txt", FormattableString.Invariant($"PASS: {frames} recorded frames over {elapsed:F3}s; arc {initialArc:F3} -> {journey.Convoy.Progress:F3}; automatic callbacks map/window={mapRenders}/{windowRenders}. No seek, speed or clock change. Previous frame rendering verified for both cameras; {layers.Length} layer payload budgets checked each second. {EnvironmentLabel}; drive observation overhead included.\n"));
            SaveView(mapTarget,"map-finish");SaveView(windowTarget,"window-finish");
            foreach (var s in layers) s.enabled = false;
            releasing = elapsed;
        }
        catch (Exception error) { Fail(error); }
    }
    void Fail(Exception error)
    {
        if (!string.IsNullOrEmpty(folder)) { File.WriteAllText(folder + "/failure.txt", error.ToString()); File.WriteAllLines(folder + "/frames-partial.csv", rows); File.WriteAllLines(folder + "/uploads-partial.csv", uploads); File.WriteAllLines(folder + "/budgets-partial.csv", budgets); }
        Debug.LogException(error); Finish();
    }
    void Finish() {
        done = true;
        threadTrace?.Dispose();threadTrace=null;
#if UNITY_EDITOR
        SessionState.EraseString(Key);SessionState.EraseString(BaselineKey);SessionState.EraseBool(FullRouteKey);SessionState.EraseInt(Key+".ExpectedLayers");SessionState.EraseInt(Key+".ExpectedChunks");SessionState.EraseBool(MainSandboxThreadTrace.Key);EditorApplication.ExitPlaymode();
#else
        Application.Quit(File.Exists(folder+"/failure.txt")?1:0);
#endif
    }
    void SaveView(RenderTexture target,string name){
        var previousTarget=RenderTexture.active;var picture=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        try{RenderTexture.active=target;picture.ReadPixels(new Rect(0,0,target.width,target.height),0,0);picture.Apply();File.WriteAllBytes(folder+"/"+name+".png",picture.EncodeToPNG());}
        finally{RenderTexture.active=previousTarget;Destroy(picture);}
    }
#if !UNITY_EDITOR
    void OnGUI(){
        if(mapTarget)GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),mapTarget,ScaleMode.ScaleToFit);
        if(windowTarget)GUI.DrawTexture(new Rect(Screen.width*.68f,Screen.height*.68f,Screen.width*.30f,Screen.height*.30f),windowTarget,ScaleMode.ScaleToFit);
    }
#endif
    void OnDestroy()
    {
        threadTrace?.Dispose();threadTrace=null;
        engineMarkers?.Dispose();engineMarkers=null;
        RenderPipelineManager.endCameraRendering -= Rendered;
        if (capturedViewState) Application.runInBackground = priorBackground;
        if (capturedViewState && map) { map.targetTexture = priorTarget; map.aspect = priorAspect; }
        if (window) { window.targetTexture = null; Destroy(window.gameObject); }
        if (mapTarget) { mapTarget.Release(); Destroy(mapTarget); }
        if (windowTarget) { windowTarget.Release(); Destroy(windowTarget); }
    }
}
#endif
