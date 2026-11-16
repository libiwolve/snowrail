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
    public static class RailNetworkJunctionStudy
    {
        public static void InspectClearance(){
            string output=RailNetworkCandidate.Output(),scene=File.ReadAllText(output+"/candidate.txt").Trim();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(Path.GetDirectoryName(scene)+"/Presentation.asset");
            var field=new RegionAtlasField(plan,profile);var site=plan.sites.Single(s=>s.id=="site-n7436");var notes=new List<string>();
            foreach(var line in plan.RailLines())for(float arc=0;arc<RegionAtlasPlan.Length(line);arc+=.3f){
                var p=AtlasRailGeometry.At(line,arc);if(AtlasTracePlanner.Horizontal(p,site.position)>26)continue;
                if(!plan.Coordinates(p,out int ri,out int c,out int r))continue;var cell=field.Sample(ri,c,r);
                if(cell.height>p.y-.05f)notes.Add($"track={p} cell={c},{r} height={cell.height} site={cell.siteId} trace={cell.traceId} water={cell.water}");
            }
            File.WriteAllLines(output+"/junctions/clearance.txt",notes);Debug.Log("JUNCTION_CLEARANCE_POINTS "+notes.Count);
        }
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("岔口曲线接入仅供后台制作。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim();
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=world.profile;
            var config=AssetDatabase.LoadAssetAtPath<AtlasRailNetworkProfile>("Assets/Art/RegionAtlasV02/WatershedStudy/TransportNetwork.asset");
            config.junctionCurveCut=8;EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();
            AtlasNetworkJunctions.Populate(plan,config);plan.overpasses=AtlasOverpassPlanner.Select(plan,profile.overpasses);
            plan.reports=AtlasReportPlanner.Select(plan,profile);
            Directory.CreateDirectory(output+"/junctions");File.WriteAllText(output+"/junctions/probe.json",JsonUtility.ToJson(plan,true));
            Check(plan,profile,output);
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"network-junctions-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("候选已存在，不覆盖。");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            var candidate=Object.Instantiate(profile);candidate.networkLayout=config;AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            var field=new RegionAtlasField(plan,candidate);var affected=plan.regions.Select(r=>r.index).ToArray();
            using(var lease=new PcgGenerationAssetLease(candidate)){
                foreach(var entry in world.initialRegions){
                    var data=affected.Contains(entry.index)?field.Generate(entry.index):JsonUtility.FromJson<AtlasRegionData>(entry.document.text);data.worldId=plan.worldId;
                    string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                    if(!affected.Contains(entry.index))continue;
                    var root=new GameObject(plan.regions[entry.index].name+" ["+plan.regions[entry.index].id+"]");root.transform.SetParent(world.transform,false);
                    var build=RegionAtlasVisuals.Build(plan,candidate,data,field,root.transform);while(build.MoveNext()){}
                    int number=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/Meshes/"+entry.index+"-"+number+++".asset");owner.transient=false;
                    }
                    foreach(var owner in entry.visual.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
                    Object.DestroyImmediate(entry.visual);entry.visual=root;
                }
                AssetDatabase.SaveAssets();string scene=folder+"/Expedition.unity";
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("岔口候选保存失败。");
                CaptureJunctions(world,plan,candidate,field,output);
                File.WriteAllText(output+"/junctions/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);
            }
            File.WriteAllText(output+"/junctions/result.txt",plan.worldId+"\nNETWORK_JUNCTIONS_PASS junctions="+plan.railNetwork.junctions.Length+" turns="+plan.railNetwork.junctions.Sum(j=>j.turns.Length)+"\nPhysical curves shared by rails, terrain and navigation. Original edge arcs/hazards preserved. Short successive decisions expose pending choice before movement. Local scene saved; daily pointer unchanged.\n");
            Debug.Log("NETWORK_JUNCTIONS_PASS "+plan.worldId);
        }
        static void CaptureJunctions(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasProfile profile,RegionAtlasField field,string output){
            var camera=Camera.main;camera.cullingMask&=~(1<<31);
            foreach(string nodeId in new[]{"225167,10138,269500","273664,7415,186000","633931,11153,294000"}){
                var node=plan.railNetwork.nodes.Single(n=>n.id==nodeId);var temporary=new List<GameObject>();
                try{
                    foreach(var region in plan.regions){
                        var nearest=new Vector3(Mathf.Clamp(node.position.x,region.origin.x,region.origin.x+plan.Width),0,Mathf.Clamp(node.position.z,region.origin.z,region.origin.z+plan.Depth));
                        if(AtlasTracePlanner.Horizontal(nearest,node.position)>50||world.initialRegions.Any(e=>e.index==region.index))continue;
                        var temp=new GameObject("岔口临时取景 "+region.id);temporary.Add(temp);
                        var build=RegionAtlasVisuals.Build(plan,profile,field.Generate(region.index),field,temp.transform);while(build.MoveNext()){}
                    }
                    RegionSceneCapture.Frame(camera,node.position,20);RegionSceneCapture.Capture(camera,output+"/junctions/"+nodeId+".png");
                }finally{foreach(var temp in temporary){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
            }
        }
        static void Check(RegionAtlasPlan plan,RegionAtlasProfile profile,string output){
            var network=plan.railNetwork;
            foreach(var j in network.junctions){
                var edges=network.edges.Where(e=>e.fromNodeId==j.nodeId||e.toNodeId==j.nodeId).ToArray();
                if(j.turns.Length!=edges.Length*(edges.Length-1)/2)throw new InvalidDataException("圆滑岔口删除了原有选路方向。");
                foreach(var turn in j.turns){
                    foreach(var reverse in new[]{false,true}){
                        var a=network.edges.Single(e=>e.id==(reverse?turn.secondEdgeId:turn.firstEdgeId));
                        var b=network.edges.Single(e=>e.id==(reverse?turn.firstEdgeId:turn.secondEdgeId));
                        var curve=AtlasNetworkJunctions.Turn(network,j.nodeId,a.id,b.id);
                        var first=AtlasNetworkJunctions.Edge(network,a);if(a.fromNodeId==j.nodeId)Array.Reverse(first);
                        var second=AtlasNetworkJunctions.Edge(network,b);if(b.toNodeId==j.nodeId)Array.Reverse(second);
                        if(Vector3.Distance(first.Last(),curve[0])>.002f||Vector3.Distance(second[0],curve.Last())>.002f)throw new InvalidDataException("岔口曲线断缝。");
                        if(Vector3.Angle(first.Last()-first[first.Length-2],curve[1]-curve[0])>12||Vector3.Angle(curve.Last()-curve[curve.Length-2],second[1]-second[0])>12)throw new InvalidDataException("岔口曲线仍有端部硬折。");
                    }
                }
            }
            var seen=new HashSet<string>();var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());int branches=0,shortChoices=0;bool goal=false;var hits=new HashSet<string>();
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(network,choices,profile.routeRules.stopBeforeGap);
                if(route.end==AtlasNetworkEnd.Destination)goal=true;if(route.end==AtlasNetworkEnd.Obstruction)hits.Add(route.hazardId);
                if(route.end!=AtlasNetworkEnd.Decision)continue;
                var d=route.decisions.Last();if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                var upcoming=AtlasNetworkJunctions.Upcoming(route,route.stopArc);
                if(upcoming==null||upcoming.index!=d.index)throw new InvalidDataException("短岔口停车后无法从界面选择下一方向。");
                if(route.decisions.Length>1&&route.stopArc<route.decisions[route.decisions.Length-2].arc)shortChoices++;
                foreach(string edge in d.options){
                    var next=AtlasNetworkNavigation.Choose(choices,d,edge);var extended=AtlasNetworkNavigation.Build(network,next,profile.routeRules.stopBeforeGap);
                    if(!extended.points.Take(route.points.Length).SequenceEqual(route.points))throw new InvalidDataException("选路移动了实际轨道前缀。");
                    var restored=AtlasNetworkNavigation.Build(network,JsonUtility.FromJson<AtlasJourneyMemory>(JsonUtility.ToJson(new AtlasJourneyMemory{networkChoices=next})).networkChoices,profile.routeRules.stopBeforeGap);
                    if(!extended.points.SequenceEqual(restored.points))throw new InvalidDataException("曲线行程读档改变了轨道。");
                    queue.Enqueue(next);branches++;
                }
            }
            if(!goal||hits.Count!=network.hazards.Length)throw new InvalidDataException("圆滑改变了终点或危险分支的可达性。");
            if(plan.reports.Length!=network.hazards.Length)throw new InvalidDataException("圆滑后有路况记录丢失。");
            File.WriteAllText(output+"/junctions/navigation.txt","JUNCTION_NAVIGATION_PASS states="+seen.Count+" branches="+branches+" shortDecisionStates="+shortChoices+"\nAll turn pairs connected and tangent; selected prefix unchanged; saved route identical; goal and all hazards remain reachable.\n");
        }
    }
}
