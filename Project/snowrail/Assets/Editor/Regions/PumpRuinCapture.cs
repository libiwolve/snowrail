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
    public static class PumpRuinCapture
    {
        public static void Run(){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            string folder="../../美术/地区远征-停摆泵房";Directory.CreateDirectory(folder);
            File.Copy(scene,folder+"/before-pump-art-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",false);
            EditorSceneManager.OpenScene(scene);var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            string facts=world.document.text;var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);
            var rule=p.traces.rules.Single(r=>r.id=="water-intake");var traces=plan.traces.Where(t=>t.ruleId==rule.id).ToArray();
            if(traces.Length==0)throw new InvalidDataException("当前世界没有实际泵房落点。");
            folder+="/"+plan.worldId;Directory.CreateDirectory(folder);
            int changed=0;foreach(var t in traces){
                var region=world.initialRegions.FirstOrDefault(r=>r.index==t.regionIndex);if(region==null)continue;
                Replace(region.visual.transform,t,rule);changed++;
            }
            var camera=Camera.main;var position=camera.transform.position;var rotation=camera.transform.rotation;
            bool ortho=camera.orthographic,persist=world.persist;float size=camera.orthographicSize,aspect=camera.aspect;int mask=camera.cullingMask;
            var temp=new List<GameObject>();string result=plan.worldId+"\nVisual revision: frozen-pump-v1; existing saved fact identity retained.\n";
            try{
                world.persist=false;world.Initialize();camera.cullingMask&=~(1<<31);
                foreach(int variant in traces.Select(t=>t.variant).Distinct().OrderBy(i=>i)){
                    var t=traces.Where(t=>t.variant==variant).OrderByDescending(t=>world.initialRegions.Any(r=>r.index==t.regionIndex)).First();
                    Transform parent;var initial=world.initialRegions.FirstOrDefault(r=>r.index==t.regionIndex);
                    if(initial!=null)parent=initial.visual.transform;
                    else{var root=new GameObject("临时泵房取景 "+t.regionIndex);temp.Add(root);parent=root.transform;
                        var build=RegionAtlasVisuals.Build(plan,p,world.LoadFacts(t.regionIndex),world.Field,parent);while(build.MoveNext()){}}
                    var model=parent.Find(t.name+" ["+t.id+"]");if(!model)throw new InvalidDataException("未找到实际泵房模型。");
                    var focus=t.position+Vector3.up*.8f;camera.orthographic=true;camera.orthographicSize=4.2f;camera.aspect=16f/9;
                    camera.transform.position=focus+Quaternion.Euler(0,t.yaw,0)*new Vector3(7,7,-9);camera.transform.LookAt(focus);
                    RegionSceneCapture.Capture(camera,folder+"/泵房"+variant+"-现在.png");
                    model.gameObject.SetActive(false);var old=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AtlasTraceAssets.Folder+"/water-intake-"+variant+".prefab"));
                    try{old.transform.SetPositionAndRotation(t.position,Quaternion.Euler(0,t.yaw,0));RegionSceneCapture.Capture(camera,folder+"/泵房"+variant+"-之前.png");}
                    finally{Object.DestroyImmediate(old);model.gameObject.SetActive(true);}
                    RegionSceneCapture.Frame(camera,t.position,23);RegionSceneCapture.Capture(camera,folder+"/泵房"+variant+"-沙盘.png");
                    result+=t.id+" variant="+variant+" region="+t.regionIndex+" source="+t.waterSourceCell+" footprint="+t.footprintCells.Length+"\n";
                }
            }finally{
                foreach(var root in temp){foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(root);}
                camera.transform.SetPositionAndRotation(position,rotation);camera.orthographic=ortho;camera.orthographicSize=size;camera.aspect=aspect;camera.cullingMask=mask;world.persist=persist;
            }
            if(world.document.text!=facts)throw new InvalidDataException("纯外观修改不应改变地图事实。");
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("无法保存当前泵房外观。");
            File.WriteAllText(folder+"/result.txt",result+$"Saved initial models replaced={changed}; total water-intake traces={traces.Length}. Source variants wired for future region generation. No regeneration, new placements, route ride or performance test. Camera restored; temporary region removed.\n");
            Debug.Log("PUMP_RUIN_SAVED "+plan.worldId+" initial="+changed+" all="+traces.Length);
        }
        static void Replace(Transform parent,AtlasTrace t,AtlasTraceRule rule){
            string label=t.name+" ["+t.id+"]";var old=parent.Find(label);if(!old)throw new InvalidDataException("本地泵房实例缺失："+t.id);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(rule.variants[t.variant],parent);go.name=label;
            go.transform.localPosition=t.position;go.transform.localRotation=Quaternion.Euler(0,t.yaw,0);Object.DestroyImmediate(old.gameObject);
        }
    }
}
