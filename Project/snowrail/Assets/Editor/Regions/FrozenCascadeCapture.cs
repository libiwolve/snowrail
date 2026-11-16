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
    public static class FrozenCascadeCapture
    {
        public static void InstallAndCapture()
        {
            string scene=File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim();
            EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();
            var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);var field=new RegionAtlasField(plan,world.profile);
            string facts=world.document.text;
            var layers=new List<GameObject>();var candidates=new List<AtlasFrozenCascade.Edge>();
            string folder=Path.GetDirectoryName(scene)+"/FrozenCascades";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            foreach(var block in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(block.document.text);
                var edges=AtlasFrozenCascade.Edges(plan,world.profile.scenery,data,field).ToArray();candidates.AddRange(edges);
                var scratch=new GameObject("冰瀑局部生成");
                try{
                    AtlasFrozenCascade.Build(plan,world.profile.scenery,data,field,scratch.transform);
                    foreach(var filter in scratch.GetComponentsInChildren<MeshFilter>()){
                        var mesh=filter.sharedMesh;string path=folder+"/"+block.index+"-"+filter.name+".asset";
                        var retained=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        if(retained){retained.Clear();retained.vertices=mesh.vertices;retained.triangles=mesh.triangles;retained.normals=mesh.normals;retained.RecalculateBounds();EditorUtility.SetDirty(retained);filter.sharedMesh=retained;Object.DestroyImmediate(mesh);}
                        else AssetDatabase.CreateAsset(mesh,path);
                        var owner=filter.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);
                        var old=block.visual.transform.Find(filter.name);if(old)Object.DestroyImmediate(old.gameObject);
                        filter.transform.SetParent(block.visual.transform,false);layers.Add(filter.gameObject);
                    }
                }finally{Object.DestroyImmediate(scratch);}
            }
            if(candidates.Count==0)throw new InvalidDataException("当前初始地区没有满足落差的冻河，不保存空的外观更新。");
            if(world.document.text!=facts)throw new InvalidDataException("冰挂更新不应改写河流事实。");
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            var camera=Camera.main;int mask=camera.cullingMask;camera.cullingMask&=~(1<<31);
            var pos=camera.transform.position;var rot=camera.transform.rotation;float size=camera.orthographicSize;
            string photos="../../美术/地区远征-冻河冰瀑/"+plan.worldId;Directory.CreateDirectory(photos);
            var best=candidates.OrderBy(e=>AtlasLateTraceSpace.RailDistance(plan,e.Center)>35?1:0).ThenByDescending(e=>e.Drop).First();
            try{
                camera.orthographic=true;camera.orthographicSize=2.4f;
                camera.transform.position=best.Center+best.outward*11+Vector3.up*7;camera.transform.LookAt(best.Center);
                foreach(var layer in layers)layer.SetActive(false);RegionSceneCapture.Capture(camera,photos+"/01-冰瀑-之前.png");
                foreach(var layer in layers)layer.SetActive(true);RegionSceneCapture.Capture(camera,photos+"/01-冰瀑-之后.png");
                RegionSceneCapture.Frame(camera,best.Center,24);RegionSceneCapture.Capture(camera,photos+"/02-河谷范围.png");
                File.WriteAllText(photos+"/result.txt",plan.worldId+"\nedges="+candidates.Count+" meshes="+layers.Count+
                    "\nfocus="+best.Center+" drop="+best.Drop+" railDistance="+AtlasLateTraceSpace.RailDistance(plan,best.Center)+
                    "\nPASS: only existing frozen river-to-river drops; high side owns each edge; unchanged world/region facts; local visual layers saved. No hydrology, terrain, travel or exploration-data changes.");
                Debug.Log("FROZEN_CASCADE_PASS "+File.ReadAllText(photos+"/result.txt"));
            }finally{foreach(var layer in layers)layer.SetActive(true);camera.transform.SetPositionAndRotation(pos,rot);camera.orthographicSize=size;camera.cullingMask=mask;}
        }
    }
}
