using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class RockLayersStudy
    {
        const string Output="../../美术/地区远征-高地到河谷";
        static readonly List<GameObject> roots=new List<GameObject>();
        static readonly List<(Transform parent,MeshFilter mesh)> meshes=new List<(Transform,MeshFilter)>();
        static RegionAtlasPlan Open(out RegionAtlasWorld world){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅供当前保存世界制作。");
            CurrentSandbox.Open();world=Object.FindObjectOfType<RegionAtlasWorld>();var p=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            if(p.worldId!="atlas-v6-7E40A9F17DCE")throw new InvalidDataException("本次只处理已核对的保存世界。");return p;
        }
        static List<string> Build(RegionAtlasPlan plan,RegionAtlasWorld world){
            var field=new RegionAtlasField(plan,world.profile);
            var savedData=world.initialRegions.ToDictionary(e=>e.index,e=>JsonUtility.FromJson<AtlasRegionData>(e.document.text));
            RegionCell Sample(Vector3 point){if(!plan.Coordinates(point,out int r,out int x,out int z))throw new InvalidDataException("岩层越界。");
                return savedData.TryGetValue(r,out var data)?data.cells[z*plan.cellColumns+x]:field.Sample(r,x,z);}
            var notes=new List<string>{plan.worldId,"Only visible layer surfaces on existing tall dry hex faces; no terrain generation or height edit."};
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);var root=new GameObject("岩壁源预览");roots.Add(root);
                AtlasRockLayersView.Build(plan,world.profile,data,field,root.transform);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    if(entry.visual.transform.Find(f.name))throw new InvalidDataException("已有岩壁层，不重复安装。");
                    foreach(var v in f.sharedMesh.vertices)if(!float.IsFinite(v.y))throw new InvalidDataException("无效岩层顶点。");
                    var vertices=f.sharedMesh.vertices;var triangles=f.sharedMesh.triangles;int checkedFaces=0;
                    for(int i=0;i<triangles.Length;i+=3){
                        var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
                        var normal=Vector3.Cross(b-a,c-a).normalized;if(normal.sqrMagnitude<.5f)continue;
                        // Clipped slivers amplify world-coordinate float rounding in the cross product.
                        // Check the actual vertices against the exact vertical hex-face direction instead.
                        float angle=Mathf.Round(Mathf.Atan2(normal.z,normal.x)/(Mathf.PI/3))*(Mathf.PI/3);
                        normal=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                        if(Mathf.Abs(Vector3.Dot(b-a,normal))>.0001f||Mathf.Abs(Vector3.Dot(c-a,normal))>.0001f)
                            throw new InvalidDataException("岩层顶点偏离竖直六边崖面。");
                        var midpoint=(a+b+c)/3;var inside=Sample(midpoint-normal*.03f);var outside=Sample(midpoint+normal*.03f);
                        float low=Mathf.Min(a.y,Mathf.Min(b.y,c.y)),high=Mathf.Max(a.y,Mathf.Max(b.y,c.y));
                        if(inside.water||outside.water||inside.groundHeight-outside.groundHeight<world.profile.rockLayers.minimumFace-.001f||
                            high>inside.groundHeight-.11f||low<outside.groundHeight+.05f)throw new InvalidDataException($"岩层离开已有干地崖面：{midpoint:F6} normal={normal:F6} inside={inside.groundHeight:F6}/{inside.water} outside={outside.groundHeight:F6}/{outside.water} low={low:F6} high={high:F6} a={a:F6} b={b:F6} c={c:F6}");
                        checkedFaces++;
                    }
                    notes.Add("checkedDryFaceTriangles="+checkedFaces);
                    meshes.Add((entry.visual.transform,f));notes.Add("region="+entry.index+" mesh="+f.name+" vertices="+f.sharedMesh.vertexCount);
                }
            }return notes;
        }
        public static void Preview(){
            var plan=Open(out var world);try{
                var notes=Build(plan,world);foreach(var root in roots)root.SetActive(false);Shots(plan,"rock-before");
                foreach(var root in roots)root.SetActive(true);Shots(plan,"rock-after");
                File.WriteAllLines(Output+"/rock-preview.txt",notes);Debug.Log("ROCK_LAYERS_PREVIEWED "+string.Join("; ",notes));
            }finally{Clean();}
        }
        static void Shots(RegionAtlasPlan plan,string prefix){
            var view=Object.FindObjectOfType<RegionAtlasView>();var camera=view.mapCamera;camera.cullingMask&=~(1<<31);
            var edges=new[]{"edge-12","edge-8"};var arcs=new[]{65f,140f};
            for(int i=0;i<2;i++){
                var line=plan.railNetwork.edges.Single(e=>e.id==edges[i]).points;var p=AtlasRailGeometry.At(line,arcs[i]);
                RegionSceneCapture.Frame(camera,p,23);Shot(camera,prefix+"-"+i+"-map");
                var forward=AtlasRailGeometry.At(line,arcs[i]-.6f);var back=AtlasRailGeometry.At(line,arcs[i]+.6f);
                RegionAtlasView.WindowPose((forward+back)*.5f,Quaternion.LookRotation(forward-back),out var eye,out var look);
                view.windowCamera.aspect=16f/9;view.windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));Shot(view.windowCamera,prefix+"-"+i+"-window");
            }
            var point=new Vector3(356.8025f,12.5394f,274.1681f);camera.orthographic=true;camera.aspect=16f/9;camera.orthographicSize=6;
            camera.transform.position=point+new Vector3(-14,3,4);camera.transform.LookAt(point);Shot(camera,prefix+"-close");
        }
        static void Shot(Camera c,string name){RegionSceneCapture.Capture(c,Output+"/warmup.png");RegionSceneCapture.Capture(c,Output+"/"+name+".png");}
        static void Clean(){foreach(var root in roots){if(!root)continue;foreach(var o in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
            o.transient=false;var mesh=o.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
        }Object.DestroyImmediate(root);}roots.Clear();meshes.Clear();}
        public static void Install(){
            var plan=Open(out var world);
            if(!File.Exists(Output+"/rock-preview.txt")||!File.Exists(Output+"/scene-before.unity"))throw new InvalidDataException("先备份与预览。");
            try{
                var notes=Build(plan,world);File.WriteAllLines(Output+"/rock-surface-check.txt",notes);string folder=Path.GetDirectoryName(EditorSceneManager.GetActiveScene().path).Replace('\\','/');
                int i=0;
                foreach(var pair in meshes){
                    string asset=folder+"/rock-layer-"+i+++".asset";if(AssetDatabase.LoadMainAssetAtPath(asset))throw new IOException("不能覆盖已有岩层网格。");
                    var mesh=Object.Instantiate(pair.mesh.sharedMesh);AssetDatabase.CreateAsset(mesh,asset);
                    var obj=AtlasMesh.Attach(pair.mesh.name,pair.parent,pair.mesh.GetComponent<Renderer>().sharedMaterial,mesh);obj.GetComponent<AtlasGeneratedMeshOwner>().transient=false;
                }
                Clean();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("场景未保存。");
            }finally{Clean();}
            plan=Open(out world);var field=new RegionAtlasField(plan,world.profile);
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);var root=new GameObject("源核对");roots.Add(root);
                AtlasRockLayersView.Build(plan,world.profile,data,field,root.transform);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var old=entry.visual.transform.Find(f.name).GetComponent<MeshFilter>();
                    if(!AssetDatabase.Contains(old.sharedMesh)||!old.sharedMesh.vertices.SequenceEqual(f.sharedMesh.vertices)||
                        !old.sharedMesh.triangles.SequenceEqual(f.sharedMesh.triangles)||!old.sharedMesh.normals.SequenceEqual(f.sharedMesh.normals))
                        throw new InvalidDataException("重开后岩层与源不一致。");
                }
            }
            Clean();Shots(plan,"rock-saved");Debug.Log("ROCK_LAYERS_SAVED_REOPENED");
        }
    }
}
