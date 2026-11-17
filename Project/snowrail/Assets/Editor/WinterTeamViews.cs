using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Train;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools {
public static class WinterTeamViews {
    static string Output=>Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
    [MenuItem("Snowrail/开发诊断/核对桥头细线是否为阴影")]
    static void InspectBridgeShadows(){
        var scene=EditorSceneManager.GetActiveScene();
        if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
            throw new InvalidOperationException("需要已保存的主沙盘编辑场景。");
        var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        var curve=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,recipe.world.curveFile))).curves.Single();
        var spline=new TrainRailSpline(PcgBranchPresentation.Points(curve),curve.step,1,0,0,0);
        float arc=recipe.tracksideLine.spacing*45;var at=spline.PositionAt(arc);
        var forward=(spline.PositionAt(arc+1)-spline.PositionAt(arc-1)).normalized;
        var side=Vector3.Cross(Vector3.up,forward).normalized*(recipe.tracksideLine.leftSide?-1:1);
        var lights=Object.FindObjectsOfType<Light>().Select(l=>(light:l,shadows:l.shadows)).ToArray();
        var go=new GameObject("临时桥头阴影核对"){hideFlags=HideFlags.HideAndDontSave};
        var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
        var previous=Output;var path=Path.GetFullPath("../../美术/主项目集成-2026-11-13/bridge-shadow");Directory.CreateDirectory(path);
        try{
            Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",path);
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            void Shot(string name)=>Close(cam,chunks,name,at-forward*16+side*3+Vector3.up*5,at+forward*26-side*13+Vector3.up*.7f,62,null,
                c=>InspectBridgePixels(c,path));
            Shot("current");foreach(var item in lights)item.light.shadows=LightShadows.None;
            Shot("without-shadows");
        }finally{
            foreach(var item in lights)item.light.shadows=item.shadows;
            Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);
        }
        File.WriteAllText(Path.Combine(path,"capture.txt"),scene.path+"; same rail arc "+arc+"; only light shadow modes temporarily changed and restored; scene dirty="+scene.isDirty+". No saved art or lighting changes.");
    }
    static void InspectBridgePixels(Camera camera,string path){
        var method=typeof(HandleUtility).GetMethod("IntersectRayMesh",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
        if(method==null)throw new MissingMethodException("Unity editor mesh intersection unavailable");
        var meshes=Object.FindObjectsOfType<MeshFilter>().Where(f=>f.sharedMesh&&f.GetComponent<Renderer>()&&f.GetComponent<Renderer>().enabled).ToArray();
        var records=new List<string>();
        foreach(var pixel in new[]{new Vector2(755,708),new Vector2(748,672),new Vector2(680,805),new Vector2(678,749)}){
            for(int dy=-2;dy<=2;dy++){
                var ray=camera.ViewportPointToRay(new Vector3(pixel.x/1600,1-(pixel.y+dy)/900,0));
                float nearest=float.PositiveInfinity;MeshFilter found=null;RaycastHit hit=default;
                foreach(var f in meshes){
                    if(!f.GetComponent<Renderer>().bounds.IntersectRay(ray))continue;
                    object[] args={ray,f.sharedMesh,f.transform.localToWorldMatrix,null};
                    if(!(bool)method.Invoke(null,args))continue;
                    var h=(RaycastHit)args[3];if(h.distance<nearest){nearest=h.distance;hit=h;found=f;}
                }
                if(found){string name=found.name;for(var t=found.transform.parent;t;t=t.parent)name=t.name+"/"+name;
                    records.Add(pixel+" dy="+dy+" => "+name+" mesh="+found.sharedMesh.name+" at="+hit.point.ToString("F4"));}
            }
        }
        File.WriteAllLines(Path.Combine(path,"pixel-meshes.txt"),records);
    }
    public static void Run(){
        try{
            var scene=Environment.GetEnvironmentVariable("SNOWRAIL_VIEW_SCENE")??PcgWinterWorldGeneration.ScenePath;
            EditorSceneManager.OpenScene(scene); PcgSavedWorldScene.Verify(EditorSceneManager.GetActiveScene());
            Capture(scene,PcgWinterWorldGeneration.Load().tracksideLine);
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(Output,"capture-failure.txt"),e.ToString());EditorApplication.Exit(1);}
    }
    [MenuItem("Snowrail/聚落与沿线/导出当前长途沙盘实景")]
    static void CaptureCurrent(){
        var scene=EditorSceneManager.GetActiveScene();
        if(Application.isPlaying||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
            throw new InvalidOperationException("请在已保存的正常长途沙盘中导出。");
        var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
        if(!recipe||!recipe.tracksideLine)throw new InvalidOperationException("主沙盘配方缺少沿线电杆配置。");
        var output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/沿线实景");
        Directory.CreateDirectory(output);var previous=Output;
        var go=new GameObject("临时沿线取景",typeof(Camera)){hideFlags=HideFlags.HideAndDontSave};
        try{
            Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);
            var camera=go.GetComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;
            Capture(scene.path,recipe.tracksideLine,camera);
        }finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",previous);Object.DestroyImmediate(go);}
    }
    internal static void Capture(string scene,PcgTracksideLineProfile profile,Camera camera=null){
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var cam=camera?camera:Camera.main;
            var terrain=chunks.Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
            var b=terrain[0].WorldBounds;foreach(var c in terrain)b.Encapsulate(c.WorldBounds);
            var world=Object.FindObjectOfType<PcgWorldBootstrap>().world;
            var cr=JsonUtility.FromJson<RailCurveFile>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,world.curveFile))).curves.Single();
            var pts=Enumerable.Range(0,cr.p.Length/3).Select(i=>new Vector3(cr.p[i*3],cr.p[i*3+1],cr.p[i*3+2])).ToArray();
            var spline=new TrainRailSpline(pts,cr.step,1,0,0,0);
            cam.orthographic=true;cam.aspect=2f;cam.orthographicSize=Mathf.Max(b.extents.z,b.extents.x/2)*1.015f;cam.farClipPlane=6000;
            cam.transform.SetPositionAndRotation(b.center+Vector3.up*1700,Quaternion.LookRotation(Vector3.down,Vector3.forward));
            Save(cam,"world",2400,1200);
            var route=pts.Where((v,i)=>i%6==0||i==pts.Length-1).Select(v=>cam.WorldToViewportPoint(v)).Select(v=>FormattableString.Invariant($"{v.x:F6},{v.y:F6}"));
            File.WriteAllLines(Path.Combine(Output,"route.csv"),route);
            var jobs=new List<(string,Vector3,Vector3,float)>();
            for(int i=0;i<3;i++){
                float s=profile.spacing*(new[]{8,22,45}[i]);var at=spline.PositionAt(s);var fw=(spline.PositionAt(s+1)-spline.PositionAt(s-1)).normalized;
                var side=Vector3.Cross(Vector3.up,fw).normalized*(profile.leftSide?-1:1);
                var eye=at-fw*8-side*1.55f+Vector3.up*1.45f;
                jobs.Add(("line"+i,eye,at+fw*2+side*1.4f+Vector3.up*1.7f,56));
                if(i==1)jobs.Add(("rail",at-fw*2-side*1.0f+Vector3.up*.7f,at+fw*2+Vector3.up*.08f,53));
                if(camera&&i==2)jobs.Add(("bridge-bend",at-fw*16+side*3+Vector3.up*5,at+fw*26-side*13+Vector3.up*.7f,62));
            }
            jobs.Add(("edge",new Vector3(1799.68f,7.12f,480.65f),new Vector3(1798.80f,7.085f,481.26f),64));
            foreach(var j in jobs)Close(cam,chunks,j.Item1,j.Item2,j.Item3,j.Item4);
            File.WriteAllText(Path.Combine(Output,"capture.txt"),scene+"; official full terrain bounds "+b+"; rail coordinates from published curve. Editor camera study; saved scene unchanged.");
            if(Environment.GetEnvironmentVariable("SNOWRAIL_SITE_SURVEY")=="1")WinterSiteSurvey.Survey(Output);
    }
    internal static void Close(Camera cam,MapStreamChunk[] chunks,string name,Vector3 eye,Vector3 target,float fov,IReadOnlyDictionary<MapStreamChunk,MapForestFile> previewForest=null,Action<Camera> inspect=null){
        cam.orthographic=false;cam.aspect=16f/9;cam.fieldOfView=fov;cam.nearClipPlane=.04f;cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
        var batches=new List<(MapForestBatches,Transform)>();var swaps=new List<(MeshFilter,Mesh,Mesh,Renderer,Material)>();var hidden=new List<Renderer>();
        foreach(var c in chunks){
            if(c.WorldBounds.SqrDistance(eye)>50*50)continue;
            string path=Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile);
            if(c.forestInstances){var f=previewForest!=null&&previewForest.TryGetValue(c,out var fitted)?fitted:MapForestFile.Read(path,48L<<20,c.forestInstances.revision);batches.Add((new MapForestBatches(f,c.forestInstances),c.transform));c.overview.enabled=false;hidden.Add(c.overview);continue;}
            var mf=c.overview.GetComponent<MeshFilter>();using(var up=new MapMeshUpload(MapMeshFile.Read(path),c.name)){while(!up.Step()){}var m=up.Take();swaps.Add((mf,mf.sharedMesh,m,c.overview,c.overview.sharedMaterial));mf.sharedMesh=m;c.overview.sharedMaterial=c.material;}
        }
        void Draw(ScriptableRenderContext ctx,Camera c){if(c==cam)foreach(var f in batches)f.Item1.Draw(c,f.Item2);}
        RenderPipelineManager.beginCameraRendering+=Draw;
        try{inspect?.Invoke(cam);Save(cam,name,1600,900);}finally{RenderPipelineManager.beginCameraRendering-=Draw;foreach(var r in hidden)r.enabled=true;foreach(var x in swaps){x.Item1.sharedMesh=x.Item2;x.Item4.sharedMaterial=x.Item5;Object.DestroyImmediate(x.Item3);}}
    }
    internal static void Save(Camera c,string name,int w,int h){
        var rt=RenderTexture.GetTemporary(w,h,24);var prev=RenderTexture.active;var img=new Texture2D(w,h,TextureFormat.RGB24,false);try{c.aspect=(float)w/h;c.targetTexture=rt;c.Render();c.Render();RenderTexture.active=rt;img.ReadPixels(new Rect(0,0,w,h),0,0);img.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),img.EncodeToPNG());}finally{c.targetTexture=null;RenderTexture.active=prev;Object.DestroyImmediate(img);RenderTexture.ReleaseTemporary(rt);}
    }
}}
