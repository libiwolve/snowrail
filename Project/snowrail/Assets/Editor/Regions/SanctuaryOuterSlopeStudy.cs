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
    public static class SanctuaryOuterSlopeStudy
    {
        const string Output="../../美术/地区远征-桃花源外山坡";
        static string baseline;
        public static void Build(){
            baseline=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(baseline);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            world.persist=false;world.Initialize();Photos(world,"before-"+world.Plan.worldId);
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(WatershedBaseline.ProfilePath);
            p.sanctuary.outerSlopeRise=5.5f;p.sanctuary.outerSlopeRings=8;EditorUtility.SetDirty(p.sanctuary);AssetDatabase.SaveAssets();
            using(var lease=new PcgGenerationAssetLease(p))RegionAtlasScene.BuildRetained(p,WatershedBaseline.Local,Output,()=>{
                var current=Object.FindObjectOfType<RegionAtlasWorld>();current.persist=false;current.Initialize();
                Check(current);Photos(current,current.Plan.worldId);
            });
        }
        static void Photos(RegionAtlasWorld world,string name){
            string folder=Output+"/"+name;Directory.CreateDirectory(folder);
            var s=world.Plan.sanctuaries.Single();var cam=Camera.main;int mask=cam.cullingMask;
            var pos=cam.transform.position;var rot=cam.transform.rotation;float size=cam.orthographicSize;
            GameObject root=null;
            try{
                cam.cullingMask&=~(1<<31);
                if(!world.initialRegions.Any(r=>r.index==s.regionIndex)){
                    root=new GameObject("桃花源外坡取景");var build=RegionAtlasVisuals.Build(world.Plan,world.profile,world.LoadFacts(s.regionIndex),world.Field,root.transform);while(build.MoveNext()){}
                }
                RegionSceneCapture.Frame(cam,s.position,40);RegionSceneCapture.Capture(cam,folder+"/山谷与外坡.png");
                RegionSceneCapture.Frame(cam,s.position,22);RegionSceneCapture.Capture(cam,folder+"/粮谷近景.png");
            }finally{
                if(root){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
                cam.cullingMask=mask;cam.transform.SetPositionAndRotation(pos,rot);cam.orthographicSize=size;
            }
        }
        static void Check(RegionAtlasWorld world){
            var old=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(baseline)+"/Atlas.json"));
            var p=world.Plan;var a=old.sanctuaries.Single();var b=p.sanctuaries.Single();
            var prior=a.modifiedCells.Select((id,i)=>new{id,y=a.heights[i]}).ToDictionary(x=>x.id,x=>x.y);
            var heights=b.modifiedCells.Select((id,i)=>new{id,y=b.heights[i]}).ToDictionary(x=>x.id,x=>x.y);
            if(a.id!=b.id||a.position!=b.position||a.waterSource!=b.waterSource||a.entranceCell!=b.entranceCell||
                !a.roadCells.SequenceEqual(b.roadCells)||!a.interiorCells.SequenceEqual(b.interiorCells)||!a.road.SequenceEqual(b.road))
                throw new InvalidDataException("外山坡移动了粮谷或入口。");
            foreach(int id in b.roadCells.Concat(b.interiorCells))if(prior[id]!=heights[id])throw new InvalidDataException("农区或山道高度改变。");
            if(prior.Any(k=>heights[k.Key]<k.Value-.001f))throw new InvalidDataException("外山坡降低了原围山。");
            old.worldId=p.worldId;old.sanctuaries=p.sanctuaries;
            if(JsonUtility.ToJson(old)!=JsonUtility.ToJson(p))throw new InvalidDataException("外山坡改变了其他世界计划。");
            int width=p.regionColumns*p.cellColumns;
            IEnumerable<int> Neighbours(int id){int row=id/width,col=id%width,o=(row&1)-1;
                return new[]{id-1,id+1,(row-1)*width+col+o,(row-1)*width+col+o+1,(row+1)*width+col+o,(row+1)*width+col+o+1};}
            HashSet<int> Reach(bool closed){var seen=new HashSet<int>{b.centerCell};var q=new Queue<int>();q.Enqueue(b.centerCell);
                while(q.Count>0){int id=q.Dequeue();foreach(int n in Neighbours(id))
                    if((!closed||n!=b.entranceCell)&&heights.ContainsKey(n)&&Mathf.Abs(heights[id]-heights[n])<=1.5f&&seen.Add(n))q.Enqueue(n);}return seen;}
            var boundary=heights.Keys.Where(id=>Neighbours(id).Any(n=>!heights.ContainsKey(n))).ToHashSet();
            if(!Reach(false).Overlaps(boundary)||Reach(true).Overlaps(boundary))throw new InvalidDataException("窄口不能通行或存在侧向绕路。");
            var data=world.LoadFacts(b.regionIndex);int changed=0;
            foreach(var cell in data.cells){int id=(p.regions[b.regionIndex].z*p.cellRows+cell.row)*width+p.regions[b.regionIndex].x*p.cellColumns+cell.column;
                if(!heights.TryGetValue(id,out float h))continue;
                if(cell.water||Mathf.Abs(h-cell.height)>.001f)throw new InvalidDataException("保存山坡与探险地形不一致。");
                if(!prior.ContainsKey(id)||prior[id]!=h)changed++;
            }
            for(float t=2;t<90;t+=2){var ray=b.position+Vector3.up*.6f+b.sunlightDirection*t;if(world.Field.HeightAt(ray)>ray.y)throw new InvalidDataException("外坡挡住日照方向。");}
            if(!AtlasExplorationBundle.TryCapture(world,b.position,10,Vector2.zero,Vector2.up,1,"sanctuary-outer-slope",0,out var bundle,out var error))throw new InvalidDataException(error);
            string folder=Output+"/"+p.worldId;Directory.CreateDirectory(folder);File.WriteAllText(folder+"/exploration.json",bundle.ToJson(true));
            File.WriteAllText(folder+"/result.txt",$"{p.worldId}\nbaseline={baseline}\nchangedSlopeCells={changed}; originalPatch={a.modifiedCells.Length}; newPatch={b.modifiedCells.Length}; maximumEarthwork={b.maximumEarthwork}\nFarm/road/water/site preserved. Other plan facts identical. Open pass reaches boundary; closed pass cannot reach any boundary. Sun corridor and same-source detail passed.");
            Debug.Log($"SANCTUARY_OUTER_SLOPE_PASS {p.worldId} changed={changed} patch={b.modifiedCells.Length}");
        }
    }
}
