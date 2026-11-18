using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Snowrail.Map.Regions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class WornYardStudy
    {
        const string Output="../../美术/地区远征-住户雪院";
        public static void Capture()=>CaptureSites(null);
        public static void CaptureSavedHome()=>CaptureSites("site-n4793");
        static void CaptureSites(string only){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台取景。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();
            world.persist=false;world.Initialize();
            var plan=world.Plan;var view=Object.FindObjectOfType<RegionAtlasView>();
            Directory.CreateDirectory(Output);var notes=new List<string>{plan.worldId,"mapHalfHeight="+view.nearSize};
            foreach(var home in plan.sites.Where(s=>s.inhabitedHousehold&&(only==null||s.id==only))){
                var data=world.LoadFacts(home.regionIndex);var saved=world.initialRegions.FirstOrDefault(e=>e.index==home.regionIndex);
                GameObject temp=null;try{
                    var root=saved?.visual;
                    if(!root){root=temp=new GameObject("雪院现场");var build=RegionAtlasVisuals.Build(plan,world.profile,data,world.Field,root.transform);while(build.MoveNext()){}}
                    var mark=root.transform.Find(AtlasWornYard.Name(home))?.gameObject;
                    if(!mark&&saved!=null)mark=AtlasWornYard.Build(plan,world.profile,data,home,root.transform);
                    if(!mark)throw new InvalidDataException("缺少雪院："+home.id);
                    var holder=root.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");
                    var smoke=holder.GetComponentsInChildren<ParticleSystem>().Single(s=>s.name=="住户炉烟");smoke.Simulate(4,false,true);smoke.Pause();
                    var camera=view.mapCamera;camera.cullingMask&=~(1<<31);
                    void Shot(string suffix,float size){RegionSceneCapture.Frame(camera,home.position,size);RegionSceneCapture.Capture(camera,Output+"/"+home.id+"-"+suffix+".png");}
                    mark.SetActive(false);if(notes.Count==2)Shot("warmup",view.nearSize);Shot("before",view.nearSize);mark.SetActive(true);Shot("after",view.nearSize);Shot("yard",5);
                    if(!AtlasWaysideReading.TryRead(world,home.position,3,out var along,out var error)||
                       !AtlasExplorationBundle.TryCapture(world,home.position,3,Vector2.zero,Vector2.up,1,"worn-yard",31,out var bundle,out error))throw new InvalidDataException(error);
                    if(!along.inhabitedHouseholds.Contains(plan.worldId+"/"+home.id)||JsonUtility.ToJson(along)!=JsonUtility.ToJson(AtlasWaysideReading.FromArea(world,bundle.context.Area)))throw new InvalidDataException("住户现场事实不一致。");
                    var m=mark.GetComponent<MeshFilter>().sharedMesh;
                    notes.Add(home.id+" savedRegion="+(saved!=null)+" yardBounds="+m.bounds.size+" household=true sameLocalReading=true");
                }finally{if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
            }
            File.WriteAllLines(Output+(only==null?"/result.txt":"/saved-home.txt"),notes);Debug.Log("WORN_YARD_CAPTURED "+plan.worldId);
        }
        public static void Install(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台接入。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            if(File.ReadAllLines(Output+"/result.txt")[0]!=plan.worldId)throw new InvalidOperationException("未核对当前世界的院地。");
            string scene=EditorSceneManager.GetActiveScene().path;var savedNames=new List<string>();
            foreach(var entry in world.initialRegions){
                var homes=plan.sites.Where(s=>s.regionIndex==entry.index&&s.inhabitedHousehold).ToArray();if(homes.Length==0)continue;
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                foreach(var home in homes){
                    string name=AtlasWornYard.Name(home);savedNames.Add(name);
                    if(entry.visual.transform.Find(name))continue;
                    var go=AtlasWornYard.Build(plan,world.profile,data,home,entry.visual.transform);
                    if(!go)throw new InvalidDataException("无法保存雪院："+home.id);
                    string mesh=Path.GetDirectoryName(scene)+"/yard-"+home.id+".asset";
                    var mf=go.GetComponent<MeshFilter>();if(AssetDatabase.LoadMainAssetAtPath(mesh))throw new IOException("已有同名网格："+mesh);
                    AssetDatabase.CreateAsset(mf.sharedMesh,mesh);go.GetComponent<AtlasGeneratedMeshOwner>().transient=false;
                }
            }
            AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("雪院保存失败。");
            CurrentSandbox.Open();world=Object.FindObjectOfType<RegionAtlasWorld>();
            foreach(var name in savedNames){var found=world.initialRegions.SelectMany(e=>e.visual.GetComponentsInChildren<MeshFilter>(true)).Single(f=>f.name==name);if(!AssetDatabase.Contains(found.sharedMesh))throw new InvalidDataException(name);}
            File.WriteAllLines(Output+"/installed.txt",new[]{plan.worldId,"reopened saved scene: "+string.Join(", ",savedNames)});Debug.Log("WORN_YARD_INSTALLED "+plan.worldId);
        }
    }
}
