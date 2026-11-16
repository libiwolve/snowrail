using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class RailTunnelCapture
    {
        public const string Folder="Assets/Art/RegionAtlasV02/Tunnels";
        public static void Promote(){
            string output=RailTunnelRide.CandidateOutput();string oldScene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(oldScene);string sourcePath=AssetDatabase.GetAssetPath(Object.FindObjectOfType<RegionAtlasWorld>().profile);
            string scene=File.ReadAllText(output+"/candidate.txt").Trim();EditorSceneManager.OpenScene(scene);var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string ride=File.ReadAllText(output+"/ride.txt"),handoff=File.ReadAllText(output+"/handoff.txt");
            if(!ride.StartsWith(plan.worldId+"\n")||!ride.Contains("TUNNEL_RIDE_PASS")||!handoff.StartsWith(plan.worldId+"\n")||!handoff.Contains("TUNNEL_HANDOFF_PASS"))throw new InvalidDataException("当前候选缺少相同世界的短程行车/探险证据。");
            var source=AssetDatabase.LoadAssetAtPath<RegionAtlasProfile>(sourcePath);
            string backup=output+"/profile-before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".asset";File.Copy(sourcePath,backup);
            source.enableTunnels=true;source.tunnels=world.profile.tunnels;source.Validate();EditorUtility.SetDirty(source);EditorUtility.SetDirty(source.tunnels);AssetDatabase.SaveAssets();
            world.profile=source;if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("日常隧道场景保存失败。");
            File.WriteAllText(WatershedBaseline.Local+"/latest.txt",scene);
            File.WriteAllText(output+"/published.txt",plan.worldId+"\noldScene="+oldScene+"\nscene="+scene+"\nSource profile wired; one later-region tunnel. Original initial visual meshes/cameras/train objects retained; old scene and save identity preserved. No full-world rebuild or full journey.\n");Debug.Log("TUNNEL_DAILY_SAVED "+plan.worldId);
        }
        public static void CheckSaved(){
            string output=RailTunnelRide.CandidateOutput();Directory.CreateDirectory(output);
            string pointer=File.Exists(output+"/candidate.txt")?output+"/candidate.txt":WatershedBaseline.Local+"/latest.txt";
            EditorSceneManager.OpenScene(File.ReadAllText(pointer).Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();var t=world.Plan.tunnels.Single();
            if(!AtlasExplorationBundle.TryCapture(world,t.path[t.path.Length/2],10,Vector2.zero,Vector2.up,1,"tunnel-v1",0,out var b,out var error))throw new InvalidDataException(error);
            if(!b.context.Area.Rejection.Split(',').Select(s=>s.Trim()).Contains("Tunnel")||b.context.MapEntrySuitable||b.tunnels.tunnels.Length!=1)throw new InvalidDataException("洞内拒绝判断失败。");
            File.WriteAllText(output+"/exploration.json",b.ToJson(true));AtlasExplorationBundle.FromJson(b.ToJson());
            var cap=t.caps.OrderBy(c=>AtlasTracePlanner.Horizontal(c.center,t.path[t.path.Length/2])).First();var roof=cap.center;roof.y=cap.surface;
            if(!AtlasExplorationBundle.TryCapture(world,roof,2,Vector2.zero,Vector2.up,1,"tunnel-roof",0,out var roofBundle,out error)||roofBundle.context.Area.Rejection.Split(',').Select(s=>s.Trim()).Contains("Tunnel"))throw new InvalidDataException("山顶误判为洞内。");
            int legacyCount=0;foreach(int version in new[]{1,2,3})foreach(var f in Directory.GetFiles("../../Docs/Examples/AtlasExplorationBundleV"+version,"*.json")){
                var legacy=AtlasExplorationBundle.FromJson(File.ReadAllText(f));if(legacy.schemaVersion!=version||legacy.tunnels!=null)throw new InvalidDataException("旧版隧道未知语义改变。");AtlasExplorationBundle.FromJson(legacy.ToJson());legacyCount++;
            }
            File.WriteAllText(output+"/handoff.txt",world.Plan.worldId+"\nTUNNEL_HANDOFF_PASS caps="+t.caps.Length+" legacySamples="+legacyCount+"\nBore rejected; roof not mistaken for bore; v4 roundtrip and old v1-v3 read passed.\n");Debug.Log("TUNNEL_HANDOFF_PASS "+world.Plan.worldId);
        }
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("请用后台局部接入工具。");
            string originalScene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(originalScene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;var old=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();var cfg=AssetDatabase.LoadAssetAtPath<AtlasTunnelProfile>(Folder+"/ShortMountainTunnel.asset");
            if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasTunnelProfile>();cfg.rock=profile.landscape.rock;cfg.snow=profile.landscape.snow;cfg.lining=profile.landscape.railSteel;cfg.portal=profile.scenery.exposedRock;AssetDatabase.CreateAsset(cfg,Folder+"/ShortMountainTunnel.asset");}
            var trial=Object.Instantiate(profile);trial.enableTunnels=true;trial.tunnels=cfg;trial.Validate();
            AtlasTunnelPlanner.Populate(plan,trial);if(plan.tunnels.Length!=1)throw new InvalidDataException("当前世界没有满足坡度/覆土/占地的隧道候选。");var tunnel=plan.tunnels[0];
            if(world.initialRegions.Any(r=>r.index==tunnel.regionIndex))throw new InvalidDataException("首批局部迁移仅允许未烘焙的后续区。");
            // Only the selected line, its earthwork poles and the new tunnel record may differ.
            var check=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));check.tunnels=old.tunnels;check.linePoles=old.linePoles;
            Array.Copy(old.RailLines().ElementAt(tunnel.lineIndex),check.RailLines().ElementAt(tunnel.lineIndex),check.RailLines().ElementAt(tunnel.lineIndex).Length);
            if(JsonUtility.ToJson(check)!=JsonUtility.ToJson(old))throw new InvalidDataException("隧道改写了无关地图事实。");
            var field=new RegionAtlasField(plan,trial);foreach(var cap in tunnel.caps){
                plan.Coordinates(cap.center,out int ri,out int c,out int r);if(Mathf.Abs(field.Sample(ri,c,r).height-cap.surface)>.0001f)throw new InvalidDataException("洞顶事实不同源。");
            }
            string output="../../美术/地区远征-隧道接入/"+old.worldId;Directory.CreateDirectory(output);
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;bool ortho=cam.orthographic;float size=cam.orthographicSize,aspect=cam.aspect;int mask=cam.cullingMask;
            var root=new GameObject("实际铁路隧道接入取景");
            try{
                cam.cullingMask&=~(1<<31);var build=RegionAtlasVisuals.Build(plan,trial,field.Generate(tunnel.regionIndex),field,root.transform);while(build.MoveNext()){}
                var center=(tunnel.start+tunnel.end)*.5f;RegionSceneCapture.Frame(cam,center,22);RegionSceneCapture.Capture(cam,output+"/01-山口隧道.png");
                var dir=(tunnel.end-tunnel.start).normalized;var right=Vector3.Cross(Vector3.up,dir);
                cam.orthographic=true;cam.aspect=16f/9;cam.orthographicSize=6;cam.transform.position=tunnel.start-dir*10+right*6+Vector3.up*6;cam.transform.LookAt(tunnel.start+Vector3.up*.7f);RegionSceneCapture.Capture(cam,output+"/02-入口.png");
                cam.transform.position=tunnel.end+dir*10-right*6+Vector3.up*6;cam.transform.LookAt(tunnel.end+Vector3.up*.7f);RegionSceneCapture.Capture(cam,output+"/03-出口.png");
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);
                cam.transform.SetPositionAndRotation(pos,rot);cam.orthographic=ortho;cam.orthographicSize=size;cam.aspect=aspect;cam.cullingMask=mask;
            }
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"tunnel-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/TunnelStudy/"+plan.worldId;Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            string atlas=folder+"/Atlas.json";File.WriteAllText(atlas,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(atlas);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(atlas);
            foreach(var entry in world.initialRegions){var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);data.worldId=plan.worldId;string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);}
            // Persist a candidate profile and scene for local play; publish the daily pointer only after the short ride.
            var candidate=Object.Instantiate(trial);AssetDatabase.CreateAsset(candidate,folder+"/TunnelCandidate.asset");world.profile=candidate;AssetDatabase.SaveAssets();
            string scene=folder+"/Expedition.unity";if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("隧道候选保存失败。");
            world.persist=false;world.Initialize();var mid=tunnel.path[tunnel.path.Length/2];
            if(!AtlasExplorationBundle.TryCapture(world,mid,10,Vector2.zero,Vector2.up,1,"tunnel-v1",0,out var bundle,out var error))throw new InvalidDataException(error);
            if(((PcgLocationRejection)Enum.Parse(typeof(PcgLocationRejection),bundle.context.Area.Rejection)&PcgLocationRejection.Tunnel)==0||bundle.context.MapEntrySuitable||bundle.tunnels.tunnels.Length!=1)throw new InvalidDataException("洞内下车未拒绝或附加数据遗漏。");
            File.WriteAllText(output+"/exploration.json",bundle.ToJson(true));AtlasExplorationBundle.FromJson(bundle.ToJson());
            var capMid=tunnel.caps.OrderBy(c=>AtlasTracePlanner.Horizontal(c.center,mid)).First();var roof=capMid.center;roof.y=capMid.surface;
            if(!AtlasExplorationBundle.TryCapture(world,roof,2,Vector2.zero,Vector2.up,1,"tunnel-roof",0,out var roofBundle,out error)||((PcgLocationRejection)Enum.Parse(typeof(PcgLocationRejection),roofBundle.context.Area.Rejection)&PcgLocationRejection.Tunnel)!=0)throw new InvalidDataException("山顶误判为洞内。");
            File.WriteAllText(output+"/candidate.txt",scene);File.WriteAllText(output+"/result.txt",plan.worldId+"\nsource="+old.worldId+"\ntunnel="+tunnel.id+" region="+tunnel.regionIndex+" caps="+tunnel.caps.Length+" polesRemoved="+(old.linePoles.Length-plan.linePoles.Length)+"\nOne candidate scene saved, daily pointer unchanged. Shared roof/floor facts, bore rejection, roof distinction and v4 bundle roundtrip passed. Actual train ride pending.\n");
            Object.DestroyImmediate(trial);Debug.Log("TUNNEL_CANDIDATE_SAVED "+scene);
        }
    }
}
