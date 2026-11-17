using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools.Regions
{
    public static class SanctuaryCropCapture
    {
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera){
            var s=plan.sanctuaries.Single();var initial=world.initialRegions.Single(r=>r.index==s.regionIndex);
            var holder=initial.visual.transform.Find("桃花源 · 地热粮谷 ["+s.id+"]");
            var modules=world.profile.sanctuary.farm.modules;
            string folder="../../美术/地区远征-粮谷作物/"+plan.worldId;Directory.CreateDirectory(folder);
            int crops=0;
            foreach(var module in modules){
                if(!AssetDatabase.GetAssetPath(module.prefab).StartsWith(SanctuaryCropArt.Folder+"/",StringComparison.Ordinal))continue;
                var b=AtlasSettlementEdges.ModuleBounds(module);
                if(b.min.y<-.01f||new Vector2(Mathf.Max(Mathf.Abs(b.min.x),Mathf.Abs(b.max.x)),Mathf.Max(Mathf.Abs(b.min.z),Mathf.Abs(b.max.z))).magnitude>world.profile.sanctuary.farm.radius)
                    throw new InvalidDataException("农区模型超出统一占地");crops++;
            }
            if(crops!=4||holder.GetComponentsInChildren<MeshFilter>().Count(f=>f.name=="清楚的暖土垄")!=4)throw new InvalidDataException("四座暖棚未接入新作物");
            RegionSceneCapture.Frame(camera,s.position,10);RegionSceneCapture.Capture(camera,folder+"/粮谷近处.png");
            var old=new System.Collections.Generic.List<GameObject>();
            try{
                for(int i=0;i<4;i++){
                    var child=holder.GetChild(i);bool wheat=modules[i].prefab.name.Contains("麦");
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(SanctuaryCropArt.Sources+(wheat?"小麦暖棚":"土豆暖棚")+".prefab");
                    var copy=Object.Instantiate(prefab,holder);old.Add(copy);copy.transform.localPosition=child.localPosition;copy.transform.localRotation=child.localRotation;copy.transform.localScale=child.localScale;child.gameObject.SetActive(false);
                }
                RegionSceneCapture.Capture(camera,folder+"/粮谷之前.png");
            }finally{foreach(var o in old)Object.DestroyImmediate(o);for(int i=0;i<4;i++)holder.GetChild(i).gameObject.SetActive(true);}
            for(int i=0;i<2;i++){
                var focus=holder.TransformPoint(modules[i].offset);RegionSceneCapture.Frame(camera,focus,2.7f);
                RegionSceneCapture.Capture(camera,folder+(i==0?"/麦田.png":"/薯田.png"));
            }
            RegionSceneCapture.Frame(camera,s.position,23);RegionSceneCapture.Capture(camera,folder+"/群山中的粮谷.png");
            camera.orthographic=false;camera.fieldOfView=65;camera.nearClipPlane=.05f;
            camera.transform.position=s.approach+Vector3.up*1.5f;camera.transform.LookAt(s.entrance+Vector3.up*.7f);
            RegionSceneCapture.Capture(camera,folder+"/窄口.png");
            File.WriteAllText(folder+"/result.txt",plan.worldId+"\n"+s.id+" four crop modules, two wheat/two potato; original greenhouse envelope and farm footprint retained; actual saved-scene static views. No crop yield, trade, sunlight or exploration simulation.");
            Debug.Log("SANCTUARY_CROPS_PASS "+folder);
        }
    }
}
