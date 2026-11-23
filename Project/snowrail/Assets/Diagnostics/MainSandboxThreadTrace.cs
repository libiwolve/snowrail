#if UNITY_EDITOR || DEVELOPMENT_BUILD || SNOWRAIL_DRIVE_OBSERVATION
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;

// Optional Windows observer. CPU counters share the entry-to-entry interval;
// the binary profile covers only the previously observed slow section.
public sealed class MainSandboxThreadTrace : IDisposable
{
    public static readonly Guid MetadataId = new Guid("342a4de0-d4fb-4bc2-b3bb-105f7dd776bb");
    public const string Key = MainSandboxDriveTiming.Key + ".ThreadTrace";
    public const string LastFolderKey = Key + ".LastFolder";
    [DllImport("kernel32.dll")] static extern bool GetThreadTimes(IntPtr handle, out ulong creation, out ulong exit, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr handle, out ulong cycles);
    struct Sample { public int frame; public float arc; public double seconds, wallMs, cpuMs; public ulong cycles; }
    readonly List<Sample> samples = new List<Sample>(30000);
    readonly int[] metadata = new int[1];
    readonly string folder, priorLog;
    readonly float fromArc,toArc;
    bool capturing, captured, disposed, havePrevious;
    double previous;
    ulong previousCpu, previousCycles;

    public MainSandboxThreadTrace(string folder,float fromArc,float toArc)
    {
        if (Application.platform != RuntimePlatform.WindowsEditor && Application.platform != RuntimePlatform.WindowsPlayer)
            throw new NotSupportedException("Thread timing requires Windows.");
        if (Profiler.enabled || Profiler.enableBinaryLog)
            throw new InvalidOperationException("Stop the existing profiler recording before requesting this diagnostic.");
        if(!float.IsFinite(fromArc)||!float.IsFinite(toArc)||fromArc<0||toArc<=fromArc)throw new ArgumentException("Invalid current-route trace interval.");
        this.folder = folder; priorLog = Profiler.logFile;this.fromArc=fromArc;this.toArc=toArc;
        File.WriteAllText(folder + "/thread-scope.txt", $"Windows current-thread CPU time and cycles sampled at LateUpdate entry. CPU time is quantized (typically 15.625ms); analyze multi-frame windows. Cycles are execution cycles, not time or GPU work. Wall minus CPU is not a specific wait attribution. Binary profiling only at arc {fromArc:F4}..{toArc:F4} (explicit interval within this configured station segment), no deep profiling requested. Existing active profiler is refused. Metadata tag 1 carries actual Time.frameCount; all overhead included.");
    }
    public void Record(double now, float arc)
    {
        var thread = new IntPtr(-2);
        if (!GetThreadTimes(thread, out _, out _, out ulong kernel, out ulong user) || !QueryThreadCycleTime(thread, out ulong cycles))
            throw new InvalidOperationException("Windows thread counters unavailable.");
        ulong cpu = kernel + user;
        if (havePrevious) samples.Add(new Sample { frame = Time.frameCount, arc = arc, seconds = now,
            wallMs = (now - previous) * 1000, cpuMs = (cpu - previousCpu) / 10000d, cycles = cycles - previousCycles });
        previous = now; previousCpu = cpu; previousCycles = cycles; havePrevious = true;
        if (!captured && !capturing && arc >= fromArc && arc < toArc)
        {
            Profiler.logFile = folder + "/slow-section.raw";
            Profiler.enableBinaryLog = true; Profiler.enabled = true; capturing = true;
            File.WriteAllText(folder + "/trace-start.txt", $"Game frame {Time.frameCount}; arc {arc.ToString("F4", CultureInfo.InvariantCulture)}");
        }
        if (capturing)
        {
            metadata[0] = Time.frameCount; Profiler.EmitFrameMetaData(MetadataId, 1, metadata);
            if (arc >= toArc)
            {
                StopCapture(); captured = true;
                File.WriteAllText(folder + "/trace-end.txt", $"Game frame {Time.frameCount}; arc {arc.ToString("F4", CultureInfo.InvariantCulture)}");
            }
        }
    }
    void StopCapture()
    {
        if (!capturing) return;
        Profiler.enabled = false; Profiler.enableBinaryLog = false; Profiler.logFile = priorLog; capturing = false;
    }
    public void Dispose()
    {
        if (disposed) return; disposed = true; StopCapture();
        using (var output = new StreamWriter(folder + "/thread-times.csv"))
        {
            output.WriteLine("frame,realtime,arc,entryMs,threadCpuMs,threadCycles");
            foreach (var s in samples) output.WriteLine(FormattableString.Invariant($"{s.frame},{s.seconds:F6},{s.arc:F4},{s.wallMs:F5},{s.cpuMs:F5},{s.cycles}"));
        }
    }
}
#endif
