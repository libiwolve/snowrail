using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterSandtableBase
    {
        const string Folder="Assets/Art/WinterSandtableBase";
        internal static string Output=>Path.GetFullPath("../../美术/主项目集成-2026-11-13/sandtable-base");
        [MenuItem("Snowrail/沙盘表现/更新薄木托板")]
        static void Apply()
        {
            var original=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||original.isDirty||EditorSceneManager.sceneCount!=1||original.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的正常长途沙盘编辑状态更新托板。");
            string originalPath=original.path;Directory.CreateDirectory(Output);
            var recipe=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var scenes=new[]{"Assets/LocalWinterFoodWorldV01","Assets/LocalWinterFoodRebuildV01"}.Where(Directory.Exists).SelectMany(d=>Directory.GetFiles(d,"*.unity")).ToArray();
            string backup=Output+"/before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
            foreach(string path in scenes)using(var file=File.Create(backup+"/"+path.Replace('/','_').Replace('\\','_')+".gz"))using(var zip=new GZipStream(file,CompressionMode.Compress))
            {var bytes=File.ReadAllBytes(path);zip.Write(bytes,0,bytes.Length);}
            if(!recipe.sandtableBase)
            {
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                if(File.Exists(Folder+"/Profile.asset"))throw new IOException("已有托板配置未接线，请先核对。");
                var template=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/WinterCityVariedV03/Modules/暗铁.mat");
                Material Mat(string name,Color color){var mat=new Material(template){name=name};mat.SetColor("_BaseColor",color);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.1f);AssetDatabase.CreateAsset(mat,Folder+"/"+name+".mat");return mat;}
                var profile=ScriptableObject.CreateInstance<PcgSandtableBaseProfile>();
                profile.topMaterial=Mat("哑光旧木",new Color(.22f,.15f,.095f));profile.edgeMaterial=Mat("深木侧沿",new Color(.13f,.085f,.052f));
                AssetDatabase.CreateAsset(profile,Folder+"/Profile.asset");recipe.sandtableBase=profile;EditorUtility.SetDirty(recipe);AssetDatabase.SaveAssets();
            }
            var notes=new List<string>();
            using(var held=new PcgGenerationAssetLease(recipe))try
            {
                foreach(string path in scenes)
                {
                    var scene=EditorSceneManager.OpenScene(path);PcgSavedWorldScene.Verify(scene);
                    var roots=scene.GetRootGameObjects();var transforms=roots.Where(r=>!r.GetComponent<PcgSandtableBase>()).SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
                    var positions=transforms.Select(t=>t.localPosition).ToArray();var rotations=transforms.Select(t=>t.localRotation).ToArray();var scales=transforms.Select(t=>t.localScale).ToArray();
                    foreach(var old in roots.Select(r=>r.GetComponent<PcgSandtableBase>()).Where(b=>b))Object.DestroyImmediate(old.gameObject);
                    var support=PcgSandtableBaseBuilder.Build(recipe.sandtableBase,Object.FindObjectsOfType<MapStreamChunk>());
                    if(support.GetComponentsInChildren<Collider>(true).Length!=0)throw new InvalidDataException("装饰托板不能添加碰撞体。");
                    for(int i=0;i<transforms.Length;i++)if(transforms[i].localPosition!=positions[i]||transforms[i].localRotation!=rotations[i]||transforms[i].localScale!=scales[i])
                        throw new InvalidDataException("原场景对象的变换意外改变。");
                    EditorSceneManager.MarkSceneDirty(scene);if(!EditorSceneManager.SaveScene(scene))throw new IOException("托板保存失败。");
                    notes.Add(path+": preserved "+transforms.Length+" original transforms; base "+support.WorldBounds+"; no colliders; "+PcgSavedWorldScene.Verify(scene));
                }
                File.WriteAllLines(Output+"/applied.txt",notes);
            }
            finally{EditorSceneManager.OpenScene(originalPath);}
            Photos();
        }
        [MenuItem("Snowrail/沙盘表现/查看薄木托板")]
        static void Photos()
        {
            var support=Object.FindObjectOfType<PcgSandtableBase>();if(!support)throw new InvalidOperationException("当前场景没有已启用的托板。");
            var chunks=Object.FindObjectsOfType<MapStreamChunk>();var bounds=support.WorldBounds;
            foreach(var chunk in chunks.Where(c=>c.relativeFile.Replace('\\','/').Contains("/Terrain/")))bounds.Encapsulate(chunk.WorldBounds);
            var go=new GameObject("临时托板取景"){hideFlags=HideFlags.HideAndDontSave};string prior=Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            try
            {
                Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",Output);
                var camera=go.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;camera.orthographic=true;camera.aspect=2;camera.farClipPlane=6000;
                var direction=new Vector3(0,1.25f,-1);var rotation=Quaternion.LookRotation(-direction.normalized);
                Vector3 right=rotation*Vector3.right,up=rotation*Vector3.up,e=bounds.extents;
                float Extent(Vector3 axis)=>Mathf.Abs(axis.x)*e.x+Mathf.Abs(axis.y)*e.y+Mathf.Abs(axis.z)*e.z;
                camera.orthographicSize=Mathf.Max(Extent(up),Extent(right)/2)*1.06f;
                camera.transform.SetPositionAndRotation(bounds.center+direction.normalized*3000,rotation);
                WinterTeamViews.Save(camera,"overview",2400,1200);
                var corner=new Vector3(bounds.min.x+8,support.WorldBounds.max.y,bounds.min.z+8);
                WinterTeamViews.Close(camera,chunks,"edge",corner+new Vector3(-80,65,-85),corner+new Vector3(45,12,45),54);
                File.WriteAllText(Output+"/capture.txt","Actual saved main-project world and independent base. Editor render; no world/rail scaling, no weather or final-lighting changes.");
            }
            finally{Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS",prior);Object.DestroyImmediate(go);}
        }
    }
}
