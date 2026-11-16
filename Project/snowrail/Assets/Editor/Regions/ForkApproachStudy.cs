using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    // Static framing along actual incoming rails; not a train ride or HUD capture.
    public static class ForkApproachStudy
    {
        public const string Output="../../美术/地区远征-岔路接近辨识";
        public static void CaptureMineFar(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部取景。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var edge=plan.railNetwork.edges.Single(e=>e.id=="edge-3-after-mine");
            var focus=AtlasRailGeometry.At(AtlasNetworkNavigation.Orient(edge,"mine-switch-coal-yard-site-n6800"),45);
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
            RegionSceneCapture.Frame(camera,focus,23);
            RegionSceneCapture.Capture(camera,Output+"/warmup.png");
            RegionSceneCapture.Capture(camera,Output+"/矿场分支-距岔口45.png");
            Debug.Log("FORK_APPROACH_FAR_RECAPTURED");
        }
        public static void Capture(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供局部取景。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var p=world.profile;var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
            var temporary=new GameObject("岔路局部取景");Directory.CreateDirectory(Output);
            RegionSceneCapture.Frame(camera,plan.turnouts[0].position,23);RegionSceneCapture.Capture(camera,Output+"/warmup.png");
            var lines=new List<string>{plan.worldId,"Static actual-rail framing; no train movement, HUD, knowledge change or save."};
            try{
                foreach(int index in new[]{6,10}){
                    var region=new GameObject(plan.regions[index].id);region.transform.SetParent(temporary.transform,false);
                    var build=RegionAtlasVisuals.Build(plan,p,field.Generate(index),field,region.transform);while(build.MoveNext()){}
                }
                var cases=new[]{new[]{"矿场分支","mine-switch-coal-yard-site-n6800","edge-3-after-mine"},new[]{"林村分岔","633931,11153,294000","edge-12"}};
                foreach(var sample in cases){
                    var t=plan.turnouts.Single(a=>a.nodeId==sample[1]);var incoming=plan.railNetwork.edges.Single(e=>e.id==sample[2]);
                    var line=AtlasNetworkNavigation.Orient(incoming,t.nodeId); // outward from the junction
                    foreach(float distance in new[]{45f,20f,8f}){
                        var focus=AtlasRailGeometry.At(line,Mathf.Min(distance,RegionAtlasPlan.Length(line)));
                        RegionSceneCapture.Frame(camera,focus,23);RegionSceneCapture.Capture(camera,Output+"/"+sample[0]+"-距岔口"+distance+".png");
                        var screen=camera.WorldToViewportPoint(t.position+Vector3.up*2);
                        lines.Add(sample[0]+" distance="+distance+" focus="+focus.ToString("F4")+" signViewport="+screen.ToString("F4"));
                    }
                    RegionSceneCapture.Frame(camera,t.position+Vector3.up,2.5f);RegionSceneCapture.Capture(camera,Output+"/"+sample[0]+"-方向牌近景.png");
                    var decision=new AtlasNetworkDecision{nodeId=t.nodeId,incomingEdgeId=incoming.id};
                    foreach(var edge in plan.railNetwork.edges.Where(e=>(e.fromNodeId==t.nodeId||e.toNodeId==t.nodeId)&&e.id!=incoming.id))
                        lines.Add(sample[0]+" option="+edge.id+" "+AtlasNetworkNavigation.Direction(plan,decision,edge.id));
                }
                File.WriteAllLines(Output+"/result.txt",lines);Debug.Log("FORK_APPROACH_CAPTURED");
            }finally{
                foreach(var owner in temporary.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                }
                Object.DestroyImmediate(temporary);
            }
        }
    }
}
