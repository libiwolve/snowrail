using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;
using Snowrail.Map.Presentation;

// Isolated Player uses the real reader/reservation code and real baked chunks.
// Measurements are observations, not an assertion of a whole-game memory cap.
public sealed class NativeMemoryReview : MonoBehaviour
{
    public MapNativeChunkCatalog catalog;
    public Material material;
    [StructLayout(LayoutKind.Sequential)] struct ProcessMemory
    {
        public uint size,pageFaults;
        public UIntPtr peakWorkingSet,workingSet,quotaPeakPaged,quotaPaged,quotaPeakNonPaged,quotaNonPaged,pagefile,peakPagefile,privateBytes;
    }
    [DllImport("psapi.dll",SetLastError=true)] static extern bool GetProcessMemoryInfo(IntPtr process,ref ProcessMemory counters,uint size);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    struct Sample
    {
        public int frame,cycle,state,slots;public double seconds,frameMs;
        public long reserved,mesh,allocated,heapReserved,graphics,working,privateBytes;
    }
    readonly Sample[] samples=new Sample[12000];
    readonly List<string> events=new List<string>();
    readonly MapMeshReservations budget=new MapMeshReservations();
    readonly MapNativeChunkRead[] reads=new MapNativeChunkRead[2];
    readonly Mesh[] meshes=new Mesh[2];
    readonly GameObject[] visible=new GameObject[2];
    readonly Camera[] cameras=new Camera[2];
    readonly RenderTexture[] targets=new RenderTexture[2];
    readonly bool[] pictured=new bool[2];
    int state,cycle,frames,count,renderCount,openEvents,closeEvents;bool ended;
    double last,started,stateStarted;string output;
    const int Cycles=12;
    static double Now=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
    void Start()
    {
        try
        {
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-nativeMemoryReport");
            if(index<0||index+1>=args.Length)throw new Exception("Explicit report folder required.");
            output=args[index+1];Directory.CreateDirectory(output);
            if(!catalog||catalog.entries.Length!=2||!material)throw new Exception("Two real native entries and material required.");
            Application.runInBackground=true;Application.targetFrameRate=60;QualitySettings.vSyncCount=0;
            for(int i=0;i<2;i++)
            {
                cameras[i]=new GameObject("Native memory camera "+i).AddComponent<Camera>();cameras[i].enabled=false;
                cameras[i].orthographic=true;cameras[i].orthographicSize=35;cameras[i].nearClipPlane=.1f;cameras[i].farClipPlane=500;
                cameras[i].clearFlags=CameraClearFlags.SolidColor;cameras[i].backgroundColor=Color.black;cameras[i].cullingMask=1<<(29+i);
                cameras[i].transform.position=new Vector3(25,60,-50);cameras[i].transform.LookAt(Vector3.zero);
                targets[i]=new RenderTexture(512,512,24);targets[i].Create();cameras[i].targetTexture=targets[i];
            }
            var sun=new GameObject("Memory review sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(40,-30,0);
            events.Add("frame,cycle,chunk,phase,reservedCount,reservedBytes");MapNativeChunkRead.Observed+=Observe;
            started=last=stateStarted=Now;
            File.WriteAllText(Path.Combine(output,"scope.txt"),"Real native reader + effective reservations, two real lossless bundles, twelve alternating one/two-owner cycles; manual cameras render every Update.\n"+
                "Profiler runtime mesh size, total native allocator allocated/reserved, graphics-driver allocated, Windows working set/private bytes are separate observations. Graphics counter is not dedicated VRAM. Process numbers include player, shaders, render targets, logger and engine. No GC.Collect or Resources.UnloadUnusedAssets is used to force the results.\n"+
                "State 0 warmup; 1 loading; 2 resident; 3 async unloading; 4 quiet post-unload. First mesh screenshots occur after the sampled frame and are explicitly logged. Not a real train journey or full-world pressure test.\n"+
                SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType+" / Unity "+Application.unityVersion+"\n"+
                JsonUtility.ToJson(catalog,true));
        }
        catch(Exception e){Fail(e);}
    }
    void Observe(string key,string phase)
    {
        if(phase=="requested")openEvents++;if(phase=="closed")closeEvents++;
        events.Add($"{Time.frameCount},{cycle},{key},{phase},{budget.Count},{budget.Bytes}");
    }
    void Change(int next){state=next;frames=0;stateStarted=Now;}
    void Update()
    {
        if(ended)return;
        try
        {
            double now=Now;
            if(now-started>120||now-stateStarted>30)throw new Exception("Memory review timed out in state "+state);
            Tick();
            if(ended)return;
            for(int i=0;i<2;i++){cameras[i].Render();renderCount++;}
            if(count>=samples.Length)throw new Exception("Sample capacity exhausted.");
            var memory=new ProcessMemory();memory.size=(uint)Marshal.SizeOf(typeof(ProcessMemory));
            if(!GetProcessMemoryInfo(GetCurrentProcess(),ref memory,memory.size))throw new Exception("Windows memory counter unavailable: "+Marshal.GetLastWin32Error());
            long meshBytes=0;foreach(var mesh in meshes)if(mesh)meshBytes+=Profiler.GetRuntimeMemorySizeLong(mesh);
            samples[count++]=new Sample{frame=Time.frameCount,cycle=cycle,state=state,slots=budget.Count,seconds=now-started,frameMs=(now-last)*1000,
                reserved=budget.Bytes,mesh=meshBytes,allocated=Profiler.GetTotalAllocatedMemoryLong(),heapReserved=Profiler.GetTotalReservedMemoryLong(),
                graphics=Profiler.GetAllocatedMemoryForGraphicsDriver(),working=(long)memory.workingSet.ToUInt64(),privateBytes=(long)memory.privateBytes.ToUInt64()};
            last=now;frames++;
            if(state==2)for(int i=0;i<2;i++)if(meshes[i]&&!pictured[i])Capture(i);
        }
        catch(Exception e){Fail(e);}
    }
    void Tick()
    {
        if(state==0){if(frames>=120)StartCycle();return;}
        if(state==1)
        {
            if(reads.Any(r=>r!=null&&!r.Ready))return;
            for(int i=0;i<2;i++)if(reads[i]!=null)
            {
                if(reads[i].Error!=null||!reads[i].Mesh)throw new Exception("Native load failed: "+reads[i].Error);
                meshes[i]=reads[i].Mesh;
                visible[i]=new GameObject("Measured native chunk "+i);visible[i].layer=29+i;visible[i].transform.position=-meshes[i].bounds.center;
                visible[i].AddComponent<MeshFilter>().sharedMesh=meshes[i];visible[i].AddComponent<MeshRenderer>().sharedMaterial=material;
            }
            Change(2);return;
        }
        if(state==2&&frames>=60)
        {
            int held=budget.Count;
            for(int i=0;i<2;i++)if(reads[i]!=null){visible[i].SetActive(false);Destroy(visible[i]);reads[i].Dispose();reads[i]=null;}
            if(budget.Count!=held)throw new Exception("Unload released capacity synchronously.");
            Change(3);return;
        }
        if(state==3)
        {
            if(budget.Count!=0)return;
            if(budget.Bytes!=0||meshes.Any(m=>m)||AssetBundle.GetAllLoadedAssetBundles().Any())throw new Exception("Native objects or budget survive closed callbacks.");
            Change(4);return;
        }
        if(state==4&&frames>=60)
        {
            cycle++;if(cycle>=Cycles){Finish();return;}StartCycle();
        }
    }
    void StartCycle()
    {
        // terrain only, forest only, both, both; repeat to compare late quiet baselines.
        int mode=cycle%4;long bytes=catalog.entries.Sum(e=>e.meshBytes);
        for(int i=0;i<2;i++)if(mode>=2||mode==i)
        {
            var e=catalog.entries[i];var lease=budget.TryReserve(e.meshBytes,2,bytes);
            if(lease==null)throw new Exception("Fresh cycle reservation rejected.");
            reads[i]=MapNativeChunkRead.TryStart(e,lease);if(reads[i]==null)throw new Exception("Previous bundle still claimed.");
        }
        Change(1);
    }
    void Capture(int i)
    {
        var old=RenderTexture.active;RenderTexture.active=targets[i];var image=new Texture2D(512,512,TextureFormat.RGB24,false);
        try{
            image.ReadPixels(new Rect(0,0,512,512),0,0);image.Apply();var pixels=image.GetPixels32();
            int changed=pixels.Count(p=>p.r+p.g+p.b>24);if(changed<30)throw new Exception("Measured mesh has no visible pixels.");
            string name=Path.GetFileNameWithoutExtension(catalog.entries[i].relativeFile);
            File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());pictured[i]=true;
            events.Add($"{Time.frameCount},{cycle},{catalog.entries[i].relativeFile},capture-{changed}-pixels,{budget.Count},{budget.Bytes}");
        }finally{RenderTexture.active=old;Destroy(image);}
    }
    void Finish()
    {
        if(openEvents!=18||closeEvents!=18||!pictured.All(p=>p)||budget.Count!=0)throw new Exception("Incomplete memory lifecycle.");
        ended=true;Save();MapNativeChunkRead.Observed-=Observe;
        File.WriteAllText(Path.Combine(output,"verified.txt"),$"PASS: {Cycles} cycles, {openEvents} real bundle requests and {closeEvents} closes; both visible; all meshes destroyed and reservations zero after each cycle; {count} frame samples/{renderCount} renders. Memory deltas require separate analysis; not a whole-world bound.\n");
        Application.Quit(0);
    }
    void Save()
    {
        using(var writer=new StreamWriter(Path.Combine(output,"memory.csv")))
        {
            writer.WriteLine("frame,cycle,state,seconds,frameMs,slots,reservedBytes,meshReportedBytes,unityAllocatedBytes,unityReservedBytes,graphicsAllocatedBytes,workingSetBytes,privateBytes");
            for(int i=0;i<count;i++){var s=samples[i];writer.WriteLine(FormattableString.Invariant($"{s.frame},{s.cycle},{s.state},{s.seconds:F6},{s.frameMs:F6},{s.slots},{s.reserved},{s.mesh},{s.allocated},{s.heapReserved},{s.graphics},{s.working},{s.privateBytes}"));}
        }
        File.WriteAllLines(Path.Combine(output,"events.csv"),events);
    }
    void Fail(Exception e)
    {
        ended=true;MapNativeChunkRead.Observed-=Observe;foreach(var r in reads)r?.Dispose();Debug.LogException(e);
        if(output!=null){Save();File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);}Application.Quit(1);
    }
}
