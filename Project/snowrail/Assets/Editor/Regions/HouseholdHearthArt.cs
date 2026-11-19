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
    public static class HouseholdHearthArt
    {
        const string Output="../../美术/地区远征-住户炉烟";
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var cfg=p.wildHouseholds;
            string materialPath="Assets/Art/RegionAtlasV02/WatershedStudy/HearthSmoke.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(!material){material=new Material(p.spring.vapour);material.name="HearthSmoke";material.SetColor("_BaseColor",new Color(.37f,.40f,.42f,1));AssetDatabase.CreateAsset(material,materialPath);}
            cfg.hearthSmoke=material;
            var prefabs=p.settlementArt.rules.Where(r=>r.scale=="Dwelling").SelectMany(r=>r.variants).SelectMany(v=>v.modules)
                .Select(m=>m.prefab).Distinct().Where(go=>go.name.EndsWith("-余下暖窗")).ToArray();
            if(prefabs.Length==0)throw new InvalidDataException("没有有人小屋源模板。");
            // Author the explicit outlets once from the tallest chimney rim of these two cottage meshes.
            cfg.hearthOutlets=prefabs.Select(prefab=>{
                var vertices=prefab.GetComponentsInChildren<MeshFilter>().SelectMany(f=>f.sharedMesh.vertices.Select(v=>prefab.transform.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
                float top=vertices.Max(v=>v.y);var rim=vertices.Where(v=>v.y>top-.02f).ToArray();
                var min=rim.Aggregate(Vector3.Min);var max=rim.Aggregate(Vector3.Max);
                if(max.x-min.x>.9f||max.z-min.z>.9f)throw new InvalidDataException("小屋最高面不是窄烟口，请手工指定："+prefab.name);
                return new AtlasHearthOutlet{prefab=prefab,localPosition=new Vector3((min.x+max.x)*.5f,top+.025f,(min.z+max.z)*.5f)};
            }).ToArray();
            cfg.showHearthSmoke=true;cfg.Validate();EditorUtility.SetDirty(cfg);AssetDatabase.SaveAssets();
            foreach(var home in plan.sites.Where(s=>s.inhabitedHousehold)){
                var entry=world.initialRegions.FirstOrDefault(r=>r.index==home.regionIndex);if(entry==null)continue;
                var holder=entry.visual.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");
                if(!holder)throw new InvalidDataException("已保存住户不在本地地区："+home.id);
                foreach(var smoke in holder.GetComponentsInChildren<ParticleSystem>().Where(s=>s.name=="住户炉烟").ToArray())Object.DestroyImmediate(smoke.gameObject);
                AtlasHouseholdHearthView.Build(p,home,holder);
            }
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("住户炉烟保存失败。");
            Directory.CreateDirectory(Output);var notes=new List<string>{plan.worldId};
            foreach(var o in cfg.hearthOutlets)notes.Add(o.prefab.name+" outlet="+o.localPosition);
            var field=new RegionAtlasField(plan,p);
            foreach(var home in plan.sites.Where(s=>s.inhabitedHousehold)){
                GameObject temporary=null;try{
                    var entry=world.initialRegions.FirstOrDefault(r=>r.index==home.regionIndex);
                    GameObject root=entry?.visual;
                    if(!root){temporary=new GameObject("住户现场取景");root=temporary;var build=RegionAtlasVisuals.Build(plan,p,field.Generate(home.regionIndex),field,root.transform);while(build.MoveNext()){}}
                    var holder=root.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");
                    var smoke=holder.GetComponentsInChildren<ParticleSystem>().Single(s=>s.name=="住户炉烟");
                    smoke.Simulate(4,false,true);smoke.Pause();notes.Add(home.id+" particles="+smoke.particleCount);
                    var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.aspect=16f/9;
                    RegionSceneCapture.Frame(camera,home.position,5);RegionSceneCapture.Capture(camera,Output+"/"+home.id+".png");
                    if(home.id.StartsWith("household-")){RegionSceneCapture.Frame(camera,home.position,22);RegionSceneCapture.Capture(camera,Output+"/"+home.id+"-country.png");}
                }finally{if(temporary){foreach(var owner in temporary.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temporary);}}
            }
            File.WriteAllLines(Output+"/result.txt",notes);Debug.Log("HOUSEHOLD_HEARTH_SAVED "+plan.worldId);
        }
    }
}
