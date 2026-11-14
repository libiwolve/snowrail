using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;
using Snowrail.Map.Presentation;

// Independent diagnostic Player only; does not generate or load the world scene.
public sealed class MeshNativeProbe : MonoBehaviour
{
    public Material material;
    [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread,out ulong cycles);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    readonly string[] files={"P1TerrainLocal/Terrain0040.bytes","P1ForestLocal/Forest0215.bytes","P1ForestLocal/Forest0236.bytes"};
    readonly List<string> rows=new List<string>();
    readonly Queue<GameObject> resident=new Queue<GameObject>();
    MapMeshFile[] data;LegacyMeshUpload upload;SplitMeshUpload split;bool separate,predeclared;Camera cameraView;RenderTexture target;
    string output;int count=240,finished,renders,warmup=120,settle;bool ended,profile;double started;
    static string F(double n)=>n.ToString("F6",CultureInfo.InvariantCulture);
    static double Now()=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
    void Start()
    {
        try
        {
            var args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-meshReport");
            predeclared=args.Contains("-meshPredeclare");separate=predeclared||args.Contains("-meshSplitStreams");
            if(index<0||index+1>=args.Length)throw new Exception("Explicit mesh report folder required.");
            output=args[index+1];Directory.CreateDirectory(output);
            index=Array.IndexOf(args,"-meshCount");
            if(index>=0&&(index+1>=args.Length||!int.TryParse(args[index+1],out count)||count<3||count>3000))throw new Exception("Invalid mesh count.");
            if(!QueryThreadCycleTime(new IntPtr(-2),out _))throw new Exception("Windows thread-cycle timing unavailable.");
            Application.runInBackground=true;Application.targetFrameRate=60;QualitySettings.vSyncCount=0;
            string root=Path.Combine(Application.streamingAssetsPath,"WildernessChunks");
            data=files.Select(f=>MapMeshFile.Read(Path.Combine(root,f))).ToArray();
            cameraView=new GameObject("Mesh probe camera").AddComponent<Camera>();cameraView.enabled=false;
            cameraView.orthographic=true;cameraView.nearClipPlane=.1f;cameraView.farClipPlane=3000;
            cameraView.clearFlags=CameraClearFlags.SolidColor;cameraView.backgroundColor=new Color(.1f,.15f,.2f);
            var light=new GameObject("Mesh probe sun").AddComponent<Light>();light.type=LightType.Directional;
            light.transform.rotation=Quaternion.Euler(40,-30,0);
            target=new RenderTexture(1280,720,24);target.Create();cameraView.targetTexture=target;
            rows.Add("iteration,file,stage,wallMs,threadCycles,gcCollections,vertices,indices,renderMs");
            File.WriteAllText(Path.Combine(output,"inputs.txt"),"Windows thread="+GetCurrentThreadId()+"; graphics="+SystemInfo.graphicsDeviceName+
                "; multiThreaded="+SystemInfo.graphicsMultiThreaded+"; mode="+SystemInfo.renderingThreadingMode+"; count="+count+"; candidate="+separate+"; predeclaredSingleStream="+predeclared+"\n"+
                string.Join("\n",files.Select((f,i)=>f+"; vertices="+data[i].vertices.Length+"; indices="+data[i].triangles.Length+"; bytes="+data[i].Bytes))+
                "\nLegacy MapMeshUpload or split-stream candidate (explicit flag); one stage/frame; 16 resident meshes; only latest visible; payloads read once before measurement. CPU cycles are not GPU time.\n");
            profile=args.Contains("-meshProfile");
            UnityEngine.Profiling.Profiler.enabled=false;UnityEngine.Profiling.Profiler.enableBinaryLog=false;
            if(profile)
            {
                UnityEngine.Profiling.Profiler.maxUsedMemory=256*1024*1024;
                UnityEngine.Profiling.Profiler.logFile=Path.Combine(output,"mesh.raw");
                UnityEngine.Profiling.Profiler.enableBinaryLog=true;UnityEngine.Profiling.Profiler.enabled=true;
            }
            started=Now();
        }
        catch(Exception e){Fail(e);}
    }
    void LateUpdate()
    {
        if(ended)return;
        try
        {
            if(warmup-->0){cameraView.Render();renders++;return;}
            // Allow the final new renderer to enter the render pipeline before taking evidence.
            if(finished>=count){cameraView.Render();renders++;if(++settle>=3)Finish();return;}
            int which=finished%data.Length;
            if(upload==null&&split==null)
            {
                if(separate)split=new SplitMeshUpload(data[which],"Native probe "+finished,predeclared);
                else upload=new LegacyMeshUpload(data[which],"Native probe "+finished);
            }
            string stage=separate?split.NextStage:upload.NextStage;int gc=GC.CollectionCount(0);
            UnityEngine.Profiling.Profiler.BeginSample("MeshProbe."+stage);
            if(!QueryThreadCycleTime(new IntPtr(-2),out ulong before))throw new Exception("Cycle query failed.");
            double time=Now();bool ready=separate?split.Step():upload.Step();double ms=(Now()-time)*1000;
            if(!QueryThreadCycleTime(new IntPtr(-2),out ulong after))throw new Exception("Cycle query failed.");
            UnityEngine.Profiling.Profiler.EndSample();
            int collections=GC.CollectionCount(0)-gc;
            if(ready)
            {
                foreach(var old in resident)old.SetActive(false);
                var mesh=separate?split.Take():upload.Take();upload?.Dispose();split?.Dispose();upload=null;split=null;
                var part=new GameObject("Visible mesh");part.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial=material;resident.Enqueue(part);
                if(resident.Count>16){var old=resident.Dequeue();Destroy(old.GetComponent<MeshFilter>().sharedMesh);Destroy(old);}
                var bounds=mesh.bounds;float radius=Mathf.Max(10,Mathf.Max(bounds.extents.x,bounds.extents.z));
                cameraView.orthographicSize=radius*1.1f;
                cameraView.transform.position=bounds.center+new Vector3(0,radius*2,-radius*2);
                cameraView.transform.LookAt(bounds.center);
            }
            double renderStart=Now();cameraView.Render();renders++;double renderMs=(Now()-renderStart)*1000;
            rows.Add(finished+","+files[which]+","+stage+","+F(ms)+","+(after-before)+","+collections+","+
                data[which].vertices.Length+","+data[which].triangles.Length+","+F(renderMs));
            if(ready)finished++;
        }
        catch(Exception e){Fail(e);}
    }
    void Finish()
    {
        ended=true;StopProfile();
        File.WriteAllLines(Path.Combine(output,"steps.csv"),rows);
        var previous=RenderTexture.active;RenderTexture.active=target;
        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
        var pixels=image.GetPixels32();var background=pixels[0];
        int visible=pixels.Count(p=>Math.Abs(p.r-background.r)+Math.Abs(p.g-background.g)+Math.Abs(p.b-background.b)>12);
        File.WriteAllBytes(Path.Combine(output,"last-mesh.png"),image.EncodeToPNG());Destroy(image);RenderTexture.active=previous;
        File.WriteAllText(Path.Combine(output,"render-verified.txt"),"Non-background pixels="+visible+"; final renderer="+resident.Last().GetComponent<MeshRenderer>().bounds+"\n");
        if(visible<100)throw new Exception("Final diagnostic mesh was not visible; timing is not rendered acceptance.");
        File.WriteAllText(Path.Combine(output,"verified.txt"),"CAPTURE COMPLETE: "+finished+" meshes; steps="+(rows.Count-1)+"; renders="+renders+
            "; seconds="+F(Now()-started)+". No world load/generation or journey acceptance; profiling overhead included when enabled.\n");
        Application.Quit(0);
    }
    void StopProfile(){if(profile){UnityEngine.Profiling.Profiler.enabled=false;UnityEngine.Profiling.Profiler.enableBinaryLog=false;profile=false;}}
    void Fail(Exception e)
    {
        ended=true;StopProfile();Debug.LogException(e);
        if(!string.IsNullOrEmpty(output)){Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"verified.txt"),"FAIL\n"+e);}
        Application.Quit(1);
    }
}
