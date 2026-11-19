using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WildernessPresentationReview
    {
        const string Folder = "Assets/Art/WildernessPresentation";
        public const string ScenePath = "Assets/Scenes/WildernessPresentationReview.unity";
        static string Evidence
        {
            get {var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-wildernessReport");return i>=0?args[i+1]:"Library/WildernessPresentation";}
        }
        static int snapshotIndex;
        sealed class Source { public string name, materialPath; public Mesh mesh; public Vector3 position; public Quaternion rotation; public Vector3 scale; public Bounds bounds; }
        static Source Copy(MeshFilter f)
        {
            var mesh=Object.Instantiate(f.sharedMesh);mesh.hideFlags=HideFlags.None;
            mesh.name="Snapshot"+snapshotIndex;
            AssetDatabase.CreateAsset(mesh,Folder+"/Snapshot"+(snapshotIndex++).ToString("D3")+".asset");
            return new Source { name=f.name, mesh=mesh, materialPath=AssetDatabase.GetAssetPath(f.GetComponent<Renderer>().sharedMaterial),
                position=f.transform.position, rotation=f.transform.rotation, scale=f.transform.lossyScale, bounds=f.GetComponent<Renderer>().bounds };
        }

        // Run in the independent review project; never rebuild the user's current sandbox.
        public static void Build()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("样段烘焙需在独立验证工程运行，主工程只打开已交付样段。");
            Directory.CreateDirectory(Folder); Directory.CreateDirectory(Evidence); AssetDatabase.Refresh();
            if (AssetDatabase.LoadAssetAtPath<MapDetailProfile>(Folder+"/ForestDetail.asset"))
                throw new InvalidOperationException("已有样段资产，请保留后使用独立输出目录重做。");
            snapshotIndex=0;
            var scene=EditorSceneManager.OpenScene(PcgLocalSandbox.LocalPath);
            var bootstrap=PcgSceneDeliveryTools.FindBootstrap(scene);
            var trees=bootstrap.GeneratedRoot.Find("[PCG树]").GetComponentsInChildren<MeshFilter>();
            var anchor=trees.Where(f=>f.sharedMesh.vertexCount>1000).OrderBy(f=>f.sharedMesh.bounds.size.y).First();
            var selected=trees.OrderBy(f=>(f.GetComponent<Renderer>().bounds.center-anchor.GetComponent<Renderer>().bounds.center).sqrMagnitude).Take(9).ToArray();
            Bounds area=selected[0].GetComponent<Renderer>().bounds;
            foreach(var f in selected) area.Encapsulate(f.GetComponent<Renderer>().bounds);
            Vector3 center=new Vector3(area.center.x,0,area.center.z);
            var forest=selected.Select(Copy).ToArray();
            var terrain=bootstrap.GeneratedRoot.Find("[PCG地形]").GetComponentsInChildren<MeshFilter>()
                .Where(f=>Overlap(f.GetComponent<Renderer>().bounds,area)).Select(Copy).ToArray();
            var world=MapDataLoader.LoadFromStreamingAssets();
            scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var profile=ScriptableObject.CreateInstance<MapDetailProfile>();
            AssetDatabase.CreateAsset(profile,Folder+"/ForestDetail.asset");
            var root=new GameObject("荒野植被远近样段");
            var controller=root.AddComponent<MapDetailController>();controller.profile=profile;
            var light=new GameObject("Sun").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.1f;light.transform.rotation=Quaternion.Euler(48,-30,0);
            RenderSettings.ambientLight=new Color(.65f,.71f,.75f);
            int asset=0;
            foreach(var source in terrain) Emit(source,root.transform,center,"Ground",ref asset);
            var patches=new List<MapDetailPatch>();
            foreach(var source in forest)
            {
                var holder=new GameObject("林区块 "+patches.Count.ToString("D2"));holder.transform.SetParent(root.transform,false);
                var near=Emit(source,holder.transform,center,"Near",ref asset);near.gameObject.layer=30;
                var patch=holder.AddComponent<MapDetailPatch>();patch.nearRenderer=near;
                var bounds=source.mesh.bounds;
                string texturePath=Folder+"/Forest"+patches.Count.ToString("D2")+".png";
                Bake(near,texturePath);
                var farMesh=GroundGrid(bounds,world);
                farMesh.name="Overview"+patches.Count.ToString("D2");
                AssetDatabase.CreateAsset(farMesh,Folder+"/Overview"+patches.Count.ToString("D2")+".asset");
                var mat=new Material(Shader.Find("Snowrail/Map Forest Overview"));mat.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                AssetDatabase.CreateAsset(mat,Folder+"/Overview"+patches.Count.ToString("D2")+".mat");
                var far=new GameObject("二维林区");far.transform.SetParent(holder.transform,false);
                far.transform.position=near.transform.position;far.transform.rotation=near.transform.rotation;far.transform.localScale=near.transform.localScale;
                far.AddComponent<MeshFilter>().sharedMesh=farMesh;var renderer=far.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;patch.farRenderer=renderer;
                patch.Show(true,true);patches.Add(patch);
            }
            controller.patches=patches.ToArray();
            var camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=65;
            camera.nearClipPlane=.1f;camera.farClipPlane=1000;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.73f,.79f,.81f);
            var target=area.center-center;camera.transform.position=target+new Vector3(0,85,-65);camera.transform.LookAt(target);
            controller.observers=new[]{camera};controller.Refresh();
            AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,ScenePath);
            ValidateAndCapture();
        }

        static bool Overlap(Bounds a,Bounds b)=>a.max.x>=b.min.x && a.min.x<=b.max.x && a.max.z>=b.min.z && a.min.z<=b.max.z;
        static MeshRenderer Emit(Source source,Transform parent,Vector3 center,string prefix,ref int index)
        {
            index++;
            var go=new GameObject(source.name);go.transform.SetParent(parent,false);go.transform.position=source.position-center;
            go.transform.rotation=source.rotation;go.transform.localScale=source.scale;
            go.AddComponent<MeshFilter>().sharedMesh=source.mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(source.materialPath);
            return renderer;
        }

        static Mesh GroundGrid(Bounds bounds,MapData map)
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            // Match the actual stepped hex surface; an interpolated grid sinks into higher cells.
            foreach(var cell in map.Cells)
            {
                if(cell.X<bounds.min.x-1||cell.X>bounds.max.x+1||cell.Z<bounds.min.z-1||cell.Z>bounds.max.z+1)continue;
                int start=vertices.Count;
                vertices.Add(new Vector3(cell.X,cell.Height+.08f,cell.Z));
                for(int corner=0;corner<6;corner++)
                {float angle=(30+corner*60)*Mathf.Deg2Rad;vertices.Add(new Vector3(cell.X+Mathf.Cos(angle)*.98f,cell.Height+.08f,cell.Z+Mathf.Sin(angle)*.98f));}
                for(int i=start;i<vertices.Count;i++)uv.Add(new Vector2((vertices[i].x-bounds.min.x)/bounds.size.x,(vertices[i].z-bounds.min.z)/bounds.size.z));
                for(int corner=0;corner<6;corner++)triangles.AddRange(new[]{start,start+1+(corner+1)%6,start+1+corner});
            }
            var mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        static void Bake(Renderer renderer,string path)
        {
            var others=Object.FindObjectsOfType<Renderer>().Where(r=>r!=renderer&&r.gameObject.layer==30&&r.enabled).ToArray();
            foreach(var other in others)other.enabled=false;
            var camera=new GameObject("Bake camera").AddComponent<Camera>();var b=renderer.bounds;
            camera.transform.position=new Vector3(b.center.x,b.max.y+20,b.center.z);camera.transform.rotation=Quaternion.Euler(90,0,0);
            camera.orthographic=true;camera.orthographicSize=b.size.z*.5f;camera.aspect=b.size.x/b.size.z;camera.cullingMask=1<<30;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.nearClipPlane=.1f;camera.farClipPlane=200;
            try { Capture(camera,path,512,Mathf.Max(64,Mathf.RoundToInt(512*b.size.z/b.size.x))); }
            finally { Object.DestroyImmediate(camera.gameObject);foreach(var other in others)other.enabled=true; }
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.alphaIsTransparency=true;importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Clamp;importer.SaveAndReimport();
        }

        public static void Open()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(ScenePath);Far();
        }
        static MapDetailController Controller()=>Object.FindObjectOfType<MapDetailController>() ?? throw new InvalidOperationException("请先打开植被远近样段。");

        public static void Near(){var c=Controller();var target=c.patches.OrderByDescending(p=>p.nearRenderer.GetComponent<MeshFilter>().sharedMesh.vertexCount).First().WorldBounds.center;View(c,target,12);}

        public static void Far(){var c=Controller();var bounds=c.patches[0].WorldBounds;foreach(var p in c.patches)bounds.Encapsulate(p.WorldBounds);View(c,bounds.center,80);}
        static void View(MapDetailController c,Vector3 target,float size){var camera=c.observers[0];camera.transform.position=target+new Vector3(0,85,-65);camera.transform.LookAt(target);camera.orthographicSize=size;c.Refresh();SceneView.RepaintAll();}

        public static void RebakeOverview()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var controller=Controller();var map=MapDataLoader.LoadFromStreamingAssets();
            for(int i=0;i<controller.patches.Length;i++)
            {
                var patch=controller.patches[i];patch.Show(true,true);Bake(patch.nearRenderer,Folder+"/Forest"+i.ToString("D2")+".png");
                var mesh=GroundGrid(patch.nearRenderer.GetComponent<MeshFilter>().sharedMesh.bounds,map);
                var target=patch.farRenderer.GetComponent<MeshFilter>().sharedMesh;
                // CopySerialized also copies the name; preserve the asset filename on every rebake.
                mesh.name=Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(target));
                EditorUtility.CopySerialized(mesh,target);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(target);
            }
            AssetDatabase.SaveAssets();ValidateAndCapture();
        }

        public static void ValidateAndCapture()
        {
            Directory.CreateDirectory(Evidence);
            var controller=Controller();var camera=controller.observers[0];
            var target=RenderTexture.GetTemporary(1280,1000,24);camera.targetTexture=target;
            var before=controller.patches.Select(p=>p.nearRenderer.transform.localToWorldMatrix).ToArray();
            try
            {
                Near();if(controller.NearCount==0)throw new Exception("Near view has no 3D patches");
                Capture(camera,Evidence+"/near.png",1280,1000);
                Far();if(controller.FarCount==0||controller.NearCount!=0)throw new Exception("Overview did not switch to 2D");
                Capture(camera,Evidence+"/far.png",1280,1000);
                var focus=new GameObject("Detail focus test");focus.transform.position=controller.patches[0].WorldBounds.center;
                controller.detailFoci=new[]{focus.transform};controller.Refresh();if(!controller.patches[0].IsNear)throw new Exception("Train focus lost detail");
                Capture(camera,Evidence+"/focus.png",1280,1000);controller.detailFoci=new Transform[0];Object.DestroyImmediate(focus);
                var second=new GameObject("Second observer test").AddComponent<Camera>();second.CopyFrom(camera);second.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);second.orthographicSize=12;
                controller.observers=new[]{camera,second};controller.Refresh();if(controller.NearCount==0)throw new Exception("Second observer lost detail");
                controller.observers=new[]{camera};Object.DestroyImmediate(second.gameObject);
                Near();camera.orthographicSize=controller.profile.referenceTreeHeight*camera.pixelHeight/30f;controller.Refresh();
                if(controller.NearCount==0)throw new Exception("Near hysteresis not retained");
                Far();camera.orthographicSize=controller.profile.referenceTreeHeight*camera.pixelHeight/30f;controller.Refresh();
                if(controller.NearCount!=0)throw new Exception("Far hysteresis not retained");
                Near();camera.orthographic=false;var look=controller.patches.OrderByDescending(p=>p.nearRenderer.GetComponent<MeshFilter>().sharedMesh.vertexCount).First().WorldBounds.center;
                camera.transform.position=look+new Vector3(0,7,-6);camera.transform.LookAt(look);controller.Refresh();
                if(controller.NearCount==0)throw new Exception("Perspective near failed");
                camera.transform.position=look+new Vector3(0,450,-350);camera.transform.LookAt(look);controller.Refresh();
                if(controller.NearCount!=0||controller.FarCount==0)throw new Exception("Perspective far failed");
                camera.transform.position=new Vector3(0,1000,0);camera.transform.rotation=Quaternion.Euler(-90,0,0);controller.Refresh();
                if(controller.NearCount+controller.FarCount!=0)throw new Exception("Out-of-view patches remain visible");
                camera.orthographic=true;
                for(int i=0;i<20;i++){Near();Far();}
                if(!before.SequenceEqual(controller.patches.Select(p=>p.nearRenderer.transform.localToWorldMatrix)))throw new Exception("LOD changed world positions");
                int near=controller.patches.Sum(p=>p.nearRenderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3),far=controller.patches.Sum(p=>p.farRenderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3);
                File.WriteAllText(Evidence+"/verified.txt","PASS: near/far, focus override, second observer, hysteresis, perspective, out-of-view culling, 20 zoom cycles keep positions.\nPatches="+controller.patches.Length+"\nNear triangles="+near+"\nFar triangles="+far+"\nRendering only; meshes remain resident; no streaming or journey timing claim.\n");
            }
            finally {camera.targetTexture=null;RenderTexture.ReleaseTemporary(target);}
            Far();EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),ScenePath);
            var deps=AssetDatabase.GetDependencies(ScenePath,true);
            if(deps.Any(p=>p.StartsWith(PcgLocalSandbox.CacheFolder)))throw new Exception("Review depends on ignored local cache");
            if(deps.Where(File.Exists).Any(p=>new FileInfo(p).Length>=100L*1024*1024))throw new Exception("Review dependency exceeds 100 MiB");
            File.WriteAllLines(Evidence+"/dependencies.txt",deps);
        }

        static void Capture(Camera camera,string path,int width,int height)
        {
            var previous=camera.targetTexture;var active=RenderTexture.active;var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            try {camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var tex=new Texture2D(width,height,TextureFormat.RGBA32,false);tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);}
            finally {camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);}
        }
    }
}
