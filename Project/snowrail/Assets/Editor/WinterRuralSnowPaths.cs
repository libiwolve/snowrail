using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;

namespace Snowrail.ArtTools
{
    // Reuses existing fitted paths and entrance steps. Geometry and settlement ownership stay intact.
    internal static class WinterRuralSnowPaths
    {
        const string Original="Assets/Art/WinterSettledStations/压实雪路.mat";
        const string Folder="Assets/Art/WinterRuralSnowPaths";
        internal static Material Material()
        {
            string path=Folder+"/PackedSnow.mat";
            var saved=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(saved)return saved;
            var source=Need<Material>(Original);
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
            saved=new Material(source){name="村落浅色压实雪路"};
            var color=new Color(.79f,.83f,.84f,1);
            saved.SetColor("_BaseColor",color);saved.SetColor("_Color",color);
            saved.SetFloat("_Smoothness",.08f);
            AssetDatabase.CreateAsset(saved,path);AssetDatabase.SaveAssetIfDirty(saved);return saved;
        }

        [MenuItem("Snowrail/聚落/更新村庄与散居的浅色雪路")]
        static void Apply()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||
                scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态更新村落雪路。");
            string backup=Path.GetFullPath("../../美术/主项目集成-2026-11-14/rural-snow-paths/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            var files=WinterRuralTemplates.Keys.SelectMany(k=>new[]{"/Composition.asset","/Site/Composition.asset","/Site/Settlement.prefab"}
                .Select(s=>WinterRuralTemplates.Folder+"/"+k+s)).ToArray();
            foreach(string path in files)
            {
                if(!File.Exists(path))throw new FileNotFoundException("缺少现役村落源",path);
                string copy=Path.Combine(backup,path);Directory.CreateDirectory(Path.GetDirectoryName(copy));File.Copy(path,copy);
            }
            var material=Material();var notes=new List<string>();
            try
            {
                foreach(string key in WinterRuralTemplates.Keys)
                {
                    string root=WinterRuralTemplates.Folder+"/"+key;
                    var recipes=new[]{Need<SettlementComposition>(root+"/Composition.asset"),Need<SettlementComposition>(root+"/Site/Composition.asset")};
                    var old=recipes.Select(c=>c.pathMaterial).Distinct().ToArray();
                    string path=root+"/Site/Settlement.prefab";var site=PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        int changed=0;
                        foreach(var groupName in new[]{"Paths and stepped approaches","Household entrances"})
                        {
                            var group=site.transform.Find(groupName);if(!group)continue;
                            foreach(var renderer in group.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                if(renderer.name=="Stair support"||renderer.name=="Entry support")continue;
                                if(!old.Contains(renderer.sharedMaterial)&&renderer.sharedMaterial!=material)
                                    throw new InvalidOperationException(key+": 雪路使用了未登记材质："+renderer.name);
                                renderer.sharedMaterial=material;changed++;
                            }
                        }
                        if(changed==0)throw new InvalidOperationException(key+": 没有找到现役雪路。");
                        if(!PrefabUtility.SaveAsPrefabAsset(site,path))throw new IOException("雪路保存失败："+key);
                        foreach(var recipe in recipes){recipe.pathMaterial=material;EditorUtility.SetDirty(recipe);AssetDatabase.SaveAssetIfDirty(recipe);}
                        notes.Add(key+": "+changed+" existing path/entrance renderers; material only, no geometry or placement edits.");
                    }
                    finally{PrefabUtility.UnloadPrefabContents(site);}
                }
                AssetDatabase.SaveAssets();File.WriteAllLines(backup+"/applied.txt",notes);
            }
            catch
            {
                foreach(string path in files){File.Copy(Path.Combine(backup,path),path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);}
                throw;
            }
            Debug.Log("十处村庄与散居雪路源已更新："+backup);
        }
        static T Need<T>(string path)where T:UnityEngine.Object
        {var asset=AssetDatabase.LoadAssetAtPath<T>(path);if(!asset)throw new FileNotFoundException(path);return asset;}
    }
}
