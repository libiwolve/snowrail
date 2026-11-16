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
    public static class RailNetworkMineStudy
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("矿场接线仅供后台制作。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim();
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=world.profile;
            const string settings="Assets/Art/RegionAtlasV02/WatershedStudy/NetworkMineSiding.asset";
            var mineCfg=AssetDatabase.LoadAssetAtPath<AtlasMineSidingProfile>(settings);
            if(!mineCfg){mineCfg=Object.Instantiate(profile.mineSiding);mineCfg.name="NetworkMineSiding";mineCfg.joinSearchRadius=40;mineCfg.bows=new[]{2f,4f,8f,16f,24f,32f,40f};AssetDatabase.CreateAsset(mineCfg,settings);AssetDatabase.SaveAssets();}
            profile=Object.Instantiate(profile);profile.mineSiding=mineCfg;
            AtlasNetworkMineConnection.Connect(plan,profile);
            Directory.CreateDirectory(output+"/mine");File.WriteAllText(output+"/mine/probe.json",JsonUtility.ToJson(plan,true));
            Check(plan,profile,output);
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"network-mine-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("候选已存在，不覆盖。");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            var candidate=Object.Instantiate(profile);AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            var field=new RegionAtlasField(plan,candidate);var affected=world.initialRegions.Select(r=>r.index).ToArray();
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
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("矿场候选保存失败。");
                Capture(world,plan,field,output);
                File.WriteAllText(output+"/mine/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);
            }
            File.WriteAllText(output+"/mine/result.txt",plan.worldId+"\nNETWORK_MINE_PASS\nExisting yard, coal source and models retained. Physical industrial branch added to graph, choose at junction, stop at loading end and reverse actual line. No mining or inventory mechanics. Daily pointer unchanged.\n");
            Debug.Log("NETWORK_MINE_PASS "+plan.worldId);
        }
        static void Check(RegionAtlasPlan plan,RegionAtlasProfile profile,string output){
            var yard=plan.traces.Single(t=>t.ruleId=="coal-town-yard");var target=plan.railNetwork.nodes.Single(n=>n.placeId==yard.id);
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();var hazards=new HashSet<string>();bool goal=false,mine=false;int branches=0;
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                if(route.end==AtlasNetworkEnd.Destination)goal=true;
                if(route.end==AtlasNetworkEnd.Obstruction)hazards.Add(route.hazardId);
                if(route.end==AtlasNetworkEnd.Terminus&&route.endNodeId==target.id){mine=true;File.WriteAllText(output+"/mine/choices.json",JsonUtility.ToJson(new AtlasJourneyMemory{networkChoices=choices},true));}
                if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                foreach(var edge in d.options){var next=AtlasNetworkNavigation.Choose(choices,d,edge);var extension=AtlasNetworkNavigation.Build(plan.railNetwork,next,profile.routeRules.stopBeforeGap);
                    if(!extension.points.Take(route.points.Length).SequenceEqual(route.points))throw new InvalidDataException("矿场选路改变了此前轨道。");queue.Enqueue(next);branches++;}
            }
            if(!mine||!goal||hazards.Count!=plan.railNetwork.hazards.Length||plan.reports.Length!=plan.railNetwork.hazards.Length)throw new InvalidDataException("矿场接线丢失可达去向或路况记录。");
            File.WriteAllText(output+"/mine/navigation.txt",$"MINE_NETWORK_NAVIGATION_PASS states={seen.Count} choices={branches} hazards={hazards.Count}\nMine loader reachable as graph terminus, goal and all original hazards remain accessible; driven prefixes preserved.\n");
        }
        public static void RunWithClearance(){RailNetworkClearanceStudy.Inspect();Run();}
        public static void RefreshSavedAndRide(){
            string output=RailNetworkCandidate.Output(),scene=File.ReadAllText(output+"/candidate.txt").Trim(),folder=Path.GetDirectoryName(scene);
            File.Copy(scene,output+"/mine/before-neighbour-refresh.unity",true);EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,world.profile);
            var notes=new List<string>();
            using(var lease=new PcgGenerationAssetLease(world.profile)){
                foreach(var entry in world.initialRegions){
                    var data=field.Generate(entry.index);var old=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                    if(JsonUtility.ToJson(data)==JsonUtility.ToJson(old)){notes.Add("unchanged="+entry.index);continue;}
                    string facts=AssetDatabase.GetAssetPath(entry.document);File.WriteAllText(facts,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(facts);entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(facts);
                    var root=new GameObject(plan.regions[entry.index].name+" ["+plan.regions[entry.index].id+"]");root.transform.SetParent(world.transform,false);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,data,field,root.transform);while(build.MoveNext()){}
                    int i=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,AssetDatabase.GenerateUniqueAssetPath(folder+"/Meshes/refresh-"+entry.index+"-"+i+++".asset"));owner.transient=false;
                    }
                    foreach(var owner in entry.visual.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
                    Object.DestroyImmediate(entry.visual);entry.visual=root;notes.Add("updated="+entry.index);
                }
                AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());Capture(world,plan,field,output);
            }
            File.WriteAllLines(output+"/mine/initial-regions.txt",notes);RailNetworkMineRide.Run();
        }
        static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasField field,string output){
            var yard=plan.traces.Single(t=>t.ruleId=="coal-town-yard");var camera=Camera.main;camera.cullingMask&=~(1<<31);var temporary=new List<GameObject>();
            try{
                foreach(var region in plan.regions){
                    var nearest=new Vector3(Mathf.Clamp(yard.position.x,region.origin.x,region.origin.x+plan.Width),0,Mathf.Clamp(yard.position.z,region.origin.z,region.origin.z+plan.Depth));
                    if(AtlasTracePlanner.Horizontal(nearest,yard.position)>65||world.initialRegions.Any(e=>e.index==region.index))continue;
                    var temp=new GameObject("矿区相邻地区取景");temporary.Add(temp);var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(region.index),field,temp.transform);while(build.MoveNext()){}
                }
                var siding=plan.mineSidings[0];RegionSceneCapture.Frame(camera,(yard.position+siding.points[0])*.5f,34);RegionSceneCapture.Capture(camera,output+"/mine/yard-and-connection.png");
                RegionSceneCapture.Frame(camera,siding.points.Last(),12);RegionSceneCapture.Capture(camera,output+"/mine/loading-end.png");
            }finally{foreach(var temp in temporary){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
        }
    }
}
