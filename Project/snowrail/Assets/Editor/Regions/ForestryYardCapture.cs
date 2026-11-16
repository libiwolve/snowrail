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
    public static class ForestryYardCapture
    {
        public static void CaptureLatest(){
            EditorSceneManager.OpenScene(File.ReadAllText(RegionAtlasScene.Local+"/latest.txt"));
            var world=Object.FindObjectOfType<RegionAtlasWorld>();Capture(world,JsonUtility.FromJson<RegionAtlasPlan>(world.document.text),Camera.main);
        }
        internal static void Capture(RegionAtlasWorld world,RegionAtlasPlan plan,Camera camera)
        {
            string folder="../../美术/地区远征-林业木场/"+plan.worldId;Directory.CreateDirectory(folder);
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(ForestryYardArt.Original);
            var bounds=SettlementArtAssets.Bounds(original);var notes=new List<string>{plan.worldId};
            var roots=world.initialRegions.ToDictionary(r=>r.index,r=>r.visual);var temporary=new List<GameObject>();
            var field=new RegionAtlasField(plan,world.profile);int count=0;
            foreach(var rule in world.profile.settlementArt.rules.Where(r=>r.livelihood=="forestry"))foreach(var combo in rule.variants){
                var module=combo.modules.Single(m=>AssetDatabase.GetAssetPath(m.prefab).StartsWith(ForestryYardArt.Folder+"/",StringComparison.Ordinal));
                var b=SettlementArtAssets.Bounds(module.prefab);
                if((b.center-bounds.center).sqrMagnitude>.000001f||(b.size-bounds.size).sqrMagnitude>.000001f)
                    throw new InvalidDataException("木场改变原有支撑外廓："+combo.name);
                foreach(var v in combo.modules){var box=AtlasSettlementEdges.ModuleBounds(v);
                    if(box.min.y<-.01f||new Vector2(Mathf.Max(Mathf.Abs(box.min.x),Mathf.Abs(box.max.x)),Mathf.Max(Mathf.Abs(box.min.z),Mathf.Abs(box.max.z))).magnitude>combo.radius)
                        throw new InvalidDataException("林业模块越出统一聚落占地："+combo.name);
                }
                count++;
            }
            try{
                foreach(var site in plan.sites.Where(s=>s.livelihood=="forestry").GroupBy(s=>s.scale+"/"+world.profile.Template(s.scale,s.livelihood,s.natureCell).name)
                    .Select(g=>g.OrderByDescending(s=>roots.ContainsKey(s.regionIndex)).First())){
                    foreach(var region in plan.regions){
                        if(roots.ContainsKey(region.index)||site.position.x+46<region.origin.x||site.position.x-46>region.origin.x+plan.Width||
                            site.position.z+46<region.origin.z||site.position.z-46>region.origin.z+plan.Depth)continue;
                        var root=new GameObject("林业取景 "+region.id);temporary.Add(root);roots.Add(region.index,root);
                        var task=RegionAtlasVisuals.Build(plan,world.profile,field.Generate(region.index),field,root.transform);while(task.MoveNext()){}
                    }
                    var holder=roots[site.regionIndex].transform.Find(site.name+" · "+site.scale+" ["+site.id+"]");
                    var combo=world.profile.Template(site.scale,site.livelihood,site.natureCell);
                    int index=Array.FindIndex(combo.modules,m=>AssetDatabase.GetAssetPath(m.prefab).StartsWith(ForestryYardArt.Folder+"/",StringComparison.Ordinal));
                    var yard=holder.GetChild(index);
                    if(yard.GetComponentsInChildren<MeshFilter>().Length!=6)throw new InvalidDataException("场景未接入新木场");
                    string key=site.scale+"-"+site.id;
                    var local=AtlasSettlementEdges.ModuleBounds(combo.modules[index]);var focus=site.position+local.center;
                    RegionSceneCapture.Frame(camera,focus,site.scale=="Dwelling"?1.9f:3.1f);
                    RegionSceneCapture.Capture(camera,folder+"/"+key+"-木场.png");
                    var old=Object.Instantiate(original,holder);old.transform.localPosition=yard.localPosition;
                    old.transform.localRotation=yard.localRotation;old.transform.localScale=yard.localScale;
                    try{yard.gameObject.SetActive(false);RegionSceneCapture.Capture(camera,folder+"/"+key+"-之前.png");}
                    finally{yard.gameObject.SetActive(true);Object.DestroyImmediate(old);}
                    RegionSceneCapture.Frame(camera,site.position+Vector3.up,site.scale=="City"?12:site.scale=="Dwelling"?5:9);
                    RegionSceneCapture.Capture(camera,folder+"/"+key+"-聚落.png");
                    RegionSceneCapture.Frame(camera,site.position,25);RegionSceneCapture.Capture(camera,folder+"/"+key+"-荒野.png");
                    notes.Add(site.id+" "+site.scale+" region="+site.regionIndex+" source="+combo.modules[index].prefab.name);
                }
            }finally{
                foreach(var root in temporary){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                    owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
                }Object.DestroyImmediate(root);}
            }
            notes.Add("PASS "+count+" source combinations; original module envelope, ground contact and settlement bounds; actual forestry city/town/dwelling variants rendered; no production gameplay or extra resource records.");
            File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("FORESTRY_YARD_PASS "+folder);
        }
    }
}
