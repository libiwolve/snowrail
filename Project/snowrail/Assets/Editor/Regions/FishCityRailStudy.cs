using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Inspect the current fishing city and actual station approaches without saving temporary regions.
    public static class FishCityRailStudy
    {
        const string Output="../../美术/地区远征-渔业城站岸";
        public static void Capture(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作取景。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            var site=plan.sites.Single(s=>s.scale=="City"&&s.livelihood=="fishing");
            var node=plan.railNetwork.nodes.Single(n=>n.siteId==site.id);
            var root=new GameObject("渔业城当前站岸取景");
            var notes=new List<string>{plan.worldId,"Static full-knowledge authoring capture; no train movement or scene save.",
                site.id+" region="+site.regionIndex+" waterSource="+site.waterSource+" node="+node.id};
            try{
                if(world.initialRegions.Any(r=>r.index==site.regionIndex))throw new InvalidDataException("此取景限于未保存的后续地区。");
                var data=field.Generate(site.regionIndex);var task=RegionAtlasVisuals.Build(plan,p,data,field,root.transform);while(task.MoveNext()){}
                var path=AtlasLogHaulPath.Find(plan,p,data,site,p.fishHaul);
                if(p.fishHaul){
                    if(path==null){File.WriteAllText(Output+"/city-ground.json",JsonUtility.ToJson(data));throw new InvalidDataException("当前渔业城没有满足干地与净空条件的运输雪迹。");}
                    var trail=root.transform.Find(p.fishHaul.label+" ["+site.id+"]");if(!trail)throw new InvalidDataException("源生成未接入雪迹。");
                    if(!trail.Find("站旁搬运木踏步"))throw new InvalidDataException("当前站口缺少预期踏步与木台。");
                    foreach(var filter in trail.GetComponentsInChildren<MeshFilter>()){
                        var v=filter.sharedMesh.vertices;var t=filter.sharedMesh.triangles;
                        if(filter.name=="站旁搬运木踏步"||filter.name=="踏步边缘残雪"){
                            foreach(var q in v){if(AtlasLateTraceSpace.RailDistance(plan,q)<1.25f||!plan.Coordinates(q,out int ri,out int x,out int z)||ri!=data.index||data.cells[z*plan.cellColumns+x].water)throw new InvalidDataException("木踏步进入轨道净空或水面。");}
                            continue;
                        }
                        for(int i=0;i<t.Length;i+=3){var q=(v[t[i]]+v[t[i+1]]+v[t[i+2]])/3;
                            if(!plan.Coordinates(q,out int ri,out int x,out int z)||ri!=data.index)throw new InvalidDataException("雪迹离开原地区。");
                            var c=data.cells[z*plan.cellColumns+x];float lift=q.y-c.groundHeight;
                            if(c.water||c.tree||lift<.012f||lift>.029f||AtlasLateTraceSpace.RailDistance(plan,q)<1.25f)throw new InvalidDataException("雪迹离开干地或进入铁路净空。");
                        }
                    }
                    notes.Add("haul cells="+path.Length+" length="+RegionAtlasPlan.Length(path)+" maxStep="+Enumerable.Range(1,path.Length-1).Max(i=>Mathf.Abs(path[i].y-path[i-1].y)));
                    File.WriteAllText(Output+"/path.json",JsonUtility.ToJson(new PathRecord{points=path},true));
                    // Compare the unchanged timber geometry with the already saved first town.
                    foreach(var entry in world.initialRegions){var facts=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                        foreach(var town in plan.sites.Where(s=>s.regionIndex==entry.index&&s.scale=="Town"&&s.livelihood=="forestry")){
                            var line=AtlasLogHaulPath.Find(plan,p,facts,town);var saved=entry.visual.transform.Find(AtlasLogHaulView.Name(town));
                            if((line!=null)!=(saved!=null))throw new InvalidDataException("原木场雪迹选址改变。");if(line==null)continue;
                            var check=AtlasLogHaulView.Build(p,town,line,root.transform);
                            var before=saved.GetComponentsInChildren<MeshFilter>();var after=check.GetComponentsInChildren<MeshFilter>();
                            if(before.Length!=after.Length||before.Where((f,i)=>!f.sharedMesh.vertices.SequenceEqual(after[i].sharedMesh.vertices)||!f.sharedMesh.triangles.SequenceEqual(after[i].sharedMesh.triangles)).Any())throw new InvalidDataException("原木场雪迹网格改变。");
                            notes.Add("Existing forestry geometry unchanged: "+town.id);
                            foreach(var owner in check.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(check);
                        }
                    }
                }
                var view=Object.FindObjectOfType<RegionAtlasView>();var cam=view.mapCamera;cam.cullingMask&=~(1<<31);cam.aspect=16f/9;
                if(path!=null){RegionSceneCapture.Frame(cam,(path[0]+path[path.Length-1])*.5f,6);Shot(cam,"haul-close");
                    var focus=path[path.Length-1]+Vector3.up*.5f;cam.orthographic=true;cam.orthographicSize=2.5f;cam.transform.position=focus+new Vector3(-6,3,-5);cam.transform.LookAt(focus);Shot(cam,"steps-side");}
                foreach(float size in new[]{12f,23f,42f}){RegionSceneCapture.Frame(cam,site.position,size);Shot(cam,"city-"+size);}
                var combo=p.Template(site);
                for(int i=0;i<combo.modules.Length;i++){var m=combo.modules[i];notes.Add("module="+i+" prefab="+m.prefab.name+" offset="+m.offset+" bounds="+AtlasSettlementEdges.ModuleBounds(m));}
                foreach(var edge in plan.railNetwork.edges.Where(e=>e.fromNodeId==node.id||e.toNodeId==node.id)){
                    var other=plan.railNetwork.edges.Single(e=>e.id!=edge.id&&(e.fromNodeId==node.id||e.toNodeId==node.id));
                    var turn=AtlasNetworkJunctions.Turn(plan.railNetwork,node.id,other.id,edge.id);
                    var port=RegionAtlasPlan.ClosestArc(turn,site.railPosition);
                    var approach=AtlasNetworkJunctions.Slice(turn,port,RegionAtlasPlan.Length(turn));
                    var segment=AtlasNetworkJunctions.Edge(plan.railNetwork,edge);
                    if(edge.toNodeId==node.id)segment=segment.Reverse().ToArray();
                    if(Vector3.Distance(approach.Last(),segment[0])>.002f)throw new InvalidDataException("取景线路没有连续接入通过站弯道。");
                    var line=approach.Concat(segment.Skip(1)).ToArray();
                    foreach(float arc in new[]{0f,20f,45f}){
                        var pos=AtlasRailGeometry.At(line,arc);RegionSceneCapture.Frame(cam,pos,23);Shot(cam,edge.id+"-"+arc+"-map");
                        var toward=AtlasRailGeometry.At(line,Mathf.Max(0,arc-.6f))-AtlasRailGeometry.At(line,arc+.6f);
                        RegionAtlasView.WindowPose(pos,Quaternion.LookRotation(toward),out var eye,out var look);
                        view.windowCamera.aspect=16f/9;view.windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));Shot(view.windowCamera,edge.id+"-"+arc+"-window");
                        notes.Add(edge.id+" arcFromStation="+arc+" pos="+pos.ToString("F5"));
                    }
                }
                File.WriteAllLines(Output+"/capture.txt",notes);Debug.Log("FISH_CITY_RAIL_CAPTURED");
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);}
                Object.DestroyImmediate(root);
            }
        }
        // Regional transition at the normal constrained follow-camera scale.
        public static void CaptureJourney(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作取景。");
            const string folder="../../美术/地区远征-渔城到林村";
            CurrentSandbox.Open();Directory.CreateDirectory(folder);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,world.profile);
            var site=plan.sites.Single(s=>s.scale=="City"&&s.livelihood=="fishing");
            var node=plan.railNetwork.nodes.Single(n=>n.siteId==site.id);
            var edges=plan.railNetwork.edges.Where(e=>e.fromNodeId==node.id||e.toNodeId==node.id).ToArray();
            var frames=new List<(string name,Vector3 position)>();
            foreach(var edge in edges){
                var other=edges.Single(e=>e.id!=edge.id);
                var turn=AtlasNetworkJunctions.Turn(plan.railNetwork,node.id,other.id,edge.id);
                var approach=AtlasNetworkJunctions.Slice(turn,RegionAtlasPlan.ClosestArc(turn,site.railPosition),RegionAtlasPlan.Length(turn));
                var segment=AtlasNetworkJunctions.Edge(plan.railNetwork,edge);
                if(edge.toNodeId==node.id)segment=segment.Reverse().ToArray();
                if(Vector3.Distance(approach.Last(),segment[0])>.002f)throw new InvalidDataException("站曲线不连续。");
                var line=approach.Concat(segment.Skip(1)).ToArray();
                foreach(float arc in edge.id=="edge-0"?new[]{0f,45f,90f,135f}:new[]{0f,25f,55f,85f}){
                    if(arc>RegionAtlasPlan.Length(line))throw new InvalidDataException("取景超出相邻线路。");
                    frames.Add((edge.id+"-"+arc,AtlasRailGeometry.At(line,arc)));
                }
            }
            var view=Object.FindObjectOfType<RegionAtlasView>();var cam=view.mapCamera;
            var state=EditorJsonUtility.ToJson(cam);var oldPos=cam.transform.position;var oldRot=cam.transform.rotation;
            var root=new GameObject("渔城沿轨过渡临时取景");
            var facts=new Dictionary<int,AtlasRegionData>();
            var notes=new List<string>{plan.worldId,"Static full-knowledge normal follow framing; no train movement, scene save or player discovery verification.","Cell counts use a horizontal radius of 30, not the camera footprint."};
            try{
                cam.orthographic=true;cam.aspect=16f/9;cam.cullingMask&=~(1<<31);
                var centers=frames.Select(f=>view.FrameSandbox(plan,field,f.position,view.nearSize,true)).ToArray();
                // Include neighboring ground within 100 units of a frame; do not rebuild the whole world.
                foreach(var region in plan.regions){
                    if(!centers.Any(c=>c.x+100>=region.origin.x&&c.x-100<=region.origin.x+plan.Width&&c.z+100>=region.origin.z&&c.z-100<=region.origin.z+plan.Depth))continue;
                    var saved=world.initialRegions.FirstOrDefault(r=>r.index==region.index);
                    var data=saved!=null?JsonUtility.FromJson<AtlasRegionData>(saved.document.text):field.Generate(region.index);
                    facts.Add(region.index,data);
                    if(saved==null){var child=new GameObject(region.id);child.transform.SetParent(root.transform,false);
                        var build=RegionAtlasVisuals.Build(plan,world.profile,data,field,child.transform);while(build.MoveNext()){}
                    }
                    notes.Add("loaded="+region.id+" saved="+(saved!=null));
                }
                foreach(var frame in frames){
                    var center=view.FrameSandbox(plan,field,frame.position,view.nearSize,true);
                    RegionSceneCapture.Capture(cam,folder+"/warmup.png");RegionSceneCapture.Capture(cam,folder+"/"+frame.name+".png");
                    var cells=new List<RegionCell>();
                    foreach(var data in facts.Values)foreach(var cell in data.cells){
                        var pos=plan.CellPosition(data.index,cell.column,cell.row,cell.height);
                        if(AtlasTracePlanner.Horizontal(pos,frame.position)<=30)cells.Add(cell);
                    }
                    notes.Add(frame.name+" pos="+frame.position.ToString("F4")+" center="+center.ToString("F4")+" size="+view.nearSize+
                        " cells="+cells.Count+" trees="+cells.Count(c=>c.tree)+" water="+cells.Count(c=>c.water)+" height="+cells.Min(c=>c.height).ToString("F2")+".."+cells.Max(c=>c.height).ToString("F2")+
                        " biomes="+string.Join(",",cells.GroupBy(c=>c.biome).Select(g=>g.Key+":"+g.Count())));
                }
                File.WriteAllLines(folder+"/capture.txt",notes);Debug.Log("FISH_CITY_TRANSITION_CAPTURED");
            }finally{
                EditorJsonUtility.FromJsonOverwrite(state,cam);cam.transform.SetPositionAndRotation(oldPos,oldRot);
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);}
                Object.DestroyImmediate(root);
            }
        }
        static void Shot(Camera camera,string name){RegionSceneCapture.Capture(camera,Output+"/warmup.png");RegionSceneCapture.Capture(camera,Output+"/"+name+".png");}
        [Serializable] sealed class PathRecord{public Vector3[] points;}
    }
}
