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
    public static class LongJourneyArtValidation
    {
        const string Key="LongJourneyArtValidation";
        static int stage, frames, peakCount, captures;
        static long peakBytes;
        static double started, warmUploadMax;
        static readonly System.Collections.Generic.List<double> tickTimes=new System.Collections.Generic.List<double>();
        static bool Realtime => Environment.GetCommandLineArgs().Contains("-journeyRealtime");
        static readonly System.Collections.Generic.List<string> errors=new System.Collections.Generic.List<string>();
        static LongJourneyArtValidation(){if(SessionState.GetBool(Key,false))Attach();}
        public static void BuildAndRun(){LongJourneyArtReview.Build();Run();}
        public static void RefineAndRun(){LongJourneyArtReview.RefineTerrain();Run();}
        public static void Run()
        {
            EditorSceneManager.OpenScene(LongJourneyArtReview.ScenePath);
            var p=Object.FindObjectOfType<JourneyArtPreview>();
            var ui=Object.FindObjectOfType<JourneyReviewControls>();if(ui)ui.visible=false;
            foreach (string townName in new[]{"出发地尺度参照","远方聚落尺度参照"})
            {
                var town=GameObject.Find(townName);
                var renderers=town.GetComponentsInChildren<Renderer>();
                if(renderers.Length==0)throw new Exception("Town scale reference has no geometry");
                var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                if(Vector3.Distance(bounds.center,town.transform.position)>60)throw new Exception("Town geometry is offset from its reference position");
            }
            if(p.NominalSeconds<300||p.NominalSeconds>480)throw new Exception("Review duration outside 5–8 minute study range");
            if(p.profile.ridges.Length<4||p.profile.worldSize.y<900)throw new Exception("Review became a narrow corridor");
            var dependencies=AssetDatabase.GetDependencies(LongJourneyArtReview.ScenePath,true);
            if(dependencies.Any(d=>d.Contains("LocalSandboxCache")||d.Contains("rail_curve")))throw new Exception("Art study unexpectedly depends on current world/rail cache");
            foreach(var chunk in p.streaming.chunks)
            {
                var data=MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",chunk.relativeFile),chunk.meshBytes);
                if(data.Bytes!=chunk.meshBytes)throw new Exception("Payload metadata mismatch");
            }
            CheckSurfacePlacement(p.profile);
            // Position/height and deterministic art scatter are independent of generation order.
            var first=JourneyArtGeometry.Trees(p.profile,360,0,30);
            JourneyArtGeometry.Trees(p.profile,1800,120,131);
            if(!first.SequenceEqual(JourneyArtGeometry.Trees(p.profile,360,0,30)))throw new Exception("Art seed is not repeatable");
            SessionState.SetBool(Key,true);SessionState.SetFloat(Key+"start",(float)EditorApplication.timeSinceStartup);
            Attach();EditorApplication.isPlaying=true;
        }
        static void CheckSurfacePlacement(JourneyArtProfile profile)
        {
            var ground=GameObject.Find("连续雪原与六条山脊");
            var colliders=new System.Collections.Generic.List<MeshCollider>();
            try
            {
                foreach(var filter in ground.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("Terrain")))
                {
                    filter.gameObject.layer=29;
                    var collider=filter.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=filter.sharedMesh;colliders.Add(collider);
                }
                Physics.SyncTransforms();int id=0,checks=0;
                for(float x=0;x<profile.worldSize.x;x+=profile.chunkSize)
                for(float z=-profile.worldSize.y*.5f;z<profile.worldSize.y*.5f;z+=profile.chunkSize,id++)
                {
                    if(id%7!=0)continue;
                    foreach(var tree in JourneyArtGeometry.Trees(profile,x,z,id).Take(3))
                    {
                        RaycastHit hit;
                        if(!Physics.Raycast(new Vector3(tree.x,500,tree.z),Vector3.down,out hit,1000,1<<29)||Mathf.Abs(hit.point.y-tree.y)>.02f)
                            throw new Exception("Tree placement differs from rendered terrain triangles");
                        checks++;
                    }
                }
                if(checks<20)throw new Exception("Too few terrain placement checks");
            }
            finally{foreach(var collider in colliders){collider.gameObject.layer=0;Object.DestroyImmediate(collider);}}
        }
        static void Attach(){EditorApplication.update-=Tick;EditorApplication.update+=Tick;Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;}
        static void Log(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)errors.Add(message);}
        static void Tick()
        {
            if(!SessionState.GetBool(Key,false))return;
            try
            {
                if(EditorApplication.timeSinceStartup-SessionState.GetFloat(Key+"start",0)>(Realtime?600:220))throw new Exception("Art review validation timeout");
                if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
                if(errors.Count>0)throw new Exception(string.Join("\n",errors));
                var p=Object.FindObjectOfType<JourneyArtPreview>();if(!p)return;
                var stream=p.streaming;
                peakCount=Math.Max(peakCount,stream.ResidentCount);peakBytes=Math.Max(peakBytes,stream.ResidentBytes);
                if(stream.ResidentCount>stream.profile.maxResidentChunks||stream.ResidentBytes>stream.profile.maxMeshMiB*1048576L)throw new Exception("Art chunk budget exceeded");
                if(stream.chunks.Any(c=>c.WantsNear&&!c.Resident&&!c.overview.enabled))throw new Exception("Missing overview while loading");
                if(stage==0){CaptureSites(p);p.paused=true;p.Seek(.1f);p.view=JourneyArtView.Ground;p.ApplyView();stage=1;frames=0;}
                else if(stage==1&&++frames>30&&stream.Loads>0&&!stream.Loading)
                {
                    Capture(p,"ground.png");p.view=JourneyArtView.Map;p.ApplyView();Capture(p,"near-map.png");
                    var point=p.detailFocus.position;p.view=JourneyArtView.Overview;p.ApplyView();Capture(p,"overview.png");
                    if(p.detailFocus.position!=point)throw new Exception("Zoom changed world position");
                    p.view=JourneyArtView.Ground;p.Seek(0);p.previewMultiplier=Realtime?1:8;p.paused=false;started=EditorApplication.timeSinceStartup;stage=2;
                }
                else if(stage==2)
                {
                    if(EditorApplication.timeSinceStartup-started>5){tickTimes.Add(stream.LastTickMilliseconds);warmUploadMax=Math.Max(warmUploadMax,stream.LastUploadStepMilliseconds);}
                    if(p.Distance/p.Length>(captures+1)*.25f&&captures<3){Capture(p,"journey-"+captures+".png");captures++;}
                    if(p.Finished)
                    {
                        if(stream.Loads<6)throw new Exception("Traversal did not exercise enough chunks");
                        p.paused=true;stream.enabled=false;stage=3;frames=0;
                    }
                }
                else if(stage==3&&++frames>15)
                {
                    if(stream.ResidentCount!=0||Resources.FindObjectsOfTypeAll<Mesh>().Any(m=>m.name.StartsWith("林区 ")&&m.name.EndsWith(" loaded")))throw new Exception("Review leaked dynamic meshes");
                    Finish(null,$"Art study only; route is NOT authoritative railway.\nNominalSeconds={p.NominalSeconds:F3}\nSurveyLength={p.Length:F3}\nPlaybackMultiplier={p.previewMultiplier}\nTraversalWallSeconds={EditorApplication.timeSinceStartup-started:F3}\nLoads={stream.Loads}\nReleases={stream.Releases}\nPeakResidentChunks={peakCount}\nPeakResidentPayloadBytes={peakBytes}\nPeakUploadStepMs={stream.PeakUploadStepMilliseconds:F3}\nPeakUploadStep={stream.PeakUploadStepDescription}\nWarmUploadMaxMs={warmUploadMax:F3}\nSlowUploadSteps={stream.SlowUploadSteps}\nStreamTickP95Ms={Percentile(.95):F3}\nStreamTickMaxMs={Percentile(1):F3}\nFinalOwnedMeshes=0\n");
                }
            }
            catch(Exception e){Finish(e.ToString(),"");}
        }
        static void CaptureSites(JourneyArtPreview preview)
        {
            int index=0;
            foreach(var name in new[]{"出发地尺度参照","远方聚落尺度参照"})
            {
                var town=GameObject.Find(name);var renderers=town.GetComponentsInChildren<Renderer>();
                var bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
                preview.observer.orthographic=true;preview.observer.orthographicSize=Mathf.Max(20,bounds.extents.magnitude);
                preview.observer.transform.position=bounds.center+new Vector3(20,30,-30);preview.observer.transform.LookAt(bounds.center);
                Capture(preview,"town-"+(index++)+".png");
            }
            foreach(var landmark in preview.profile.dressing.landmarks)
            {
                var target=new Vector3(landmark.position.x,preview.profile.SurfaceHeight(landmark.position.x,landmark.position.y),landmark.position.y);
                preview.observer.orthographic=true;preview.observer.orthographicSize=18;
                preview.observer.transform.position=target+new Vector3(20,18,-24);preview.observer.transform.LookAt(target+Vector3.up*3);
                Capture(preview,"landmark-"+landmark.id+".png");
            }
            preview.ApplyView();
        }
        static double Percentile(double p)
        {
            if(tickTimes.Count==0)return 0;
            var sorted=tickTimes.OrderBy(t=>t).ToArray();return sorted[Math.Min(sorted.Length-1,(int)(p*(sorted.Length-1)))];
        }
        static void Finish(string error,string detail)
        {
            SessionState.SetBool(Key,false);Directory.CreateDirectory("Library/LongJourneyFinal");
            File.WriteAllText("Library/LongJourneyFinal/verified.txt",error==null?"PASS: payloads, raycast surface placement, seeded art, duration calculation, continuous traversal (see PlaybackMultiplier), fallback, budget, view-position invariance and release.\n"+detail:error);
            EditorApplication.Exit(error==null?0:1);
        }
        static void Capture(JourneyArtPreview p,string name)
        {
            Directory.CreateDirectory("Library/LongJourneyFinal");var camera=p.observer;var target=camera.targetTexture;var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(1440,900,24);var texture=new Texture2D(1440,900,TextureFormat.RGB24,false);
            try{camera.targetTexture=rt;p.streaming.detail.Refresh();camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,1440,900),0,0);texture.Apply();File.WriteAllBytes("Library/LongJourneyFinal/"+name,texture.EncodeToPNG());}
            finally{camera.targetTexture=target;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(texture);p.streaming.detail.Refresh();}
        }
    }
}
