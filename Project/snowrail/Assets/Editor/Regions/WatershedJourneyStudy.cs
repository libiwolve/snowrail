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
    public static class WatershedJourneyStudy
    {
        const string Local=RegionAtlasScene.Local+"/WatershedStudy";
        const string Profile=RegionAtlasScene.Art+"/WatershedStudy/AtlasCandidate.asset";
        const string Output="../../美术/地区远征-流域站线样段";
        [MenuItem("Snowrail/沙盘/制作工具/打开流域站线样段")]
        public static void Open(){
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(File.Exists(Local+"/latest.txt"))EditorSceneManager.OpenScene(File.ReadAllText(Local+"/latest.txt").Trim());else Build();
        }
        public static void Build(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            var p=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(Profile);
            if(!p||p.nature.terrainMode!=AtlasTerrainMode.WatershedRanges)throw new InvalidOperationException("缺少连续山系候选配方。");
            using(var lease=new PcgGenerationAssetLease(p))RegionAtlasScene.BuildRetained(p,Local,Output,Capture);
        }
        static void Capture(){
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();var plan=world.Plan;
            string folder=Path.Combine(Output,plan.worldId);Directory.CreateDirectory(folder);
            var groups=plan.sites.GroupBy(s=>s.scale).Select(g=>g.Key+"="+g.Count());
            var notes=new List<string>{plan.worldId,string.Join(", ",groups),
                $"legs={plan.legs.Length} traces={plan.traces.Length} mineSidings={plan.mineSidings.Length} impacts={plan.impacts.Length} springs={plan.springs.Length} sanctuary={plan.sanctuaries.Length}"};
            var camera=Camera.main;camera.cullingMask&=~(1<<31);var loaded=new List<GameObject>();
            try{
                foreach(var region in plan.regions.Where(r=>!world.initialRegions.Any(b=>b.index==r.index))){
                    var root=new GameObject(region.id);loaded.Add(root);
                    var work=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(region.index),world.Field,root.transform);while(work.MoveNext()){}
                }
                float w=plan.regionColumns*plan.Width,d=plan.regionRows*plan.Depth;
                RegionSceneCapture.Frame(camera,new Vector3(w*.5f,8,d*.5f),Mathf.Max(w/(16f/9),d*.87f)*.57f);
                RegionSceneCapture.Capture(camera,folder+"/01-十六区站线.png");
                var mine=plan.sites.FirstOrDefault(s=>s.majorFuelDepot);
                var fish=plan.sites.Where(s=>s.livelihood=="fishing").OrderBy(s=>s.scale=="Village"?0:1).ThenBy(s=>s.waterSource<0?float.MaxValue:Vector3.Distance(s.position,plan.nature.cells[s.waterSource].position)).FirstOrDefault();
                foreach(var site in new[]{plan.sites.Single(s=>s.id==plan.legs[0].startSiteId),mine,fish}.Where(s=>s!=null).Distinct()){
                    if(site.waterSource<0||!plan.nature.cells[site.waterSource].Wet)throw new InvalidDataException("聚落缺少有效水源："+site.id);
                    RegionSceneCapture.Frame(camera,site.position+Vector3.up,site.majorFuelDepot?18:13);RegionSceneCapture.Capture(camera,folder+"/"+site.id+".png");
                    if(!AtlasExplorationBundle.TryCapture(world,site.position,6,Vector2.zero,Vector2.up,1,"watershed-study",0,out var bundle,out var error))throw new InvalidDataException(error);
                    notes.Add($"{site.name} {site.id} region={site.regionIndex} water={site.waterSource} waterDistance={AtlasTracePlanner.Horizontal(site.position,plan.nature.cells[site.waterSource].position):F1} sources={site.resourceSources.Length}");
                    File.WriteAllText(folder+"/"+site.id+".json",bundle.ToJson(true));
                }
                File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("WATERSHED_JOURNEY_STUDY "+string.Join("; ",notes));
            }finally{foreach(var root in loaded){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
        }
    }
}
