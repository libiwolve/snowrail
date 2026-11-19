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
    public static class HouseholdYardArt
    {
        const string Output="../../美术/地区远征-住户院内避让";
        public static void Run(){
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供后台制作。");
            CurrentSandbox.Open();var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string scene=EditorSceneManager.GetActiveScene().path,folder=Path.GetDirectoryName(scene);
            Directory.CreateDirectory(Output);var notes=new List<string>{plan.worldId};
            var changed=plan.sites.Where(s=>s.inhabitedHousehold&&plan.settlementEdges.Any(e=>e.siteId==s.id)).ToArray();
            foreach(var home in changed){
                var anchor=AtlasHouseholdLayout.Anchor(plan,p,home);
                notes.Add(home.id+" rackAnchor="+anchor+" existingRemnants="+plan.settlementEdges.Count(e=>e.siteId==home.id));
                var entry=world.initialRegions.FirstOrDefault(r=>r.index==home.regionIndex);if(entry==null)continue;
                var holder=entry.visual.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");
                if(!holder)throw new InvalidDataException("没有原有住户："+home.id);
                string[] names={"修整过的木架与码齐的柴","晾杆","门前晾晒的毯子与手套","住户炉烟"};
                foreach(var name in names){var old=holder.Find(name);if(!old)throw new InvalidDataException("缺少原陈设："+name);
                    foreach(var owner in old.GetComponentsInChildren<AtlasGeneratedMeshOwner>())owner.transient=false;Object.DestroyImmediate(old.gameObject);}
                AtlasHouseholdView.Build(plan,p,home,holder);
                foreach(var name in names.Take(3)){
                    var owner=holder.Find(name).GetComponent<AtlasGeneratedMeshOwner>();
                    AssetDatabase.CreateAsset(owner.GetComponent<MeshFilter>().sharedMesh,AssetDatabase.GenerateUniqueAssetPath(folder+"/Meshes/household-yard.asset"));owner.transient=false;
                }
            }
            AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("院内避让保存失败。");
            var field=new RegionAtlasField(plan,p);
            foreach(var home in changed){GameObject temporary=null;try{
                var entry=world.initialRegions.FirstOrDefault(r=>r.index==home.regionIndex);GameObject root=entry?.visual;
                if(!root){temporary=new GameObject("住户院内取景");root=temporary;var build=RegionAtlasVisuals.Build(plan,p,field.Generate(home.regionIndex),field,root.transform);while(build.MoveNext()){}}
                var holder=root.transform.Find(home.name+" · "+home.scale+" ["+home.id+"]");
                foreach(var smoke in holder.GetComponentsInChildren<ParticleSystem>()){smoke.Simulate(4,false,true);smoke.Pause();}
                var camera=Camera.main;camera.cullingMask&=~(1<<31);camera.aspect=16f/9;
                RegionSceneCapture.Frame(camera,home.position,5);RegionSceneCapture.Capture(camera,Output+"/"+home.id+".png");
            }finally{if(temporary){foreach(var owner in temporary.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(temporary);}}}
            File.WriteAllLines(Output+"/result.txt",notes);Debug.Log("HOUSEHOLD_YARD_SAVED "+plan.worldId);
        }
    }
}
