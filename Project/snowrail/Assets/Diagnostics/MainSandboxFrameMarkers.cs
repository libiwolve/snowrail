#if UNITY_EDITOR || DEVELOPMENT_BUILD || SNOWRAIL_DRIVE_OBSERVATION
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

// Observes engine counters without enabling deep profiling or changing scene settings.
internal sealed class MainSandboxFrameMarkers : IDisposable
{
    readonly List<(string name,ProfilerRecorder recorder)> counters=new List<(string,ProfilerRecorder)>();
    readonly List<string> rows=new List<string>(12000);
    readonly string folder;
    public MainSandboxFrameMarkers(string output)
    {
        folder=output;
        var options=ProfilerRecorderOptions.StartImmediately|ProfilerRecorderOptions.WrapAroundWhenCapacityReached|ProfilerRecorderOptions.SumAllSamplesInFrame;
        counters.Add(("CameraDetail [TimeNanoseconds; main thread]",ProfilerRecorder.StartNew(Snowrail.Map.Presentation.MapDetailController.CameraMarker,1,options|ProfilerRecorderOptions.CollectOnlyOnCurrentThread)));
        counters.Add(("ForestDrawSubmit [TimeNanoseconds; main thread; within CameraDetail]",ProfilerRecorder.StartNew(Snowrail.Map.Presentation.MapForestBatches.DrawMarker,1,options|ProfilerRecorderOptions.CollectOnlyOnCurrentThread)));
        var handles=new List<ProfilerRecorderHandle>();ProfilerRecorderHandle.GetAvailable(handles);
        var descriptions=handles.Select(h=>(handle:h,description:ProfilerRecorderHandle.GetDescription(h))).ToArray();
        File.WriteAllLines(folder+"/available-markers.txt",descriptions.Select(d=>d.description.Category.Name+" / "+d.description.Name+" / "+d.description.UnitType));
        string[] names={"Main Thread","Render Thread","PlayerLoop","EditorLoop","Camera.Render",
            "RenderPipelineManager.DoRenderLoop_Internal","Gfx.WaitForPresentOnGfxThread","Gfx.WaitForRenderThread",
            "Gfx.WaitForGfxCommandsFromMainThread","WaitForTargetFPS","Semaphore.WaitForSignal",
            "GC.Collect","GC.Incremental.Collect","Mesh.UploadMeshData","Mesh.CreateMesh",
            "PostLateUpdate.FinishFrameRendering","PostLateUpdate.PlayerSendFrameComplete",
            "Update.ScriptRunBehaviourUpdate","PreLateUpdate.ScriptRunBehaviourLateUpdate",
            "GfxDeviceD3D11.WaitForLastPresent","GfxDeviceD3D11.WaitForQueuedPresentsToComplete",
            "RenderLoop.Draw","RenderLoop.Submit","RenderLoop.ScheduleDraw","CullResults.Cull"};
        foreach(var item in descriptions.Where(d=>names.Contains(d.description.Name)))
        {
            var recorder=new ProfilerRecorder(item.handle,1,ProfilerRecorderOptions.StartImmediately|
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached|ProfilerRecorderOptions.SumAllSamplesInFrame);
            counters.Add((item.description.Category.Name+"/"+item.description.Name+" ["+item.description.UnitType+"]",recorder));
            if(item.description.Name=="Semaphore.WaitForSignal")
                counters.Add(("MainThread/Semaphore.WaitForSignal [TimeNanoseconds]",new ProfilerRecorder(item.handle,1,options|ProfilerRecorderOptions.CollectOnlyOnCurrentThread)));
        }
        rows.Add("readAtGameFrame,readAtRealtime,"+string.Join(",",counters.Select(c=>"\""+c.name+"\"")));
        File.WriteAllText(folder+"/marker-scope.txt",(Application.isEditor?"Unity Editor. ":"Standalone development player. ")+"ProfilerRecorder LastValue at LateUpdate: most recently completed engine frame, not current script-only elapsed time. Names/units are taken from actual available handles. Missing marker is omitted, not measured as zero. Counters overlap and must not be added. Unless explicitly marked main thread, sums include multiple threads and may exceed frame wall time; total Semaphore alone is not a bottleneck attribution. Development instrumentation overhead included. No deep profiling or global Profiler enable.");
    }
    public void Record()
    {
        rows.Add(Time.frameCount+","+Time.realtimeSinceStartupAsDouble.ToString("F6",System.Globalization.CultureInfo.InvariantCulture)+","+
            string.Join(",",counters.Select(c=>c.recorder.Valid&&c.recorder.Count>0?c.recorder.LastValue.ToString():"")));
    }
    public void Dispose()
    {
        foreach(var item in counters)item.recorder.Dispose();
        File.WriteAllLines(folder+"/engine-markers.csv",rows);
    }
}
#endif
