#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

// Additional evidence for shared-model forests during the existing no-seek journey recorder.
[DefaultExecutionOrder(12000)]
public sealed class TemplateForestJourneyAudit : MonoBehaviour
{
    PcgTrainJourney journey;
    PcgTrainJourneyCamera rig;
    MapStreamController forest;
    Camera window;
    string output;
    StreamWriter csv;
    double start, next;
    double stoppedAt = -1;
    int shot, samples;
    bool done;
    float[] shotTimes = { 12, 24, 36, 48, 60, 72, 84 };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested()
    {
        if (Application.isBatchMode && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("P1_TEMPLATE_AUDIT")))
            new GameObject("Template forest runtime audit").AddComponent<TemplateForestJourneyAudit>();
    }

    void Start()
    {
        output = Environment.GetEnvironmentVariable("P1_TEMPLATE_AUDIT");
        try
        {
            journey = FindObjectOfType<PcgTrainJourney>(); rig = FindObjectOfType<PcgTrainJourneyCamera>();
            forest = FindObjectsOfType<MapStreamController>().Single(s => s.chunks.Any(c => c.forestInstances));
            window = GameObject.Find("Actual moving window").GetComponent<Camera>();
            if (!journey || !journey.Convoy || !rig || !window || forest.chunks.Any(c => !c.forestInstances))
                throw new Exception("Shared forest or paired camera setup missing");
            start = Time.realtimeSinceStartupAsDouble;
            csv = new StreamWriter(Path.Combine(output, "forest-cameras.csv"));
            csv.WriteLine("seconds,arc,zoom,resident,accountedBytes,mapNear,windowNear,loads,releases,errors");
        }
        catch (Exception e) { Fail(e); }
    }

    void LateUpdate()
    {
        if (done) return;
        try
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - start;
            if(journey.Convoy.Stopped)
            {
                if(stoppedAt<0)stoppedAt=elapsed;
                if(elapsed-stoppedAt>1.8)
                {
                    int before=forest.ResidentCount;
                    forest.enabled=false;
                    if(forest.ResidentCount!=0||forest.AccountedBytes!=0||forest.Loading)
                        throw new Exception("Shared forest resources survived controller shutdown");
                    File.WriteAllText(Path.Combine(output,"forest-release-verified.txt"),
                        $"After real terminal arrival, disabling forest controller released {before} resident blocks; accounted bytes=0; no pending load. Saved scene unchanged.");
                    done=true;csv.Dispose();csv=null;return;
                }
            }
            rig.zoom = elapsed < 40 ? Mathf.Clamp01((float)(elapsed - 10) / 30) :
                elapsed < 55 ? 1 : Mathf.Clamp01(1 - (float)(elapsed - 55) / 30);
            if (forest.Errors != 0 || forest.AccountedCount > forest.profile.maxResidentChunks ||
                forest.AccountedBytes > forest.profile.maxMeshMiB * 1048576L)
                throw new Exception("Forest load or residency failure");
            if (elapsed < next) return;
            next = elapsed + 1;
            rig.observer.Render(); int mapNear = forest.chunks.Count(c => c.NearVisible);
            foreach (var chunk in forest.chunks.Where(c => c.Resident && c.GetComponent<MapDetailPatch>().IsVisible))
            {
                forest.detail.EvaluateCamera(rig.observer, chunk.WorldBounds, chunk.NearVisible, out _, out bool expected);
                // The rig applied last frame's input; visible tree meshes also fade for the configured duration.
                // Compare settled output with the actual rendered camera, not this frame's requested zoom.
                if (elapsed>40+forest.detail.profile.forestBlendSeconds+1 && elapsed<54 &&
                    Mathf.Abs(rig.observer.orthographicSize-journey.profile.farSize)<.01f && chunk.NearVisible!=expected)
                    throw new Exception("Settled far map camera representation mismatch");
            }
            window.Render(); int windowNear = forest.chunks.Count(c => c.NearVisible);
            if (elapsed > 10 && forest.Loads == 0) throw new Exception("No shared forest blocks loaded");
            if (elapsed > 45 && elapsed < 54 && (mapNear != 0 || windowNear == 0))
                throw new Exception("Far sandbox did not retain independent window detail");
            csv.WriteLine(FormattableString.Invariant($"{elapsed:F3},{journey.Convoy.Progress:F3},{rig.zoom:F3},{forest.ResidentCount},{forest.AccountedBytes},{mapNear},{windowNear},{forest.Loads},{forest.Releases},{forest.Errors}"));
            csv.Flush(); samples++;
            if (shot < shotTimes.Length && elapsed >= shotTimes[shot])
            {
                Capture(rig.observer, "zoom-map-" + shot); Capture(window, "zoom-window-" + shot); shot++;
            }
            File.WriteAllText(Path.Combine(output, "forest-audit-status.txt"),
                $"samples={samples}; shots={shot}; elapsed={elapsed:F2}; loads={forest.Loads}; releases={forest.Releases}; errors={forest.Errors}; mapNear={mapNear}; windowNear={windowNear}; accounted={forest.AccountedBytes}");
        }
        catch (Exception e) { Fail(e); }
    }

    void Capture(Camera camera, string name)
    {
        camera.Render(); var prior = RenderTexture.active; RenderTexture.active = camera.targetTexture;
        var image = new Texture2D(camera.targetTexture.width, camera.targetTexture.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0); image.Apply(); RenderTexture.active = prior;
        File.WriteAllBytes(Path.Combine(output, name + ".png"), image.EncodeToPNG()); Destroy(image);
    }
    void Fail(Exception e)
    {
        done = true; csv?.Dispose(); Debug.LogException(e);
        File.WriteAllText(Path.Combine(output, "forest-audit-failure.txt"), e.ToString()); EditorApplication.Exit(1);
    }
    void OnDestroy() { csv?.Dispose(); }
}
#endif
