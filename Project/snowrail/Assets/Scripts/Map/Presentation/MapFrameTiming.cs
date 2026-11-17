using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;

namespace Snowrail.Map.Presentation
{
    /// <summary>Optional diagnostic recorder. Units and unavailable engine markers are explicit in the evidence.</summary>
    public sealed class MapFrameTiming : IDisposable
    {
        readonly List<ProfilerRecorder> recorders=new List<ProfilerRecorder>();
        readonly StreamWriter output;
        long previousCpuTicks;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentThread();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        [return:System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        static extern bool GetThreadTimes(IntPtr thread,out long creation,out long exit,out long kernel,out long user);
#endif
        static long ThreadCpuTicks()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if(GetThreadTimes(GetCurrentThread(),out _,out _,out long kernel,out long user))return kernel+user;
#endif
            return -1;
        }
        public MapFrameTiming(string folder)
        {
            var wanted=new HashSet<string>{"Main Thread","Render Thread","PlayerLoop","Gfx.WaitForPresentOnGfxThread","Gfx.WaitForRenderThread","WaitForTargetFPS","GC.Collect","GC.Alloc","GC Allocated In Frame","GC Used Memory","Camera.Render","Gfx.PresentFrame","Gfx.ProcessCommands"};
            var handles=new List<ProfilerRecorderHandle>();ProfilerRecorderHandle.GetAvailable(handles);
            var names=new List<string>();var metadata=new List<string>();
            foreach(var handle in handles)
            {
                var description=ProfilerRecorderHandle.GetDescription(handle);
                if(!wanted.Remove(description.Name))continue;
                var recorder=ProfilerRecorder.StartNew(description.Category,description.Name,1);
                if(!recorder.Valid){metadata.Add("Unavailable: "+description.Name);recorder.Dispose();continue;}
                recorders.Add(recorder);names.Add(description.Name.Replace(',','_'));
                metadata.Add(description.Name+" | unit="+description.UnitType+" | category="+description.Category);
            }
            metadata.AddRange(wanted.Select(name=>"Unavailable: "+name));
            metadata.Add("Profiler columns are raw LastValue from the engine's completed sample, potentially one frame behind the current wall-clock row. Missing markers are not reported as zero-time work.");
            metadata.Add("mainThreadCpuMs is Windows thread CPU delta between observations, with system timer granularity; it excludes time descheduled or blocked. NaN means unavailable. Streaming stage columns describe the current tick.");
            File.WriteAllLines(Path.Combine(folder,"profiler-markers.txt"),metadata);
            output=new StreamWriter(Path.Combine(folder,"engine-timing.csv"));
            output.WriteLine("seconds,frameMs,streamTickMs,detailMs,selectionMs,releaseMs,transferMs,uploadMs,renderMs,mainThreadCpuMs,cameraPatchEvaluations,gc0,gc1,gc2,"+string.Join(",",names));
            previousCpuTicks=ThreadCpuTicks();
        }
        public void Record(double seconds,double frame,MapStreamController[] streams,double upload,double render)
        {
            long cpu=ThreadCpuTicks();double cpuMs=cpu<0||previousCpuTicks<0?double.NaN:(cpu-previousCpuTicks)*.0001;previousCpuTicks=cpu;
            output.Write(string.Join(",",new[]{seconds,frame,streams.Sum(s=>s.LastTickMilliseconds),streams.Sum(s=>s.LastDetailMilliseconds),
                streams.Sum(s=>s.LastSelectionMilliseconds),streams.Sum(s=>s.LastReleaseMilliseconds),streams.Sum(s=>s.LastTransferMilliseconds),upload,render,cpuMs,streams.Sum(s=>s.detail.LastCameraPatchEvaluations)}.Select(v=>v.ToString("F5",CultureInfo.InvariantCulture))));
            output.Write(","+GC.CollectionCount(0)+","+GC.CollectionCount(1)+","+GC.CollectionCount(2));
            foreach(var recorder in recorders)output.Write(","+recorder.LastValue.ToString(CultureInfo.InvariantCulture));
            output.WriteLine();
        }
        public void Dispose(){output?.Dispose();foreach(var recorder in recorders)recorder.Dispose();}
    }
}
