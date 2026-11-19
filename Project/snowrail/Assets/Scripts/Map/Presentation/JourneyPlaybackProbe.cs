using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snowrail.Map.Presentation
{
    /// <summary>Opt-in standalone performance evidence. Inactive unless -journeyProbe is supplied.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class JourneyPlaybackProbe : MonoBehaviour
    {
        struct Sample { public double seconds, frame, stream, upload, render; public int resident; public long bytes; }
        readonly List<Sample> samples = new List<Sample>(40000);
        readonly List<string> errors = new List<string>();
        JourneyArtPreview preview;
        string folder;
        double started;
        int renders, framesAfterFinish;
        bool finished;
        RenderTexture renderTarget;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartRequestedProbe()
        {
            if (!Environment.GetCommandLineArgs().Contains("-journeyProbe")) return;
            new GameObject("Standalone journey evidence").AddComponent<JourneyPlaybackProbe>();
        }

        void Start()
        {
            var args = Environment.GetCommandLineArgs();
            int output = Array.IndexOf(args, "-journeyReport");
            folder = output >= 0 && output + 1 < args.Length ? args[output + 1] : Path.Combine(Application.persistentDataPath, "JourneyProbe");
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Application.logMessageReceived += Log;
            RenderPipelineManager.endCameraRendering += Rendered;
            preview = FindObjectOfType<JourneyArtPreview>();
            if (!preview) { Complete("No journey preview in the requested scene"); return; }
            var controls = FindObjectOfType<JourneyReviewControls>();
            if (controls) controls.enabled = false;
            preview.Seek(0); preview.previewMultiplier = 1; preview.paused = false;
            preview.view = JourneyArtView.Ground; preview.ApplyView();
            // A hidden Windows player skips normal presentation. Explicit offscreen rendering
            // exercises the actual scene and GPU every frame without opening a window for the user.
            renderTarget = new RenderTexture(1280, 720, 24);
            renderTarget.Create();
            preview.observer.targetTexture = renderTarget;
            started = Time.realtimeSinceStartupAsDouble;
            File.WriteAllText(Path.Combine(folder, "started.txt"), DateTime.UtcNow.ToString("O"));
        }

        void Rendered(ScriptableRenderContext context, Camera camera)
        {
            if (preview && camera == preview.observer) renders++;
        }

        void Log(string message, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && errors.Count < 12) errors.Add(message);
        }

        void LateUpdate()
        {
            if (!preview) return;
            var stream = preview.streaming;
            double elapsed = Time.realtimeSinceStartupAsDouble - started;
            if (errors.Count > 0) { Complete(string.Join("\n", errors)); return; }
            if (elapsed > preview.NominalSeconds + 90) { Complete("Playback timeout"); return; }
            var renderTimer = System.Diagnostics.Stopwatch.StartNew();
            preview.observer.Render(); renderTimer.Stop();
            if (elapsed > 3 && renders == 0) { Complete("Offscreen camera did not render"); return; }
            if (!finished)
            {
                samples.Add(new Sample { seconds = elapsed, frame = Time.unscaledDeltaTime * 1000,
                    stream = stream.LastTickMilliseconds, upload = stream.LastUploadStepMilliseconds,
                    render = renderTimer.Elapsed.TotalMilliseconds, resident = stream.ResidentCount, bytes = stream.ResidentBytes });
                if (stream.ResidentCount > stream.profile.maxResidentChunks || stream.ResidentBytes > stream.profile.maxMeshMiB * 1048576L)
                { Complete("Residency exceeded configured limits"); return; }
                if (Time.frameCount % 60 == 0 && stream.chunks.Any(c => c.WantsNear && !c.Resident && !c.overview.enabled))
                { Complete("No overview while detail is loading"); return; }
                if (!preview.Finished) return;
                preview.paused = true;
                CaptureArrival();
                stream.enabled = false;
                finished = true;
            }
            else if (++framesAfterFinish >= 5)
            {
                if (stream.ResidentCount != 0 || stream.Loads != stream.Releases) { Complete("Unreleased near meshes"); return; }
                if (renders < samples.Count * .9) { Complete("Insufficient rendered frames; hidden/minimized run is not rendering evidence"); return; }
                Complete(null);
            }
        }

        static double Percentile(IEnumerable<double> values, double fraction)
        {
            var ordered = values.OrderBy(v => v).ToArray();
            return ordered.Length == 0 ? 0 : ordered[Math.Min(ordered.Length - 1, (int)((ordered.Length - 1) * fraction))];
        }

        void CaptureArrival()
        {
            var active = RenderTexture.active;
            var image = new Texture2D(renderTarget.width, renderTarget.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = renderTarget;
                image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(folder, "arrival.png"), image.EncodeToPNG());
            }
            finally { RenderTexture.active = active; Destroy(image); }
        }

        void Complete(string failure)
        {
            enabled = false;
            Application.logMessageReceived -= Log;
            RenderPipelineManager.endCameraRendering -= Rendered;
            if (folder == null) folder = Application.persistentDataPath;
            var stream = preview ? preview.streaming : null;
            var warm = samples.Where(s => s.seconds > 5).ToArray();
            string report = (failure == null ? "PASS: full speed, continuously rendered standalone traversal, budget, fallback and release.\n" : "FAIL: " + failure + "\n") +
                "Art route only; NOT authoritative train acceptance.\nRenderMode=explicit offscreen 1280x720; CPU/frame timings, not GPU timestamp timings\n" +
                $"Unity={Application.unityVersion}\nGraphics={SystemInfo.graphicsDeviceName}\nGraphicsAPI={SystemInfo.graphicsDeviceType}\n" +
                FormattableString.Invariant($"Samples={samples.Count}\nRenderedFrames={renders}\nNominalSeconds={preview?.NominalSeconds:F3}\nPlaybackSeconds={(samples.Count > 0 ? samples[samples.Count - 1].seconds : 0):F3}\n") +
                FormattableString.Invariant($"WarmFrameP95Ms={Percentile(warm.Select(s => s.frame), .95):F3}\nWarmFrameP99Ms={Percentile(warm.Select(s => s.frame), .99):F3}\nWarmFrameMaxMs={Percentile(warm.Select(s => s.frame), 1):F3}\n") +
                FormattableString.Invariant($"WarmStreamP95Ms={Percentile(warm.Select(s => s.stream), .95):F3}\nWarmStreamMaxMs={Percentile(warm.Select(s => s.stream), 1):F3}\nWarmUploadMaxMs={Percentile(warm.Select(s => s.upload), 1):F3}\n") +
                FormattableString.Invariant($"WarmRenderCpuP95Ms={Percentile(warm.Select(s => s.render), .95):F3}\nWarmRenderCpuMaxMs={Percentile(warm.Select(s => s.render), 1):F3}\n") +
                FormattableString.Invariant($"PeakUploadStepMs={stream?.PeakUploadStepMilliseconds:F3}\nPeakUploadStep={stream?.PeakUploadStepDescription}\nLoads={stream?.Loads}\nReleases={stream?.Releases}\nErrors={stream?.Errors}\n") +
                $"PeakResidentChunks={(samples.Count == 0 ? 0 : samples.Max(s => s.resident))}\nPeakPayloadBytes={(samples.Count == 0 ? 0 : samples.Max(s => s.bytes))}\n";
            File.WriteAllText(Path.Combine(folder, "verified.txt"), report);
            using (var writer = new StreamWriter(Path.Combine(folder, "frames.csv")))
            {
                writer.WriteLine("seconds,frameMs,streamMs,uploadMs,renderCpuMs,chunks,payloadBytes");
                foreach (var s in samples) writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F4},{1:F4},{2:F4},{3:F4},{4:F4},{5},{6}", s.seconds, s.frame, s.stream, s.upload, s.render, s.resident, s.bytes));
            }
            if (preview) preview.observer.targetTexture = null;
            if (renderTarget) { renderTarget.Release(); Destroy(renderTarget); }
            Application.Quit(failure == null ? 0 : 1);
        }
    }
}
