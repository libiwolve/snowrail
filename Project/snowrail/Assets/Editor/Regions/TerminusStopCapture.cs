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
    public static class TerminusStopCapture
    {
        public static void InstallAndCapture()=>Capture(true);
        public static void CaptureLatest()=>Capture(false);
        static void Capture(bool install)
        {
            if(install)TerminusStopArt.Install();
            string scene=File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string original=world.document.text;
            var terminals=plan.legs.Where(l=>l.End(2)==AtlasRouteEnd.Terminus).ToArray();
            int updated=0;
            foreach(var block in world.initialRegions){
                var owned=terminals.Where(l=>Owner(l)==block.index).ToArray();if(owned.Length==0)continue;
                // This legacy mesh contains only the old wooden stops in the current schema.
                if(plan.legs.Any(l=>Enumerable.Range(0,3).Any(c=>l.BreakArc(c)>0&&
                    !plan.routeDamage.Any(d=>plan.legs[d.legIndex]==l&&d.choice==c))))
                    throw new InvalidDataException("仍有旧式断口残骸混在挡车木中，停止局部替换。");
                var old=block.visual.transform.Find("断轨残骸与货场挡车木");
                if(old)Object.DestroyImmediate(old.gameObject);
                foreach(var leg in owned){
                    var exists=block.visual.transform.Find(AtlasTerminusView.ObjectName(leg));
                    if(!exists)AtlasTerminusView.Build(leg,world.profile,block.visual.transform);
                    updated++;
                }
            }
            // Save only intended model replacements, before temporary fog and capture cameras.
            if(updated>0){EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());}
            world.persist=false;world.Initialize();
            var camera=Camera.main;camera.cullingMask&=~(1<<31);
            string folder="../../美术/地区远征-旧车挡/"+plan.worldId;Directory.CreateDirectory(folder);
            var temporary=new List<GameObject>();var loaded=new HashSet<int>(world.initialRegions.Select(r=>r.index));
            var notes=new List<string>{plan.worldId,"initial stops replaced="+updated};
            try{
                foreach(var leg in terminals){
                    int index=Owner(leg);
                    if(loaded.Add(index)){
                        var root=new GameObject("车挡取景地区");temporary.Add(root);
                        var build=RegionAtlasVisuals.Build(plan,world.profile,world.LoadFacts(index),world.Field,root.transform);while(build.MoveNext()){}
                    }
                    var model=Object.FindObjectsOfType<Transform>().Single(t=>t.name==AtlasTerminusView.ObjectName(leg));
                    var end=leg.spur.Last();
                    if((model.position-end).sqrMagnitude>.000001f||model.GetComponentsInChildren<MeshFilter>().Length!=4)
                        throw new InvalidDataException("尽头车挡的地点或模型不一致。");
                    RegionSceneCapture.Frame(camera,end+Vector3.up*.35f,3.2f);
                    RegionSceneCapture.Capture(camera,folder+"/"+leg.id+"-车挡.png");
                    RegionSceneCapture.Frame(camera,end,22);
                    RegionSceneCapture.Capture(camera,folder+"/"+leg.id+"-支线终点.png");
                    notes.Add(leg.id+" region="+index+" railEnd="+end);
                }
                if(original!=world.document.text)throw new InvalidDataException("车挡更新不应改变路线与世界事实。");
                notes.Add("PASS: all existing Terminus branches only, four source meshes, original world facts and stopping endpoints; local scene model replacements saved before capture. No route replay or train code change.");
                File.WriteAllLines(folder+"/result.txt",notes);Debug.Log("TERMINUS_STOP_PASS "+string.Join("; ",notes));
            }finally{foreach(var root in temporary){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}}
            int Owner(AtlasLeg leg){if(!plan.Coordinates(leg.spur.Last(),out int region,out _,out _))throw new InvalidDataException("支线终点不在地区中。");return region;}
        }
    }
}
