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
    public static class CityRooflineCapture
    {
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台城市外观制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            var rule=p.settlementArt.rules.Single(r=>r.scale=="City"&&r.livelihood=="forestry");
            var sites=plan.sites.Where(s=>s.scale=="City"&&s.livelihood=="forestry").ToArray();
            var originals=sites.ToDictionary(s=>s.id,s=>p.Template(s));
            string output="../../美术/地区远征-林业城市轮廓";Directory.CreateDirectory(output);
            Directory.CreateDirectory(CityRooflineArt.Folder);AssetDatabase.Refresh();
            // Keep the old compositions intact. Each new style is an independent configurable asset.
            var variants=new CompactSiteProfile[3];
            for(int i=0;i<3;i++){
                string path=CityRooflineArt.Folder+"/City-forestry-"+i+".asset";
                variants[i]=AssetDatabase.LoadAssetAtPath<CompactSiteProfile>(path);if(variants[i])continue;
                var basis=AssetDatabase.LoadAssetAtPath<CompactSiteProfile>(SettlementArtAssets.Folder+"/City-forestry-"+(i==2?0:1)+".asset");
                var next=Object.Instantiate(basis);next.name="City-forestry-"+i;
                next.identity="林业城市 · "+new[]{"坡顶街楼","阶梯公寓","六角塔楼"}[i];
                next.modules[0].prefab=CityRooflineArt.Make(p,basis.modules[0].prefab,i);
                AssetDatabase.CreateAsset(next,path);variants[i]=next;
            }
            rule.variants=variants;p.Validate();
            var notes=new List<string>{plan.worldId};var field=new RegionAtlasField(plan,p);
            foreach(var site in sites){
                var before=originals[site.id];var after=p.Template(site);
                if(before.modules.Length!=after.modules.Length)throw new InvalidDataException("城市组合模块数改变。");
                for(int i=0;i<before.modules.Length;i++){
                    var a=AtlasSettlementEdges.ModuleBounds(before.modules[i]);var b=AtlasSettlementEdges.ModuleBounds(after.modules[i]);
                    if((a.min-b.min).magnitude>.005f||(a.max-b.max).magnitude>.005f)throw new InvalidDataException("原城市建筑范围改变："+site.id+" / "+i);
                }
                if(world.initialRegions.Any(r=>r.index==site.regionIndex))throw new InvalidDataException("此批为后续城市源模板，不覆盖初始场景。");
                var root=new GameObject("城市轮廓临时取景");try{
                    var build=RegionAtlasVisuals.Build(plan,p,field.Generate(site.regionIndex),field,root.transform);while(build.MoveNext()){}
                    var holder=root.transform.Find(site.name+" · "+site.scale+" ["+site.id+"]");
                    var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.aspect=16f/9;
                    RegionSceneCapture.Frame(camera,site.position+Vector3.up,12);RegionSceneCapture.Capture(camera,output+"/"+site.id+"-after.png");
                    RegionSceneCapture.Frame(camera,site.position,24);RegionSceneCapture.Capture(camera,output+"/"+site.id+"-wide.png");
                    var current=holder.GetChild(0);current.gameObject.SetActive(false);
                    var old=Object.Instantiate(before.modules[0].prefab,holder);var m=before.modules[0];
                    old.transform.localPosition=m.offset;old.transform.localRotation=Quaternion.Euler(0,m.yaw,0);old.transform.localScale=Vector3.one*m.scale;
                    RegionSceneCapture.Frame(camera,site.position+Vector3.up,12);RegionSceneCapture.Capture(camera,output+"/"+site.id+"-before.png");
                    Object.DestroyImmediate(old);current.gameObject.SetActive(true);
                    notes.Add(site.id+" region="+site.regionIndex+" "+after.identity+" original bounds retained; source="+AssetDatabase.GetAssetPath(after));
                }finally{
                    foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}
                    Object.DestroyImmediate(root);
                }
            }
            EditorUtility.SetDirty(p.settlementArt);AssetDatabase.SaveAssets();
            File.WriteAllLines(output+"/result.txt",notes);Debug.Log("CITY_ROOFLINES_SAVED count="+sites.Length);
        }
    }
}
