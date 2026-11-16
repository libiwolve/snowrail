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
    public static class GaugeStationCapture
    {
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var trace=plan.traces.Single(t=>t.ruleId=="confluence-gauge");
            var rule=world.profile.traces.rules.Single(r=>r.id==trace.ruleId);
            if(rule.variants.Any(v=>!AssetDatabase.GetAssetPath(v).StartsWith(GaugeStationArt.Folder+"/",StringComparison.Ordinal)))throw new InvalidDataException("新量水架未接入原规则");
            string folder="../../美术/地区远征-旧量水架/"+plan.worldId;Directory.CreateDirectory(folder);
            world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
            var roots=new List<GameObject>();
            try{
                foreach(var r in plan.regions){
                    if(world.initialRegions.Any(x=>x.index==r.index)||trace.position.x+48<r.origin.x||trace.position.x-48>r.origin.x+plan.Width||
                        trace.position.z+48<r.origin.z||trace.position.z-48>r.origin.z+plan.Depth)continue;
                    var root=new GameObject("量水架临时取景 "+r.id);roots.Add(root);
                    var task=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(task.MoveNext()){}
                }
                var model=Object.FindObjectsOfType<Transform>().Single(t=>t.name==trace.name+" ["+trace.id+"]").gameObject;
                if(!model.GetComponentsInChildren<MeshFilter>().Any(m=>m.name=="卷线与断缆"))throw new InvalidDataException("实际量水站仍为旧模型");
                RegionSceneCapture.Frame(camera,trace.position,23);RegionSceneCapture.Capture(camera,folder+"/冻河汇流处.png");
                var focus=trace.position+Vector3.up*.85f;camera.orthographicSize=3.3f;
                camera.transform.position=focus+Quaternion.Euler(0,trace.yaw,0)*new Vector3(4,3.4f,7);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,folder+"/旧量水架.png");
                model.SetActive(false);
                var old=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AtlasTraceAssets.Folder+"/ConfluenceGauge-"+trace.variant+".prefab"));
                try{old.transform.SetPositionAndRotation(trace.position,Quaternion.Euler(0,trace.yaw,0));RegionSceneCapture.Capture(camera,folder+"/之前.png");}
                finally{Object.DestroyImmediate(old);model.SetActive(true);}
                if(!RegionAtlasExploration.TryCapture(world,trace.position,10,Vector2.zero,Vector2.up,1,"gauge-art",0,out var area,out string error))throw new InvalidDataException(error);
                var extra=AtlasTraceContext.Capture(world,area);var exported=extra.traces.Single(t=>t.id==trace.id);
                if(exported.waterSourceCell!=trace.waterSourceCell||!exported.tributarySourceCells.SequenceEqual(trace.tributarySourceCells))throw new InvalidDataException("汇流来源交接发生变化");
                File.WriteAllText(folder+"/hooks.json",JsonUtility.ToJson(extra,true));
                File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+trace.id+" region="+trace.regionIndex+" variant="+trace.variant+
                    "; original dry-bank radius="+trace.radius+"; river="+trace.waterSourceCell+" tributaries="+string.Join(",",trace.tributarySourceCells)+
                    ". Source variants wired; actual static local views; no new site, reward, hydrology or journey simulation.");
                Debug.Log("GAUGE_STATION_PASS "+folder);
            }finally{
                foreach(var root in roots){
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                    }
                    Object.DestroyImmediate(root);
                }
            }
        }
    }
}
