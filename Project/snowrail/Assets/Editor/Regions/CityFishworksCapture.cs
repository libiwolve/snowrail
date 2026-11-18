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
    public static class CityFishworksCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            string facts=world.document.text;var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);
            var rule=p.settlementArt.rules.Single(r=>r.scale=="City"&&r.livelihood=="fishing");
            var sites=plan.sites.Where(s=>s.scale=="City"&&s.livelihood=="fishing").ToArray();
            if(sites.Length==0)throw new InvalidDataException("当前地图没有渔业城市。");
            string output="../../美术/地区远征-城市熏鱼院/"+plan.worldId;Directory.CreateDirectory(output);
            string backup=output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
            var supplyPath=AssetDatabase.GetAssetPath(p.supplyArt);File.Copy(supplyPath,backup+"/SupplyArt.asset");
            Directory.CreateDirectory(CityFishworksArt.Folder);AssetDatabase.Refresh();
            var old=new Dictionary<CompactSiteProfile,GameObject>();var indices=new Dictionary<CompactSiteProfile,int>();
            for(int i=0;i<rule.variants.Length;i++){
                var combo=rule.variants[i];string path=AssetDatabase.GetAssetPath(combo);File.Copy(path,backup+"/"+Path.GetFileName(path));
                int at=Array.FindIndex(combo.modules,m=>AssetDatabase.GetAssetPath(m.prefab).StartsWith(FisheryYardArt.Folder+"/",StringComparison.Ordinal));
                if(at<0)throw new InvalidDataException("城市熏鱼院已接线或原鱼架缺失；请勿重复运行安装。");
                var module=combo.modules[at];old.Add(combo,module.prefab);indices.Add(combo,at);
                var before=AtlasSettlementEdges.ModuleBounds(module);
                module.prefab=CityFishworksArt.Make(p,module.prefab,i,false);
                var closed=CityFishworksArt.Make(p,old[combo],i,true);
                if(closed.GetComponentsInChildren<MeshFilter>().Any(f=>f.name=="少量挂鱼"))throw new InvalidDataException("停用熏鱼院不应显示挂鱼。");
                p.supplyArt.replacements=p.supplyArt.replacements.Where(e=>e.operating!=module.prefab)
                    .Concat(new[]{new AtlasSupplyArtEntry{operating=module.prefab,suspended=closed}}).ToArray();
                EditorUtility.SetDirty(p.supplyArt);
                var after=AtlasSettlementEdges.ModuleBounds(module);
                var activeBounds=SettlementArtAssets.Bounds(module.prefab);var closedBounds=SettlementArtAssets.Bounds(closed);
                if((activeBounds.center-closedBounds.center).sqrMagnitude>.000001f||(activeBounds.size-closedBounds.size).sqrMagnitude>.000001f)
                    throw new InvalidDataException("启用与停用的熏鱼院范围不一致。");
                if(Mathf.Abs(before.min.x-after.min.x)>.001f||Mathf.Abs(before.max.x-after.max.x)>.001f||
                    Mathf.Abs(before.min.z-after.min.z)>.001f||Mathf.Abs(before.max.z-after.max.z)>.001f||Mathf.Abs(before.min.y-after.min.y)>.001f)
                    throw new InvalidDataException("熏鱼院改变了原鱼架的平面范围或接地高度。");
                if(after.max.y>4||new Vector2(Mathf.Max(Mathf.Abs(after.min.x),Mathf.Abs(after.max.x)),Mathf.Max(Mathf.Abs(after.min.z),Mathf.Abs(after.max.z))).magnitude>combo.radius)
                    throw new InvalidDataException("城市熏鱼院超出微缩占地或高度。");
                EditorUtility.SetDirty(combo);
            }
            p.Validate();AssetDatabase.SaveAssets();
            var field=new RegionAtlasField(plan,p);var roots=world.initialRegions.ToDictionary(r=>r.index,r=>r.visual);var temporary=new List<GameObject>();
            var cam=Camera.main;var pos=cam.transform.position;var rot=cam.transform.rotation;
            float size=cam.orthographicSize,aspect=cam.aspect;bool ortho=cam.orthographic;int mask=cam.cullingMask;
            var notes=new List<string>{plan.worldId,"Visual revision city-fishworks-v1; saved facts retained.","cityCount="+sites.Length};int updated=0;
            try{
                cam.cullingMask&=~(1<<31);
                foreach(var site in sites){
                    if(!roots.ContainsKey(site.regionIndex))continue;
                    var combo=p.Template(site);int at=indices[combo];var module=combo.modules[at];
                    var holder=roots[site.regionIndex].transform.Find(site.name+" · "+site.scale+" ["+site.id+"]");
                    var previous=holder.GetChild(at);var next=(GameObject)PrefabUtility.InstantiatePrefab(p.supplyArt.Resolve(plan,site,module.prefab),holder);
                    next.transform.localPosition=module.offset;next.transform.localRotation=Quaternion.Euler(0,module.yaw,0);next.transform.localScale=Vector3.one*module.scale;
                    next.transform.SetSiblingIndex(at);Object.DestroyImmediate(previous.gameObject);updated++;
                }
                foreach(var site in sites.GroupBy(s=>p.Template(s)).Select(g=>g.First())){
                    if(!roots.ContainsKey(site.regionIndex)){
                        var root=new GameObject("城市熏鱼院取景 "+site.regionIndex);temporary.Add(root);roots.Add(site.regionIndex,root);
                        var task=RegionAtlasVisuals.Build(plan,p,field.Generate(site.regionIndex),field,root.transform);while(task.MoveNext()){}
                    }
                    var combo=p.Template(site);int at=indices[combo];var module=combo.modules[at];
                    var holder=roots[site.regionIndex].transform.Find(site.name+" · "+site.scale+" ["+site.id+"]");var current=holder.GetChild(at);
                    var focus=site.position+AtlasSettlementEdges.ModuleBounds(module).center;
                    cam.orthographic=true;cam.orthographicSize=3.4f;cam.aspect=16f/9;
                    cam.transform.position=focus+new Vector3(8,7,-10);cam.transform.LookAt(focus);
                    string key=site.id;
                    RegionSceneCapture.Capture(cam,output+"/"+key+"-作业棚.png");
                    var previous=Object.Instantiate(p.supplyArt.Resolve(plan,site,old[combo]),holder);
                    try{
                        previous.transform.localPosition=module.offset;previous.transform.localRotation=Quaternion.Euler(0,module.yaw,0);previous.transform.localScale=Vector3.one*module.scale;
                        current.gameObject.SetActive(false);RegionSceneCapture.Capture(cam,output+"/"+key+"-之前.png");
                    }finally{current.gameObject.SetActive(true);Object.DestroyImmediate(previous);}
                    RegionSceneCapture.Frame(cam,site.position+Vector3.up,12);RegionSceneCapture.Capture(cam,output+"/"+key+"-城市.png");
                    RegionSceneCapture.Frame(cam,site.position,23);RegionSceneCapture.Capture(cam,output+"/"+key+"-沙盘.png");
                    notes.Add(site.id+" closed="+(AtlasFalloutRules.Closure(plan,site.id)!=null)+" region="+site.regionIndex+" combo="+combo.name+" fishworks="+module.prefab.name);
                }
            }finally{
                foreach(var root in temporary){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                }Object.DestroyImmediate(root);}
                cam.transform.SetPositionAndRotation(pos,rot);cam.orthographicSize=size;cam.aspect=aspect;cam.orthographic=ortho;cam.cullingMask=mask;
            }
            if(world.document.text!=facts)throw new InvalidDataException("城市外观不应修改世界数据。");
            if(updated>0&&!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("无法保存本地城市外观。");
            notes.Add("initialInstances="+updated+"; two city source combinations and two suspended-state replacements wired. XZ envelope, module transform and ground base retained; height capped below 4. Closed variants have no hanging fish and retain the active envelope. Town/village/dwelling models unchanged. Temporary later regions removed, camera restored. No new production or stock gameplay, full world generation, train replay or performance test.");
            File.WriteAllLines(output+"/result.txt",notes);Debug.Log("CITY_FISHWORKS_SAVED "+string.Join("; ",notes));
        }
    }
}
