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
    public static class FrostLarchCapture
    {
        public static void InstallAndCapture(){
            string scene=File.ReadAllText(RegionAtlasScene.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            string facts=world.document.text;var saved=world.initialRegions.Select(r=>r.document.text).ToArray();
            var regions=saved.Select(s=>JsonUtility.FromJson<AtlasRegionData>(s)).ToArray();
            var trees=regions.SelectMany(d=>d.cells.Where(c=>c.tree&&c.biome==5).Select(c=>plan.CellPosition(d.index,c.column,c.row,c.height))).ToArray();
            if(trees.Length==0)throw new InvalidDataException("当前驻留地区没有落叶松，不创建虚假林地取景。");
            var focus=trees.OrderByDescending(p=>trees.Count(q=>(p-q).sqrMagnitude<100)).First()+Vector3.up*1.8f;
            string photos="../../美术/地区远征-冻土落叶松/"+plan.worldId;Directory.CreateDirectory(photos);
            Photograph("01-落叶松-之前.png",6);
            var template=world.profile.forest.Template(5);var old=template.prefabs;
            var prefabs=FrostLarchArt.Create(world.profile);
            for(int i=0;i<prefabs.Length;i++){
                var renderers=prefabs[i].GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;
                foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                if(bounds.size.y<3.7f||bounds.size.x>2.6f||bounds.size.z>2.6f)throw new InvalidDataException("落叶松尺寸超过原有林地树形范围。");
            }
            template.prefabs=prefabs;EditorUtility.SetDirty(template);AssetDatabase.SaveAssets();
            string cache=Path.GetDirectoryName(scene)+"/FrostLarch";Directory.CreateDirectory(cache);AssetDatabase.Refresh();
            int rows=0,meshes=0;
            foreach(var data in regions){
                var block=world.initialRegions.Single(r=>r.index==data.index);
                foreach(int first in data.cells.Where(c=>c.tree&&c.biome==5).Select(c=>c.row/16*16).Distinct()){
                    var scratch=new GameObject("落叶松局部林带");
                    try{
                        AtlasForestView.Build(plan,world.profile,data,first,scratch.transform);
                        int index=0;
                        foreach(var f in scratch.GetComponentsInChildren<MeshFilter>()){
                            var mesh=f.sharedMesh;string path=cache+"/"+data.index+"-"+first+"-"+(index++)+".asset";
                            var retained=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                            if(retained){retained.Clear();retained.vertices=mesh.vertices;retained.triangles=mesh.triangles;retained.normals=mesh.normals;retained.RecalculateBounds();EditorUtility.SetDirty(retained);f.sharedMesh=retained;Object.DestroyImmediate(mesh);}
                            else AssetDatabase.CreateAsset(mesh,path);
                            var owner=f.GetComponent<AtlasGeneratedMeshOwner>();owner.transient=false;Object.DestroyImmediate(owner);meshes++;
                        }
                        // All materials in one row share a name; replace the entire row, never just its first material.
                        var previous=new List<GameObject>();
                        foreach(Transform child in block.visual.transform)if(child.name=="地区群落林带 "+first)previous.Add(child.gameObject);
                        if(previous.Count==0)throw new InvalidDataException("找不到需要更新的原林带，停止保存。");
                        foreach(var go in previous)Object.DestroyImmediate(go);
                        foreach(var f in scratch.GetComponentsInChildren<MeshFilter>())f.transform.SetParent(block.visual.transform,false);
                        rows++;
                    }finally{Object.DestroyImmediate(scratch);}
                }
            }
            if(world.document.text!=facts||world.initialRegions.Where((r,i)=>r.document.text!=saved[i]).Any())throw new InvalidDataException("美术更新不应改变地区事实。");
            world.profile.Validate();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Photograph("01-落叶松-之后.png",6);Photograph("02-林地沙盘距离.png",19);
            // A separate specimen plate makes the three source silhouettes reviewable, without planting extra trees in the scene.
            var models=new List<GameObject>();var camera=Camera.main;var p=camera.transform.position;var q=camera.transform.rotation;var size=camera.orthographicSize;bool ortho=camera.orthographic;int mask=camera.cullingMask;
            try{
                var origin=new Vector3(-1000,40,-1000);
                for(int i=0;i<3;i++){var go=(GameObject)PrefabUtility.InstantiatePrefab(prefabs[i]);go.transform.position=origin+Vector3.right*(i-1)*2.7f;models.Add(go);}
                camera.cullingMask&=~(1<<31);camera.orthographic=true;camera.orthographicSize=3.15f;var target=origin+Vector3.up*1.85f;
                camera.transform.position=target+new Vector3(0,2,-14);camera.transform.LookAt(target);RegionSceneCapture.Capture(camera,photos+"/03-三款树形样板.png");
            }finally{foreach(var go in models)Object.DestroyImmediate(go);camera.transform.SetPositionAndRotation(p,q);camera.orthographicSize=size;camera.orthographic=ortho;camera.cullingMask=mask;}
            File.WriteAllText(photos+"/result.txt",plan.worldId+"\ninitialLarchTrees="+trees.Length+" replacedRows="+rows+" meshes="+meshes+" focus="+focus+
                "\nPASS: region-only source prefabs wired into existing biome5 template; same height/weights and saved world/region facts; only affected initial forest rows refreshed. Other biomes in those rows use their original source templates. No regeneration or journey replay.");
            Debug.Log("FROST_LARCH_PASS "+File.ReadAllText(photos+"/result.txt"));
            void Photograph(string name,float framing){
                var cam=Camera.main;var position=cam.transform.position;var rotation=cam.transform.rotation;float zoom=cam.orthographicSize;bool orthographic=cam.orthographic;int culling=cam.cullingMask;
                try{cam.cullingMask&=~(1<<31);cam.orthographic=true;cam.orthographicSize=framing;cam.transform.position=focus+new Vector3(.40f,.36f,-1)*24;cam.transform.LookAt(focus);RegionSceneCapture.Capture(cam,photos+"/"+name);}
                finally{cam.transform.SetPositionAndRotation(position,rotation);cam.orthographicSize=zoom;cam.orthographic=orthographic;cam.cullingMask=culling;}
            }
        }
    }
}
