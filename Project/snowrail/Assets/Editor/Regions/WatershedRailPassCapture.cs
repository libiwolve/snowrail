using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class WatershedRailPassCapture
    {
        // Static travel views, on an actually accessible branch and at equal arc offsets.
        public static void Capture(){
            var pointer=RegionAtlasScene.Local+"/WatershedStudy/latest.txt";
            EditorSceneManager.OpenScene(File.ReadAllText(pointer).Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var p=world.Plan;var cells=p.nature.cells;var basins=new int[cells.Length];
            for(int i=0;i<cells.Length;i++){int j=i;while(cells[j].downstream>=0)j=cells[j].downstream;basins[i]=j;}
            var areas=basins.GroupBy(i=>i).ToDictionary(g=>g.Key,g=>g.Count());
            Vector3[] best=null;float arc=0,score=float.NegativeInfinity;int leg=-1,choice=-1,before=-1,after=-1;
            foreach(var l in p.legs)for(int branch=0;branch<2;branch++){
                var line=l.DriveLine(branch);float length=RegionAtlasPlan.Length(line),s=0;
                for(int i=1;i<line.Length;i++){
                    s+=Vector3.Distance(line[i-1],line[i]);if(s<36||s>length-36)continue;
                    int a=Basin(line[i-1]),b=Basin(line[i]);if(a==b||Math.Min(areas[a],areas[b])<750)continue;
                    var start=AtlasRailGeometry.At(line,s-35);var end=AtlasRailGeometry.At(line,s+35);
                    if(Basin(start)!=a||Basin(end)!=b)continue;
                    float relief=line[i].y-(start.y+end.y)*.5f;
                    if(relief<=score)continue;score=relief;best=line;arc=s;leg=l.order;choice=branch;before=a;after=b;
                }
            }
            if(best==null)throw new InvalidDataException("当前可行驶分支没有跨两个大汇水区且前后有足够行程的分水岭。");
            string folder="../../美术/地区远征-流域站线样段/"+p.worldId;var camera=Camera.main;camera.cullingMask&=~(1<<31);
            var loaded=new Dictionary<int,GameObject>();var notes=new List<string>{$"{p.worldId} leg={leg} branch={choice} stationArc={arc:F1} relief={score:F2} basins={before}:{areas[before]} -> {after}:{areas[after]}"};
            try{
                foreach(var offset in new[]{-35,0,35}){
                    var point=AtlasRailGeometry.At(best,arc+offset);
                    foreach(var r in p.regions){
                        if(world.initialRegions.Any(v=>v.index==r.index)||loaded.ContainsKey(r.index)||point.x<r.origin.x-80||point.z<r.origin.z-80||point.x>r.origin.x+p.Width+80||point.z>r.origin.z+p.Depth+80)continue;
                        var root=new GameObject(r.id);loaded.Add(r.index,root);
                        var draw=RegionAtlasVisuals.Build(p,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(draw.MoveNext()){}
                    }
                    camera.GetComponent<RegionAtlasView>().FrameSandbox(p,world.Field,point,20,true);
                    RegionSceneCapture.Capture(camera,folder+"/分水岭-"+(offset<0?"01-上坡":offset==0?"02-越岭":"03-入谷")+".png");
                    notes.Add($"offset={offset} railPoint={point} catchment={Basin(point)}");
                }
                File.WriteAllLines(folder+"/pass.txt",notes);Debug.Log("WATERSHED_PASS_VIEWS "+string.Join("; ",notes));
            }finally{foreach(var root in loaded.Values){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
            int Basin(Vector3 point)=>basins[p.nature.IndexAt(point)];
        }
    }
}
