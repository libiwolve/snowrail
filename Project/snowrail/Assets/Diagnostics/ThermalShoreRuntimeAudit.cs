#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Presentation;

// Opt-in evidence camera only; never saved in a scene or attached to the train.
[DefaultExecutionOrder(13000)]
public sealed class ThermalShoreRuntimeAudit : MonoBehaviour
{
    string output;
    Camera view;
    RenderTexture target;
    ParticleSystem vent;
    MapDetailController[] details;
    Camera[][] previous;
    double started;
    int shot;
    readonly float[] times = { 3, 8, 13 };
    readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[96];
    Vector3 lastParticle;
    bool done;
    MeshRenderer waterSurface;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested()
    {
        if (Application.isBatchMode && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SNOWRAIL_THERMAL_AUDIT")))
            new GameObject("Thermal shore evidence").AddComponent<ThermalShoreRuntimeAudit>();
    }
    void Start()
    {
        try
        {
            output = Environment.GetEnvironmentVariable("SNOWRAIL_THERMAL_AUDIT");
            var layer = FindObjectOfType<PcgThermalShoreLayer>();
            if (!layer || layer.ventCells.Length == 0) throw new Exception("Missing saved thermal shore.");
            var systems = layer.GetComponentsInChildren<ParticleSystem>().Where(ps=>ps.name.StartsWith("泉岸气 ",StringComparison.Ordinal)).ToArray();
            if (systems.Length != layer.ventCells.Length) throw new Exception("Incomplete saved vent systems.");
            vent = systems[0];
            if(Environment.GetEnvironmentVariable("SNOWRAIL_WARM_WATER_AUDIT")=="1")vent=layer.GetComponentsInChildren<ParticleSystem>().First(ps=>ps.name.StartsWith("水面热汽 ",StringComparison.Ordinal));
            if(Environment.GetEnvironmentVariable("SNOWRAIL_WATER_MOTION")=="1")waterSurface=layer.GetComponentsInChildren<MeshRenderer>().Single(r=>r.sharedMaterial&&r.sharedMaterial.shader.name=="Snowrail/Thermal Water");
            view = new GameObject("Thermal evidence camera").AddComponent<Camera>(); view.CopyFrom(Camera.main);
            view.orthographic = false; view.fieldOfView = 58; view.nearClipPlane = .04f; view.farClipPlane = 1200;
            var at = vent.transform.position;
            view.transform.SetPositionAndRotation(at + new Vector3(-4, 2.4f, -5), Quaternion.LookRotation(new Vector3(4, -1.7f, 5)));
            target = new RenderTexture(1280, 720, 24); target.Create(); view.targetTexture = target; view.aspect = 16f / 9;
            details = FindObjectsOfType<MapDetailController>(); previous = details.Select(d => d.observers).ToArray();
            foreach (var d in details) d.observers = d.observers.Concat(new[] { view }).ToArray();
            started = Time.realtimeSinceStartupAsDouble;
            File.WriteAllText(Path.Combine(output, "steam-runtime.csv"), "seconds,simulationTime,particles,firstX,firstY,firstZ\n");
        }
        catch (Exception e) { Fail(e); }
    }
    void LateUpdate()
    {
        if (done) return;
        try
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - started;
            if (elapsed < times[shot]) return;
            view.Render(); int count = vent.GetParticles(particles);
            if (!vent.isPlaying || count < 1 || count > 96) throw new Exception("Visible vent did not keep emitting.");
            var point = particles[0].position;
            if (shot > 0 && point == lastParticle) throw new Exception("Steam remained frozen across particle lifetimes.");
            lastParticle = point;
            File.AppendAllText(Path.Combine(output, "steam-runtime.csv"), FormattableString.Invariant($"{elapsed:F3},{vent.time:F3},{count},{point.x:F4},{point.y:F4},{point.z:F4}\n"));
            var prior = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply(); RenderTexture.active = prior;
            File.WriteAllBytes(Path.Combine(output, "steam-runtime-" + shot + ".png"), image.EncodeToPNG()); Destroy(image);
            if(waterSurface)CaptureWater();
            if (++shot == times.Length)
            {
                File.WriteAllText(Path.Combine(output, "steam-runtime-verified.txt"), "Saved scene Play startup; visible vent emitted at 3/8/13 second samples; maximum configured lifetime="+vent.main.startLifetime.constantMax+" seconds. No manual Play/Simulate, no scene save or train change. Temporary observer removed.");
                done = true; Cleanup();
                if(Environment.GetEnvironmentVariable("SNOWRAIL_THERMAL_ONLY")=="1")EditorApplication.Exit(0);
            }
        }
        catch (Exception e) { Fail(e); }
    }
    void CaptureWater(){
        // A fixed, isolated render of the actual live water mesh/material; only _Time changes.
        int oldLayer=waterSurface.gameObject.layer;var c=new GameObject("Water motion evidence").AddComponent<Camera>();
        var rt=new RenderTexture(512,512,24);rt.Create();Texture2D img=null;
        try{
            waterSurface.gameObject.layer=31;c.cullingMask=1<<31;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=Color.black;
            c.orthographic=true;c.orthographicSize=6;c.nearClipPlane=.1f;c.farClipPlane=50;c.aspect=1;c.targetTexture=rt;
            c.transform.SetPositionAndRotation(vent.transform.position+Vector3.up*20,Quaternion.LookRotation(Vector3.down,Vector3.forward));c.Render();
            var previous=RenderTexture.active;RenderTexture.active=rt;img=new Texture2D(512,512,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,512,512),0,0);img.Apply();RenderTexture.active=previous;
            File.WriteAllBytes(Path.Combine(output,"water-motion-"+shot+".png"),img.EncodeToPNG());
            File.AppendAllText(Path.Combine(output,"water-motion-times.csv"),Time.time.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+"\n");
        }finally{waterSurface.gameObject.layer=oldLayer;c.targetTexture=null;Destroy(c.gameObject);if(img)Destroy(img);rt.Release();Destroy(rt);}
    }
    void Cleanup()
    {
        if (details != null) for (int i = 0; i < details.Length; i++) if (details[i]) details[i].observers = previous[i];
        details = null;
        if (view) { view.targetTexture = null; Destroy(view.gameObject); }
        if (target) { target.Release(); Destroy(target); }
    }
    void Fail(Exception e)
    {
        done = true; Cleanup(); Debug.LogException(e);
        File.WriteAllText(Path.Combine(output, "steam-runtime-failure.txt"), e.ToString()); EditorApplication.Exit(1);
    }
    void OnDestroy() { Cleanup(); }
}
#endif
