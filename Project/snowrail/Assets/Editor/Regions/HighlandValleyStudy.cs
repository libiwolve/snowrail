using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class HighlandValleyStudy
    {
        const string Output="../../美术/地区远征-高地到河谷";
        public static void Capture(){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅供已保存世界取景。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var p=world.profile;var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var view=Object.FindObjectOfType<RegionAtlasView>();var notes=new List<string>{plan.worldId,"Static authoring route samples. No train movement, travel-time test or scene save."};
            var data=world.initialRegions.ToDictionary(e=>e.index,e=>JsonUtility.FromJson<AtlasRegionData>(e.document.text));
            var temporary=new GameObject("河谷邻区取景");
            try{
                // The route crosses the north edge of the retained four regions; show the actual adjacent valley.
                data[9]=field.Generate(9);var build=RegionAtlasVisuals.Build(plan,p,data[9],field,temporary.transform);while(build.MoveNext()){}
                var edgeIds=new[]{"edge-12","edge-12","edge-12","edge-12","edge-8","edge-8","edge-8"};
                var arcs=new[]{125f,95f,65f,25f,175f,140f,100f};
                for(int i=0;i<arcs.Length;i++){
                    var edge=plan.railNetwork.edges.Single(e=>e.id==edgeIds[i]);float arc=arcs[i];var focus=AtlasRailGeometry.At(edge.points,arc);
                    plan.Coordinates(focus,out int region,out int col,out int row);var center=data[region].cells[row*plan.cellColumns+col];
                    var local=new List<RegionCell>();
                    foreach(var regionData in data.Values)foreach(var c in regionData.cells){
                        var q=plan.CellPosition(regionData.index,c.column,c.row,c.height);
                        if(AtlasTracePlanner.Horizontal(q,focus)<20)local.Add(c);
                    }
                    view.mapCamera.cullingMask&=~(1<<31);view.mapCamera.aspect=16f/9;view.mapCamera.orthographic=true;
                    view.FrameSandbox(plan,field,focus,view.nearSize,true);Shot(view.mapCamera,i+"-map");
                    var back=AtlasRailGeometry.At(edge.points,arc+.6f);var front=AtlasRailGeometry.At(edge.points,arc-.6f);
                    RegionAtlasView.WindowPose((front+back)*.5f,Quaternion.LookRotation(front-back),out var eye,out var look);
                    view.windowCamera.aspect=16f/9;view.windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));Shot(view.windowCamera,i+"-window");
                    var nature=plan.nature.cells[center.natureCell];
                    notes.Add($"sample={i} edge={edge.id} arc={arc} focus={focus:F4} region={region} nature={center.natureCell} biome={nature.biome} nearbyTrees={local.Count(c=>c.tree)} nearbyRiver={local.Count(c=>c.river)} nearbyWater={local.Count(c=>c.water)}");
                }
                File.WriteAllLines(Output+"/capture.txt",notes);Debug.Log("HIGHLAND_VALLEY_CAPTURED "+string.Join("; ",notes));
            }finally{
                foreach(var owner in temporary.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
                }Object.DestroyImmediate(temporary);
            }
        }
        public static void CaptureEast(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作。");
            const string folder="../../美术/地区远征-东侧越岭";
            CurrentSandbox.Open();Directory.CreateDirectory(folder);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var line=AtlasNetworkJunctions.Edge(plan.railNetwork,plan.railNetwork.edges.Single(e=>e.id=="edge-25"));
            var arcs=new[]{0f,55f,110f,150f,195f,250f,310f};
            var view=Object.FindObjectOfType<RegionAtlasView>();var cam=view.mapCamera;
            cam.orthographic=true;cam.aspect=16f/9;cam.cullingMask&=~(1<<31);
            var frames=arcs.Select(a=>AtlasRailGeometry.At(line,a)).ToArray();
            var centers=frames.Select(f=>view.FrameSandbox(plan,field,f,view.nearSize,true)).ToArray();
            var data=new Dictionary<int,AtlasRegionData>();var root=new GameObject("东侧越岭临时取景");
            var notes=new List<string>{plan.worldId,"Static full-knowledge capture; no train movement or scene save.","edge-25 trimmed navigation line length="+RegionAtlasPlan.Length(line)};
            try{
                foreach(var region in plan.regions){
                    if(!centers.Any(c=>c.x+70>=region.origin.x&&c.x-70<=region.origin.x+plan.Width&&c.z+70>=region.origin.z&&c.z-70<=region.origin.z+plan.Depth))continue;
                    var saved=world.initialRegions.FirstOrDefault(r=>r.index==region.index);
                    var facts=saved!=null?JsonUtility.FromJson<AtlasRegionData>(saved.document.text):field.Generate(region.index);data.Add(region.index,facts);
                    if(saved==null){var child=new GameObject(region.id);child.transform.SetParent(root.transform,false);var build=RegionAtlasVisuals.Build(plan,p,facts,field,child.transform);while(build.MoveNext()){}
                    }
                    notes.Add("loaded="+region.id);
                }
                for(int i=0;i<frames.Length;i++){
                    var focus=frames[i];view.FrameSandbox(plan,field,focus,view.nearSize,true);
                    Take(cam,i+"-map");
                    var front=AtlasRailGeometry.At(line,arcs[i]+.6f);var back=AtlasRailGeometry.At(line,Mathf.Max(0,arcs[i]-.6f));
                    RegionAtlasView.WindowPose(focus,Quaternion.LookRotation(front-back),out var eye,out var look);
                    var window=view.windowCamera;window.aspect=16f/9;window.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));Take(window,i+"-window");
                    var cells=new List<RegionCell>();var scree=0;var rocks=0;
                    foreach(var facts in data.Values)foreach(var c in facts.cells){
                        var pos=plan.CellPosition(facts.index,c.column,c.row,c.height);if(AtlasTracePlanner.Horizontal(pos,focus)>30)continue;
                        cells.Add(c);if(Array.IndexOf(p.scenery.screeBiomes,c.biome)>=0)scree++;
                        if(AtlasSceneryView.At(plan,p,facts,field,c)==AtlasAccent.RidgeStone)rocks++;
                    }
                    notes.Add($"sample={i} arc={arcs[i]} focus={focus:F4} trees={cells.Count(c=>c.tree)} water={cells.Count(c=>c.water)} screeBiome={scree} ridgeRocks={rocks} biomes="+string.Join(",",cells.GroupBy(c=>c.biome).Select(g=>g.Key+":"+g.Count())));
                }
                File.WriteAllLines(folder+"/capture.txt",notes);Debug.Log("EAST_HIGHLAND_CAPTURED");
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);}
                Object.DestroyImmediate(root);
            }
            void Take(Camera c,string name){RegionSceneCapture.Capture(c,folder+"/warmup.png");RegionSceneCapture.Capture(c,folder+"/"+name+".png");}
        }
        static void Shot(Camera camera,string name){RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+name+".png");}
    }
}
