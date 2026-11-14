using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;
using Snowrail.Map.Presentation;

// Explicit diagnostics flag only. Samples once per second, never forces GC/unload.
public sealed class JourneyMemoryCapture : MonoBehaviour
{
    [StructLayout(LayoutKind.Sequential)] struct ProcessMemory
    {
        public uint size,pageFaults;
        public UIntPtr peakWorkingSet,workingSet,quotaPeakPaged,quotaPaged,quotaPeakNonPaged,quotaNonPaged,pagefile,peakPagefile,privateBytes;
    }
    [DllImport("psapi.dll",SetLastError=true)] static extern bool GetProcessMemoryInfo(IntPtr process,ref ProcessMemory counters,uint size);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    struct Row
    {
        public double seconds,headS,costMs;public int chunks,accounted,native;
        public long payload,accountedBytes,nativeBytes,allocated,reserved,graphics,monoUsed,monoHeap,working,privateBytes;
    }
    readonly Row[] rows=new Row[1024];int count;double next;string output,error;
    MapStreamController[] streams;PcgTrainJourney journey;
    static double Now=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Requested()
    {
        if(Environment.GetCommandLineArgs().Contains("-p1MemoryCapture"))new GameObject("Journey low-frequency memory evidence").AddComponent<JourneyMemoryCapture>();
    }
    void Start()
    {
        var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-journeyReport");
        if(index<0||index+1>=args.Length){error="Missing journey report folder";enabled=false;Debug.LogError(error);return;}
        output=args[index+1];Directory.CreateDirectory(output);
        streams=FindObjectsOfType<MapStreamController>();journey=FindObjectOfType<PcgTrainJourney>();
        if(!journey||streams.Length!=4){error="Expected actual four-layer engineering journey";enabled=false;Debug.LogError(error);}
    }
    void LateUpdate()
    {
        if(Time.realtimeSinceStartupAsDouble<next)return;next=Time.realtimeSinceStartupAsDouble+1;Capture();
    }
    void Capture()
    {
        if(error!=null)return;
        try{
            double start=Now;
            if(count>=rows.Length)throw new Exception("Memory capture sample capacity reached");
            var process=new ProcessMemory();process.size=(uint)Marshal.SizeOf(typeof(ProcessMemory));
            if(!GetProcessMemoryInfo(GetCurrentProcess(),ref process,process.size))throw new Exception("Process memory unavailable");
            var row=new Row{seconds=Time.realtimeSinceStartupAsDouble,headS=journey.Convoy.Progress,
                allocated=Profiler.GetTotalAllocatedMemoryLong(),reserved=Profiler.GetTotalReservedMemoryLong(),graphics=Profiler.GetAllocatedMemoryForGraphicsDriver(),
                monoUsed=Profiler.GetMonoUsedSizeLong(),monoHeap=Profiler.GetMonoHeapSizeLong(),working=(long)process.workingSet.ToUInt64(),privateBytes=(long)process.privateBytes.ToUInt64()};
            foreach(var stream in streams){row.chunks+=stream.ResidentCount;row.accounted+=stream.AccountedCount;row.native+=stream.NativeReservedCount;
                row.payload+=stream.ResidentBytes;row.accountedBytes+=stream.AccountedBytes;row.nativeBytes+=stream.NativeReservedBytes;}
            row.costMs=(Now-start)*1000;rows[count++]=row;
        }catch(Exception e){error=e.ToString();Debug.LogException(e);enabled=false;}
    }
    void OnApplicationQuit()
    {
        if(output==null)return;
        Capture();
        using(var writer=new StreamWriter(Path.Combine(output,"memory.csv")))
        {
            writer.WriteLine("seconds,headS,sampleMs,residentChunks,accountedChunks,nativeCount,payloadBytes,accountedBytes,nativeBytes,unityAllocatedBytes,unityReservedBytes,graphicsAllocatedBytes,monoUsedBytes,monoHeapBytes,workingSetBytes,privateBytes");
            for(int i=0;i<count;i++){var r=rows[i];writer.WriteLine(FormattableString.Invariant($"{r.seconds:F6},{r.headS:F6},{r.costMs:F6},{r.chunks},{r.accounted},{r.native},{r.payload},{r.accountedBytes},{r.nativeBytes},{r.allocated},{r.reserved},{r.graphics},{r.monoUsed},{r.monoHeap},{r.working},{r.privateBytes}"));}
        }
        File.WriteAllText(Path.Combine(output,"memory-capture.txt"),error==null?$"CAPTURED {count} samples at about 1Hz plus shutdown; includes static world/engine/driver/diagnostic allocations, graphics counter is not dedicated VRAM. No forced GC/unload, not proof of total-memory bound.\n":"FAIL\n"+error);
    }
}
