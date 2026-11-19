using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    // Compare one proposed table-side light at the same actual sites. Never save the preview.
    internal static class WinterBoardLightStudy
    {
        [MenuItem("Snowrail/开发诊断/定位林缘取景近物")]
        static void IdentifyForeground()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")throw new InvalidOperationException("需要已保存的正常场景。");
            var eye=new Vector3(1799.68f,7.12f,480.65f);var aim=new Vector3(1798.80f,7.085f,481.26f);
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var root=new GameObject("近物核对"){hideFlags=HideFlags.HideAndDontSave};
            var output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/board-light-study");
            string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");Directory.CreateDirectory(output);
            try{
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",output);var cam=root.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;
                var nearTrees=chunks.Where(c=>c.forestInstances&&c.WorldBounds.SqrDistance(eye)<=2500)
                    .SelectMany(c=>MapForestFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile),48L<<20,c.forestInstances.revision)
                    .trees.Select(t=>(id:t.cellId,root:c.transform.TransformPoint(t.position),t.height,t.palette,t.variant)))
                    .OrderBy(t=>Vector2.Distance(new Vector2(t.root.x,t.root.z),new Vector2(eye.x,eye.z))).Take(6).ToArray();
                var offset=Quaternion.LookRotation(aim-eye)*Vector3.right*1.6f;
                WinterTeamViews.Close(cam,chunks,"treeline-step-aside",eye+offset,aim+offset,64);
                foreach(var c in chunks.Where(c=>c.forestInstances))c.overview.enabled=false;
                WinterTeamViews.Close(cam,chunks.Where(c=>!c.forestInstances).ToArray(),"treeline-without-trees",eye,aim,64);
                var hitMesh=typeof(HandleUtility).GetMethod("IntersectRayMesh",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                bool Hit(Ray ray,Mesh mesh,Transform tr,out RaycastHit hit){
                    object[] args={ray,mesh,tr.localToWorldMatrix,default(RaycastHit)};
                    bool found=(bool)hitMesh.Invoke(null,args);hit=(RaycastHit)args[3];return found;
                }
                var sight=cam.ViewportPointToRay(new Vector3(.477f,.8f,0));
                var hits=new System.Collections.Generic.List<(MeshFilter filter,RaycastHit hit)>();
                foreach(var filter in Object.FindObjectsOfType<MeshFilter>()){
                    var rend=filter.GetComponent<Renderer>();if(!rend||!rend.enabled||!filter.sharedMesh||!rend.bounds.IntersectRay(sight))continue;
                    if(Hit(sight,filter.sharedMesh,filter.transform,out var h))hits.Add((filter,h));
                }
                var front=hits.OrderBy(h=>h.hit.distance).First();var line=front.filter;var poleHit=front.hit;
                var vertices=line.sharedMesh.vertices.Select(v=>line.transform.TransformPoint(v)).Where(v=>
                    new Vector2(v.x-poleHit.point.x,v.z-poleHit.point.z).sqrMagnitude<.4f*.4f).ToArray();
                float bottom=vertices.Min(v=>v.y);float? ground=null;
                var ray=new Ray(new Vector3(poleHit.point.x,500,poleHit.point.z),Vector3.down);
                foreach(var c in chunks.Where(c=>c.relativeFile.Contains("/Terrain/")&&c.WorldBounds.IntersectRay(ray))){
                    using(var upload=new MapMeshUpload(MapMeshFile.Read(Path.Combine(Application.streamingAssetsPath,"WildernessChunks",c.relativeFile)),c.name)){
                        while(!upload.Step()){}var mesh=upload.Take();
                        try{if(Hit(ray,mesh,c.transform,out var terrainHit))ground=ground.HasValue?Mathf.Max(ground.Value,terrainHit.point.y):terrainHit.point.y;}
                        finally{Object.DestroyImmediate(mesh);}
                    }
                }
                if(!ground.HasValue)throw new Exception("缺少杆底实际近景地面。");
                var lineName=line.name+" / "+AssetDatabase.GetAssetPath(line.sharedMesh);var fullEye=eye-(aim-eye).normalized*12+Vector3.up*3;
                EditorSceneManager.OpenScene(scene.path);
                var fullGo=new GameObject("杆基全景"){hideFlags=HideFlags.HideAndDontSave};try{
                    var full=fullGo.AddComponent<Camera>();full.CopyFrom(Camera.main);full.enabled=false;
                    WinterTeamViews.Close(full,Object.FindObjectsOfType<MapStreamChunk>(),"treeline-pole-context",fullEye,poleHit.point+Vector3.up*.7f,59);
                }finally{Object.DestroyImmediate(fullGo);}
                File.WriteAllText(Path.Combine(output,"pole-contact.txt"),FormattableString.Invariant(
                    $"Actual pixel hit {lineName} at {poleHit.point:F3}; pole mesh min Y {bottom:F4}; actual detail terrain at same XZ {ground.Value:F4}; base minus ground {bottom-ground.Value:F4}."));
                File.WriteAllLines(Path.Combine(output,"closest-trees.txt"),nearTrees.Select(t=>$"id={t.id} root={t.root:F4} height={t.height:F4} palette={t.palette} variant={t.variant}"));
            }finally{if(root)Object.DestroyImmediate(root);Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);EditorSceneManager.OpenScene("Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity");}
        }
        [MenuItem("Snowrail/沙盘表现/对照左上方柔光（仅取景）")]
        static void Run()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||
               scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的正常旅程主场景取景。");
            var path=scene.path;
            var light=Object.FindObjectsOfType<Light>().Single(l=>l.enabled&&l.type==LightType.Directional);
            var boot=Object.FindObjectOfType<PcgWorldBootstrap>();var chunks=Object.FindObjectsOfType<MapStreamChunk>();
            var city=boot.places.bindings.Single(b=>b.placeId=="p1-city-676916").appearance.position+boot.world.mapSource.RootOffset;
            var farm=boot.places.bindings.Single(b=>b.placeId=="p1-farm-433343").appearance.position+boot.world.mapSource.RootOffset;
            var support=Object.FindObjectOfType<PcgSandtableBase>().WorldBounds;
            var bounds=support;foreach(var c in chunks.Where(c=>c.relativeFile.Contains("/Terrain/")))bounds.Encapsulate(c.WorldBounds);
            string folder=Path.GetFullPath("../../美术/主项目集成-2026-11-13/board-light-study");
            Directory.CreateDirectory(folder);string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            var go=new GameObject("临时取景"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var cam=go.AddComponent<Camera>();cam.CopyFrom(Camera.main);cam.enabled=false;cam.farClipPlane=6000;
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",folder);
                foreach(var phase in new[]{"current","northwest"})
                {
                    if(phase=="northwest"){
                        // Incoming from board north-west (world -X,+Z), not a corner point light.
                        light.transform.rotation=Quaternion.LookRotation(new Vector3(.52f,-.83f,-.39f));
                        light.color=new Color(1,.972f,.925f);light.intensity=.88f;
                        RenderSettings.ambientMode=AmbientMode.Trilight;
                        RenderSettings.ambientSkyColor=new Color(.72f,.78f,.84f);
                        RenderSettings.ambientEquatorColor=new Color(.56f,.62f,.68f);
                        RenderSettings.ambientGroundColor=new Color(.61f,.66f,.69f);
                    }
                    cam.orthographic=true;cam.aspect=2;cam.orthographicSize=Mathf.Max(bounds.extents.z,bounds.extents.x/2)*1.04f;
                    cam.transform.SetPositionAndRotation(bounds.center+Vector3.up*1700,Quaternion.LookRotation(Vector3.down,Vector3.forward));
                    WinterTeamViews.Save(cam,phase+"-board",1800,900);
                    WinterTeamViews.Close(cam,chunks,phase+"-city",city+new Vector3(43,41,-57),city+Vector3.up*3,58);
                    WinterTeamViews.Close(cam,chunks,phase+"-farm",farm+new Vector3(48,38,-50),farm,58);
                    var eye=new Vector3(1799.68f,7.12f,480.65f);
                    WinterTeamViews.Close(cam,chunks,phase+"-treeline",eye,new Vector3(1798.80f,7.085f,481.26f),64);
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);
                Object.DestroyImmediate(go);EditorSceneManager.OpenScene(path);
            }
            File.WriteAllText(Path.Combine(folder,"capture.txt"),path+"; original scene reopened, dirty="+EditorSceneManager.GetActiveScene().isDirty+
                ". Paired actual editor views under existing light and temporary north-west diffuse key with sky/snow fill. No local sunlight, lamp prop, fog, shadows or weather added; no source or scene settings saved.");
        }
    }
}
