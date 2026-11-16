using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Snowrail.Map.Regions;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class HazardApproachStudy
    {
        public const string Output="../../美术/地区远征-断路接近";
        public static void Capture(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台取景。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var paths=new Dictionary<string,AtlasNetworkRoute>();var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,p.routeRules.stopBeforeGap);
                if(route.end==AtlasNetworkEnd.Obstruction&&!paths.ContainsKey(route.hazardId))paths.Add(route.hazardId,route);
                if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();
                if(seen.Add(d.nodeId+"/"+d.incomingEdgeId))foreach(var e in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,e));
            }
            var view=Object.FindObjectOfType<RegionAtlasView>();Directory.CreateDirectory(Output);
            var notes=new List<string>{plan.worldId};
            foreach(var hazard in plan.railNetwork.hazards.Where(h=>h.kind==AtlasNetworkHazardKind.Cliff)){
                var route=paths[hazard.id];var position=AtlasRailGeometry.At(route.points,route.stopArc);
                var temporary=new List<GameObject>();
                try{
                    plan.Coordinates(position,out int ri,out _,out _);var region=plan.regions[ri];
                    foreach(var near in plan.regions.Where(r=>r.index==region.index)){
                        if(world.initialRegions.Any(e=>e.index==near.index))continue;
                        var root=new GameObject("断路取景 "+near.id);temporary.Add(root);var task=RegionAtlasVisuals.Build(plan,p,field.Generate(near.index),field,root.transform);while(task.MoveNext()){}
                    }
                    var crib=temporary.SelectMany(o=>o.GetComponentsInChildren<Transform>()).Single(o=>o.name==AtlasCliffCribView.Name).gameObject;
                    var filters=crib.GetComponentsInChildren<MeshFilter>();
                    foreach(var f in filters)foreach(var v in f.sharedMesh.vertices){
                        if(field.RailDistance(v)<1.15f)throw new InvalidDataException("木护坡侵入轨道。");
                        float nearest=RegionAtlasPlan.ClosestArc(plan.railNetwork.edges.Single(e=>e.id==hazard.edgeId).points,v);
                        if(nearest>hazard.fromArc+.1f&&nearest<hazard.toArc-.1f)throw new InvalidDataException("木护坡伸入缺口。");
                    }
                    notes.Add("all crib vertices outside track clearance and gap");
                    notes.Add(hazard.id+" woodenBeams="+(filters.Single(f=>f.name=="残存的交错木垛").sharedMesh.vertexCount/36)+" gap="+hazard.fromArc+".."+hazard.toArc);
                    var cfg=p.routeDamage;cfg.cliffCribs=false;
                    try{if(AtlasCliffCribView.Build(plan,p,hazard.regionIndex,field,temporary[0].transform)!=null)throw new InvalidDataException("关闭配置仍绘出护坡。");}
                    finally{cfg.cliffCribs=true;}
                    var front=AtlasRailGeometry.At(route.points,route.stopArc+.6f);var back=AtlasRailGeometry.At(route.points,route.stopArc-.6f);
                    var rotation=Quaternion.LookRotation(front-back);
                    for(int i=0;i<view.journey.cars.Length;i++){float arc=route.stopArc-i*view.journey.spacing;var a=AtlasRailGeometry.At(route.points,arc+.6f);var b=AtlasRailGeometry.At(route.points,arc-.6f);view.journey.cars[i].SetPositionAndRotation((a+b)*.5f,Quaternion.LookRotation(a-b));}
                    RegionAtlasView.WindowPose((front+back)*.5f,rotation,out var eye,out var look);view.windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));view.windowCamera.aspect=16f/9;
                    for(int version=0;version<2;version++){
                        crib.SetActive(version==1);string label=version==0?"before":"after";
                        RegionSceneCapture.Capture(view.windowCamera,Output+"/warm.png");
                        RegionSceneCapture.Capture(view.windowCamera,Output+"/"+label+"-window.png");
                        var down=hazard.cliffToe-hazard.position;down.y=0;down.Normalize();
                        var camera=view.mapCamera;camera.cullingMask&=~(1<<31);camera.orthographic=true;camera.orthographicSize=12;camera.aspect=16f/9;
                        camera.transform.position=hazard.position+down*22+Vector3.up*13;
                        camera.transform.LookAt(hazard.position-Vector3.up*2);
                        RegionSceneCapture.Capture(camera,Output+"/"+label+"-side.png");
                    }
                    RegionSceneCapture.Capture(view.windowCamera,Output+"/warm.png");RegionSceneCapture.Capture(view.windowCamera,Output+"/"+hazard.kind+"-window.png");
                    view.mapCamera.cullingMask&=~(1<<31);RegionSceneCapture.Frame(view.mapCamera,position,23);RegionSceneCapture.Capture(view.mapCamera,Output+"/"+hazard.kind+"-map.png");
                }finally{foreach(var root in temporary){foreach(var o in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
            }
            File.WriteAllLines(Output+"/crib.txt",notes);
            Debug.Log("HAZARD_APPROACH_CAPTURED "+plan.worldId);
        }
    }
}
