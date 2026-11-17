using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Same mesh uploader and route, A/B/A hidden-editor render cadence experiment. No scene saves.</summary>
    [InitializeOnLoad]
    public static class MapUploadCadenceValidation
    {
        const string Key = "MapUploadCadenceValidation";
        const string Folder = "Library/MapUploadCadence";
        const double PhaseSeconds = 75;
        static JourneyArtPreview preview;
        static RenderTexture target;
        static int phase = -1, lastFrame = -1, renders, startLoads, startReleases, settling;
        static double started;
        static readonly List<double> uploads = new List<double>();
        static readonly List<double> ticks = new List<double>();
        static readonly List<string> errors = new List<string>();
        static readonly StringBuilder report = new StringBuilder();
        static StreamWriter rows;
        static string worst;
        static int slowSteps, peakChunks;
        static long peakBytes;

        static MapUploadCadenceValidation() { if (SessionState.GetBool(Key, false)) Attach(); }
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
            Directory.CreateDirectory(Folder);
            EditorSceneManager.OpenScene(LongJourneyArtReview.ScenePath);
            SessionState.SetBool(Key, true);
            SessionState.SetFloat(Key + "start", (float)EditorApplication.timeSinceStartup);
            Attach(); EditorApplication.isPlaying = true;
        }
        static void Attach()
        {
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
            Application.logMessageReceived -= Log; Application.logMessageReceived += Log;
            RenderPipelineManager.endCameraRendering -= Rendered; RenderPipelineManager.endCameraRendering += Rendered;
        }
        static void Log(string message, string stack, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && errors.Count < 12) errors.Add(message);
        }
        static void Rendered(ScriptableRenderContext context, Camera camera)
        { if (preview && camera == preview.observer) renders++; }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false)) return;
            try
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + "start", 0) > 330)
                    throw new Exception("Render cadence experiment timed out");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling || Time.frameCount == lastFrame) return;
                lastFrame = Time.frameCount;
                if (errors.Count != 0) throw new Exception(string.Join("\n", errors));
                if (!preview)
                {
                    preview = Object.FindObjectOfType<JourneyArtPreview>();
                    if (!preview) return;
                    var controls = Object.FindObjectOfType<JourneyReviewControls>(); if (controls) controls.enabled = false;
                    Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
                    target = new RenderTexture(1280, 720, 24); target.Create();
                    preview.paused = true; preview.view = JourneyArtView.Ground; preview.Seek(0);
                    report.AppendLine("DIAGNOSTIC: identical existing MapMeshUpload, A/B/A rendering cadence; no production upload changes.");
                    report.AppendLine("Art scene; NOT P1 train acceptance. Camera seek follows elapsed time over the same first 75 seconds of the route.");
                    report.AppendLine("Unity=" + Application.unityVersion + "; GPU=" + SystemInfo.graphicsDeviceName + "; API=" + SystemInfo.graphicsDeviceType);
                    BeginPhase(); return;
                }
                var stream = preview.streaming;
                if (settling > 0)
                {
                    if (--settling > 0) return;
                    if (stream.ResidentCount != 0 || stream.Loads != stream.Releases) throw new Exception("Resident meshes not released between phases");
                    if (phase == 2) { Finish(null); return; }
                    BeginPhase(); return;
                }
                double elapsed = EditorApplication.timeSinceStartup - started;
                if (stream.Errors != 0) throw new Exception("Chunk streaming errors");
                if (stream.ResidentCount > stream.profile.maxResidentChunks || stream.ResidentBytes > stream.profile.maxMeshMiB * 1048576L)
                    throw new Exception("Streaming exceeded residency budget");
                if (stream.chunks.Any(c => c.WantsNear && !c.Resident && !c.overview.enabled)) throw new Exception("Missing fallback");
                peakChunks = Math.Max(peakChunks, stream.ResidentCount); peakBytes = Math.Max(peakBytes, stream.ResidentBytes);
                if (uploads.Count == 0 || stream.LastUploadStepMilliseconds > uploads.Max()) worst = stream.LastUploadStepDescription;
                if (stream.LastUploadStepMilliseconds > 16.667) slowSteps++;
                uploads.Add(stream.LastUploadStepMilliseconds); ticks.Add(stream.LastTickMilliseconds);
                rows.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F4},{1},{2:F4},{3:F4},{4},{5},{6},{7}",
                    elapsed, Time.frameCount, stream.LastUploadStepMilliseconds, stream.LastTickMilliseconds,
                    renders, stream.Loads - startLoads, stream.ResidentBytes, stream.LastUploadStepDescription));
                if (phase == 1) preview.observer.Render();
                // Exact same distance versus wall time; stalls do not move one phase to a different route section.
                preview.Seek((float)(Math.Min(elapsed, PhaseSeconds) / preview.NominalSeconds));
                if (elapsed < PhaseSeconds) return;
                if (stream.Loads - startLoads < 20) throw new Exception("Too few mesh uploads for a cadence comparison");
                if (phase == 1 && renders < uploads.Count * .9) throw new Exception("Continuous phase did not actually render");
                report.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "Phase={0}; ExplicitRender={1}; Seconds={2:F3}; Ticks={3}; RenderCallbacks={4}; Loads={5}; UploadPeakMs={6:F3}; UploadP99Ms={7:F3}; SlowSteps={8}; TickPeakMs={9:F3}; PeakChunks={10}; PeakPayloadBytes={11}; Worst={12}",
                    phase, phase == 1, elapsed, uploads.Count, renders, stream.Loads - startLoads, uploads.Max(), Percentile(uploads, .99), slowSteps, ticks.Max(), peakChunks, peakBytes, worst));
                rows.Dispose(); rows = null;
                File.WriteAllText(Folder + "/progress.txt", report.ToString());
                stream.enabled = false; preview.observer.targetTexture = null; settling = 5;
            }
            catch (Exception error) { Finish(error.ToString()); }
        }
        static double Percentile(List<double> values, double fraction)
        { var ordered = values.OrderBy(v => v).ToArray(); return ordered[(int)((ordered.Length - 1) * fraction)]; }
        static void BeginPhase()
        {
            phase++; uploads.Clear(); ticks.Clear(); slowSteps = peakChunks = 0; peakBytes = 0; worst = null;
            preview.streaming.enabled = false;
            preview.Seek(0); preview.observer.targetTexture = phase == 1 ? target : null;
            renders = 0; startLoads = preview.streaming.Loads; startReleases = preview.streaming.Releases;
            rows = new StreamWriter(Folder + "/phase-" + phase + ".csv");
            rows.WriteLine("seconds,frame,uploadMs,streamMs,renderCallbacks,loads,payloadBytes,stage");
            preview.streaming.enabled = true; started = EditorApplication.timeSinceStartup;
        }
        static void Finish(string error)
        {
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick;
            Application.logMessageReceived -= Log; RenderPipelineManager.endCameraRendering -= Rendered;
            rows?.Dispose(); rows = null;
            if (preview) { preview.streaming.enabled = false; preview.observer.targetTexture = null; }
            if (target) { target.Release(); Object.DestroyImmediate(target); }
            File.WriteAllText(Folder + "/verified.txt", (error == null ? "EXPERIMENT COMPLETED (interpret A/B/A timings; not a performance pass).\n" : "FAIL: " + error + "\n") + report);
            EditorApplication.isPlaying = false; EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
