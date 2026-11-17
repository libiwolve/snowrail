using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Persistent scene and actual rendered streaming check; static convoy pose, not a journey acceptance.</summary>
    [InitializeOnLoad]
    public static class PcgRailSurfaceReview
    {
        public const string ScenePath = "Assets/Scenes/P1RailSurfaceReviewLocal.unity";
        const string Key = "PcgRailSurfaceReview", Evidence = "Library/P1RailSurfaceReview";
        static int stage, frames, peakChunks;
        static long peakBytes;
        static double deadline;
        static Camera camera;
        static RenderTexture target;
        static MapStreamController rail;
        static MapStreamController[] streams;
        static Transform focus;

        static PcgRailSurfaceReview() { if (SessionState.GetBool(Key,false)) Attach(); }
        public static void RunExisting()
        {
            Directory.CreateDirectory(Evidence);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
                EditorSceneManager.OpenScene(ScenePath);
                var profile=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var prefab=PcgWorldRailSurface.BuildLocal(profile,out _);
                var instance=GameObject.Find("P1 Rail Surface");
                if (!instance || PrefabUtility.GetCorrespondingObjectFromSource(instance)!=prefab ||
                    Vector3.Distance(instance.transform.position,profile.world.mapSource.RootOffset)>.001f)
                    throw new InvalidOperationException("Saved rail review does not match the verified local surface.");
                SessionState.SetBool(Key,true); SessionState.SetFloat(Key+"start",(float)EditorApplication.timeSinceStartup);
                Attach(); EditorApplication.isPlaying=true;
            }
            catch(Exception error){File.WriteAllText(Evidence+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
        }
        public static void Run()
        {
            Directory.CreateDirectory(Evidence);
            try
            {
                if (!Application.isBatchMode) throw new InvalidOperationException("Use the independent validation project.");
                if (File.Exists(ScenePath)) throw new InvalidOperationException("保留已有本地巡视场景；重生成前请先备份。");
                EditorSceneManager.OpenScene(PcgWorldTerrainReview.ScenePath);
                var presentation = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath);
                var map = presentation.world.LoadMapData(); var source = presentation.world.LoadFinalRail(map);
                var curve = source.Curves[0]; var points = new Vector3[curve.p.Length/3];
                for (int i=0;i<points.Length;i++) points[i] = new Vector3(curve.p[i*3],curve.p[i*3+1]+source.RailTopOffset,curve.p[i*3+2]);
                var spline = new TrainRailSpline(points,curve.step,1,0,0,0);
                var prefab = PcgWorldRailSurface.BuildLocal(presentation,out _);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab); instance.name = "P1 Rail Surface";
                instance.transform.position = source.RootOffset;
                var config = presentation.railSurface.train;
                var convoyRoot = new GameObject("Static convoy diagnostic"); var convoy = convoyRoot.AddComponent<TrainConvoy>();
                convoy.enabled = false; convoy.bogieHalf = config.bogieHalf; convoy.followSlope = true;
                var place = typeof(TrainConvoy).GetMethod("PlaceCar",BindingFlags.Instance|BindingFlags.NonPublic);
                if (place == null) throw new InvalidOperationException("Convoy placement method changed.");
                var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/LongJourneyP1/P1Terrain.mat");
                for (int i=0;i<config.carCount;i++)
                {
                    var car = new GameObject("Car "+i).transform; car.SetParent(convoyRoot.transform,false);
                    var body = GameObject.CreatePrimitive(PrimitiveType.Cube); body.name="Body"; body.transform.SetParent(car,false);
                    body.transform.localPosition = Vector3.up*(config.floorClearance+config.height*.5f);
                    body.transform.localScale = new Vector3(config.width,config.height,config.length);
                    body.GetComponent<Renderer>().sharedMaterial = steel;
                    place.Invoke(convoy,new object[] { car,spline,360.7f-i*config.carSpacing });
                }
                Object.DestroyImmediate(convoy); // Static diagnostic only, never a second running train implementation.
                var observer = new GameObject("Rail review focus").transform; observer.position = spline.PositionAt(352);
                var view = Camera.main; view.orthographic=true; view.orthographicSize=13;
                view.transform.position = observer.position+new Vector3(0,23,-19); view.transform.LookAt(observer.position);
                foreach (var stream in Object.FindObjectsOfType<MapStreamController>())
                { stream.detail.observers=new[] {view}; stream.detail.detailFoci=new[] {observer}; }
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),ScenePath);
                SessionState.SetBool(Key,true); SessionState.SetFloat(Key+"start",(float)EditorApplication.timeSinceStartup);
                Attach(); EditorApplication.isPlaying=true;
            }
            catch(Exception error) { File.WriteAllText(Evidence+"/verified.txt","FAIL\n"+error); EditorApplication.Exit(1); }
        }
        static void Attach() { EditorApplication.update-=Tick; EditorApplication.update+=Tick; }
        static void Tick()
        {
            if (!SessionState.GetBool(Key,false)) return;
            try
            {
                if (EditorApplication.timeSinceStartup-SessionState.GetFloat(Key+"start",0)>180) throw new Exception("Rail streaming review timed out.");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                if (stage==0)
                {
                    camera=Camera.main; target=new RenderTexture(1280,720,24); target.Create(); camera.targetTexture=target;
                    focus=GameObject.Find("Rail review focus").transform;
                    rail=GameObject.Find("P1 Rail Surface").GetComponent<MapStreamController>();
                    streams=Object.FindObjectsOfType<MapStreamController>(); stage=1; deadline=EditorApplication.timeSinceStartup+50;
                }
                foreach(var stream in streams)
                {
                    if (stream.Errors>0 || stream.ResidentCount>stream.profile.maxResidentChunks || stream.ResidentBytes>stream.profile.maxMeshMiB*1024L*1024L)
                        throw new Exception("Rail/terrain stream exceeded budget or failed.");
                    foreach(var chunk in stream.chunks)
                        if(chunk.WantsNear&&!chunk.Resident&&!chunk.overview.enabled) throw new Exception("Missing overview during detail loading.");
                }
                peakChunks=Math.Max(peakChunks,rail.ResidentCount); peakBytes=Math.Max(peakBytes,rail.ResidentBytes);
                camera.Render(); frames++;
                if(stage==1)
                {
                    if(EditorApplication.timeSinceStartup>deadline) throw new Exception("Near rail/terrain did not load.");
                    if(!streams.All(s=>s.chunks.Any(c=>c.WantsNear)&&s.chunks.Where(c=>c.WantsNear).All(c=>c.Resident)))return;
                    Capture("near.png");
                    // Keep distant relief in front of the camera when widening the orthographic view.
                    camera.transform.position=focus.position+(camera.transform.position-focus.position)*(220/camera.orthographicSize);
                    camera.orthographicSize=220; stage=2; deadline=EditorApplication.timeSinceStartup+4;
                }
                else if(stage==2 && EditorApplication.timeSinceStartup>=deadline)
                {
                    if(!rail.chunks.Any(c=>c.WantsNear&&c.Resident)) throw new Exception("Zooming out removed train focus detail.");
                    Capture("zoom-focus.png");
                    foreach(var stream in streams){stream.detail.detailFoci=new Transform[0];stream.detail.observers=new Camera[0];}
                    stage=3;deadline=EditorApplication.timeSinceStartup+20;
                }
                else if(stage==3)
                {
                    if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Unused rail/terrain detail did not release.");
                    if(streams.Any(s=>s.ResidentCount!=0))return;
                    File.WriteAllText(Evidence+"/verified.txt",$"PASS: actual rendered near rail+terrain, far zoom retains train focus, overview fallback and configured budgets, all detail released after observers removed.\nFrames={frames}\nRailPeakChunks={peakChunks}\nRailPeakBytes={peakBytes}\nStatic five-car pose at s360.7; no bridge/embankment support, station integration or real-time journey acceptance.\n");
                    Finish(0);
                }
            }
            catch(Exception error){File.WriteAllText(Evidence+"/verified.txt","FAIL\n"+error);Finish(1);}
        }
        static void Capture(string name)
        {
            var previous=RenderTexture.active;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
            try { RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(Evidence+"/"+name,image.EncodeToPNG()); }
            finally { RenderTexture.active=previous;Object.DestroyImmediate(image); }
        }
        static void Finish(int code)
        {
            SessionState.SetBool(Key,false);EditorApplication.update-=Tick;
            if(camera)camera.targetTexture=null;if(target){target.Release();Object.DestroyImmediate(target);}
            EditorApplication.isPlaying=false;EditorApplication.Exit(code);
        }
    }
}
