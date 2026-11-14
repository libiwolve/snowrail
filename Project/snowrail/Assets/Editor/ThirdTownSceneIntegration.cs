using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Merge generated scenery into the current scene while retaining existing town instances and unrelated objects.</summary>
    public static class ThirdTownSceneIntegration
    {
        const string MeshFolder="Assets/Art/ThirdTown18974/SceneMeshes";
        public static string Output
        {
            get {var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-terraceOutput");return i>=0 ? args[i+1] : Path.GetFullPath(Path.Combine(Application.dataPath,"../../../美术/第三城镇-v01"));}
        }
        [MenuItem("Snowrail/聚落/将岔口补给镇接入 Sandbox")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出运行模式。");
            Directory.CreateDirectory(Output);Directory.CreateDirectory(MeshFolder);AssetDatabase.Refresh();
            var scene=SceneManager.GetSceneByPath(TerraceTownReview.ScenePath);
            if(!scene.IsValid() || !scene.isLoaded)
            {
                bool dirty=Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty);
                scene=EditorSceneManager.OpenScene(TerraceTownReview.ScenePath,dirty ? OpenSceneMode.Additive : OpenSceneMode.Single);
            }
            SceneManager.SetActiveScene(scene);
            var root=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Transform>(true)).Single(t=>t.name=="[PCG]");
            var settings=AssetDatabase.LoadAssetAtPath<PcgSettings>(TerraceTownReview.SettingsPath);
            var map=SettlementMapBaker.LoadMap(settings);
            var site=settings.siteAppearances.Single(a=>a.centerCell==18974);
            var protectedObjects=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("[Town9445]") || t.name.StartsWith("[Town12941]") || t.name=="[PCG铁轨-河湾样式]").ToArray();
            if(protectedObjects.Length!=3)throw new InvalidOperationException("现役两座城镇或铁路缺失，停止集成。");
            var fingerprints=protectedObjects.Select(Fingerprint).ToArray();
            // Save a copy of the in-memory scene, including unsaved user edits, before changing generated scenery.
            if(!EditorSceneManager.SaveScene(scene,Path.Combine(Output,"before-integration.unity"),true))throw new IOException("无法保存场景备份。");
            var staging=new GameObject("Third town integration staging");SceneManager.MoveGameObjectToScene(staging,scene);staging.transform.SetParent(root,false);
            int changed=0,reused=0;
            try
            {
                var mats=Enumerable.Range(0,6).Select(i=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PCG/Terrain_"+MapData.TerrainName(i)+".mat")).ToArray();
                var context=new PcgContext(map,settings,staging.transform,mats,null);
                foreach(var layer in new IPcgLayer[]{new SettlementLayer(),new TreeLayer(),new BushLayer(),new SoilLayer()})layer.Build(context);
                foreach(var layer in staging.transform.Cast<Transform>().ToArray())
                {
                    var oldLayer=root.Find(layer.name);
                    if(!oldLayer)throw new InvalidOperationException("缺少原生成层："+layer.name);
                    var generatedNames=new HashSet<string>(layer.Cast<Transform>().Select(t=>t.name));
                    foreach(var child in layer.Cast<Transform>().ToArray())
                    {
                        // Old town instances may contain user edits; never replace them with prefab defaults.
                        if(child.name.StartsWith("[Town") && !child.name.StartsWith("[Town18974]")){Object.DestroyImmediate(child.gameObject);continue;}
                        var old=child.name.StartsWith("[Town18974]") ? oldLayer.Cast<Transform>().FirstOrDefault(t=>t.name.StartsWith("[Town18974]")) : oldLayer.Find(child.name);
                        var mesh=child.GetComponent<MeshFilter>();var oldMesh=old ? old.GetComponent<MeshFilter>() : null;
                        if(mesh && oldMesh && SameMesh(mesh.sharedMesh,oldMesh.sharedMesh))
                        {ReleaseMeshes(child.gameObject);Object.DestroyImmediate(child.gameObject);reused++;continue;}
                        foreach(var filter in child.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if(!filter.sharedMesh || AssetDatabase.Contains(filter.sharedMesh))continue;
                            string name=layer.name.Trim('[',']')+"_"+child.name+"_"+filter.gameObject.name;
                            string path=MeshFolder+"/"+name+".asset";
                            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);filter.sharedMesh.name=name;
                            if(existing){EditorUtility.CopySerialized(filter.sharedMesh,existing);Object.DestroyImmediate(filter.sharedMesh);filter.sharedMesh=existing;EditorUtility.SetDirty(existing);}
                            else AssetDatabase.CreateAsset(filter.sharedMesh,path);
                        }
                        if(old)Object.DestroyImmediate(old.gameObject);
                        child.SetParent(oldLayer,false);changed++;
                    }
                    if(layer.name=="[PCG树]")
                    {
                        // Remove only stale numbered generator chunks, leaving any other scene children intact.
                        foreach(var old in oldLayer.Cast<Transform>().Where(t=>t.name.StartsWith("树_") && int.TryParse(t.name.Substring(2),out _) && !generatedNames.Contains(t.name)).ToArray())
                            Object.DestroyImmediate(old.gameObject);
                    }
                }
                for(int i=0;i<protectedObjects.Length;i++)if(!protectedObjects[i] || Fingerprint(protectedObjects[i])!=fingerprints[i])throw new Exception("既有城镇或铁路发生了非预期修改。");
                Object.DestroyImmediate(staging);staging=null;
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Sandbox 保存失败。");
                var town=root.Find("[PCG聚落]").Cast<Transform>().Single(t=>t.name.StartsWith("[Town18974]"));
                Selection.activeGameObject=town.gameObject;
                if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(SettlementCompositionBaker.BoundsOf(town.gameObject),false);
                TerraceTownReview.Capture(root,site.position+new Vector3(8,1,-4),18,Path.Combine(Output,"05-sandbox-context.png"),20);
                TerraceTownReview.Capture(root,site.position+new Vector3(4,1,-2),12,Path.Combine(Output,"06-sandbox-close.png"),-45);
                File.WriteAllText(Path.Combine(Output,"scene-integration.txt"),"PASS: Sandbox saved; three towns present. Existing town instances and railway fingerprints unchanged.\nGenerated objects changed="+changed+", unchanged meshes reused="+reused+".\n");
                Debug.Log("THIRD_TOWN_SCENE_INTEGRATED");
            }
            finally{if(staging){ReleaseMeshes(staging);Object.DestroyImmediate(staging);}}
        }
        static bool SameMesh(Mesh a,Mesh b)=>a && b && a.vertexCount==b.vertexCount && a.vertices.SequenceEqual(b.vertices) && a.triangles.SequenceEqual(b.triangles) &&
            a.normals.SequenceEqual(b.normals) && a.colors32.SequenceEqual(b.colors32) && a.uv.SequenceEqual(b.uv);
        static void ReleaseMeshes(GameObject root)
        {foreach(var mesh in root.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).Where(m=>m && !AssetDatabase.Contains(m)).Distinct())Object.DestroyImmediate(mesh);}
        static string Fingerprint(Transform root)=>string.Join("\n",root.GetComponentsInChildren<Transform>(true).Select(t=>
            t.GetInstanceID()+"|"+t.name+"|"+t.localPosition.ToString("R")+"|"+t.localRotation.ToString("R")+"|"+t.localScale.ToString("R")));
    }
}
