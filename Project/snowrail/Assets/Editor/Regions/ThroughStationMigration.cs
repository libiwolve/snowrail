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
    // Explicit local migration, never an automatic load-time rewrite or full-world rebuild.
    public static class ThroughStationMigration
    {
        public const string Output="../../美术/地区远征-通过站弯道接入";
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台局部迁移。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            var before=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string previous=EditorSceneManager.GetActiveScene().path;
            Directory.CreateDirectory(Output);
            int count=AtlasNetworkJunctions.RoundThroughStations(plan,profile.networkLayout);
            if(count==0)throw new InvalidDataException("没有新增通过站曲线，保留当前世界。");
            var added=plan.railNetwork.junctions.Skip(before.railNetwork.junctions.Length).ToArray();
            var nodeIds=new HashSet<string>(added.Select(j=>j.nodeId));
            var check=JsonUtility.FromJson<RegionAtlasPlan>(JsonUtility.ToJson(plan));
            check.railNetwork.junctions=before.railNetwork.junctions;
            foreach(var site in check.sites)site.railPosition=before.sites.Single(s=>s.id==site.id).railPosition;
            if(JsonUtility.ToJson(check)!=JsonUtility.ToJson(before))throw new InvalidDataException("改动超出通过站曲线与站台接点。");
            var repeat=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            AtlasNetworkJunctions.RoundThroughStations(repeat,profile.networkLayout);
            if(JsonUtility.ToJson(repeat)!=JsonUtility.ToJson(plan)||AtlasNetworkJunctions.RoundThroughStations(repeat,profile.networkLayout)!=0)
                throw new InvalidDataException("通过站生成不确定或重复接入。");
            var disabled=Object.Instantiate(profile.networkLayout);
            try{disabled.roundThroughStations=false;
                if(AtlasNetworkJunctions.RoundThroughStations(check,disabled)!=0||JsonUtility.ToJson(check)!=JsonUtility.ToJson(before))
                    throw new InvalidDataException("关闭配置仍修改事实。");
            }finally{Object.DestroyImmediate(disabled);}
            var paths=CheckRoutes(before,plan,profile,nodeIds);
            var affected=new HashSet<int>();
            foreach(var j in added)foreach(var point in j.turns.Single().points){
                // Rail grading and station access sample beyond the centreline; include neighbours.
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                    if(plan.Coordinates(point+new Vector3(x*12,0,z*12),out int region,out _,out _))affected.Add(region);
            }
            // Field grading decimates each physical line from its first vertex. Trimming a
            // station end can change those samples along the edge, beyond the bend itself.
            // Include every region touched by a changed line so retained data stays source-identical.
            var oldLines=before.RailLines().ToArray();var newLines=plan.RailLines().ToArray();
            for(int i=0;i<newLines.Length;i++){
                if(i<oldLines.Length&&newLines[i].SequenceEqual(oldLines[i]))continue;
                foreach(var point in newLines[i])for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                    if(plan.Coordinates(point+new Vector3(x*12,0,z*12),out int region,out _,out _))affected.Add(region);
            }
            File.WriteAllText(Output+"/previous.txt",previous);
            File.WriteAllText(Output+"/nodes.txt",string.Join("\n",added.Select(j=>j.nodeId)));
            var lines=new List<string>{"source="+before.worldId,"added="+count,"affected="+string.Join(",",affected.OrderBy(i=>i))};
            foreach(var n in plan.railNetwork.nodes.Where(n=>!string.IsNullOrEmpty(n.siteId)&&plan.railNetwork.edges.Count(e=>e.fromNodeId==n.id||e.toNodeId==n.id)==2)){
                var bend=added.FirstOrDefault(j=>j.nodeId==n.id);
                lines.Add(n.siteId+" node="+n.id+" "+(bend==null?"retained (below angle threshold or no clear candidate)":"cut="+bend.cut+" reachableRoutes="+paths[n.id]));
                if(bend!=null&&plan.Coordinates(n.position,out int ri,out _,out _)&&world.initialRegions.Any(r=>r.index==ri))Capture(n.position,n.siteId+"-before");
            }
            using(var sha=System.Security.Cryptography.SHA256.Create())plan.worldId="atlas-v"+plan.version+"-"+
                BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(plan)+"through-stations-v2"))).Replace("-","").Substring(0,12);
            string folder=CurrentSandbox.Local+"/"+plan.worldId;
            if(Directory.Exists(folder))throw new IOException("迁移目录已经存在，拒绝覆盖："+folder);
            Directory.CreateDirectory(folder+"/Meshes");AssetDatabase.Refresh();
            string atlas=folder+"/Atlas.json";File.WriteAllText(atlas,JsonUtility.ToJson(plan));AssetDatabase.ImportAsset(atlas);
            world.document=AssetDatabase.LoadAssetAtPath<TextAsset>(atlas);
            var field=new RegionAtlasField(plan,profile);
            using(var lease=new PcgGenerationAssetLease(profile))foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);data.worldId=plan.worldId;
                if(affected.Contains(entry.index)){
                    data=field.Generate(entry.index);
                    var root=new GameObject(plan.regions[entry.index].name+" ["+plan.regions[entry.index].id+"]");root.transform.SetParent(world.transform,false);
                    var build=RegionAtlasVisuals.Build(plan,profile,data,field,root.transform);while(build.MoveNext()){}
                    int number=0;foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,folder+"/Meshes/"+entry.index+"-"+number+++".asset");owner.transient=false;
                    }
                    foreach(var owner in entry.visual.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;
                    Object.DestroyImmediate(entry.visual);entry.visual=root;lines.Add("rebuilt initial region="+entry.index);
                }
                string path=folder+"/"+data.regionId+".json";File.WriteAllText(path,JsonUtility.ToJson(data));AssetDatabase.ImportAsset(path);
                entry.document=AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            }
            AssetDatabase.SaveAssets();string scene=folder+"/Expedition.unity";
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("通过站场景保存失败。");
            File.WriteAllText(Output+"/candidate.txt",scene);
            // Later regions are generated only for pictures, never added to the saved startup scene.
            var photoRegions=added.Select(j=>plan.railNetwork.nodes.Single(n=>n.id==j.nodeId)).Select(n=>{
                plan.Coordinates(n.position,out int region,out _,out _);return region;
            }).Distinct().OrderBy(i=>i);
            using(var lease=new PcgGenerationAssetLease(profile))foreach(int region in photoRegions){
                GameObject temporary=null;
                try{
                    if(!world.initialRegions.Any(r=>r.index==region)){
                        temporary=new GameObject("通过站临时取景 "+region);
                        var build=RegionAtlasVisuals.Build(plan,profile,field.Generate(region),field,temporary.transform);while(build.MoveNext()){}
                    }
                    foreach(var j in added){var n=plan.railNetwork.nodes.Single(v=>v.id==j.nodeId);
                        if(plan.Coordinates(n.position,out int ri,out _,out _)&&ri==region)Capture(n.position,n.siteId+"-after");
                    }
                }finally{if(temporary){foreach(var owner in temporary.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                }Object.DestroyImmediate(temporary);}}
            }
            lines.Insert(0,plan.worldId);lines.Add("Source stage connected. Route outcomes, decisions, hazards, full edges and all other plan facts preserved. Local convoy check and daily promotion pending.");
            File.WriteAllText(Output+"/result.txt",string.Join("\n",lines));
            Debug.Log("THROUGH_STATION_MIGRATION_SAVED "+scene);
        }
        static Dictionary<string,int> CheckRoutes(RegionAtlasPlan before,RegionAtlasPlan plan,RegionAtlasProfile profile,HashSet<string> nodes){
            var hits=nodes.ToDictionary(n=>n,n=>0);var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();
            while(queue.Count>0){var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,choices,profile.routeRules.stopBeforeGap);
                var prior=AtlasNetworkNavigation.Build(before.railNetwork,choices,profile.routeRules.stopBeforeGap);
                if(route.end!=prior.end||route.endNodeId!=prior.endNodeId||route.hazardId!=prior.hazardId||route.decisions.Length!=prior.decisions.Length)
                    throw new InvalidDataException("通过站曲线改变了路线后果。");
                foreach(var d in route.decisions){var old=prior.decisions[d.index];
                    if(nodes.Contains(d.nodeId)||d.nodeId!=old.nodeId||d.incomingEdgeId!=old.incomingEdgeId||!d.options.SequenceEqual(old.options))
                        throw new InvalidDataException("通过站改变了选路。");}
                foreach(string node in nodes){var curve=plan.railNetwork.junctions.Single(j=>j.nodeId==node).turns.Single().points;
                    if(route.points.Any(p=>Vector3.Distance(p,curve[curve.Length/2])<.001f))hits[node]++;}
                if(route.end!=AtlasNetworkEnd.Decision)continue;var decision=route.decisions.Last();
                if(!seen.Add(decision.nodeId+"/"+decision.incomingEdgeId))continue;
                foreach(var edge in decision.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,decision,edge));
            }
            if(hits.Values.Any(n=>n==0))throw new InvalidDataException("某条新增站线没有可达路径。");
            return hits;
        }
        static void Capture(Vector3 focus,string name){
            var camera=Camera.main;var position=camera.transform.position;var rotation=camera.transform.rotation;
            float size=camera.orthographicSize,aspect=camera.aspect;int mask=camera.cullingMask;
            try{camera.aspect=16f/9;camera.cullingMask&=~(1<<31);
                RegionSceneCapture.Frame(camera,focus,18);RegionSceneCapture.Capture(camera,Output+"/"+name+".png");
            }finally{camera.transform.SetPositionAndRotation(position,rotation);camera.orthographicSize=size;camera.aspect=aspect;camera.cullingMask=mask;}
        }
    }
}
