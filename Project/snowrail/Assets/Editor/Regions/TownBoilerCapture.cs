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
    public static class TownBoilerCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;string facts=world.document.text;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);var sites=plan.sites.Where(s=>s.scale=="Town").ToArray();
            string output="../../美术/地区远征-城镇供暖炉/"+plan.worldId;Directory.CreateDirectory(output);
            string backup=output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);File.Copy(scene,backup+"/Expedition.unity");
            Directory.CreateDirectory(TownBoilerArt.Folder);AssetDatabase.Refresh();
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;float size=cam.orthographicSize,aspect=cam.aspect;bool ortho=cam.orthographic;int mask=cam.cullingMask;
            var indices=new Dictionary<CompactSiteProfile,int>();var variants=new Dictionary<CompactSiteProfile,int>();
            var detail=new List<string>();int replaced=0;
            try{
                cam.cullingMask&=~(1<<31);var prefabs=new[]{TownBoilerArt.Make(p,0),TownBoilerArt.Make(p,1)};
                foreach(var rule in p.settlementArt.rules.Where(r=>r.scale=="Town"))for(int v=0;v<rule.variants.Length;v++){
                    var combo=rule.variants[v];string path=AssetDatabase.GetAssetPath(combo);File.Copy(path,backup+"/"+Path.GetFileName(path));
                    int at=Array.FindIndex(combo.modules,m=>AssetDatabase.GetAssetPath(m.prefab)==TownBoilerArt.Original||AssetDatabase.GetAssetPath(m.prefab).StartsWith(TownBoilerArt.Folder+"/",StringComparison.Ordinal));
                    if(at<0)throw new InvalidDataException("城镇锅炉模块缺失："+combo.name);
                    var module=combo.modules[at];var before=AtlasSettlementEdges.ModuleBounds(module);module.prefab=prefabs[v];var after=AtlasSettlementEdges.ModuleBounds(module);
                    if((before.min-after.min).sqrMagnitude>.000001f||(before.max-after.max).sqrMagnitude>.000001f)throw new InvalidDataException("锅炉改变占地或高度："+combo.name);
                    indices.Add(combo,at);variants.Add(combo,v);EditorUtility.SetDirty(combo);
                }
                foreach(var site in sites){
                    var region=world.initialRegions.FirstOrDefault(r=>r.index==site.regionIndex);var combo=p.Template(site);detail.Add(site.id+" r"+site.regionIndex+" "+combo.name);
                    if(region==null)continue;int at=indices[combo];var m=combo.modules[at];var holder=region.visual.transform.Find(site.name+" · "+site.scale+" ["+site.id+"]");
                    if(!holder)throw new InvalidDataException("本地城镇缺失："+site.id);var old=holder.GetChild(at);var next=(GameObject)PrefabUtility.InstantiatePrefab(m.prefab,holder);
                    next.transform.localPosition=m.offset;next.transform.localRotation=Quaternion.Euler(0,m.yaw,0);next.transform.localScale=Vector3.one*m.scale;next.transform.SetSiblingIndex(at);Object.DestroyImmediate(old.gameObject);replaced++;
                }
                foreach(var group in sites.GroupBy(s=>variants[p.Template(s)])){
                    var site=group.OrderByDescending(s=>world.initialRegions.Any(r=>r.index==s.regionIndex)).First();var initial=world.initialRegions.FirstOrDefault(r=>r.index==site.regionIndex);GameObject temp=null;
                    try{
                        if(initial==null){temp=new GameObject("实际城镇锅炉取景");var field=new RegionAtlasField(plan,p);var build=RegionAtlasVisuals.Build(plan,p,field.Generate(site.regionIndex),field,temp.transform);while(build.MoveNext()){}}
                        var combo=p.Template(site);var m=combo.modules[indices[combo]];var focus=site.position+AtlasSettlementEdges.ModuleBounds(m).center;
                        cam.orthographic=true;cam.aspect=16f/9;cam.orthographicSize=1.9f;cam.transform.position=focus+new Vector3(5,4,-7);cam.transform.LookAt(focus);
                        RegionSceneCapture.Capture(cam,output+"/锅炉近景-"+group.Key+".png");
                        focus=site.position+Vector3.up;cam.orthographicSize=9;cam.transform.position=focus+new Vector3(9,12,-15);cam.transform.LookAt(focus);
                        RegionSceneCapture.Capture(cam,output+"/实际城镇-"+group.Key+".png");
                        RegionSceneCapture.Frame(cam,site.position,23);RegionSceneCapture.Capture(cam,output+"/沙盘距离-"+group.Key+".png");
                    }finally{if(temp){foreach(var owner in temp.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temp);}}
                }
                p.Validate();AssetDatabase.SaveAssets();
            }finally{cam.transform.SetPositionAndRotation(pos,rot);cam.orthographic=ortho;cam.orthographicSize=size;cam.aspect=aspect;cam.cullingMask=mask;}
            if(world.document.text!=facts)throw new InvalidDataException("地图事实改变。");
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("保存失败。");
            File.WriteAllText(output+"/result.txt",plan.worldId+"\ntown-boiler-v1; source="+indices.Count+"; actual="+sites.Length+"; saved local="+replaced+"\n"+string.Join("\n",detail)+"\nOriginal envelope, transforms and facts retained. Camera restored, temporary regions removed. No heat simulation, full generation or journey test.\n");
            Debug.Log("TOWN_BOILER_SAVED "+plan.worldId);
        }
    }
}
