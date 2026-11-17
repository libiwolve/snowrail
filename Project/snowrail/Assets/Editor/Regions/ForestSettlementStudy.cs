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
    public static class ForestSettlementStudy
    {
        const string Output="../../美术/地区远征-薪柴户与林缘旧迹";
        public static void Capture(){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅供已保存世界后台制作。");
            CurrentSandbox.Open();Directory.CreateDirectory(Output);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();world.persist=false;world.Initialize();
            var plan=world.Plan;var view=Object.FindObjectOfType<RegionAtlasView>();var cam=view.mapCamera;
            cam.orthographic=true;cam.aspect=16f/9;cam.cullingMask&=~(1<<31);
            var home=plan.sites.Single(s=>s.id=="household-n569");var trace=plan.traces.OrderBy(t=>AtlasTracePlanner.Horizontal(home.position,t.position)).First();
            var rail=Vector3.zero;float nearest=float.PositiveInfinity;
            foreach(var line in plan.RailLines())for(int i=1;i<line.Length;i++){
                var a=line[i-1];var b=line[i];var flat=b-a;flat.y=0;var t=Mathf.Clamp01(Vector3.Dot(home.position-a,flat)/Mathf.Max(.000001f,flat.sqrMagnitude));
                var q=Vector3.Lerp(a,b,t);float d=AtlasTracePlanner.Horizontal(home.position,q);if(d<nearest){nearest=d;rail=q;}
            }
            if(!plan.Coordinates(rail,out int rr,out _,out _))throw new InvalidDataException("未知轨道位置。");
            var roots=new List<GameObject>();var memory=JsonUtility.ToJson(world.Memory);var logs=new List<string>{plan.worldId,$"home={home.id} trace={trace.id} nearestRail={nearest:F3} homeToTrace={AtlasTracePlanner.Horizontal(home.position,trace.position):F3}"};
            try{
                foreach(var i in new[]{rr,home.regionIndex,trace.regionIndex}.Distinct()){
                    if(world.initialRegions.Any(r=>r.index==i))continue;
                    var root=new GameObject("林缘对照 "+i);roots.Add(root);var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(i),world.Field,root.transform);while(build.MoveNext()){}
                    foreach(var s in root.GetComponentsInChildren<ParticleSystem>().Where(s=>s.name=="住户炉烟")){s.Simulate(4,false,true);s.Pause();}
                }
                foreach(var item in new[]{("rail",rail),("home",home.position),("trace",trace.position)}){
                    view.FrameSandbox(plan,world.Field,item.Item2,view.nearSize,true);
                    var vp=cam.WorldToViewportPoint(home.position);logs.Add(item.Item1+" pos="+item.Item2.ToString("F4")+" homeViewport="+vp.ToString("F3"));
                    Photo(item.Item1+"-map");
                    if(item.Item1!="rail"){RegionSceneCapture.Frame(cam,item.Item2,5);Photo(item.Item1+"-close");}
                    if(!AtlasWaysideReading.TryRead(world,item.Item2,3,out var reading,out var error)||
                       !AtlasExplorationBundle.TryCapture(world,item.Item2,3,Vector2.zero,Vector2.up,1,"forest-settlement-study",0,out var bundle,out error))throw new InvalidDataException(error);
                    if(JsonUtility.ToJson(reading)!=JsonUtility.ToJson(AtlasWaysideReading.FromArea(world,bundle.context.Area)))throw new InvalidDataException("同位置沿途与探险查询不一致。");
                    bool containsHome=reading.inhabitedHouseholds.Contains(plan.worldId+"/"+home.id);
                    bool containsTrace=reading.humanTraces.Contains(plan.worldId+"/"+trace.id);
                    if(containsHome!=(item.Item1=="home")||containsTrace!=(item.Item1=="trace"))throw new InvalidDataException("住户与运材旧址关联错误："+item.Item1+" "+string.Join(",",reading.humanTraces));
                    logs.Add(item.Item1+" inhabited="+string.Join(",",reading.inhabitedHouseholds)+" traces="+string.Join(",",reading.humanTraces)+" localFactsMatch=true");
                    File.WriteAllText(Output+"/"+item.Item1+"-bundle.json",bundle.ToJson(true));
                }
                if(memory!=JsonUtility.ToJson(world.Memory))throw new InvalidDataException("查询修改玩家知识。");
                File.WriteAllLines(Output+"/capture.txt",logs);Debug.Log("FOREST_SETTLEMENT_CAPTURED "+plan.worldId);
            }finally{foreach(var root in roots){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;var mesh=owner.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);}Object.DestroyImmediate(root);}}
            void Photo(string name){RegionSceneCapture.Capture(cam,Output+"/warm.png");RegionSceneCapture.Capture(cam,Output+"/"+name+".png");}
        }
    }
}
