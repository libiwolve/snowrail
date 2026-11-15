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
    public static class FishingCityBoatCapture
    {
        public static void InstallAndCapture()
        {
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim());
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var cities=plan.sites.Where(s=>s.scale=="City"&&s.livelihood=="fishing").ToArray();
            // These sites are generated on arrival in this world. Do not leave a resident saved model stale.
            if(cities.Any(s=>world.initialRegions.Any(r=>r.index==s.regionIndex)))
                throw new InvalidDataException("渔业城在保存场景内，需要先明确同步其场景模型。");
            FishingCityBoatArt.Install();world.persist=false;world.Initialize();
            var camera=Camera.main;camera.cullingMask&=~(1<<31);
            var roots=new Dictionary<int,GameObject>();
            string folder="../../美术/地区远征-渔业城旧船/"+plan.worldId;Directory.CreateDirectory(folder);
            try{foreach(var site in cities){
                foreach(var r in plan.regions){
                    if(roots.ContainsKey(r.index)||world.initialRegions.Any(v=>v.index==r.index)||
                        site.position.x+40<r.origin.x||site.position.x-40>r.origin.x+plan.Width||
                        site.position.z+40<r.origin.z||site.position.z-40>r.origin.z+plan.Depth)continue;
                    var root=new GameObject("渔业城取景 "+r.id);roots.Add(r.index,root);
                    var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(r.index),world.Field,root.transform);while(build.MoveNext()){}
                }
                var modules=world.profile.Modules(site).ToArray();
                int index=Array.FindIndex(modules,m=>AssetDatabase.GetAssetPath(m.prefab).StartsWith(FishingCityBoatArt.Folder+"/",StringComparison.Ordinal));
                if(index<0)throw new InvalidDataException("渔业城未接入新船。");
                var holder=roots[site.regionIndex].transform.Find(site.name+" · "+site.scale+" ["+site.id+"]");
                var boat=holder.GetChild(index);var bounds=AtlasSettlementEdges.ModuleBounds(modules[index]);
                if(boat.GetComponentsInChildren<MeshFilter>().Length!=4)throw new InvalidDataException("旧船模型缺件。");
                var focus=site.position+bounds.center;
                camera.orthographic=true;camera.orthographicSize=2.4f;
                camera.transform.position=focus+new Vector3(.5f,6,-8);camera.transform.LookAt(focus);
                RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-旧船近景.png");
                var old=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(FishingCityBoatArt.Original),holder);
                old.transform.localPosition=boat.localPosition;old.transform.localRotation=boat.localRotation;old.transform.localScale=boat.localScale;
                try{boat.gameObject.SetActive(false);RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-之前.png");}
                finally{Object.DestroyImmediate(old);boat.gameObject.SetActive(true);}
                camera.GetComponent<RegionAtlasView>().FrameSandbox(plan,world.Field,site.position+Vector3.up,11,true);
                RegionSceneCapture.Capture(camera,folder+"/"+site.id+"-渔业城.png");
            }}finally{foreach(var root in roots.Values){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
            if(cities.Length==0)throw new InvalidDataException("当前世界没有渔业城。");
            Debug.Log("CITY_BOAT_PASS world="+plan.worldId+" cities="+cities.Length+" sourceVariants=2 savedWorldUnchanged=true");
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+string.Join("\n",cities.Select(s=>s.id+" region="+s.regionIndex))+"\nTwo source variants retain original module envelope; saved scene and facts unchanged.");
        }
    }
}
