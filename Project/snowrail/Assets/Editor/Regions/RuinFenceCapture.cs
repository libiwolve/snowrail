using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class RuinFenceCapture
    {
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行。");
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            string scene=File.ReadAllText(WatershedBaseline.Local+"/latest.txt").Trim();EditorSceneManager.OpenScene(scene);
            var world=Object.FindObjectOfType<RegionAtlasWorld>();var p=world.profile;
            string facts=world.document.text;var plan=JsonUtility.FromJson<RegionAtlasPlan>(facts);var impact=plan.impacts.Single();
            var region=world.initialRegions.Single(r=>r.index==impact.regionIndex);var field=new RegionAtlasField(plan,p);
            string output="../../美术/地区远征-破损围网/"+plan.worldId;Directory.CreateDirectory(output);
            string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss");File.Copy(scene,output+"/before-"+stamp+".unity");
            File.Copy(AssetDatabase.GetAssetPath(p),output+"/profile-before-"+stamp+".asset");
            var retained=region.visual.transform.Find("开裂井盖与破铁丝网").GetComponent<MeshFilter>();
            var camera=Camera.main;var pos=camera.transform.position;var rot=camera.transform.rotation;
            float size=camera.orthographicSize,aspect=camera.aspect;bool ortho=camera.orthographic;int mask=camera.cullingMask;
            var scratch=new GameObject("军事围网局部更新");int vertices=0;
            try{
                camera.cullingMask&=~(1<<31);Close();RegionSceneCapture.Capture(camera,output+"/01-围栏之前.png");
                string folder=RegionAtlasScene.Art+"/Impact";
                var cfg=AssetDatabase.LoadAssetAtPath<AtlasRuinFenceProfile>(folder+"/RuinFence.asset");
                if(!cfg){cfg=ScriptableObject.CreateInstance<AtlasRuinFenceProfile>();AssetDatabase.CreateAsset(cfg,folder+"/RuinFence.asset");}
                cfg.Validate();
                var settings=AssetDatabase.LoadAssetAtPath<AtlasImpactProfile>(folder+"/RuinedFenceImpact.asset");
                if(!settings){settings=Object.Instantiate(p.impact);settings.name="RuinedFenceImpact";AssetDatabase.CreateAsset(settings,folder+"/RuinedFenceImpact.asset");}
                settings.ruinFence=cfg;settings.Validate();p.impact=settings;EditorUtility.SetDirty(settings);EditorUtility.SetDirty(p);
                AtlasImpactView.Build(plan,p,impact.regionIndex,field,scratch.transform);
                var source=scratch.transform.Find(retained.name).GetComponent<MeshFilter>().sharedMesh;
                vertices=source.vertexCount;
                foreach(var v in source.vertices){
                    float r=AtlasTracePlanner.Horizontal(v,impact.position);
                    // Chord inset plus .08 inward lean, .09 barb and .05 thickness/rotation allowance.
                    float minimum=(impact.radius+3)*Mathf.Cos(Mathf.PI/24)-.22f;
                    if(r>impact.radius+4.5f||r<minimum||field.RailDistance(v)<2.9f)
                        throw new InvalidDataException("破网越界：radius="+r+" minimum="+minimum+" rail="+field.RailDistance(v));
                }
                string local=Path.GetDirectoryName(scene)+"/RuinFence";Directory.CreateDirectory(local);AssetDatabase.Refresh();
                string meshPath=local+"/Fence.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if(!saved){saved=Object.Instantiate(source);AssetDatabase.CreateAsset(saved,meshPath);}
                else{saved.Clear();saved.indexFormat=source.indexFormat;saved.vertices=source.vertices;saved.triangles=source.triangles;saved.normals=source.normals;saved.bounds=source.bounds;EditorUtility.SetDirty(saved);}
                retained.sharedMesh=saved;scratch.SetActive(false);
                Close();RegionSceneCapture.Capture(camera,output+"/02-破网现在.png");
                RegionSceneCapture.Frame(camera,impact.position,23);RegionSceneCapture.Capture(camera,output+"/03-弹坑与封锁线.png");
            }finally{
                foreach(var owner in scratch.GetComponentsInChildren<AtlasGeneratedMeshOwner>(true)){owner.transient=false;Object.DestroyImmediate(owner.GetComponent<MeshFilter>().sharedMesh);}Object.DestroyImmediate(scratch);
                camera.transform.SetPositionAndRotation(pos,rot);camera.orthographic=ortho;camera.orthographicSize=size;camera.aspect=aspect;camera.cullingMask=mask;
            }
            if(world.document.text!=facts)throw new InvalidDataException("围网外观不应改动地图事实。");
            AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene))throw new IOException("围网保存失败。");
            File.WriteAllText(output+"/result.txt",plan.worldId+"\nruin-fence-v1; "+impact.id+" region="+impact.regionIndex+" vertices="+vertices+
                "\nExisting crater, rail break and world facts unchanged. Current initial fence uses a separate local mesh, preserving previous saved worlds. Source profile wired. Fence vertices inside prior exterior envelope and outside rail clearance. Camera restored; no full regeneration, journey or performance test.\n");
            Debug.Log("RUIN_FENCE_SAVED "+plan.worldId);
            void Close(){var focus=impact.position+new Vector3(impact.radius+3,0,-1);focus.y=field.HeightAt(focus)+.7f;
                camera.orthographic=true;camera.orthographicSize=5.2f;camera.aspect=16f/9;
                camera.transform.position=focus+new Vector3(10,5,-8);camera.transform.LookAt(focus);}
        }
    }
}
