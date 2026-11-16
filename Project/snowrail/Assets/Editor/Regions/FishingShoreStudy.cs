using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class FishingShoreStudy
    {
        public const string Output="../../美术/地区远征-渔村岸边";
        public static void Capture(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台查看。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,p);
            Directory.CreateDirectory(Output);var notes=new List<string>{plan.worldId,"savedIceFish="+plan.iceFishing.Length};
            var selected=AtlasIceFishPlanner.Select(plan,p);notes.Add("currentRulesIceFish="+selected.Length);
            foreach(var f in selected)notes.Add(JsonUtility.ToJson(f));
            foreach(var site in plan.sites.Where(s=>s.scale=="Village"&&s.livelihood=="fishing")){
                var entry=world.initialRegions.FirstOrDefault(e=>e.index==site.regionIndex);GameObject temp=null;
                try{
                    if(entry==null){temp=new GameObject("当前渔村现场");var build=RegionAtlasVisuals.Build(plan,p,field.Generate(site.regionIndex),field,temp.transform);while(build.MoveNext()){}}
                    var data=entry!=null?JsonUtility.FromJson<AtlasRegionData>(entry.document.text):field.Generate(site.regionIndex);
                    var path=FishingBankProbe.Find(plan,p,data,field,site);
                    notes.Add(site.id+" dryBankRoute="+(path==null?"none":path.Length.ToString()));
                    var relaxed=FishingBankProbe.Find(plan,p,data,field,site,4);
                    notes.Add(site.id+" diagnosisOnlyStep4="+(relaxed==null?"none":relaxed.Length+" cells, largestRise="+Enumerable.Range(1,relaxed.Length-1).Max(i=>Mathf.Abs(relaxed[i].y-relaxed[i-1].y))));
                    if(path!=null)File.WriteAllLines(Output+"/"+site.id+"-path.txt",path.Select(q=>q.ToString("F3")));
                    var water=plan.nature.cells[site.waterSource];
                    notes.Add(site.id+" sourceWater="+JsonUtility.ToJson(water)+" radius="+site.radius);
                    var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
                    RegionSceneCapture.Frame(camera,site.position,23);RegionSceneCapture.Capture(camera,Output+"/"+site.id+"-map.png");
                    RegionSceneCapture.Frame(camera,site.position,8);RegionSceneCapture.Capture(camera,Output+"/"+site.id+"-close.png");
                }finally{if(temp){foreach(var o in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){o.transient=false;Object.DestroyImmediate(o.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
            }
            File.WriteAllLines(Output+"/shore.txt",notes);Debug.Log("FISHING_SHORE_CAPTURED");
        }
    }
}
