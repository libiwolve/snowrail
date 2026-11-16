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
    public static class RailNetworkTunnelStudy
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("网络隧道接入仅供后台制作。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim();
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var before=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=world.profile;
            if(!plan.UsesRailNetwork)throw new InvalidOperationException("需要实际网络候选。");
            AtlasTunnelPlanner.Populate(plan,profile);
            if(plan.tunnels.Length!=1)throw new InvalidDataException("当前网络没有满足原隧道覆土、坡度和占地条件的山口。");
            var tunnel=plan.tunnels.Single();var edge=plan.railNetwork.edges.Single(e=>e.id==tunnel.edgeId);
            var check=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));
            check.tunnels=before.tunnels;check.linePoles=before.linePoles;
            check.railNetwork.edges.Single(e=>e.id==tunnel.edgeId).points=before.railNetwork.edges.Single(e=>e.id==tunnel.edgeId).points;
            if(JsonUtility.ToJson(check)!=JsonUtility.ToJson(before))throw new InvalidDataException("隧道改变了其他地图事实。");
            string photos=output+"/tunnel";Directory.CreateDirectory(photos);
            var choices=FindJourney(plan,profile,tunnel);
            File.WriteAllText(photos+"/choices.json",JsonUtility.ToJson(new AtlasJourneyMemory{networkChoices=choices},true));
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"network-tunnel-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("隧道候选已存在，不覆盖。");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            var candidate=Object.Instantiate(profile);AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            var field=new RegionAtlasField(plan,candidate);var notes=new List<string>();
            using(var lease=new PcgGenerationAssetLease(candidate)){
                foreach(var entry in world.initialRegions){
                    var data=field.Generate(entry.index);var previous=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);previous.worldId=plan.worldId;
                    bool changed=JsonUtility.ToJson(data)!=JsonUtility.ToJson(previous)||before.linePoles.Count(p=>p.regionIndex==entry.index)!=plan.linePoles.Count(p=>p.regionIndex==entry.index);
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
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("隧道候选保存失败。");
                Capture(world,plan,field,photos);
                File.WriteAllText(photos+"/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);
            }
            File.WriteAllLines(photos+"/initial-regions.txt",notes);
            File.WriteAllText(photos+"/result.txt",plan.worldId+"\nNETWORK_TUNNEL_SAVED edge="+edge.id+" region="+tunnel.regionIndex+" caps="+tunnel.caps.Length+" polesRemoved="+(before.linePoles.Length-plan.linePoles.Length)+"\nOnly one edge elevation and corresponding tunnel/poles changed. Graph route reaches both portals. Local visual saved; actual short ride pending. Daily pointer unchanged.\n");
            Debug.Log("NETWORK_TUNNEL_SAVED "+plan.worldId);
        }
        public static void RefreshPortal(){
            string output=RailNetworkCandidate.Output(),scene=File.ReadAllText(output+"/candidate.txt").Trim(),folder=Path.GetDirectoryName(scene);
            EditorSceneManager.OpenScene(scene);var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var tunnel=plan.tunnels.Single();
            var entry=world.initialRegions.Single(e=>e.index==tunnel.regionIndex);
            var old=entry.visual.transform.Find("山口铁路隧道 ["+tunnel.id+"]");if(!old)throw new InvalidDataException("没有已保存的洞口。");
            foreach(var owner in old.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;Object.DestroyImmediate(old.gameObject);
            AtlasTunnelView.Build(plan,world.profile,entry.index,entry.visual.transform);
            var current=entry.visual.transform.Find("山口铁路隧道 ["+tunnel.id+"]");int index=0;
            foreach(var owner in current.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,AssetDatabase.GenerateUniqueAssetPath(folder+"/Meshes/portal-"+index+++".asset"));owner.transient=false;
            }
            AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("洞口外墙保存失败。");
            Capture(world,plan,new RegionAtlasField(plan,world.profile),output+"/tunnel");Debug.Log("NETWORK_TUNNEL_PORTAL_SAVED");
        }
        static List<AtlasNetworkChoice> FindJourney(RegionAtlasPlan plan,RegionAtlasProfile profile,AtlasRailTunnel tunnel){
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                float a=RegionAtlasPlan.ClosestArc(route.points,tunnel.start),b=RegionAtlasPlan.ClosestArc(route.points,tunnel.end);
                if(Vector3.Distance(AtlasRailGeometry.At(route.points,a),tunnel.start)<.15f&&Vector3.Distance(AtlasRailGeometry.At(route.points,b),tunnel.end)<.15f&&route.stopArc>Mathf.Max(a,b)+profile.tunnels.rampLength+8)return choices;
                if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                foreach(var option in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,option));
            }
            throw new InvalidDataException("没有可供实际行驶的隧道路线。");
        }
        static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasField field,string output){
            var tunnel=plan.tunnels.Single();GameObject temp=null;
            try{
                if(!world.initialRegions.Any(r=>r.index==tunnel.regionIndex)){
                    temp=new GameObject("网络山口隧道取景");var build=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(tunnel.regionIndex),field,temp.transform);while(build.MoveNext()){}
                }
                var cam=Camera.main;cam.cullingMask&=~(1<<31);RegionSceneCapture.Frame(cam,(tunnel.start+tunnel.end)*.5f,22);RegionSceneCapture.Capture(cam,output+"/mountain-pass.png");
                var dir=(tunnel.end-tunnel.start).normalized;var right=Vector3.Cross(Vector3.up,dir);
                cam.orthographicSize=7;cam.transform.position=tunnel.start-dir*12+right*8+Vector3.up*7;cam.transform.LookAt(tunnel.start+Vector3.up*.7f);RegionSceneCapture.Capture(cam,output+"/portal.png");
            }finally{if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
        }
    }
}
