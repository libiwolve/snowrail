using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SnowRescueCapture
    {
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            string folder="../../美术/地区远征-旧救援点/"+plan.worldId;Directory.CreateDirectory(folder);
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var hits=plan.traces.Where(t=>t.ruleId==SnowRescueArt.Id).ToArray();
            var notes=new List<string>{plan.worldId,"count="+hits.Length};
            foreach(var hit in hits){
                var source=plan.nature.cells[hit.natureCell];
                if(source.precipitation<.3f||hit.uphillRelief<6||hit.railDistance<8||hit.railDistance>60)throw new InvalidDataException("救援点缺少坡脚积雪或铁路依据");
                var up=plan.nature.cells[hit.uphillSourceCell].position-hit.position;up.y=0;
                if(Vector3.Angle(Quaternion.Euler(0,hit.yaw,0)*Vector3.forward,up)>1)throw new InvalidDataException("标杆没有朝向同源上坡");
                if(!RegionAtlasExploration.TryCapture(world,hit.position,5,Vector2.zero,Vector2.up,1,"rescue-art",0,out var area,out string error))throw new InvalidDataException(error);
                var extra=AtlasTraceContext.Capture(world,area);var exported=extra.traces.Single(t=>t.id==hit.id);
                if(exported.uphillSourceCell!=hit.uphillSourceCell||!exported.explorationHooks.Contains("empty-stretcher"))throw new InvalidDataException("探险交接丢失现场线索");
                File.WriteAllText(folder+"/"+hit.id+"-hooks.json",JsonUtility.ToJson(extra,true));
                var roots=new List<GameObject>();
                try{
                    foreach(var region in plan.regions){
                        if(world.initialRegions.Any(r=>r.index==region.index)||hit.position.x+55<region.origin.x||hit.position.x-55>region.origin.x+plan.Width||
                            hit.position.z+55<region.origin.z||hit.position.z-55>region.origin.z+plan.Depth)continue;
                        var root=new GameObject("救援现场临时取景 "+region.id);roots.Add(root);
                        var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(region.index),world.Field,root.transform);while(build.MoveNext()){}
                    }
                    camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,hit.position,23,true);
                    RegionSceneCapture.Capture(camera,folder+"/"+hit.id+"-环境.png");
                    var focus=hit.position+Vector3.up*.6f;camera.orthographicSize=3.8f;
                    camera.transform.position=focus+Quaternion.Euler(0,hit.yaw,0)*new Vector3(5,6,-8);camera.transform.LookAt(focus);
                    RegionSceneCapture.Capture(camera,folder+"/"+hit.id+"-近处.png");
                }finally{
                    foreach(var root in roots){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }Object.DestroyImmediate(root);}
                }
                notes.Add(hit.id+" region="+hit.regionIndex+" variant="+hit.variant+" uphill="+hit.uphillRelief+" rain="+source.precipitation+" rail="+hit.railDistance);
            }
            notes.Add("Static in-world artwork; same-source terrain evidence and exploration hook export. No simulated avalanche, victim, loot or mandatory event.");
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("SNOW_RESCUE_PASS "+folder+" count="+hits.Length);
        }
    }
}
