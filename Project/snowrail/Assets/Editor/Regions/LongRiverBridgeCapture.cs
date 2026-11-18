using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class LongRiverBridgeCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();
            string output="../../美术/地区远征-宽河钢桥";Directory.CreateDirectory(output);
            File.Copy(scene,output+"/before-bridge-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".unity",false);
            EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var profile=world.profile;
            string facts=world.document.text;var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);var field=new RegionAtlasField(plan,profile);
            var regionFacts=world.initialRegions.ToDictionary(r=>r.index,r=>r.document.text);
            string cfgPath=RegionAtlasScene.Art+"/Bridges/LongRiverSettings.asset";
            var cfg=AssetDatabase.LoadAssetAtPath<AtlasBridgeProfile>(cfgPath);
            if(!cfg){cfg=Object.Instantiate(profile.bridges);cfg.name="LongRiverSettings";AssetDatabase.CreateAsset(cfg,cfgPath);}
            cfg.longSpanTrusses=true;cfg.longSpanMinimum=6;cfg.longSpanHeight=1.6f;cfg.Validate();
            var spans=new List<(Vector3 p,Vector3 tangent,float length,int region)>();
            foreach(var line in plan.RailLines()){
                var spline=new TrainRailSpline(line,1,1,0,0,0);
                foreach(var span in AtlasLongBridgeView.FindSpans(plan,field,spline,cfg.longSpanMinimum)){
                    spline.Sample((span.start+span.end)*.5f,out var center,out var tangent);
                    plan.Coordinates(center,out int region,out _,out _);
                    if(!spans.Any(s=>Vector3.Distance(s.p,center)<3))spans.Add((center,tangent,span.Length,region));
                }
            }
            var picks=new List<(Vector3 p,Vector3 tangent,float length,int region)>();
            foreach(var s in spans.OrderBy(s=>world.initialRegions.Any(r=>r.index==s.region)?0:1).ThenByDescending(s=>s.length)){
                if(picks.All(p=>Vector3.Distance(p.p,s.p)>30))picks.Add(s);
                if(picks.Count==2)break;
            }
            if(picks.Count==0)throw new InvalidDataException("当前全图没有满足长度的实际跨水桥；不更新空的表现。");
            output+="/"+plan.worldId;Directory.CreateDirectory(output);
            var camera=Camera.main;var position=camera.transform.position;var rotation=camera.transform.rotation;
            float size=camera.orthographicSize,aspect=camera.aspect;bool ortho=camera.orthographic;int mask=camera.cullingMask;
            int saved=0;var temporary=new List<GameObject>();var parents=world.initialRegions.ToDictionary(r=>r.index,r=>r.visual.transform);
            try{
                camera.cullingMask&=~(1<<31);
                foreach(int index in picks.Select(p=>p.region).Distinct())if(!parents.ContainsKey(index)){
                    var root=new GameObject("后续地区桥梁取景 "+index);temporary.Add(root);parents.Add(index,root.transform);
                    var build=RegionAtlasVisuals.Build(plan,profile,field.Generate(index),field,root.transform);while(build.MoveNext()){}
                }
                Shot("之前");
                profile.bridges=cfg;EditorUtility.SetDirty(profile);EditorUtility.SetDirty(cfg);
                string meshFolder=Path.GetDirectoryName(scene)+"/LongRiverBridges";Directory.CreateDirectory(meshFolder);AssetDatabase.Refresh();
                foreach(var block in parents){
                    var scratch=new GameObject("跨水桥局部更新");
                    try{
                        AtlasBridgeView.Build(plan,profile,block.Key,field,scratch.transform);
                        foreach(var filter in scratch.GetComponentsInChildren<MeshFilter>()){
                            var mesh=filter.sharedMesh;string path=meshFolder+"/"+block.Key+"-"+filter.name+".asset";
                            bool local=world.initialRegions.Any(r=>r.index==block.Key);
                            if(!local){
                                var previous=block.Value.Find(filter.name);if(previous){DestroyTemporaryMesh(previous.gameObject);Object.DestroyImmediate(previous.gameObject);}
                                filter.transform.SetParent(block.Value,false);continue;
                            }
                            var retained=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                            if(retained){EditorUtility.CopySerialized(mesh,retained);EditorUtility.SetDirty(retained);filter.sharedMesh=retained;Object.DestroyImmediate(mesh);}
                            else AssetDatabase.CreateAsset(mesh,path);
                            var owner=filter.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                            var old=block.Value.Find(filter.name);if(old)Object.DestroyImmediate(old.gameObject);
                            filter.transform.SetParent(block.Value,false);saved++;
                        }
                    }finally{Object.DestroyImmediate(scratch);}
                }
                Shot("现在");
                for(int i=0;i<picks.Count;i++){
                    RegionSceneCapture.Frame(camera,picks[i].p,23);RegionSceneCapture.Capture(camera,output+"/桥"+i+"-沙盘.png");
                }
                if(world.document.text!=facts||world.initialRegions.Any(r=>r.document.text!=regionFacts[r.index]))
                    throw new InvalidDataException("桥梁外观不应改变地图或细格数据。");
            }finally{
                foreach(var root in temporary){DestroyTemporaryMesh(root);Object.DestroyImmediate(root);}
                camera.transform.SetPositionAndRotation(position,rotation);camera.orthographic=ortho;camera.orthographicSize=size;
                camera.aspect=aspect;camera.cullingMask=mask;
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("无法保存桥梁外观。");
            string report=plan.worldId+"\nVisual revision long-river-bridge-v1; current saved facts retained.\n"+
                "qualifyingSpanLocations="+spans.Count+"; initialMeshesSaved="+saved+"\n"+
                string.Join("\n",picks.Select(s=>$"photo={s.p} region={s.region} continuousWetLength={s.length:F1}"))+
                "\nExisting rail, region and world facts unchanged. Source profile wired for later regions; initial local bridge meshes saved. Camera restored. No full generation, journey replay or performance test.\n";
            File.WriteAllText(output+"/result.txt",report);Debug.Log("LONG_RIVER_BRIDGE_SAVED "+report);

            void Shot(string suffix){
                for(int i=0;i<picks.Count;i++){
                    var s=picks[i];var right=Vector3.Cross(Vector3.up,s.tangent).normalized;
                    camera.orthographic=true;camera.aspect=16f/9;camera.orthographicSize=Mathf.Clamp(s.length*.28f,5,13);
                    camera.transform.position=s.p+right*20-s.tangent*8+Vector3.up*13;camera.transform.LookAt(s.p);
                    RegionSceneCapture.Capture(camera,output+"/桥"+i+"-"+suffix+".png");
                }
            }
        }
        static void DestroyTemporaryMesh(GameObject root){
            foreach(var owner in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);
            }
        }
    }
}
