using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.Presentation;

// Exact old forest payloads, one graphics Player and a balanced order of paths.
// This fixture deliberately does not use an art-survey camera as a train route.
public sealed class ArchivedForestLoadProbe:MonoBehaviour
{
    public MapNativeChunkCatalog catalog;
    public Material material;
    [DllImport("kernel32.dll")] static extern bool QueryThreadCycleTime(IntPtr thread,out ulong cycles);
    readonly List<string> rows=new List<string>();
    readonly Dictionary<string,string> pictures=new Dictionary<string,string>();
    MapMeshFile[] data;Camera observer;RenderTexture target;MeshFilter holder;
    LegacyMeshUpload upload;MapNativeChunkRead read;Mesh installed;
    string output;int frame,iteration,hold,draws,installDraws;bool ended,closed=true,closing,frameSnapshot;
    double previous,requested;
    const int Count=32;
    static double Now()=>System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
    static string F(double x)=>x.ToString("F5",CultureInfo.InvariantCulture);
    static ulong Cycles(){if(!QueryThreadCycleTime(new IntPtr(-2),out ulong n))throw new Exception("Missing Windows thread cycle counter");return n;}
    void Start()
    {
        try{
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-archiveReport");
            if(i<0||i+1>=args.Length)throw new Exception("Report directory required");
            output=args[i+1];Directory.CreateDirectory(output);
            if(File.Exists(Path.Combine(output,"frames.csv"))||!catalog||catalog.entries.Length!=2)throw new Exception("Unexpected inputs or existing capture");
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new Exception("Graphics required");
            data=catalog.entries.Select(e=>{
                string path=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",e.relativeFile);
                using(var sha=System.Security.Cryptography.SHA256.Create())using(var f=File.OpenRead(path))
                    if(!BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").Equals(e.sourceSha256,StringComparison.OrdinalIgnoreCase))throw new Exception("Source hash mismatch");
                return MapMeshFile.Read(path);
            }).ToArray();
            Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
            observer=new GameObject("Actual forest camera").AddComponent<Camera>();observer.enabled=false;observer.orthographic=true;
            observer.nearClipPlane=.1f;observer.farClipPlane=3000;observer.clearFlags=CameraClearFlags.SolidColor;
            observer.backgroundColor=new Color(.10f,.15f,.20f);
            target=new RenderTexture(1280,720,24);target.Create();observer.targetTexture=target;
            holder=new GameObject("Current forest").AddComponent<MeshFilter>();holder.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            var sun=new GameObject("Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(40,-30,0);
            RenderPipelineManager.endCameraRendering+=Rendered;MapNativeChunkRead.Observed+=Observe;
            rows.Add("frame,iteration,file,mode,stage,priorFrameMs,stepMs,stepThreadCycles,renderMs,visible,legacyOrNativeWaitMs,captureFrame");
            File.WriteAllText(Path.Combine(output,"inputs.json"),JsonUtility.ToJson(catalog,true));
            previous=Now();
        }catch(Exception e){Fail(e);}
    }
    void Rendered(ScriptableRenderContext ctx,Camera c){if(c==observer)draws++;}
    void Observe(string file,string phase){if(phase=="closed")closed=true;}
    void LateUpdate()
    {
        if(ended)return;
        try{
            double start=Now(),dt=(start-previous)*1000;previous=start;
            int k=iteration%2;var e=catalog.entries[k];
            // Two files per phase, ABBA / BAAB over 16 installs. Each file sees both paths.
            int phase=(iteration/2)%8;bool native=phase==1||phase==2||phase==4||phase==7;
            string mode=native?"native":"legacy",stage="warmup";double latency=0;frameSnapshot=false;Mesh readyMesh=null;
            ulong cpu=Cycles();double t=Now();
            if(frame>=60&&iteration<Count)
            {
                if(closing)stage="await-release";
                else if(installed&&hold<=0)
                {
                    stage="release";holder.sharedMesh=null;if(native){read.Dispose();read=null;}else Destroy(installed);
                    installed=null;closing=true;
                }
                else if(installed){stage="hold";hold--;}
                else if(read==null&&upload==null)
                {
                    stage="request";requested=start;
                    if(native){closed=false;read=MapNativeChunkRead.TryStart(e);if(read==null)throw new Exception("Duplicate native claim");}
                    else upload=new LegacyMeshUpload(data[k],e.relativeFile);
                }
                else if(native)
                {
                    stage="engine-read";if(read.Ready){if(read.Error!=null)throw new Exception(read.Error);readyMesh=read.Mesh;}
                }
                else {stage=upload.NextStage;if(upload.Step()){readyMesh=upload.Take();upload.Dispose();upload=null;}}
                if(!installed&&!closing&&start-requested>30)throw new TimeoutException("Load never completed");
                if(closing&&start-requested>30)throw new TimeoutException("Release never completed");
            }
            double work=(Now()-t)*1000;ulong cycles=Cycles()-cpu;
            if(readyMesh)SetMesh(readyMesh);
            t=Now();observer.Render();double render=(Now()-t)*1000;
            if(installed){installDraws++;string key=k+"-"+mode;
                if(hold==4&&!pictures.ContainsKey(key)){Snapshot(key);frameSnapshot=true;}}
            rows.Add(string.Join(",",frame,iteration,e.relativeFile,mode,stage,F(dt),F(work),cycles,F(render),installed?1:0,F(latency),frameSnapshot?1:0));
            if(closing&&closed){closing=false;iteration++;}
            frame++;
            if(iteration==Count&&frame>60)
            {
                if(draws!=frame||pictures.Count!=4||installDraws<Count*4)throw new Exception("Missing rendered evidence");
                File.WriteAllLines(Path.Combine(output,"frames.csv"),rows);
                File.WriteAllText(Path.Combine(output,"verified.txt"),"Completed "+Count+" alternating installs/unloads, 8 per file/path, "+draws+" continuously rendered camera frames. PNG for each file/path. Not a train or full-world performance test.");
                ended=true;Application.Quit(0);
            }
            void SetMesh(Mesh mesh){
                if(!mesh||mesh.vertexCount!=e.vertices||mesh.GetIndexCount(0)!=e.indices||mesh.bounds!=e.nearBounds)throw new Exception("Mesh dimensions mismatch");
                installed=mesh;holder.sharedMesh=mesh;hold=5;latency=(Now()-requested)*1000;
                var b=mesh.bounds;float r=Mathf.Max(10,b.extents.x,b.extents.z);observer.orthographicSize=r*1.1f;
                observer.transform.position=b.center+new Vector3(0,r*2,-r*2);observer.transform.LookAt(b.center);
            }
        }catch(Exception e){Fail(e);}
    }
    void Snapshot(string key){
        var old=RenderTexture.active;RenderTexture.active=target;var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try{tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();var pixels=tex.GetPixels32();var bg=pixels[0];
            if(pixels.Count(p=>Math.Abs(p.r-bg.r)+Math.Abs(p.g-bg.g)+Math.Abs(p.b-bg.b)>12)<100)throw new Exception("No visible mesh");
            string file=Path.Combine(output,key+".png");File.WriteAllBytes(file,tex.EncodeToPNG());pictures.Add(key,file);
        }finally{RenderTexture.active=old;Destroy(tex);}
    }
    void Fail(Exception e){ended=true;Debug.LogException(e);if(!string.IsNullOrEmpty(output)){File.WriteAllLines(Path.Combine(output,"partial.csv"),rows);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());}Application.Quit(1);}
    void OnDestroy(){RenderPipelineManager.endCameraRendering-=Rendered;MapNativeChunkRead.Observed-=Observe;}
}
