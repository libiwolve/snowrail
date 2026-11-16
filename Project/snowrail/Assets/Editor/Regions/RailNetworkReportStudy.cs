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
    public static class RailNetworkReportStudy
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("网络记录接入仅供后台制作。");
            string output=RailNetworkCandidate.Output(),oldScene=File.ReadAllText(output+"/candidate.txt").Trim();
            EditorSceneManager.OpenScene(oldScene);var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var profile=world.profile;
            plan.reports=AtlasReportPlanner.Select(plan,profile);
            Directory.CreateDirectory(output+"/reports");File.WriteAllText(output+"/reports/probe.json",JsonUtility.ToJson(plan,true));
            if(plan.reports.Length!=plan.railNetwork.hazards.Length)throw new InvalidDataException("有危险线路尚无可提前查阅的记录，保留选址草案。");
            Check(plan,profile);
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"network-reports-v1"))).Replace("-","").Substring(0,12);
            string folder=WatershedBaseline.Local+"/NetworkStudy/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("候选已存在，不覆盖。");
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            var candidate=Object.Instantiate(profile);AssetDatabase.CreateAsset(candidate,folder+"/Presentation.asset");world.profile=candidate;
            string document=folder+"/Atlas.json";File.WriteAllText(document,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(document);world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(document);
            var field=new RegionAtlasField(plan,candidate);var affected=plan.reports.Select(r=>r.regionIndex).Distinct().ToArray();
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
                if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("记录候选保存失败。");
                CaptureReports(world,plan,candidate,field,output);
                File.WriteAllText(output+"/reports/previous-candidate.txt",oldScene);File.WriteAllText(output+"/candidate.txt",scene);
            }
            File.WriteAllText(output+"/reports/result.txt",plan.worldId+"\nNETWORK_REPORTS_PASS\n"+string.Join("\n",plan.reports.Select(r=>r.id+" region="+r.regionIndex+" junction="+r.junctionNodeId+" incoming="+r.approachEdgeId+" outgoing="+r.outgoingEdgeId+" hazard="+r.hazardEdgeId))+"\nRecords before reachable choices; seeing/moving/out-of-reach/returning do not grant knowledge. Read reveals only one hazard; repeat is idempotent, memory JSON roundtrip exact. Local visuals saved; daily pointer unchanged. No full trip or performance repeat.\n");
            Debug.Log("NETWORK_REPORTS_PASS "+plan.worldId);
        }
        public static void CaptureSaved(){
            string output=RailNetworkCandidate.Output();EditorSceneManager.OpenScene(File.ReadAllText(output+"/candidate.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            using(var lease=new PcgGenerationAssetLease(world.profile))CaptureReports(world,plan,world.profile,new RegionAtlasField(plan,world.profile),output);
            Debug.Log("NETWORK_REPORT_CAPTURE_PASS");
        }
        static void CaptureReports(RegionAtlasWorld world,RegionAtlasPlan plan,RegionAtlasProfile profile,RegionAtlasField field,string output){
            var camera=Camera.main;camera.cullingMask&=~(1<<31);
            foreach(var report in plan.reports){var temporary=new List<GameObject>();
                try{
                    // Include neighbouring terrain in the shot, even when the record is on a region edge.
                    foreach(var region in plan.regions){
                        var nearest=new Vector3(Mathf.Clamp(report.position.x,region.origin.x,region.origin.x+plan.Width),0,Mathf.Clamp(report.position.z,region.origin.z,region.origin.z+plan.Depth));
                        if(AtlasTracePlanner.Horizontal(nearest,report.position)>60||world.initialRegions.Any(e=>e.index==region.index))continue;
                        var temp=new GameObject("路况记录临时取景 "+region.id);temporary.Add(temp);
                        var build=RegionAtlasVisuals.Build(plan,profile,field.Generate(region.index),field,temp.transform);while(build.MoveNext()){}
                    }
                    var junction=plan.railNetwork.nodes.Single(n=>n.id==report.junctionNodeId).position;
                    RegionSceneCapture.Frame(camera,(report.position+junction)*.5f,27);RegionSceneCapture.Capture(camera,output+"/reports/"+report.hazardEdgeId+"-approach.png");
                    RegionSceneCapture.Frame(camera,report.position,10);RegionSceneCapture.Capture(camera,output+"/reports/"+report.hazardEdgeId+"-close.png");
                }finally{foreach(var temp in temporary){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
            }
        }
        static void Check(RegionAtlasPlan plan,RegionAtlasProfile profile){
            var reached=new HashSet<string>();var seen=new HashSet<string>();var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                if(route.end!=AtlasNetworkEnd.Decision)continue;
                var d=route.decisions.Last();if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                foreach(var report in plan.reports.Where(r=>r.junctionNodeId==d.nodeId&&r.approachEdgeId==d.incomingEdgeId)){
                    if(!d.options.Contains(report.outgoingEdgeId))throw new InvalidDataException("记录不是此入线的可选方向。");
                    float nearest=float.MaxValue,arc=0,best=0;
                    for(int i=1;i<route.points.Length;i++){
                        var a=route.points[i-1];var delta=route.points[i]-a;float t=Mathf.Clamp01(Vector3.Dot(report.railPosition-a,delta)/delta.sqrMagnitude);
                        float distance=Vector3.Distance(report.railPosition,a+t*delta);if(distance<nearest){nearest=distance;best=arc+t*delta.magnitude;}arc+=delta.magnitude;
                    }
                    if(nearest>.01f||best+profile.reports.readDistance+3>=d.arc)throw new InvalidDataException("记录不在岔口之前的实际入线上。");
                    reached.Add(report.id);
                }
                foreach(string edge in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,edge));
            }
            if(reached.Count!=plan.reports.Length)throw new InvalidDataException("记录在阻断之后或不可达岔口。");
            var go=new GameObject("路况知识检查");go.SetActive(false);TextAsset document=null;
            try{
                var world=go.AddComponent<RegionAtlasWorld>();world.profile=profile;world.persist=false;
                document=new TextAsset(JsonUtility.ToJson(plan));world.document=document;world.initialRegions=Array.Empty<AtlasInitialRegion>();world.Initialize();
                foreach(var report in plan.reports){
                    world.Memory.knownNetworkEdges.Clear();world.Memory.readNetworkReports.Clear();
                    if(AtlasRouteIntel.InReach(world,report.railPosition,false)?.id!=report.id||world.Memory.knownNetworkEdges.Count!=0)throw new InvalidDataException("看见记录自动泄露知识或记录被遮盖。");
                    if(AtlasRouteIntel.Read(world,report.id,report.railPosition,false,false)||AtlasRouteIntel.Read(world,report.id,report.position+Vector3.up*100,true,false)||AtlasRouteIntel.Read(world,report.id,report.railPosition,true,true))throw new InvalidDataException("未停车/超距离/折返能读取记录。");
                    if(!AtlasRouteIntel.Read(world,report.id,report.railPosition,true,false)||!AtlasRouteIntel.Read(world,report.id,report.railPosition,true,false)||world.Memory.knownNetworkEdges.Count!=1||world.Memory.knownNetworkEdges[0]!=report.hazardEdgeId||world.Memory.readNetworkReports.Count!=1)throw new InvalidDataException("读取泄露其他线路或重复添加知识。");
                    if(string.IsNullOrEmpty(AtlasRouteIntel.Text(plan,report)))throw new InvalidDataException("没有记录正文。");
                    var saved=JsonUtility.FromJson<AtlasJourneyMemory>(JsonUtility.ToJson(world.Memory));
                    if(!saved.knownNetworkEdges.SequenceEqual(world.Memory.knownNetworkEdges)||!saved.readNetworkReports.SequenceEqual(world.Memory.readNetworkReports))throw new InvalidDataException("知识来源没有保存。");
                }
            }finally{Object.DestroyImmediate(go);if(document)Object.DestroyImmediate(document);}
        }
    }
}
