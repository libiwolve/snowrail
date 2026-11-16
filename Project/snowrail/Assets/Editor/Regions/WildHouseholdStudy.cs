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
    public static class WildHouseholdStudy
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台生成住户。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim(),photos=output+"/households";Directory.CreateDirectory(photos);
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=Object.Instantiate(world.profile);
            var settings=AssetDatabase.LoadAssetAtPath<AtlasHouseholdProfile>("Assets/Art/RegionAtlasV02/WatershedStudy/WildHouseholds.asset");profile.wildHouseholds=settings;
            var added=AtlasWildHouseholds.Populate(plan,profile);if(added.Length==0)throw new InvalidDataException("未找到符合条件的住户位置。");
            var report=new List<string>();
            foreach(var s in added){var water=plan.nature.cells[s.waterSource];float dist=AtlasLateTraceSpace.RailDistance(plan,s.position);
                if(!water.Wet||s.resourceSources.Length==0||plan.railNetwork.nodes.Any(n=>n.siteId==s.id)||dist<settings.nearRail.x-1||!plan.railNetwork.unservedSiteIds.Contains(s.id))throw new InvalidDataException("住户缺少水源、资源或离轨条件。");
                report.Add($"{s.id} {s.name} {plan.regions[s.regionIndex].id} railDistance={dist:F2} water={s.waterSource} sources={s.resourceSources.Length}");}
            File.WriteAllLines(photos+"/sites.txt",report);
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"households-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("住户候选已存在，不覆盖。");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            var candidate=Object.Instantiate(profile);candidate.wildHouseholds=settings;AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            var field=new RegionAtlasField(plan,candidate);var notes=new List<string>();
            using(var lease=new PcgGenerationAssetLease(candidate)){
                foreach(var entry in world.initialRegions){
                    var data=field.Generate(entry.index);var previous=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);previous.worldId=plan.worldId;
                    bool changed=JsonUtility.ToJson(data)!=JsonUtility.ToJson(previous)||plan.sites.Any(s=>s.inhabitedHousehold&&s.regionIndex==entry.index);
                    string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                    notes.Add(entry.index+" rebuilt="+changed);if(!changed)continue;
                    var root=new GameObject(plan.regions[entry.index].name+" ["+plan.regions[entry.index].id+"]");root.transform.SetParent(world.transform,false);
                    var build=RegionAtlasVisuals.Build(plan,candidate,data,field,root.transform);while(build.MoveNext()){}
                    int number=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/Meshes/"+entry.index+"-"+number+++".asset");owner.transient=false;
                    }
                    foreach(var owner in entry.visual.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
                    Object.DestroyImmediate(entry.visual);entry.visual=root;
                }
                AssetDatabase.SaveAssets();string scene=folder+"/Expedition.unity";
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("住户候选保存失败。");
                Capture(world,plan,field,photos,added);
                CheckNearby(world,added,photos);
                File.WriteAllText(photos+"/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);
            }
            File.WriteAllLines(photos+"/initial-regions.txt",notes);File.WriteAllText(photos+"/result.txt",plan.worldId+"\nWILD_HOUSEHOLDS_SAVED new="+added.Length+" inhabited="+plan.sites.Count(s=>s.inhabitedHousehold));Debug.Log("WILD_HOUSEHOLDS_SAVED "+plan.worldId);
        }
        static void CheckNearby(RegionAtlasWorld world,AtlasSite[] added,string photos){
            world.persist=false;world.Initialize();var lines=new List<string>();
            foreach(var s in added){
                if(!AtlasExplorationBundle.TryCapture(world,s.position,4,Vector2.zero,Vector2.up,1,"off-rail-home",0,out var bundle,out var error))throw new InvalidDataException(error);
                var places=bundle.context.Area.Places;var site=places.Single(p=>p.PlaceId==world.Plan.worldId+"/"+s.id);
                if(site.Kind!="settlement"||site.RouteConnected||site.DesignStatus!="InhabitedHouseholdInventoryUnknown")throw new InvalidDataException("住户查询未保持有人/离轨语义。");
                lines.Add(s.id+" "+site.DesignStatus+" routeConnected="+site.RouteConnected);if(s==added[0])File.WriteAllText(photos+"/example.json",bundle.ToJson(true));
            }
            File.WriteAllLines(photos+"/nearby.txt",lines);
        }
        static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasField field,string photos,AtlasSite[] added){
            var camera=Camera.main;camera.cullingMask&=~(1<<31);
            foreach(var home in added){GameObject temp=null;try{
                if(!world.initialRegions.Any(r=>r.index==home.regionIndex)){temp=new GameObject("住户现场取景");var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(home.regionIndex),field,temp.transform);while(build.MoveNext()){}}
                RegionSceneCapture.Frame(camera,home.position,7);RegionSceneCapture.Capture(camera,photos+"/"+home.id+".png");
                if(home==added[0]){RegionSceneCapture.Frame(camera,home.position,34);RegionSceneCapture.Capture(camera,photos+"/country.png");}
            }finally{if(temp){foreach(var o in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}}
        }
    }
}
