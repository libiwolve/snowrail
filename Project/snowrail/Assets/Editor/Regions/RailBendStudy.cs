using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // One actual-world draft. Does not change the daily source, scene, saved knowledge or pointer.
    public static class RailBendStudy
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台弯道样段。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var original=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            const string nodeId="304071,6572,143200";
            var node=plan.railNetwork.nodes.Single(n=>n.id==nodeId);var focus=node.position;
            if(!AtlasNetworkJunctions.RoundThroughStation(plan,profile.networkLayout,nodeId))throw new InvalidDataException("村站连接曲线未能生成。");
            var junction=plan.railNetwork.junctions.Single(j=>j.nodeId==nodeId);var curve=junction.turns.Single().points;
            foreach(var point in curve){
                if(!plan.Coordinates(point,out int region,out _,out _)||region!=1)throw new InvalidDataException("曲线跨出目标地区。");
                if(plan.traces.Any(t=>Flat(point,t.position)<t.radius+2.8f)||plan.linePoles.Any(p=>Flat(point,p.foot)<1.4f))throw new InvalidDataException("曲线侵入遗迹或通信杆。");
            }
            // Navigation must use this same curve without introducing a decision at the village.
            var queue=new System.Collections.Generic.Queue<System.Collections.Generic.List<AtlasNetworkChoice>>();
            queue.Enqueue(new System.Collections.Generic.List<AtlasNetworkChoice>());var seen=new System.Collections.Generic.HashSet<string>();int traversals=0;
            while(queue.Count>0){var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                var prior=AtlasNetworkNavigation.Build(original.railNetwork,choices,profile.routeRules.stopBeforeGap);
                if(route.end!=prior.end||route.hazardId!=prior.hazardId||route.endNodeId!=prior.endNodeId)throw new InvalidDataException("车站曲线改变了路线结果。");
                if(route.decisions.Any(d=>d.nodeId==nodeId))throw new InvalidDataException("普通车站新增了强制选路。");
                if(route.points.Any(p=>Vector3.Distance(p,curve[curve.Length/2])<.001f))traversals++;
                if(route.end!=AtlasNetworkEnd.Decision)continue;var decision=route.decisions.Last();
                if(!seen.Add(decision.nodeId+"/"+decision.incomingEdgeId))continue;
                foreach(var edgeId in decision.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,decision,edgeId));
            }
            if(traversals==0)throw new InvalidDataException("没有导航路线经过车站曲线。");
            string output="../../美术/地区远征-村站连接弯道";Directory.CreateDirectory(output);
            var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.aspect=16f/9;
            RegionSceneCapture.Frame(camera,focus,18);RegionSceneCapture.Capture(camera,output+"/01-before.png");
            camera.orthographicSize=10;camera.transform.SetPositionAndRotation(focus+Vector3.up*70,Quaternion.Euler(90,0,0));
            RegionSceneCapture.Capture(camera,output+"/02-before-top.png");
            // Candidate identity prevents accidental interpretation as the current saved world's facts.
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"through-station-bend-v1"))).Replace("-","").Substring(0,12);
            var initial=world.initialRegions.Single(r=>r.index==1);initial.visual.SetActive(false);
            var root=new GameObject("舒展弯道样段");try{
                var field=new RegionAtlasField(plan,profile);var data=field.Generate(1);
                var build=RegionAtlasVisuals.Build(plan,profile,data,field,root.transform);while(build.MoveNext()){}
                RegionSceneCapture.Capture(camera,output+"/03-after-top.png");
                RegionSceneCapture.Frame(camera,focus,18);RegionSceneCapture.Capture(camera,output+"/04-after.png");
                File.WriteAllText(output+"/CandidateAtlas.json",JsonUtility.ToJson(plan));File.WriteAllText(output+"/CandidateRegion.json",JsonUtility.ToJson(data));
                File.WriteAllText(output+"/result.txt",plan.worldId+"\nsource="+original.worldId+" station="+node.siteId+" node="+nodeId+" region=1 cut="+junction.cut+
                    "\nNavigation traversals using actual new curve="+traversals+". Same route outcomes and hazards; no added decision. Original full edges preserved; one connecting curve added and station railPosition follows it."+
                    "\nCandidate only. Shared geometry for terrain, rails, navigation and station access. Daily scene, source and journey unchanged. No actual convoy play run or source-generation integration yet.");
                Debug.Log("STATION_BEND_STUDY_PASS traversals="+traversals);
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}
                Object.DestroyImmediate(root);initial.visual.SetActive(true);
            }
        }
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
    }
}
