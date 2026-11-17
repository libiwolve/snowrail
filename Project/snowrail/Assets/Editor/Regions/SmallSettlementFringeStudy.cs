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
    public static class SmallSettlementFringeStudy
    {
        const string Output="../../美术/地区远征-村庄自然边缘";
        static string baseline;
        public static void Build(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            baseline=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(baseline);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            world.persist=false;world.Initialize();Capture(world,"before-"+world.Plan.worldId);
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(WatershedBaseline.ProfilePath);
            string path=RegionAtlasScene.Art+"/WatershedStudy/SettlementFringe.asset";
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasSettlementFringeProfile>(path);
            if(!cfg){cfg=Object.Instantiate(p.settlementFringe);cfg.name="WatershedSettlementFringe";AssetDatabase.CreateAsset(cfg,path);}
            cfg.includeSmallSettlements=true;p.settlementFringe=cfg;EditorUtility.SetDirty(cfg);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
            using(var lease=new PcgGenerationAssetLease(p))RegionAtlasScene.BuildRetained(p,WatershedBaseline.Local,Output,()=>{
                var current=Object.FindObjectOfType<RegionAtlasWorld>();current.persist=false;current.Initialize();
                Check(current);Capture(current,current.Plan.worldId);
            });
        }
        static void Capture(RegionAtlasWorld world,string name){
            string folder=Output+"/"+name;Directory.CreateDirectory(folder);var cam=Camera.main;int mask=cam.cullingMask;
            var position=cam.transform.position;var rotation=cam.transform.rotation;float size=cam.orthographicSize;
            var previews=new List<GameObject>();var loaded=world.initialRegions.Select(r=>r.index).ToHashSet();
            try{
                cam.cullingMask&=~(1<<31);
                var p=world.Plan;var sites=p.sites.Where(s=>s.scale=="Village"||s.scale=="Dwelling")
                    .OrderBy(s=>s.id=="site-n6485"?0:s.scale=="Dwelling"?1:2).Take(3);
                foreach(var site in sites){
                    if(loaded.Add(site.regionIndex)){
                        var root=new GameObject("临时聚落取景");previews.Add(root);
                        var build=RegionAtlasVisuals.Build(p,world.profile,world.LoadFacts(site.regionIndex),world.Field,root.transform);while(build.MoveNext()){}
                    }
                    RegionSceneCapture.Frame(cam,site.position,site.scale=="Dwelling"?10:13);
                    RegionSceneCapture.Capture(cam,folder+"/"+site.id+".png");
                }
            }finally{
                foreach(var root in previews){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
                cam.cullingMask=mask;cam.transform.SetPositionAndRotation(position,rotation);cam.orthographicSize=size;
            }
        }
        static void Check(RegionAtlasWorld world){
            var old=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(baseline)+"/Atlas.json"));
            var plan=world.Plan;var oldField=new RegionAtlasField(old,world.profile);int changed=0,trees=0,corners=0;
            // New field is explicit in the saved snapshot. All other plan facts must survive unchanged.
            old.worldId=plan.worldId;old.settlementFringe.includeSmallSettlements=true;
            if(JsonUtility.ToJson(old)!=JsonUtility.ToJson(plan))throw new InvalidDataException("除小聚落收边外，生成计划发生变化。");
            old.settlementFringe.includeSmallSettlements=false;
            foreach(var block in world.initialRegions){
                var before=JsonUtility.FromJson<AtlasRegionData>(File.ReadAllText(Path.GetDirectoryName(baseline)+"/"+plan.regions[block.index].id+".json"));
                var after=world.LoadFacts(block.index);
                for(int i=0;i<after.cells.Length;i++){
                    var a=before.cells[i];var b=after.cells[i];
                    if(a.height!=b.height){if(a.water||b.water)throw new InvalidDataException("收边改变水面。");changed++;}
                    if(a.tree!=b.tree){if(a.tree||string.IsNullOrEmpty(b.siteId))throw new InvalidDataException("树木变化越出聚落。");trees++;}
                    a.height=b.height;a.groundHeight=b.groundHeight;a.tree=b.tree;
                    if(JsonUtility.ToJson(a)!=JsonUtility.ToJson(b))throw new InvalidDataException("收边改变其他细格事实。");
                }
            }
            foreach(var site in plan.sites.Where(s=>s.scale=="Village"||s.scale=="Dwelling"))
                foreach(var module in world.profile.Modules(site)){
                    var b=AtlasSettlementEdges.ModuleBounds(module);
                    for(int i=0;i<4;i++){
                        var pos=site.position+b.center+new Vector3((i%2==0?-1:1)*b.extents.x,0,(i<2?-1:1)*b.extents.z);
                        if(Mathf.Abs(oldField.HeightAt(pos)-world.Field.HeightAt(pos))>.001f)throw new InvalidDataException("小聚落模型地基发生变化："+site.id);corners++;
                    }
                }
            string folder=Output+"/"+plan.worldId;Directory.CreateDirectory(folder);
            File.WriteAllText(folder+"/result.txt",$"{plan.worldId}\nbaseline={baseline}\ninitialHeightChanges={changed}; addedTrees={trees}; protectedModuleCorners={corners}\nPlan unchanged except worldId and explicit small-settlement fringe flag. No full-trip or performance rerun.");
            Debug.Log($"SMALL_FRINGE_PASS {plan.worldId} height={changed} trees={trees} supports={corners}");
        }
    }
}
