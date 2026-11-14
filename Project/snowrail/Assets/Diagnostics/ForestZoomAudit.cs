#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

// Fixed map centre plus an actual moving side-window camera. Diagnostic only, never saved.
[DefaultExecutionOrder(14000)]
public sealed class ForestZoomAudit : MonoBehaviour
{
    PcgTrainJourney journey;
    MapStreamController forest;
    Camera map, window;
    RenderTexture mapTarget, windowTarget;
    Texture2D pixels;
    StreamWriter rows;
    string output;
    double started, next;
    int shot;
    bool done;
    const int Frames = 120;
    readonly Vector3 centre = new Vector3(1800, 10, 490);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested()
    {
        if (Application.isBatchMode && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SNOWRAIL_ZOOM_STUDY")))
            new GameObject("Fixed forest zoom evidence").AddComponent<ForestZoomAudit>();
    }
    void Start()
    {
        output = Environment.GetEnvironmentVariable("SNOWRAIL_ZOOM_STUDY");
        try
        {
            journey = FindObjectOfType<PcgTrainJourney>();
            forest = FindObjectsOfType<MapStreamController>().Single(s => s.chunks.Any(c => c.forestInstances));
            if (!journey || !journey.Convoy || !forest) throw new Exception("Published world not ready");
            FindObjectOfType<PcgTrainJourneyCamera>().enabled = false;
            map = Camera.main; map.orthographic = true;
            window = new GameObject("Actual side window during fixed map zoom").AddComponent<Camera>(); window.CopyFrom(map);
            window.orthographic = false; window.fieldOfView = 64; window.nearClipPlane = .06f; window.farClipPlane = 1200;
            mapTarget = new RenderTexture(1280, 720, 24); mapTarget.Create(); map.targetTexture = mapTarget; map.aspect = 16f / 9;
            windowTarget = new RenderTexture(1280, 720, 24); windowTarget.Create(); window.targetTexture = windowTarget; window.aspect = 16f / 9;
            pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            foreach (var stream in FindObjectsOfType<MapStreamController>()) stream.detail.observers = new[] { map, window };
            started = Time.realtimeSinceStartupAsDouble; next = started + 8;
            Pose(28);
            rows = new StreamWriter(Path.Combine(output, "zoom.csv"));
            rows.WriteLine("frame,seconds,referencePixels,size,mapNear,windowNear,resident,wantedMissing,errors,arc,mapBlending,windowBlending,mapMeanNearWeight,windowMeanNearWeight");
        }
        catch (Exception e) { Fail(e); }
    }
    void Pose(float referencePixels)
    {
        float size = forest.detail.profile.referenceTreeHeight * 720 / (2 * referencePixels);
        map.orthographicSize = size;
        var offset = new Vector3(0, 85, -65).normalized * size * 2.6f;
        map.transform.SetPositionAndRotation(centre + offset, Quaternion.LookRotation(-offset));
        var car = journey.Convoy.cars[0]; var spec = journey.profile.cars;
        window.transform.position = car.position + car.right * (spec.width * .5f + .12f) + Vector3.up * (spec.floorClearance + spec.height * .65f);
        window.transform.rotation = Quaternion.LookRotation((car.right + car.forward * .18f - Vector3.up * .035f).normalized);
    }
    void LateUpdate()
    {
        if (done || !forest) return;
        try
        {
            double now = Time.realtimeSinceStartupAsDouble;
            float t = shot / (float)(Frames - 1);
            float px = t < .5f ? Mathf.Lerp(28, 6, t * 2) : Mathf.Lerp(6, 28, (t - .5f) * 2);
            Pose(px);
            if (now < next) return;
            if (forest.Errors != 0 || Time.timeScale != 1) throw new Exception("Loading errors or changed clock");
            next = now + .15;
            map.Render(); int mapNear = forest.chunks.Count(c => c.NearVisible);
            int mapBlending=forest.chunks.Count(c=>c.NearVisible&&c.LastForestNearWeight<.999f);
            float mapWeight=forest.chunks.Where(c=>c.NearVisible).Select(c=>c.LastForestNearWeight).DefaultIfEmpty(0).Average();
            Capture(mapTarget, "map-" + shot.ToString("D3"));
            window.Render(); int windowNear = forest.chunks.Count(c => c.NearVisible);
            int windowBlending=forest.chunks.Count(c=>c.NearVisible&&c.LastForestNearWeight<.999f);
            float windowWeight=forest.chunks.Where(c=>c.NearVisible).Select(c=>c.LastForestNearWeight).DefaultIfEmpty(0).Average();
            if (shot % 15 == 0) Capture(windowTarget, "window-" + shot.ToString("D3"));
            int missing = forest.chunks.Count(c => c.WantsNear && !c.Resident);
            rows.WriteLine(FormattableString.Invariant($"{shot},{now-started:F4},{px:F4},{map.orthographicSize:F4},{mapNear},{windowNear},{forest.ResidentCount},{missing},{forest.Errors},{journey.Convoy.Progress:F3},{mapBlending},{windowBlending},{mapWeight:F4},{windowWeight:F4}")); rows.Flush();
            if (++shot == Frames)
            {
                done = true; rows.Dispose(); rows = null;
                File.WriteAllText(Path.Combine(output, "captured.txt"), "120 fixed-centre orthographic frames, reference tree size 28→6→28 pixels, plus actual moving side-window evidence. No train seek, timeScale1, no scene save. Loading budget retained; visual quality requires review.");
                EditorApplication.Exit(0);
            }
        }
        catch (Exception e) { Fail(e); }
    }
    void Capture(RenderTexture rt, string name)
    {
        var previous = RenderTexture.active; RenderTexture.active = rt;
        pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply(); RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
    }
    void Fail(Exception e)
    {
        done = true; rows?.Dispose(); rows = null; Debug.LogException(e);
        File.WriteAllText(Path.Combine(output, "failure.txt"), e.ToString()); EditorApplication.Exit(1);
    }
    void OnDestroy() { rows?.Dispose(); }
}
#endif
