using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class GlacierRailStudy
    {
        const string Output="../../美术/地区远征-沿轨冰源";
        static bool preview;
        static readonly List<GameObject> temporary=new List<GameObject>();
        static readonly List<(MeshFilter saved,MeshFilter fresh)> pairs=new List<(MeshFilter,MeshFilter)>();
        public static void Preview(){preview=true;try{Capture();}finally{preview=false;Cleanup();}}
        static void Prepare(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasField field){
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                var root=new GameObject("冰源雪肩源对照");temporary.Add(root);
                AtlasGlacierView.Build(plan,world.profile,data,field,root.transform);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>()){
                    var old=entry.visual.transform.Find(f.name)?.GetComponent<MeshFilter>();
                    if(!old)throw new InvalidDataException("保存冰源网格缺失："+f.name);
                    if(f.name=="冰川来源 · 残留雪被")pairs.Add((old,f));
                    else{
                        if(!old.sharedMesh.vertices.SequenceEqual(f.sharedMesh.vertices)||!old.sharedMesh.triangles.SequenceEqual(f.sharedMesh.triangles))
                            throw new InvalidDataException("雪肩改变了露冰、侧面或裂纹："+f.name);
                        f.gameObject.SetActive(false);
                    }
                }
            }
        }
        static void Cleanup(){
            foreach(var root in temporary){if(!root)continue;foreach(var o in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                o.transient=false;var mesh=o.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
            }Object.DestroyImmediate(root);}temporary.Clear();pairs.Clear();
        }
        public static void Install(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,world.profile);
            if(plan.worldId!="atlas-v6-7E40A9F17DCE"||!File.Exists(Output+"/preview-capture.txt")||!File.Exists(Output+"/scene-before.unity"))
                throw new InvalidDataException("缺少当前世界预览与备份。");
            try{
                Prepare(world,plan,field);string folder=Path.GetDirectoryName(EditorSceneManager.GetActiveScene().path).Replace('\\','/');
                int i=0;
                foreach(var pair in pairs){
                    string asset=folder+"/glacier-shoulder-"+i+++".asset";if(AssetDatabase.LoadMainAssetAtPath(asset))throw new IOException("不能覆盖已有雪肩网格。");
                    var mesh=Object.Instantiate(pair.fresh.sharedMesh);AssetDatabase.CreateAsset(mesh,asset);pair.saved.sharedMesh=mesh;
                }
                Cleanup();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("场景保存失败。");
            }finally{Cleanup();}
            CurrentSandbox.Open();world=Object.FindObjectOfType<RegionAtlasWorld>();
            try{Prepare(world,plan,field);foreach(var pair in pairs){
                if(!pair.saved.sharedMesh.vertices.SequenceEqual(pair.fresh.sharedMesh.vertices)||!pair.saved.sharedMesh.triangles.SequenceEqual(pair.fresh.sharedMesh.triangles))
                    throw new InvalidDataException("重开后与源雪肩不一致。");
            }}finally{Cleanup();}
            Capture();Debug.Log("GLACIER_SHOULDERS_SAVED_AND_REOPENED");
        }
        public static void Capture(){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅供已保存场景取景。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(plan,world.profile);var view=Object.FindObjectOfType<RegionAtlasView>();
            if(preview){Prepare(world,plan,field);foreach(var pair in pairs)pair.saved.gameObject.SetActive(false);}
            var ice=new List<Vector3>();var notes=new List<string>{plan.worldId,"Static full-knowledge authoring views; no train ride, scene save or generation."};
            foreach(var region in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(region.document.text);
                var cells=data.cells.Where(c=>AtlasGlacierView.At(plan,world.profile,data,field,c)).ToArray();
                ice.AddRange(cells.Select(c=>plan.CellPosition(region.index,c.column,c.row,c.height)));
                notes.Add("region="+region.index+" iceCells="+cells.Length);
            }
            var candidates=new List<(string edge,float arc,Vector3 rail,Vector3 ice,int count,float distance)>();
            foreach(var edge in plan.railNetwork.edges){
                float length=RegionAtlasPlan.Length(edge.points);
                for(float arc=8;arc<length-8;arc+=6){
                    var p=AtlasRailGeometry.At(edge.points,arc);
                    if(!plan.Coordinates(p,out int r,out _,out _)||!world.initialRegions.Any(b=>b.index==r)||plan.InRailGap(p))continue;
                    var near=ice.OrderBy(q=>AtlasTracePlanner.Horizontal(q,p)).First();float distance=AtlasTracePlanner.Horizontal(near,p);
                    if(distance>26||distance<4)continue;int count=ice.Count(q=>AtlasTracePlanner.Horizontal(q,p)<28);
                    if(count<8)continue;candidates.Add((edge.id,arc,p,near,count,distance));
                }
            }
            var picks=new List<(string edge,float arc,Vector3 rail,Vector3 ice,int count,float distance)>();
            foreach(var c in candidates.OrderByDescending(c=>c.count).ThenBy(c=>c.distance)){
                if(picks.Any(x=>AtlasTracePlanner.Horizontal(x.rail,c.rail)<90))continue;picks.Add(c);if(picks.Count==2)break;
            }
            view.mapCamera.cullingMask&=~(1<<31);
            for(int i=0;i<picks.Count;i++){
                var c=picks[i];var edge=plan.railNetwork.edges.Single(e=>e.id==c.edge);
                foreach(float offset in new[]{-15f,0f,15f}){
                    var p=AtlasRailGeometry.At(edge.points,c.arc+offset);
                    view.mapCamera.aspect=16f/9;view.mapCamera.orthographic=true;
                    view.FrameSandbox(plan,field,p,view.nearSize,true);Shot(view.mapCamera,i+"-rail-"+offset);
                }
                RegionSceneCapture.Frame(view.mapCamera,c.ice,7);Shot(view.mapCamera,i+"-ice-close");
                var forward=AtlasRailGeometry.At(edge.points,c.arc+.6f)-AtlasRailGeometry.At(edge.points,c.arc-.6f);
                foreach(float sign in new[]{1f,-1f}){
                    RegionAtlasView.WindowPose(c.rail,Quaternion.LookRotation(forward*sign),out var eye,out var look);
                    var camera=view.windowCamera;camera.aspect=16f/9;camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));Shot(camera,i+"-window-"+sign);
                }
                notes.Add($"case={i} edge={c.edge} arc={c.arc} rail={c.rail:F5} nearestIce={c.ice:F5} distance={c.distance:F3} iceWithin28={c.count}");
            }
            File.WriteAllLines(Output+(preview?"/preview-capture.txt":"/capture.txt"),notes);Debug.Log("GLACIER_RAIL_CAPTURED "+string.Join("; ",notes));
        }
        static void Shot(Camera camera,string name){
            RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+name+".png");
        }
    }
}
