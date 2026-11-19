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
    public static class WatershedSlopeStudy
    {
        public static void Refresh(){
            var scene=File.ReadAllText(RegionAtlasScene.Local+"/WatershedStudy/latest.txt").Trim();EditorSceneManager.OpenScene(scene);
            var w=Object.FindObjectOfType<RegionAtlasWorld>();bool persist=w.persist;w.persist=false;w.Initialize();var p=w.Plan;
            string folder="../../美术/地区远征-山坡露岩/"+p.worldId;Directory.CreateDirectory(folder);
            var cfg=w.profile.scenery;cfg.ridgeClusters=true;cfg.ridgeClusterSize=24;cfg.ridgeClusterThreshold=.55f;cfg.ridgeChance=.07f;cfg.ridgeSlope=.32f;cfg.Validate(w.profile.nature.biome.Count);
            EditorUtility.SetDirty(cfg);
            string meshFolder=Path.GetDirectoryName(scene)+"/SlopeAccents-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(meshFolder);AssetDatabase.Refresh();
            if(!File.Exists(scene+".before-slope-accents"))File.Copy(scene,scene+".before-slope-accents");
            var notes=new List<string>{p.worldId,"Saved geography unchanged; only exposed rock/snow cap meshes refreshed."};
            var cam=Camera.main;var cp=cam.transform.position;var cr=cam.transform.rotation;float cs=cam.orthographicSize;int mask=cam.cullingMask;
            cam.cullingMask&=~(1<<31);
            foreach(var block in w.initialRegions)Replace(block.visual,w.LoadFacts(block.index));
            var temporary=new List<GameObject>();var loaded=w.initialRegions.Select(r=>r.index).ToHashSet();
            try{
                for(int leg=1;leg<4;leg++){
                    var line=p.legs[leg].north;var focus=AtlasRailGeometry.At(line,RegionAtlasPlan.Length(line)*.5f);
                    foreach(var r in p.regions){if(loaded.Contains(r.index)||focus.x+100<r.origin.x||focus.z+100<r.origin.z||focus.x-100>r.origin.x+p.Width||focus.z-100>r.origin.z+p.Depth)continue;
                        var root=new GameObject("临时坡地取景");temporary.Add(root);loaded.Add(r.index);var draw=RegionAtlasVisuals.Build(p,w.profile,w.LoadFacts(r.index),w.Field,root.transform);while(draw.MoveNext()){}
                    }
                    RegionSceneCapture.Frame(cam,focus,48);RegionSceneCapture.Capture(cam,folder+"/第"+(leg+1)+"段环境.png");
                }
                var candidates=loaded.SelectMany(i=>w.LoadFacts(i).cells.Where(c=>AtlasSceneryView.At(p,w.profile,w.LoadFacts(i),w.Field,c)==AtlasAccent.RidgeStone)
                    .Select(c=>new{cell=c,region=i,pos=p.CellPosition(i,c.column,c.row,c.height)})).ToArray();
                var close=candidates.Where(c=>w.Field.RailDistance(c.pos)<22).OrderByDescending(c=>candidates.Count(n=>Vector3.Distance(n.pos,c.pos)<12)).First();
                RegionSceneCapture.Frame(cam,close.pos,20);RegionSceneCapture.Capture(cam,folder+"/坡脚露岩.png");
                foreach(var group in candidates.GroupBy(c=>c.region))notes.Add("region="+group.Key+" rockCells="+group.Count());
                notes.Add("close="+close.pos+" sourceSlope="+p.nature.cells[close.cell.natureCell].slope);
            }finally{
                foreach(var root in temporary){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
                cam.transform.SetPositionAndRotation(cp,cr);cam.orthographicSize=cs;cam.cullingMask=mask;w.persist=persist;
            }
            AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("坡地露岩保存失败。");
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("SLOPE_ACCENTS_PASS "+string.Join("; ",notes));
            void Replace(GameObject root,AtlasRegionData data){
                var temp=new GameObject("露岩替换");AtlasSceneryView.Build(p,w.profile,data,w.Field,temp.transform);
                foreach(var f in root.GetComponentsInChildren<MeshFilter>().Where(f=>Rock(f.name)).ToArray())Object.DestroyImmediate(f.gameObject);
                int n=0;foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    var mesh=owner.GetComponent<MeshFilter>().sharedMesh;
                    if(!Rock(owner.name)){owner.transient=false;Object.DestroyImmediate(mesh);Object.DestroyImmediate(owner.gameObject);continue;}
                    owner.transform.SetParent(root.transform,false);AssetDatabase.CreateAsset(mesh,meshFolder+"/"+data.index+"-"+n+++".asset");owner.transient=false;
                }Object.DestroyImmediate(temp);
            }
        }
        static bool Rock(string name)=>name=="坡地露岩"||name=="露岩积雪";
    }
}
