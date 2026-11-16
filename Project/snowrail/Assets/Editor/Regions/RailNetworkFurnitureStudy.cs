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
    public static class RailNetworkFurnitureStudy
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("沿线设施接入仅供后台制作。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim();
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=world.profile;
            if(!plan.UsesRailNetwork||plan.turnouts.Length>0||plan.linePoles.Length>0)throw new InvalidOperationException("需使用未迁入沿线设施的网络候选。");
            profile.turnouts.Validate();profile.linePoles.Validate();
            plan.turnouts=AtlasTurnouts.Select(plan,profile);plan.linePoles=AtlasLinePoles.Select(plan,profile);
            if(plan.turnouts.Length==0||plan.linePoles.Length==0)throw new InvalidDataException("未找到实际设施落点。");
            var field=new RegionAtlasField(plan,profile);
            foreach(var turnout in plan.turnouts){
                if(!plan.railNetwork.junctions.Any(j=>j.nodeId==turnout.nodeId)||turnout.legIndex!=-1)throw new InvalidDataException("扳道器仍引用旧分段。");
                if(AtlasRouteWayfinding.Arms(plan,turnout).Length!=plan.railNetwork.edges.Count(e=>e.fromNodeId==turnout.nodeId||e.toNodeId==turnout.nodeId))throw new InvalidDataException("方向牌遗漏实际线路。");
            }
            foreach(var pole in plan.linePoles){
                if(!plan.Coordinates(pole.foot,out int r,out int c,out int z))throw new InvalidDataException("线杆超出地图。");
                var cell=field.Sample(r,c,z);
                if(cell.water||cell.tree||Mathf.Abs(cell.groundHeight-pole.foot.y)>.001f||plan.InRailGap(pole.rail))throw new InvalidDataException("线杆落在水树或断路中。");
            }
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"network-furniture-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId,photos=output+"/furniture";
            if(Directory.Exists(folder))throw new IOException("候选已存在，不覆盖。");
            Directory.CreateDirectory(folder+"/Meshes");Directory.CreateDirectory(photos);AssetDatabase.Refresh();
            var candidate=Object.Instantiate(profile);AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            using(var lease=new PcgGenerationAssetLease(candidate)){
                foreach(var entry in world.initialRegions){
                    var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);data.worldId=plan.worldId;
                    string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                    RemoveDuplicateMineStand(plan,entry.visual);
                    var root=new GameObject("网络沿线设施");root.transform.SetParent(entry.visual.transform,false);
                    AtlasTurnouts.Build(plan,candidate,entry.index,root.transform);AtlasLinePoles.Build(plan,candidate,entry.index,root.transform);
                    int number=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/Meshes/"+entry.index+"-"+number+++".asset");owner.transient=false;
                    }
                }
                AssetDatabase.SaveAssets();string scene=folder+"/Expedition.unity";
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("沿线设施保存失败。");
                Capture(world,plan,field,photos);
                File.WriteAllText(photos+"/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);
            }
            File.WriteAllText(photos+"/result.txt",plan.worldId+"\nNETWORK_FURNITURE_PASS turnouts="+plan.turnouts.Length+" poles="+plan.linePoles.Length+" fallen="+plan.linePoles.Count(p=>p.fallen)+"\nNetwork node-linked stands and unnumbered geometry arrows. Actual rail/terrain clearance shared. Original natural, settlement, trace and railway facts retained; only furniture and world identity changed. Static placement and Unity captures; no repeated full journey test.\n");
            File.WriteAllLines(photos+"/junctions.txt",plan.railNetwork.junctions.Select(j=>j.nodeId+" stand="+plan.turnouts.Any(t=>t.nodeId==j.nodeId)));
            Debug.Log("NETWORK_FURNITURE_PASS "+plan.worldId);
        }
        static void RemoveDuplicateMineStand(RegionAtlasPlan plan,GameObject root){
            foreach(var siding in plan.mineSidings.Where(s=>AtlasMineLoadingView.HasNetworkStand(plan,s)))
                foreach(var t in root.GetComponentsInChildren<Transform>().Where(t=>t.name=="矿场支线 · 手扳道岔"&&Vector3.Distance(t.position,siding.switchStand)<.01f).ToArray())Object.DestroyImmediate(t.gameObject);
        }
        public static void RefreshMineStand(){
            string output=RailNetworkCandidate.Output();EditorSceneManager.OpenScene(File.ReadAllText(output+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            foreach(var entry in world.initialRegions)RemoveDuplicateMineStand(plan,entry.visual);
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("统一矿场扳道器保存失败。");
            Capture(world,plan,new RegionAtlasField(plan,world.profile),output+"/furniture");Debug.Log("NETWORK_MINE_STAND_REFRESH_PASS");
        }
        public static void InspectCaptureMaterials(){
            string output=RailNetworkCandidate.Output()+"/furniture";
            EditorSceneManager.OpenScene(File.ReadAllText(RailNetworkCandidate.Output()+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var camera=Camera.main;camera.cullingMask&=~(1<<31);RegionSceneCapture.Frame(camera,plan.turnouts.First(t=>t.nodeId=="225167,10138,269500").position,10);
            var mats=world.GetComponentsInChildren<MeshRenderer>().SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
            File.WriteAllLines(output+"/materials.txt",mats.Select(m=>AssetDatabase.GetAssetPath(m)+" color="+(m.HasProperty("_BaseColor")?m.GetColor("_BaseColor").ToString():"none")));
            RegionSceneCapture.Capture(camera,output+"/loaded-first.png");RegionSceneCapture.Capture(camera,output+"/loaded-second.png");
            bool batching=UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching;
            try{UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching=false;RegionSceneCapture.Capture(camera,output+"/loaded-without-batching.png");}
            finally{UnityEngine.Rendering.GraphicsSettings.useScriptableRenderPipelineBatching=batching;}
            Debug.Log("NETWORK_CAPTURE_MATERIALS_INSPECTED");
        }
        static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasField field,string output){
            var camera=Camera.main;camera.cullingMask&=~(1<<31);
            var choices=plan.turnouts.Where(t=>world.initialRegions.Any(r=>r.index==t.regionIndex)).Take(2).ToArray();
            foreach(var t in choices){RegionSceneCapture.Frame(camera,t.position,10);RegionSceneCapture.Capture(camera,output+"/junction-"+t.nodeId+".png");}
            var pole=plan.linePoles.Where(p=>world.initialRegions.Any(r=>r.index==p.regionIndex)).OrderByDescending(p=>plan.linePoles.Count(q=>AtlasTracePlanner.Horizontal(q.foot,p.foot)<38)).First();
            RegionSceneCapture.Frame(camera,pole.rail,30);RegionSceneCapture.Capture(camera,output+"/line-poles.png");
            var fallen=plan.linePoles.FirstOrDefault(p=>p.fallen&&world.initialRegions.Any(r=>r.index==p.regionIndex));
            if(fallen!=null){RegionSceneCapture.Frame(camera,fallen.foot,9);RegionSceneCapture.Capture(camera,output+"/fallen-pole.png");}
        }
    }
}
