using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class RailNetworkHazardStudy
    {
        const string Settings="Assets/Art/RegionAtlasV02/WatershedStudy/NetworkHazards.asset";
        public static void CheckSaved(){
            string output=RailNetworkCandidate.Output(),scene=File.ReadAllText(output+"/candidate.txt").Trim();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(Path.GetDirectoryName(scene)+"/Presentation.asset");profile.Validate();
            Check(plan,profile,plan.railNetwork.hazards.Where(h=>h.kind!=AtlasNetworkHazardKind.NuclearGap).ToArray());
            var seen=new System.Collections.Generic.HashSet<string>();var hit=new System.Collections.Generic.HashSet<string>();
            var queue=new System.Collections.Generic.Queue<System.Collections.Generic.List<AtlasNetworkChoice>>();queue.Enqueue(new System.Collections.Generic.List<AtlasNetworkChoice>());bool goal=false;
            while(queue.Count>0){var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                if(route.end==AtlasNetworkEnd.Obstruction){hit.Add(route.hazardId);continue;}if(route.end==AtlasNetworkEnd.Destination){goal=true;continue;}if(route.end!=AtlasNetworkEnd.Decision)continue;
                var d=route.decisions.Last();if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                foreach(string edge in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,edge));
            }
            if(!goal||!plan.railNetwork.hazards.All(h=>hit.Contains(h.id)))throw new InvalidDataException("危险分支不可实际驶入或终点不可达。");
            File.WriteAllText(output+"/hazards/navigation.txt",plan.worldId+"\nNETWORK_HAZARD_NAVIGATION_PASS reachableHazards="+hit.Count+"\nActual network routing reaches all three obstructions and still reaches goal; no play-mode repeat.\n");Debug.Log("NETWORK_HAZARD_NAVIGATION_PASS");
        }
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("灾后分支接入仅供后台制作。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim();
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();var before=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=world.profile;
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasNetworkHazardProfile>(Settings);
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasNetworkHazardProfile>();AssetDatabase.CreateAsset(cfg,Settings);}
            cfg.Validate();AssetDatabase.SaveAssets();AtlasNetworkHazardPlanner.Populate(plan,profile,cfg);
            var added=plan.railNetwork.hazards.Where(h=>!before.railNetwork.hazards.Any(old=>old.id==h.id)).ToArray();
            Directory.CreateDirectory(output+"/hazards");File.WriteAllText(output+"/hazards/probe.json",JsonUtility.ToJson(plan.railNetwork,true));
            if(!added.Any(h=>h.kind==AtlasNetworkHazardKind.CollapsedBridge)||!added.Any(h=>h.kind==AtlasNetworkHazardKind.Landslide))
                throw new InvalidDataException("当前地形未同时找到可保留主线的断桥与塌方，已保存选址草案。");
            Check(plan,profile,added);
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"network-hazards-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;if(Directory.Exists(folder))throw new IOException("候选已存在，不覆盖。");Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            var candidate=Object.Instantiate(profile);candidate.networkHazards=cfg;AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            var field=new RegionAtlasField(plan,candidate);
            var affected=added.Select(h=>h.regionIndex).Distinct().ToArray();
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
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("灾后候选保存失败。");
                var camera=Camera.main;camera.cullingMask&=~(1<<31);
                foreach(var h in added){GameObject temp=null;
                    try{if(!world.initialRegions.Any(e=>e.index==h.regionIndex)){
                            temp=new GameObject("灾后分支临时取景");var build=RegionAtlasVisuals.Build(plan,candidate,field.Generate(h.regionIndex),field,temp.transform);while(build.MoveNext()){}
                        }
                        RegionSceneCapture.Frame(camera,h.position,h.kind==AtlasNetworkHazardKind.CollapsedBridge?17:22);RegionSceneCapture.Capture(camera,output+"/hazards/"+h.kind+".png");
                    }finally{if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
                }
                File.WriteAllText(output+"/hazards/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);
            }
            File.WriteAllText(output+"/hazards/result.txt",plan.worldId+"\nNETWORK_HAZARDS_PASS\n"+string.Join("\n",added.Select(h=>$"{h.kind} {h.edgeId} region={h.regionIndex} arc={h.fromArc:F2}..{h.toArc:F2} fatalPotential={h.potentiallyFatal}"))+"\nActual terrain selection; river water preserved, rockfall has uphill source; both sides stop before obstruction; remaining goal route connected. Local region visuals saved, daily pointer unchanged. No train play-mode repeat or fatal fall implementation.\n");
            Debug.Log("NETWORK_HAZARDS_PASS "+plan.worldId);
        }
        static void Check(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasNetworkHazard[] added){
            var n=plan.railNetwork;if(!AtlasNetworkHazardPlanner.GoalReachable(n,n.hazards.Select(h=>h.edgeId)))throw new InvalidDataException("全部终点路线被切断。");
            var field=new RegionAtlasField(plan,profile);
            foreach(var h in added){
                var e=n.edges.Single(x=>x.id==h.edgeId);float length=RegionAtlasPlan.Length(e.points);
                if(h.fromArc<profile.routeRules.stopBeforeGap+10||length-h.toArc<profile.routeRules.stopBeforeGap+10)throw new InvalidDataException("阻断距岔口过近。");
                if(AtlasRailNetworkDamage.SurvivingSegments(e,n.hazards).Count()<2)throw new InvalidDataException("未保留断口两侧轨道。");
                plan.Coordinates(h.position,out int ri,out int c,out int r);
                if(h.kind==AtlasNetworkHazardKind.CollapsedBridge&&!field.Sample(ri,c,r).water)throw new InvalidDataException("断桥错误抹掉河流。");
                if(h.kind==AtlasNetworkHazardKind.Landslide&&h.uphillSource.y<=h.position.y)throw new InvalidDataException("塌方没有上坡来源。");
            }
        }
    }
}
