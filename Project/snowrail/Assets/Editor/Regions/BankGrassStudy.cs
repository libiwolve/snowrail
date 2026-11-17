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
    public static class BankGrassStudy
    {
        public const string Output="../../美术/地区远征-低河岸枯草";
        public static void Preview()=>Run(false);
        public static void Install()=>Run(true);
        static void Run(bool install){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var p=world.profile;p.Validate();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;
            var cameraPosition=camera.transform.position;var cameraRotation=camera.transform.rotation;
            float cameraSize=camera.orthographicSize,cameraAspect=camera.aspect;bool orthographic=camera.orthographic;int mask=camera.cullingMask;
            void RestoreCamera(){camera.transform.SetPositionAndRotation(cameraPosition,cameraRotation);camera.orthographicSize=cameraSize;camera.aspect=cameraAspect;camera.orthographic=orthographic;camera.cullingMask=mask;}
            camera.cullingMask&=~(1<<31);
            var notes=new List<string>{plan.worldId,install?"INSTALL":"PREVIEW"};var roots=new List<GameObject>();
            try{
                foreach(var entry in world.initialRegions){
                    if(entry.visual.transform.Find(AtlasBankGrass.Name))throw new InvalidOperationException("已有保存的枯草，不重复添加。");
                    var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                    var cells=data.cells.Where(c=>AtlasBankGrass.At(plan,p,data,field,c)).ToArray();
                    notes.Add(entry.index+" clusters="+cells.Length);if(cells.Length==0)continue;
                    var root=AtlasBankGrass.Build(plan,p,data,field,entry.visual.transform);roots.Add(root);
                    int wet=0;float buried=0;
                    foreach(var mf in root.GetComponentsInChildren<MeshFilter>())foreach(var v in mf.sharedMesh.vertices){
                        var q=mf.transform.TransformPoint(v);
                        if(!plan.Coordinates(q,out int ri,out int col,out int row)||ri!=data.index)throw new InvalidDataException("枯草越区。");
                        var c=data.cells[row*plan.cellColumns+col];if(c.water)wet++;buried=Mathf.Max(buried,c.height-q.y);
                    }
                    if(wet>0||buried>.031f)throw new InvalidDataException("枯草伸入水面或埋进相邻台地。");
                    var points=cells.Select(c=>plan.CellPosition(data.index,c.column,c.row,c.height)).ToArray();
                    var focus=points.OrderByDescending(v=>points.Count(q=>AtlasTracePlanner.Horizontal(v,q)<12)).ThenBy(v=>field.RailDistance(v)).First();
                    notes.Add(entry.index+" focus="+focus.ToString("F4")+" waterVertices="+wet+" maxBuried="+buried);
                    var chosen=cells.Single(c=>Vector3.Distance(plan.CellPosition(data.index,c.column,c.row,c.height),focus)<.01f);var nature=plan.nature.cells[chosen.natureCell];
                    notes.Add("biome="+plan.nature.biomeNames[chosen.biome]+" moisture="+nature.moisture+" slope="+nature.slope);
                    for(int k=0;k<2;k++){
                        root.SetActive(k==1);string stage=k==0?"before":"after";
                        RegionSceneCapture.Frame(camera,focus,23);if(k==0)RegionSceneCapture.Capture(camera,Output+"/warmup.png");
                        RegionSceneCapture.Capture(camera,Output+"/"+stage+"-map-"+entry.index+".png");
                        RegionSceneCapture.Frame(camera,focus,5);RegionSceneCapture.Capture(camera,Output+"/"+stage+"-bank-"+entry.index+".png");
                    }
                    if(install){
                        string folder=Path.GetDirectoryName(EditorSceneManager.GetActiveScene().path);
                        foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                            string path=folder+"/bankgrass-"+entry.index+"-"+owner.name+".asset";
                            if(File.Exists(path))throw new IOException("枯草网格已存在："+path);
                            AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,path);owner.transient=false;
                        }
                    }
                }
                RestoreCamera();
                if(install){AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("保存失败。");}
                File.WriteAllLines(Output+"/"+(install?"installed":"preview")+".txt",notes);Debug.Log("BANK_GRASS_"+(install?"INSTALLED":"PREVIEWED"));
            }finally{RestoreCamera();if(!install)foreach(var root in roots)Dispose(root);}
        }
        public static void Review(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供保存检查。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var field=new RegionAtlasField(plan,world.profile);var notes=new List<string>{plan.worldId};
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);var saved=entry.visual.transform.Find(AtlasBankGrass.Name);var temp=new GameObject("枯草源核对");
                try{
                    var fresh=AtlasBankGrass.Build(plan,world.profile,data,field,temp.transform);
                    if((saved==null)!=(fresh==null))throw new InvalidDataException("保存与源层存在性不同。");
                    if(!fresh){notes.Add(entry.index+" no clusters in source or scene");continue;}
                    foreach(var mf in fresh.GetComponentsInChildren<MeshFilter>()){
                        var original=saved.Find(mf.name).GetComponent<MeshFilter>().sharedMesh;
                        if(!AssetDatabase.Contains(original)||!original.vertices.SequenceEqual(mf.sharedMesh.vertices)||!original.triangles.SequenceEqual(mf.sharedMesh.triangles))throw new InvalidDataException("源网格与保存不同。");
                    }
                    notes.Add(entry.index+" saved meshes equal source");
                }finally{Dispose(temp);}
            }
            File.WriteAllLines(Output+"/review.txt",notes);Debug.Log("BANK_GRASS_SAVED_VERIFIED");
        }
        static void Dispose(GameObject root){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
    }
}
