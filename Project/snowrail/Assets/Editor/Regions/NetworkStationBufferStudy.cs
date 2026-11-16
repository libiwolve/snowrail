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
    public static class NetworkStationBufferStudy
    {
        const string Output="../../美术/地区远征-普通站尽头车挡";
        static readonly string[] Sites={"site-n1628","site-n13254","site-n5424"};
        public static void Preview(){
            var plan=Open(out var world);
            var field=new RegionAtlasField(plan,world.profile);
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;
            var notes=new List<string>{plan.worldId,"Static stopped-pose measurements, no play session or save."};
            var routes=Routes(plan,world.profile.routeRules.stopBeforeGap);
            // Check the selection in every region without building any extra terrain.
            var probe=new GameObject("车挡选址核对");
            try{
                foreach(var region in plan.regions)AtlasTerminusView.BuildNetworkStations(plan,world.profile,region.index,probe.transform);
                var expected=Sites.Select(AtlasTerminusView.StationName).OrderBy(x=>x);
                if(!probe.transform.Cast<Transform>().Select(t=>t.name).OrderBy(x=>x).SequenceEqual(expected))throw new InvalidDataException("普通站车挡范围已变化。");
            }finally{Object.DestroyImmediate(probe);}
            foreach(var id in Sites){
                var node=plan.railNetwork.nodes.Single(n=>n.siteId==id);var site=plan.sites.Single(s=>s.id==id);
                if(!routes.TryGetValue(node.id,out var route))throw new InvalidDataException("正常导航不能抵达 "+id);
                var entry=world.initialRegions.SingleOrDefault(e=>e.index==site.regionIndex);
                GameObject temp=null;var copies=new List<GameObject>();
                try{
                    Transform root;
                    if(entry!=null){
                        root=new GameObject("车挡源实例取景").transform;temp=root.gameObject;
                        Shots(camera,node.position,id+"-before");
                        AtlasTerminusView.BuildNetworkStations(plan,world.profile,site.regionIndex,root);
                    }else{
                        temp=new GameObject("后续地区实际取景");root=temp.transform;
                        var gen=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(site.regionIndex),field,root);
                        while(gen.MoveNext()){}
                    }
                    var stop=root.Find(AtlasTerminusView.StationName(id));
                    if(!stop)throw new InvalidDataException("地区正常生成缺少车挡："+id);
                    CheckSource(stop,world);
                    Shots(camera,node.position,id+"-after");
                    // Reconstruct the stopped display pose from the same two bogie samples as TrainConvoy.
                    for(int i=0;i<journey.cars.Length;i++){
                        var car=Object.Instantiate(journey.cars[i].gameObject);copies.Add(car);
                        float s=route.stopArc-i*journey.spacing;
                        var front=AtlasRailGeometry.At(route.points,s+journey.bogieHalf);
                        var rear=AtlasRailGeometry.At(route.points,s-journey.bogieHalf);
                        car.transform.SetPositionAndRotation((front+rear)*.5f,Quaternion.LookRotation(front-rear));
                    }
                    var head=copies[0].transform;
                    float nose=Vertices(head).Max(p=>stop.InverseTransformPoint(p).z);
                    // Above the buried foot, compare the front with actual plank/stripe vertices.
                    float beam=stop.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.Contains("缓冲旧木梁")||f.name.Contains("褪色挡车条纹"))
                        .SelectMany(f=>f.sharedMesh.vertices.Select(v=>stop.InverseTransformPoint(f.transform.TransformPoint(v))))
                        .Where(v=>v.y>.32f&&v.y<.85f).Min(v=>v.z);
                    float gap=beam-nose;
                    if(gap<.05f)throw new InvalidDataException("停车挡梁与车鼻相交："+id+" "+gap);
                    float surface=field.HeightAt(stop.TransformPoint(new Vector3(0,.55f,beam)));
                    float above=stop.position.y+.55f-surface;
                    notes.Add($"{id} region={site.regionIndex} node={node.position:F4} stopBase={stop.position:F4} routeEnd={route.end} centerToEndArc={RegionAtlasPlan.Length(route.points)-route.stopArc:F3} noseToBeam={gap:F3} beamAboveGround={above:F3}");
                    RegionSceneCapture.Frame(camera,node.position,5);RegionSceneCapture.Capture(camera,Output+"/"+id+"-停车姿态.png");
                }finally{
                    foreach(var car in copies)Object.DestroyImmediate(car);
                    if(temp){foreach(var o in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        o.transient=false;var mesh=o.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
                    }Object.DestroyImmediate(temp);}
                }
            }
            File.WriteAllLines(Output+"/preview.txt",notes);Debug.Log("NETWORK_STATION_BUFFERS_PREVIEWED");
        }
        static Dictionary<string,AtlasNetworkRoute> Routes(RegionAtlasPlan plan,float clearance){
            var found=new Dictionary<string,AtlasNetworkRoute>();var seen=new HashSet<string>();
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            while(queue.Count>0){
                var path=queue.Dequeue();var route=AtlasNetworkNavigation.Build(plan.railNetwork,path,clearance);
                if(route.end==AtlasNetworkEnd.Terminus){found[route.endNodeId]=route;continue;}
                if(route.end!=AtlasNetworkEnd.Decision)continue;
                var d=route.decisions.Last();if(!seen.Add(d.nodeId+"/"+d.incomingEdgeId))continue;
                foreach(var option in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(path,d,option));
            }
            return found;
        }
        static RegionAtlasPlan Open(out RegionAtlasWorld world){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅供已保存场景后台制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            if(plan.worldId!="atlas-v6-7E40A9F17DCE")throw new InvalidDataException("本次安装只针对已核对的保存世界。");
            return plan;
        }
        static IEnumerable<Vector3> Vertices(Transform root)=>root.GetComponentsInChildren<MeshFilter>().SelectMany(f=>f.sharedMesh.vertices.Select(f.transform.TransformPoint));
        static void CheckSource(Transform stop,RegionAtlasWorld world){
            var source=world.profile.terminusStop.GetComponentsInChildren<MeshFilter>();
            var actual=stop.GetComponentsInChildren<MeshFilter>();
            if(actual.Length!=source.Length||actual.Any(f=>!source.Any(s=>s.name==f.name&&s.sharedMesh==f.sharedMesh)))throw new InvalidDataException("车挡未引用原模板网格。");
        }
        static void Shots(Camera camera,Vector3 p,string name){
            camera.cullingMask&=~(1<<31);
            foreach(float size in new[]{23f,3.5f}){
                RegionSceneCapture.Frame(camera,p,size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");
                RegionSceneCapture.Capture(camera,Output+"/"+name+"-"+size+".png");
            }
        }
        public static void Install(){
            var plan=Open(out var world);
            if(!File.Exists(Output+"/preview.txt")||!File.Exists(Output+"/scene-before.unity"))throw new InvalidDataException("须先保存备份、检查预览。");
            var site=plan.sites.Single(s=>s.id==Sites[0]);var block=world.initialRegions.Single(e=>e.index==site.regionIndex);
            var name=AtlasTerminusView.StationName(site.id);
            if(block.visual.transform.Find(name))throw new InvalidOperationException("场景已有此车挡。");
            AtlasTerminusView.BuildNetworkStations(plan,world.profile,site.regionIndex,block.visual.transform);
            CheckSource(block.visual.transform.Find(name),world);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("场景保存失败。");
            plan=Open(out world);var saved=world.initialRegions.Single(e=>e.index==site.regionIndex).visual.transform.Find(name);
            CheckSource(saved,world);
            Shots(Object.FindObjectOfType<RegionAtlasView>().mapCamera,plan.railNetwork.nodes.Single(n=>n.siteId==site.id).position,"installed");
            Debug.Log("NETWORK_STATION_BUFFER_REOPENED");
        }
    }
}
