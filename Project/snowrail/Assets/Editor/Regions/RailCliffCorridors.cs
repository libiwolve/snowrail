using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;

namespace Snowrail.ArtTools.Regions
{
    // Compare real freight corridors before selecting the point where the old embankment failed.
    public static class RailCliffCorridors
    {
        [Serializable] sealed class Study {public string worldId;public AtlasCliffFreight.Option[] options;}
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台选址。");
            string folder=RailNetworkCandidate.Output();string scene=File.ReadAllText(folder+"/candidate.txt").Trim();
            string local=Path.GetDirectoryName(scene);var plan=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(local+"/Atlas.json"));
            var profile=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(local+"/Presentation.asset");
            var found=AtlasCliffFreight.Options(plan,profile);
            string path=folder+"/cliff";Directory.CreateDirectory(path);File.WriteAllText(path+"/corridors.json",JsonUtility.ToJson(new Study{worldId=plan.worldId,options=found.OrderByDescending(x=>x.drop).ToArray()}));Debug.Log("CLIFF_CORRIDORS "+found.Length);
        }
        public static void Connect(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台接线。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim(),art=output+"/cliff";
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(oldScene);var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            var old=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var options=AtlasCliffFreight.Options(old,profile);Directory.CreateDirectory(art);
            RegionAtlasPlan plan=null;AtlasNetworkHazard cliff=null;var notes=new List<string>();
            foreach(var o in options){var trial=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
                var h=AtlasCliffFreight.Connect(trial,profile,o);var report=trial.reports.FirstOrDefault(x=>x.hazardEdgeId==h.edgeId);
                if(report==null||trial.reports.Length!=trial.railNetwork.hazards.Length){notes.Add("missing advance report "+o.siteId);continue;}
                var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();var hits=new HashSet<string>();bool goal=false,mine=false;
                while(queue.Count>0){var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(trial.railNetwork,choices,profile.routeRules.stopBeforeGap);
                    if(route.end==AtlasNetworkEnd.Obstruction){hits.Add(route.hazardId);if(route.hazardId==h.id&&route.decisions.Last().selectedEdgeId==h.edgeId)File.WriteAllText(art+"/choices.json",JsonUtility.ToJson(new AtlasJourneyMemory{networkChoices=choices},true));}
                    if(route.end==AtlasNetworkEnd.Destination)goal=true;if(route.end==AtlasNetworkEnd.Terminus&&trial.railNetwork.nodes.Single(n=>n.id==route.endNodeId).placeId==trial.traces.Single(t=>t.ruleId=="coal-town-yard").id)mine=true;
                    if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();if(seen.Add(d.nodeId+"/"+d.incomingEdgeId))foreach(var id in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,id));
                }
                if(!goal||!mine||hits.Count!=trial.railNetwork.hazards.Length)continue;
                plan=trial;cliff=h;notes.Add($"{o.siteId} {o.nodeId} drop={o.drop:F2} decisionStates={seen.Count} reachableHazards={hits.Count} goal={goal} mine={mine} report={report.id}");break;
            }
            File.WriteAllLines(art+"/selection.txt",notes);if(cliff==null)throw new InvalidDataException("支线尚未满足选路和事前路况条件。");
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"cliff-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;if(Directory.Exists(folder))throw new IOException("候选已存在，不覆盖。");
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();var candidate=UnityEngine.Object.Instantiate(profile);AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string doc=folder+"/Atlas.json";File.WriteAllText(doc,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(doc);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(doc);var field=new RegionAtlasField(plan,candidate);
            foreach(var entry in world.initialRegions){
                // A new branch can alter nearby clearances and props. Rebuild only changed resident regions.
                var data=field.Generate(entry.index);var previous=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);previous.worldId=plan.worldId;
                bool changed=JsonUtility.ToJson(previous)!=JsonUtility.ToJson(data)||Furniture(old,entry.index)!=Furniture(plan,entry.index);
                string file=folder+"/"+data.regionId+".json";File.WriteAllText(file,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(file);entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(file);
                if(!changed)continue;var root=new GameObject(entry.visual.name);root.transform.SetParent(world.transform,false);var build=RegionAtlasVisuals.Build(plan,candidate,data,field,root.transform);while(build.MoveNext()){}
                int i=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/mesh-"+entry.index+"-"+i+++".asset");owner.transient=false;}
                foreach(var owner in entry.visual.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;UnityEngine.Object.DestroyImmediate(entry.visual);entry.visual=root;
            }
            AssetDatabase.SaveAssets();string scene=folder+"/Expedition.unity";if(!UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene(),scene))throw new IOException("候选未保存。");
            var temp=new GameObject("临时悬崖取景");try{
                if(!world.initialRegions.Any(r=>r.index==cliff.regionIndex)){var b=RegionAtlasVisuals.Build(plan,candidate,field.Generate(cliff.regionIndex),field,temp.transform);while(b.MoveNext()){}}
                var cam=Camera.main;cam.cullingMask&=~(1<<31);RegionSceneCapture.Frame(cam,cliff.position,19);RegionSceneCapture.Capture(cam,art+"/cliff.png");
                var down=cliff.cliffToe-cliff.position;down.y=0;down.Normalize();cam.orthographicSize=11;cam.transform.position=cliff.position+down*24+Vector3.Cross(Vector3.up,down)*11+Vector3.up*14;cam.transform.LookAt(cliff.position-Vector3.up*2);RegionSceneCapture.Capture(cam,art+"/ledge.png");
            }finally{foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;UnityEngine.Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}UnityEngine.Object.DestroyImmediate(temp);}
            File.WriteAllText(art+"/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);File.WriteAllText(art+"/result.txt",plan.worldId+"\n"+string.Join("\n",notes));Debug.Log("CLIFF_BRANCH_SAVED "+plan.worldId);
        }
        public static void ReadLocalScar(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台查看。");
            string output=RailNetworkCandidate.Output();UnityEditor.SceneManagement.EditorSceneManager.OpenScene(File.ReadAllText(output+"/candidate.txt").Trim());
            var world=UnityEngine.Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();var plan=world.Plan;
            var h=plan.railNetwork.hazards.Single(x=>x.kind==AtlasNetworkHazardKind.Cliff);var pt=h.position;pt.y=world.Field.HeightAt(pt);
            if(h.position.y-pt.y<3)throw new InvalidDataException("崖口未产生实际地形落差。");
            if(!AtlasExplorationBundle.TryCapture(world,pt,10,Vector2.zero,Vector2.up,1,"cliff-scar",0,out var bundle,out string error))throw new InvalidDataException(error);
            string json=bundle.ToJson(true);AtlasExplorationBundle.FromJson(json);if(!json.Contains("CliffEmbankmentLost"))throw new InvalidDataException("崖口缺少对应地点记录。");
            File.WriteAllText(output+"/cliff/nearby.json",json);File.WriteAllText(output+"/cliff/ground.txt",plan.worldId+"\nRail to ground at failed shelf="+(h.position.y-pt.y)+"\nExisting exploration bundle roundtrip contains the scar place.\n");Debug.Log("CLIFF_SCAR_CONTEXT_PASS");
        }
        static string Furniture(RegionAtlasPlan plan,int ri)=>string.Join("|",plan.linePoles.Where(p=>p.regionIndex==ri).Select(p=>JsonUtility.ToJson(p)).Concat(plan.turnouts.Where(t=>t.regionIndex==ri).Select(t=>JsonUtility.ToJson(t))));
    }
}
