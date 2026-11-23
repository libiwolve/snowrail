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
    public static class LogHaulStudy
    {
        const string Output="../../美术/地区远征-木场到站口";
        static RegionAtlasPlan Open(out RegionAtlasWorld world){
            if(!Application.isBatchMode||!File.Exists(CurrentSandbox.Local+"/latest.txt"))throw new InvalidOperationException("仅供已保存日常场景后台制作。");
            CurrentSandbox.Open();world=Object.FindObjectOfType<RegionAtlasWorld>();var plan=JsonUtility.FromJson<RegionAtlasPlan>(world.document.text);
            if(plan.worldId!="atlas-v6-7E40A9F17DCE")throw new InvalidDataException("本次取景与安装只针对当前世界。");
            world.profile.logHaul.Validate();Directory.CreateDirectory(Output);return plan;
        }
        public static void Preview(){
            var plan=Open(out var world);var p=world.profile;var field=new RegionAtlasField(plan,p);
            var notes=new List<string>{plan.worldId,"Actual editor views. No train movement or scene save."};
            foreach(var s in plan.sites.Where(s=>s.scale=="Town"&&s.livelihood=="forestry")){
                var block=world.initialRegions.SingleOrDefault(e=>e.index==s.regionIndex);
                var data=block==null?field.Generate(s.regionIndex):JsonUtility.FromJson<AtlasRegionData>(block.document.text);
                var path=AtlasLogHaulPath.Find(plan,p,data,s);
                if(path==null){notes.Add(s.id+" region="+s.regionIndex+" no eligible connection");continue;}
                var root=new GameObject("雪橇印局部取景");try{
                    Transform holder;
                    if(block==null){
                        var gen=RegionAtlasVisuals.Build(plan,p,data,field,root.transform);while(gen.MoveNext()){}
                        holder=root.transform.Find(AtlasLogHaulView.Name(s));
                    }else{holder=AtlasLogHaulView.Build(p,s,path,root.transform).transform;}
                    if(!holder)throw new InvalidDataException("地区生成遗漏雪橇印："+s.id);
                    var start=path.First();var end=path.Last();
                    float maxStep=Enumerable.Range(1,path.Length-1).Max(i=>Mathf.Abs(path[i].y-path[i-1].y));
                    float rail=path.Min(v=>AtlasLateTraceSpace.RailDistance(plan,v));
                    var verts=holder.GetComponentsInChildren<MeshFilter>().SelectMany(f=>f.sharedMesh.vertices).ToArray();
                    if(rail<1.25f+p.logHaul.halfWidth-.001f||maxStep>p.logHaul.maximumRise+.001f||verts.Length==0)throw new InvalidDataException("雪痕超出净空或坡度。");
                    // Each flat face belongs to one dry hex; use triangle centroids to avoid ambiguous shared edges.
                    foreach(var f in holder.GetComponentsInChildren<MeshFilter>()){
                        var v=f.sharedMesh.vertices;var t=f.sharedMesh.triangles;
                        for(int j=0;j<t.Length;j+=3){var q=(v[t[j]]+v[t[j+1]]+v[t[j+2]])/3;
                            if(!plan.Coordinates(q,out int ri,out int x,out int z)||ri!=data.index)throw new InvalidDataException("离开地区。");
                            var c=data.cells[z*plan.cellColumns+x];float h=q.y-c.groundHeight;
                            if(c.water||c.tree||h<.012f||h>.029f)throw new InvalidDataException("雪痕离开实际干地："+s.id+" "+q.ToString("F4")+" delta="+h);
                        }
                    }
                    holder.gameObject.SetActive(false);Shots(s,path,"before");holder.gameObject.SetActive(true);Shots(s,path,"after");
                    notes.Add($"{s.id} region={s.regionIndex} cells={path.Length} length={RegionAtlasPlan.Length(path):F3} maxStep={maxStep:F3} minRail={rail:F3} start={start:F4} end={end:F4}");
                }finally{Clean(root);}
            }
            File.WriteAllLines(Output+"/preview.txt",notes);Debug.Log("LOG_HAUL_PREVIEWED "+string.Join("; ",notes));
        }
        static void Shots(AtlasSite s,Vector3[] path,string phase){
            var camera=Object.FindObjectOfType<RegionAtlasView>().mapCamera;camera.cullingMask&=~(1<<31);
            foreach(float size in new[]{23f,8f}){
                RegionSceneCapture.Frame(camera,(path[0]+path.Last())*.5f,size);RegionSceneCapture.Capture(camera,Output+"/warmup.png");
                RegionSceneCapture.Capture(camera,Output+"/"+s.id+"-"+phase+"-"+size+".png");
            }
        }
        static void Clean(GameObject root){foreach(var o in root.GetComponentsInChildren<AtlasGeneratedMeshOwner>(true)){
            o.transient=false;var mesh=o.GetComponent<MeshFilter>().sharedMesh;if(!AssetDatabase.Contains(mesh))Object.DestroyImmediate(mesh);
        }Object.DestroyImmediate(root);}
        public static void Install(){
            var plan=Open(out var world);
            if(!File.Exists(Output+"/preview.txt")||!File.Exists(Output+"/scene-before.unity"))throw new InvalidDataException("须先备份并检查取景。");
            string folder=Path.GetDirectoryName(EditorSceneManager.GetActiveScene().path).Replace('\\','/');int added=0;
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                foreach(var s in plan.sites.Where(s=>s.regionIndex==entry.index)){
                    var path=AtlasLogHaulPath.Find(plan,world.profile,data,s);if(path==null)continue;
                    if(entry.visual.transform.Find(AtlasLogHaulView.Name(s)))throw new InvalidOperationException("已有雪橇印，不重复安装。");
                    var obj=AtlasLogHaulView.Build(world.profile,s,path,entry.visual.transform);int index=0;
                    foreach(var o in obj.GetComponentsInChildren<AtlasGeneratedMeshOwner>()){
                        string asset=folder+"/loghaul-"+s.id+"-"+index+++".asset";
                        if(AssetDatabase.LoadMainAssetAtPath(asset))throw new IOException("不能覆盖已有雪迹网格。");
                        AssetDatabase.CreateAsset(o.GetComponent<MeshFilter>().sharedMesh,asset);o.transient=false;
                    }added++;
                }
            }
            if(added==0)throw new InvalidOperationException("开局地区没有合适路径。");
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("保存失败。");
            plan=Open(out world);int matched=0;
            foreach(var entry in world.initialRegions){
                var data=JsonUtility.FromJson<AtlasRegionData>(entry.document.text);
                foreach(var s in plan.sites.Where(s=>s.regionIndex==entry.index)){
                    var path=AtlasLogHaulPath.Find(plan,world.profile,data,s);if(path==null)continue;
                    var saved=entry.visual.transform.Find(AtlasLogHaulView.Name(s));if(!saved)throw new InvalidDataException("保存实例丢失。");
                    var root=new GameObject("源网格核对");try{var obj=AtlasLogHaulView.Build(world.profile,s,path,root.transform);
                        foreach(var f in obj.GetComponentsInChildren<MeshFilter>()){
                            var other=saved.Find(f.name).GetComponent<MeshFilter>();
                            if(!AssetDatabase.Contains(other.sharedMesh)||!other.sharedMesh.vertices.SequenceEqual(f.sharedMesh.vertices)||!other.sharedMesh.triangles.SequenceEqual(f.sharedMesh.triangles))throw new InvalidDataException("源网格不一致。");
                        }
                    }finally{Clean(root);}matched++;Shots(s,path,"saved");
                }
            }
            if(added!=matched)throw new InvalidDataException("重开实例数不符。");Debug.Log("LOG_HAUL_SAVED_AND_REOPENED "+matched);
        }
    }
}
