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
    public static class RailNetworkCandidate
    {
        public static string Output(){
            var scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            var p=JsonUtility.FromJson<RegionAtlasPlan>(File.ReadAllText(Path.GetDirectoryName(scene)+"/Atlas.json"));
            return RailNetworkStudy.Output+"/"+p.worldId;
        }
        [MenuItem("Snowrail/沙盘/制作工具/打开运输网络行驶候选")]
        public static void Open(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(File.ReadAllText(Output()+"/candidate.txt").Trim());
        }
        public static void Build(){
            if(!Application.isBatchMode)throw new InvalidOperationException("当前候选迁移工具仅供后台制作。");
            RailNetworkNavigationCheck.Run();
            string oldScene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim(),output=Output();
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);string previous=plan.worldId;var profile=world.profile;
            var network=JsonUtility.FromJson<AtlasRailNetwork>(File.ReadAllText(output+"/network.json"));
            if(network.sourceWorldId!=previous||network.entryLead==null||network.entryLead.Length<2)throw new InvalidDataException("网络草案或实际出发引线不匹配。");
            plan.railNetwork=network;plan.railNetworkRevision=1;
            // These old records reference numbered leg curves and cannot be silently reused on a graph.
            // Keep their originals in the daily world; reattach them deliberately before promotion.
            plan.turnouts=Array.Empty<AtlasTurnout>();plan.linePoles=Array.Empty<AtlasLinePole>();plan.reports=Array.Empty<AtlasReport>();
            plan.routeDamage=Array.Empty<AtlasRouteDamage>();plan.overpasses=Array.Empty<AtlasOverpass>();plan.tunnels=Array.Empty<AtlasRailTunnel>();plan.mineSidings=Array.Empty<AtlasMineSiding>();
            foreach(var s in plan.sites)s.supplementalRailLine=-1;
            plan.overpasses=AtlasOverpassPlanner.Select(plan,profile.overpasses);
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"network-drive-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("网络候选已存在，不覆盖已有场景："+folder);
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);
            world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            var field=new RegionAtlasField(plan,profile);
            using(var lease=new PcgGenerationAssetLease(profile))foreach(var entry in world.initialRegions){
                var oldVisual=entry.visual;var root=new GameObject(plan.regions[entry.index].name+" ["+plan.regions[entry.index].id+"]");root.transform.SetParent(world.transform,false);
                var data=field.Generate(entry.index);var build=RegionAtlasVisuals.Build(plan,profile,data,field,root.transform);while(build.MoveNext()){}
                int number=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/Meshes/"+entry.index+"-"+number+++".asset");owner.transient=false;
                }
                string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);
                entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);entry.visual=root;
                foreach(var owner in oldVisual.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
                Object.DestroyImmediate(oldVisual);Debug.Log("NETWORK_INITIAL_REGION "+entry.index);
            }
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();var route=AtlasNetworkNavigation.Build(network,Array.Empty<AtlasNetworkChoice>(),profile.routeRules.stopBeforeGap);
            float head=journey.spacing*(journey.cars.Length-1)+journey.bogieHalf+1;
            for(int i=0;i<journey.cars.Length;i++){
                float arc=head-i*journey.spacing;var pos=AtlasRailGeometry.At(route.points,arc);var tangent=AtlasRailGeometry.At(route.points,arc+.2f)-AtlasRailGeometry.At(route.points,arc-.2f);
                journey.cars[i].SetPositionAndRotation(pos+Vector3.up*.06f,Quaternion.LookRotation(tangent));
            }
            AssetDatabase.SaveAssets();string scene=folder+"/Expedition.unity";
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("网络候选场景保存失败。");
            File.WriteAllText(output+"/candidate.txt",scene);
            var camera=Camera.main;camera.cullingMask&=~(1<<31);
            using(var lease=new PcgGenerationAssetLease(profile)){
                foreach(var impact in plan.impacts){RegionSceneCapture.Frame(camera,impact.position,45);RegionSceneCapture.Capture(camera,output+"/04-核坑两侧实际铁路.png");}
                var fork=network.nodes.Where(n=>network.edges.Count(e=>e.fromNodeId==n.id||e.toNodeId==n.id)>=3&&plan.regions[0].origin.x<=n.position.x&&n.position.x<plan.Width*2&&n.position.z<plan.Depth*2).OrderBy(n=>n.position.x).First();
                RegionSceneCapture.Frame(camera,fork.position,25);RegionSceneCapture.Capture(camera,output+"/05-实际分叉.png");
            }
            File.WriteAllText(output+"/candidate-status.txt",plan.worldId+"\nsource="+previous+"\nFour initial regions rebuilt using actual graph tracks; original world and pointer retained. Natural framework, sites, springs, sanctuary and crater preserved. Old line-bound reports, turnouts, poles, damage, tunnel and mine siding deliberately not reused; their graph migration is pending. Existing train/Core source untouched. Play-mode drive pending.\n");
            Debug.Log("NETWORK_CANDIDATE_SAVED "+scene);
        }
    }
}
