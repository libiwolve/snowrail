using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    // Photographs the saved break from reachable stopping positions; never grants knowledge or crosses it.
    public static class CraterLineStudy
    {
        const string Out="../../美术/地区远征-核坑旧线去向";
        public static void CaptureLandslide(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台当前世界取景。");
            const string folder="../../美术/地区远征-落石支线查阅";
            CurrentSandbox.Open();Directory.CreateDirectory(folder);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;var net=plan.railNetwork;var p=world.profile;var field=world.Field;
            var report=plan.reports.Single(r=>r.hazardEdgeId=="edge-25");
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());var seen=new HashSet<string>();
            AtlasNetworkRoute approach=null;List<AtlasNetworkChoice> selected=null;
            while(queue.Count>0){var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(net,choices,p.routeRules.stopBeforeGap);
                if(route.end!=AtlasNetworkEnd.Decision)continue;var d=route.decisions.Last();
                if(d.nodeId==report.junctionNodeId&&d.incomingEdgeId==report.approachEdgeId){approach=route;selected=choices;break;}
                if(seen.Add(d.nodeId+"/"+d.incomingEdgeId))foreach(var id in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,id));
            }
            if(approach==null)throw new InvalidDataException("记录前岔口不可达。");
            var decision=approach.decisions.Last();var blocked=AtlasNetworkNavigation.Build(net,AtlasNetworkNavigation.Choose(selected,decision,report.outgoingEdgeId),p.routeRules.stopBeforeGap);
            if(blocked.end!=AtlasNetworkEnd.Obstruction||blocked.blockedEdgeId!=report.hazardEdgeId)throw new InvalidDataException("记录与实际停车线不符。");
            var stop=AtlasRailGeometry.At(blocked.points,blocked.stopArc);
            var notes=new List<string>{plan.worldId,"Static reachable-route samples. No actual train drive or return ride.",
                "approach="+string.Join(">",selected.Select(c=>c.edgeId)),"junctionArc="+decision.arc+" reportArc="+RegionAtlasPlan.ClosestArc(approach.points,report.railPosition),
                "stopArc="+blocked.stopArc+" stop="+stop.ToString("F4")+" fromDecision="+(blocked.stopArc-decision.arc),
                "outgoing="+report.outgoingEdgeId+" hazard="+blocked.hazardId};
            var beforeMemory=JsonUtility.ToJson(world.Memory);
            AtlasExplorationBundle Bundle(Vector3 q,string name){
                if(!AtlasExplorationBundle.TryCapture(world,q,3,Vector2.zero,Vector2.up,1,"landslide-reading",0,out var bundle,out var error))throw new InvalidDataException(error);
                if(!AtlasWaysideReading.TryRead(world,q,3,out var along,out error)||JsonUtility.ToJson(along)!=JsonUtility.ToJson(AtlasWaysideReading.FromArea(world,bundle.context.Area)))throw new InvalidDataException("沿途与探险读数不符。");
                File.WriteAllText(folder+"/"+name+".json",bundle.ToJson(true));return bundle;
            }
            var recordBefore=Bundle(report.railPosition,"record-before");var stopBefore=Bundle(stop,"stop-before");
            var hazard=net.hazards.Single(h=>h.id==blocked.hazardId);var hazardEdge=net.edges.Single(e=>e.id==hazard.edgeId);
            var damagePoint=AtlasRailGeometry.At(hazardEdge.points,(hazard.fromArc+hazard.toArc)*.5f);
            var damageBefore=Bundle(damagePoint,"damage-before");
            if(beforeMemory!=JsonUtility.ToJson(world.Memory))throw new InvalidDataException("查询改了知识。");
            if(recordBefore.networkDamage.damage.Length!=0||stopBefore.networkDamage.damage.Length!=0||!damageBefore.networkDamage.damage.Any(h=>h.id==blocked.hazardId))throw new InvalidDataException("记录点与现场损坏范围不符。");
            if(AtlasRouteIntel.Read(world,report.id,report.railPosition,false,false))throw new InvalidDataException("行驶时读到了记录。");
            if(!AtlasRouteIntel.Read(world,report.id,report.railPosition,true,false)||!AtlasRouteIntel.Read(world,report.id,report.railPosition,true,false))throw new InvalidDataException("停车查阅失败。");
            if(!world.Memory.knownNetworkEdges.SequenceEqual(new[]{"edge-25"})||!world.Memory.readNetworkReports.SequenceEqual(new[]{report.id}))throw new InvalidDataException("查阅多授予了知识。");
            if(Bundle(report.railPosition,"record-after").ToJson()!=recordBefore.ToJson()||Bundle(stop,"stop-after").ToJson()!=stopBefore.ToJson()||Bundle(damagePoint,"damage-after").ToJson()!=damageBefore.ToJson())throw new InvalidDataException("查阅修改了地理事实。");
            foreach(var id in decision.options){bool known=AtlasNetworkReports.KnownObstruction(world,decision.nodeId,id);
                if(known!=(id==report.outgoingEdgeId))throw new InvalidDataException("岔口知识方向错误。");notes.Add("choice="+id+" "+AtlasNetworkNavigation.Direction(plan,decision,id)+" knownBlocked="+known);}
            foreach(var r in plan.reports)if(!AtlasNetworkReports.Text(plan,r).Contains("驶入后需沿原轨退回。"))throw new InvalidDataException("某类损坏记录缺少后果说明。");
            notes.Add("Radius3: record=0 damage, stop=0 damage, damage-center=1 damage; stop is 8 original arc units before near break. Damage-center export is authoring-only, not a reachable train position.");
            notes.Add(AtlasNetworkReports.Text(plan,report));
            var root=new GameObject("落石支线局部取景");var view=Object.FindObjectOfType<RegionAtlasView>();var cam=view.mapCamera;
            cam.aspect=16f/9;cam.orthographic=true;cam.cullingMask&=~(1<<31);
            try{
                foreach(int region in new[]{10,11}){var part=new GameObject(plan.regions[region].id);part.transform.SetParent(root.transform,false);var build=RegionAtlasVisuals.Build(plan,p,world.LoadFacts(region),field,part.transform);while(build.MoveNext()){} }
                view.FrameSandbox(plan,field,report.railPosition,view.nearSize,true);Photo(cam,"record-map");
                RegionSceneCapture.Frame(cam,report.position,7);Photo(cam,"record-close");
                view.FrameSandbox(plan,field,net.nodes.Single(n=>n.id==decision.nodeId).position,view.nearSize,true);Photo(cam,"junction-map");
                view.FrameSandbox(plan,field,stop,view.nearSize,true);Photo(cam,"stop-map");
                var front=AtlasRailGeometry.At(blocked.points,blocked.stopArc+.6f);var back=AtlasRailGeometry.At(blocked.points,blocked.stopArc-.6f);
                RegionAtlasView.WindowPose(stop,Quaternion.LookRotation(front-back),out var eye,out var look);view.windowCamera.aspect=16f/9;
                view.windowCamera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));Photo(view.windowCamera,"stop-window");
                File.WriteAllLines(folder+"/route-and-reading.txt",notes);Debug.Log("LANDSLIDE_ROUTE_READING_PASS");
            }finally{
                foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!UnityEditor.AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);}Object.DestroyImmediate(root);
            }
            void Photo(Camera c,string name){RegionSceneCapture.Capture(c,folder+"/warmup.png");RegionSceneCapture.Capture(c,folder+"/"+name+".png");}
        }
        public static void Capture(){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("只读取已有本地世界。");
            CurrentSandbox.Open();Directory.CreateDirectory(Out);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var net=plan.railNetwork;
            var hazard=net.hazards.Single(h=>h.kind==AtlasNetworkHazardKind.NuclearGap);
            var edge=net.edges.Single(e=>e.id==hazard.edgeId);
            var view=Object.FindObjectOfType<RegionAtlasView>();var field=new RegionAtlasField(plan,p);
            var notes=new List<string>{plan.worldId,edge.id+" "+edge.fromNodeId+" -> "+edge.toNodeId,
                "Static authoring photos from route stopArc. No play, knowledge grant or scene save."};
            var lipA=AtlasRailGeometry.At(edge.points,hazard.fromArc);var lipB=AtlasRailGeometry.At(edge.points,hazard.toArc);
            var cam=view.mapCamera;cam.orthographic=true;cam.aspect=16f/9;cam.cullingMask&=~(1<<31);
            void Frame(Vector3 focus,float size){view.FrameSandbox(plan,field,focus,size,true);}
            void Shot(Camera c,string name){RegionSceneCapture.Capture(c,Out+"/warm.png");RegionSceneCapture.Capture(c,Out+"/"+name+".png");}
            void CheckRegion(Vector3 at){if(!plan.Coordinates(at,out int ri,out _,out _)||!world.initialRegions.Any(b=>b.index==ri))throw new InvalidDataException("照片需要的地区未保留。");}
            CheckRegion(lipA);CheckRegion(lipB);
            var queue=new Queue<List<AtlasNetworkChoice>>();queue.Enqueue(new List<AtlasNetworkChoice>());
            var seen=new HashSet<string>();var photographed=new HashSet<string>();
            while(queue.Count>0){
                var choices=queue.Dequeue();var route=AtlasNetworkNavigation.Build(net,choices,p.routeRules.stopBeforeGap);
                if(route.end==AtlasNetworkEnd.Decision){var d=route.decisions.Last();
                    if(seen.Add(d.nodeId+"/"+d.incomingEdgeId))foreach(var id in d.options)queue.Enqueue(AtlasNetworkNavigation.Choose(choices,d,id));
                    continue;}
                if(route.hazardId!=hazard.id||!photographed.Add(route.endNodeId))continue;
                var towardVillage=route.endNodeId==edge.fromNodeId;string label=towardVillage?"toward-village":"from-village";
                foreach(float ahead in new[]{20f,0f}){
                    var arc=route.stopArc-ahead;var q=AtlasRailGeometry.At(route.points,arc);CheckRegion(q);
                    for(int i=0;i<view.journey.cars.Length;i++){
                        float s=arc-view.journey.spacing*i;var a=AtlasRailGeometry.At(route.points,s-.6f);var b=AtlasRailGeometry.At(route.points,s+.6f);
                        view.journey.cars[i].SetPositionAndRotation((a+b)*.5f,Quaternion.LookRotation(b-a));}
                    Frame(q,view.nearSize);var far=cam.WorldToViewportPoint(towardVillage?lipB:lipA);
                    Shot(cam,label+"-"+ahead+"-map");
                    var car=view.journey.cars[0];RegionAtlasView.WindowPose(car.position,car.rotation,out var eye,out var look);
                    var win=view.windowCamera;win.aspect=16f/9;win.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look));
                    Shot(win,label+"-"+ahead+"-window");
                    notes.Add(label+" beforeStop="+ahead+" route="+string.Join(">",choices.Select(c=>c.edgeId))+" rail="+q.ToString("F4")+" size="+view.nearSize+" farLipViewport="+far.ToString("F3")+" windowFarLip="+win.WorldToViewportPoint(towardVillage?lipB:lipA).ToString("F3"));
                }
            }
            if(photographed.Count==0)throw new InvalidDataException("没有从出发站可达的核坑停车点。");
            var site=plan.sites.Single(s=>s.id==net.nodes.Single(n=>n.id==edge.toNodeId).siteId);CheckRegion(site.position);
            var tail=RegionAtlasPlan.Length(edge.points)-hazard.toArc;
            var middle=AtlasRailGeometry.At(edge.points,hazard.toArc+tail*.5f);CheckRegion(middle);
            RegionSceneCapture.Frame(cam,(lipA+lipB)*.5f,23);Shot(cam,"break");
            RegionSceneCapture.Frame(cam,middle,23);Shot(cam,"far-route");
            Frame(site.railPosition,view.nearSize);Shot(cam,"destination");
            notes.Add($"gap={hazard.fromArc:F3}..{hazard.toArc:F3} A={lipA:F3} B={lipB:F3} routeAfterGap={tail:F3} to={site.id} {site.name} {site.position:F3}");
            File.WriteAllLines(Out+"/capture.txt",notes);Debug.Log("CRATER_LINE_CAPTURED sides="+photographed.Count);
        }
    }
}
