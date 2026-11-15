using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class ForestLookoutCapture
    {
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera)
        {
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var hits=plan.traces.Where(t=>t.ruleId==ForestLookoutArt.Id).ToArray();
            if(hits.Length==0)throw new InvalidDataException("没有生成符合条件的旧瞭望塔。");
            var rule=world.profile.traces.rules.Single(r=>r.id==ForestLookoutArt.Id);
            int wood=Array.IndexOf(plan.nature.resourceIds,"wood");
            string folder="../../美术/地区远征-林区瞭望塔/"+plan.worldId;Directory.CreateDirectory(folder);
            var notes=new List<string>{plan.worldId,"count="+hits.Length};
            foreach(var hit in hits){
                var source=plan.nature.cells[hit.natureCell];var site=plan.sites.Single(s=>s.id==hit.relatedSiteId);
                if(source.Wet||source.forest<rule.minimumForest||source.bed<rule.minimumAltitude||
                    source.neighbours.Count(i=>plan.nature.cells[i].bed<source.bed)<3||site.livelihood!="forestry"||wood<0||
                    hit.resourceSourceCell<0||(plan.nature.cells[hit.resourceSourceCell].resources&(1<<wood))==0)
                    throw new InvalidDataException("瞭望塔缺少林地、高地或林业生计依据。");
                if(!AtlasExplorationBundle.TryCapture(world,hit.position,5,Vector2.zero,Vector2.up,1,"forest-lookout",0,out var bundle,out string error))
                    throw new InvalidDataException(error);
                File.WriteAllText(folder+"/"+hit.id+"-context.json",bundle.ToJson(true));
                if(!RegionAtlasExploration.TryCapture(world,hit.position,5,Vector2.zero,Vector2.up,1,"forest-lookout",0,out var area,out error))throw new InvalidDataException(error);
                var exported=AtlasTraceContext.Capture(world,area).traces.Single(t=>t.id==hit.id);
                if(exported.resourceSourceCell!=hit.resourceSourceCell||exported.relatedSiteId!=site.id||!exported.explorationHooks.Contains("old-forest-index"))
                    throw new InvalidDataException("瞭望塔线索没有传给探险。");
                var roots=new List<GameObject>();
                try{
                    foreach(var r in plan.regions){
                        if(world.initialRegions.Any(v=>v.index==r.index)||hit.position.x+50<r.origin.x||hit.position.x-50>r.origin.x+plan.Width||
                            hit.position.z+50<r.origin.z||hit.position.z-50>r.origin.z+plan.Depth)continue;
                        var root=new GameObject("瞭望塔取景 "+r.id);roots.Add(root);
                        var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(build.MoveNext()){}
                    }
                    camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,hit.position+Vector3.up*2,23,true);
                    RegionSceneCapture.Capture(camera,folder+"/"+hit.id+"-林区.png");
                    var focus=hit.position+Vector3.up*2.5f;camera.orthographic=true;camera.orthographicSize=5;
                    camera.transform.position=focus+Quaternion.Euler(0,hit.yaw,0)*new Vector3(6,5,-9);camera.transform.LookAt(focus);
                    RegionSceneCapture.Capture(camera,folder+"/"+hit.id+"-近景.png");
                }finally{foreach(var root in roots){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
                notes.Add(hit.id+" region="+hit.regionIndex+" site="+site.id+" forest="+source.forest+" altitude="+source.bed+" wood="+hit.resourceSourceCell+" rail="+hit.railDistance);
            }
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("FOREST_LOOKOUT_PASS "+string.Join("; ",notes));
        }
    }
}
