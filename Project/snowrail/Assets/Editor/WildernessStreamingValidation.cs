using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    public static class WildernessStreamingValidation
    {
        const string Key="WildernessStreamingValidation";
        static int stage, visits, waitFrames, peakCount;
        static double deadline;
        static long peakBytes, peakNative;
        static Vector3[] positions;
        static readonly System.Collections.Generic.List<string> errors=new System.Collections.Generic.List<string>();
        static WildernessStreamingValidation(){if(SessionState.GetBool(Key,false))Attach();}
        public static void Run()
        {
            var sourcePaths=VerifyPayloads();
            var deps=AssetDatabase.GetDependencies(WildernessStreamingReview.ScenePath,true);
            if(deps.Any(p=>p.Contains("LocalSandboxCache")||sourcePaths.Contains(p)))throw new Exception("Streaming scene still references resident source meshes/cache");
            EditorSceneManager.OpenScene(WildernessStreamingReview.ScenePath);
            SessionState.SetBool(Key,true);SessionState.SetFloat(Key+"start",(float)EditorApplication.timeSinceStartup);
            Attach();EditorApplication.isPlaying=true;
        }
        static string[] VerifyPayloads()
        {
            EditorSceneManager.OpenScene(WildernessPresentationReview.ScenePath);
            var detail=Object.FindObjectOfType<MapDetailController>();
            for(int i=0;i<detail.patches.Length;i++)
            {
                var mesh=detail.patches[i].nearRenderer.GetComponent<MeshFilter>().sharedMesh;
                string file="Assets/StreamingAssets/WildernessChunks/Forest"+i.ToString("D2")+".bytes";
                var data=MapMeshFile.Read(file);
                if(!data.vertices.SequenceEqual(mesh.vertices)||!data.normals.SequenceEqual(mesh.normals)||!data.colors.SequenceEqual(mesh.colors32)||!data.triangles.SequenceEqual(mesh.triangles)||!data.uv.SequenceEqual(mesh.uv))throw new Exception("Binary geometry differs from original");
                bool rejected=false;try{MapMeshFile.Read(file,1);}catch(InvalidDataException){rejected=true;}
                if(!rejected)throw new Exception("Oversized payload accepted");
            }
            Directory.CreateDirectory("Library/WildernessStreaming");
            File.WriteAllBytes("Library/WildernessStreaming/invalid.bytes",new byte[]{0,1,2,3});
            bool bad=false;try{MapMeshFile.Read("Library/WildernessStreaming/invalid.bytes");}catch(InvalidDataException){bad=true;}
            if(!bad)throw new Exception("Invalid version accepted");
            return detail.patches.Select(p=>AssetDatabase.GetAssetPath(p.nearRenderer.GetComponent<MeshFilter>().sharedMesh)).ToArray();
        }
        static void Attach(){EditorApplication.update-=Tick;EditorApplication.update+=Tick;Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;}
        static void Log(string message,string trace,LogType kind){if(message.Contains("intentional provider failure"))return;if(kind==LogType.Exception||kind==LogType.Error||kind==LogType.Assert)errors.Add(message);}
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false))return;
            try
            {
                if(EditorApplication.timeSinceStartup-SessionState.GetFloat(Key+"start",0)>180)throw new Exception("Streaming test timeout");
                if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
                var stream=Object.FindObjectOfType<MapStreamController>();if(!stream)return;
                if(errors.Count>0)throw new Exception(string.Join("\n",errors));
                peakCount=Math.Max(peakCount,stream.ResidentCount);peakBytes=Math.Max(peakBytes,stream.ResidentBytes);
                var owned=Resources.FindObjectsOfTypeAll<Mesh>().Where(m=>m.name.StartsWith("Stream chunk ")&&m.name.EndsWith(" loaded")).ToArray();
                peakNative=Math.Max(peakNative,owned.Sum(m=>UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(m)));
                if(stream.ResidentCount>stream.profile.maxResidentChunks||stream.ResidentBytes>stream.profile.maxMeshMiB*1024L*1024L)throw new Exception("Residency exceeds configured budget");
                if(stage==0)
                {
                    var check=stream.chunks[0];var original=check.transform.localPosition;
                    var oldBounds=check.WorldBounds;
                    check.transform.localPosition+=new Vector3(7,3,-5);
                    if(Vector3.Distance(check.WorldBounds.center,oldBounds.center+new Vector3(7,3,-5))>.001f)throw new Exception("Bounds cache ignored transform change");
                    check.transform.localPosition=original;
                    stream.profile=Object.Instantiate(stream.profile);stream.profile.releaseDelay=.1f;stream.profile.prefetchRadius=3;
                    stream.detail.profile=Object.Instantiate(stream.detail.profile);stream.detail.profile.focusRadius=1;
                    stream.detail.observers=new Camera[0];
                    positions=stream.chunks.Select(c=>c.WorldBounds.center).ToArray();
                    stage=1;deadline=EditorApplication.timeSinceStartup+15;
                }
                if(stage==1)
                {
                    var chunk=stream.chunks[visits%stream.chunks.Length];stream.detail.detailFoci[0].position=chunk.WorldBounds.center;
                    if(chunk.Resident&&chunk.WantsNear)
                    {
                        if(chunk.overview.enabled)throw new Exception("Overview still visible over ready detail");
                        if(visits==0)Capture(stream,"loaded.png");
                        visits++;if(visits>=27){stage=2;stream.detail.detailFoci[0].position=new Vector3(10000,10000,10000);deadline=EditorApplication.timeSinceStartup+10;}
                        else deadline=EditorApplication.timeSinceStartup+15;
                    }
                    else if(!chunk.overview.enabled&&chunk.WantsNear)throw new Exception("Loading produced a hole in overview");
                    if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Requested chunk did not load");
                }
                else if(stage==2)
                {
                    if(stream.ResidentCount==0&&!stream.Loading){stage=3;waitFrames=0;}
                    else if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Chunks failed to unload");
                }
                else if(stage==3&&++waitFrames>10)
                {
                    if(!positions.SequenceEqual(stream.chunks.Select(c=>c.WorldBounds.center)))throw new Exception("Chunk positions changed");
                    var live=Resources.FindObjectsOfTypeAll<Mesh>().Where(m=>m.name.StartsWith("Stream chunk ")&&m.name.EndsWith(" loaded")).ToArray();
                    if(live.Length!=0)throw new Exception("Owned meshes leaked after unload");
                    Capture(stream,"unloaded.png");
                    // Request and immediately revoke while IO is pending; never install obsolete work.
                    stream.detail.detailFoci[0].position=positions[0];stream.Tick();
                    stream.detail.detailFoci[0].position=new Vector3(10000,10000,10000);stage=4;deadline=EditorApplication.timeSinceStartup+10;
                }
                else if(stage==4&&!stream.Loading)
                {
                    if(stream.ResidentCount!=0)throw new Exception("Cancelled demand installed a stale mesh");
                    stream.profile.prefetchRadius=5;
                    var b=stream.chunks[0].WorldBounds;
                    stream.detail.detailFoci[0].position=new Vector3(b.max.x+2,b.center.y,b.center.z);
                    stage=5;deadline=EditorApplication.timeSinceStartup+10;
                }
                else if(stage==5)
                {
                    if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Prefetch failed");
                    if(stream.chunks[0].Resident)
                    {
                        if(stream.chunks[0].WantsNear)throw new Exception("Prefetch switched detail too early");
                        var camera=Camera.main;var other=stream.chunks.OrderByDescending(c=>(c.WorldBounds.center-positions[0]).sqrMagnitude).First();
                        camera.orthographicSize=12;camera.transform.position=other.WorldBounds.center+new Vector3(0,85,-65);camera.transform.LookAt(other.WorldBounds.center);
                        stream.detail.observers=new[]{camera};stream.detail.detailFoci[0].position=positions[0];stage=6;deadline=EditorApplication.timeSinceStartup+15;
                    }
                }
                else if(stage==6)
                {
                    if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Camera and train detail requests did not coexist");
                    if(stream.chunks[0].Resident&&stream.chunks.Skip(1).Any(c=>c.Resident&&c.WantsNear))
                    {Capture(stream,"two-observers.png");stream.enabled=false;waitFrames=0;stage=7;}
                }
                else if(stage==7&&++waitFrames>10)
                {
                    if(owned.Length!=0||stream.ResidentCount!=0)throw new Exception("Disable left owned meshes");
                    stream.detail.observers=new Camera[0];stream.detail.detailFoci[0].position=positions[0];
                    stream.profile.prefetchRadius=0;stream.Source=new FailingSource();stream.enabled=true;
                    stream.Tick();
                    if(!stream.chunks[0].Failed||stream.Loading||!stream.chunks[0].overview.enabled||stream.Errors<1)
                        throw new Exception("Synchronous provider failure did not retain fallback safely");
                    stream.enabled=false;
                    Finish(null,"Visits="+visits+" loads="+stream.Loads+" releases="+stream.Releases+" peakChunks="+peakCount+" peakPayloadBytes="+peakBytes+" peakNativeMeshBytes="+peakNative+" peakUploadStepMs="+stream.PeakUploadStepMilliseconds.ToString("F3")+" finalOwnedMeshes=0\n");
                }
            }
            catch(Exception e){Finish(e.ToString(),"");}
        }
        sealed class FailingSource : IMapMeshSource
        {
            public System.Threading.Tasks.Task<MapMeshFile> Load(string path,long maxBytes)
            {throw new IOException("intentional provider failure");}
        }
        static void Finish(string error,string details)
        {
            SessionState.SetBool(Key,false);Directory.CreateDirectory("Library/WildernessStreaming");
            File.WriteAllText("Library/WildernessStreaming/verified.txt",error==null?"PASS: payload roundtrip, malformed/oversized rejection, repeated traversal, hard budget, fallback, unload, no owned-mesh leak, stale completion discarded, prefetch, camera+train demands, disable cleanup, failed provider fallback.\n"+details:error);
            EditorApplication.Exit(error==null?0:1);
        }
        static void Capture(MapStreamController stream,string name)
        {
            var camera=Camera.main;if(!camera)return;
            var saved=stream.detail.observers;stream.detail.observers=new[]{camera};
            var savedPosition=camera.transform.position;var savedRotation=camera.transform.rotation;float savedSize=camera.orthographicSize;
            if(name=="loaded.png")
            {
                var center=stream.chunks[0].WorldBounds.center;
                camera.orthographicSize=12;camera.transform.position=center+new Vector3(0,85,-65);camera.transform.LookAt(center);
            }
            Directory.CreateDirectory("Library/WildernessStreaming");
            var old=camera.targetTexture;var active=RenderTexture.active;var rt=RenderTexture.GetTemporary(1280,1000,24);
            try
            {
                camera.targetTexture=rt;stream.detail.Refresh();camera.Render();RenderTexture.active=rt;
                var texture=new Texture2D(1280,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1280,1000),0,0);texture.Apply();
                File.WriteAllBytes("Library/WildernessStreaming/"+name,texture.EncodeToPNG());Object.DestroyImmediate(texture);
            }
            finally{camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);stream.detail.observers=saved;camera.transform.position=savedPosition;camera.transform.rotation=savedRotation;camera.orthographicSize=savedSize;stream.detail.Refresh();}
        }
    }
}
