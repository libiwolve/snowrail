using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    internal static class WinterHexTableView
    {
        const string Kit="Assets/Art/WinterFoodWorldSourceV01";
        const string Local="Assets/LocalWinterFoodWorldV01/";
        static readonly string[] Maps={"G1cSnowJourney","G1cClassroomDemo","G1cExplorationJourney","GrainDelivery"};

        static T Variant<T>(T source,string file,Action<T> initialize) where T:Object
        {
            if(!source)throw new InvalidDataException("缺少原美术配置："+file);
            string path=Kit+"/"+file;
            var value=AssetDatabase.LoadAssetAtPath<T>(path);
            if(value)return value;
            if(!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source),path))throw new IOException(path);
            value=AssetDatabase.LoadAssetAtPath<T>(path);
            initialize(value);EditorUtility.SetDirty(value);
            return value;
        }

        [MenuItem("Snowrail/应用长途六边沙盘视距",false,8)]
        static void Apply()
        {
            var active=SceneManager.GetActiveScene();
            if(Application.isPlaying||SceneManager.sceneCount!=1||active.isDirty||!Maps.Any(m=>Local+m+".unity"==active.path))
                throw new InvalidOperationException("请在已保存的长途沙盘编辑模式使用。");
            string activePath=active.path;
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
            var terrain=Variant(world.terrainMaterial,"SandtableSnow.mat",m=>{
                if(!m.HasProperty("_TileReadability"))throw new InvalidDataException("雪地材质不支持六边格。");
                var origin=world.world.mapSource.RootOffset;
                m.SetVector("_TileGrid",new Vector4(origin.x,origin.z,Mathf.Sqrt(3),1.5f));
                m.SetFloat("_TileReadability",0);
            });
            var ground=Variant(world.terrainDetail,"SandtableGroundDetail.asset",p=>{p.enterNearPixels=6.5f;p.leaveNearPixels=4.8f;});
            var trees=Variant(world.vegetation.detail,"SandtableForestDetail.asset",p=>{p.enterNearPixels=14.5f;p.leaveNearPixels=9.5f;});
            var forest=Variant(world.vegetation,"SandtableForest.asset",p=>p.detail=trees);
            AssetDatabase.SaveAssets();
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-12/hex-table/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(output);
            foreach(var map in Maps)File.Copy(Local+map+".unity",Path.Combine(output,map+".unity"));
            try{
                foreach(var map in Maps){
                    var scene=EditorSceneManager.OpenScene(Local+map+".unity");
                    var chunks=Object.FindObjectsOfType<MapStreamChunk>();
                    var land=chunks.Where(c=>c.relativeFile.Contains("/Terrain/")).ToArray();
                    var controllers=Object.FindObjectsOfType<MapDetailController>();
                    var groundController=controllers.Single(c=>land[0].transform.IsChildOf(c.transform));
                    var forestController=controllers.Single(c=>chunks.First(s=>s.forestInstances).transform.IsChildOf(c.transform));
                    groundController.profile=ground;forestController.profile=trees;
                    foreach(var c in land){c.material=terrain;c.overview.sharedMaterial=terrain;}
                    foreach(var component in land.SelectMany(c=>new Component[]{c,c.overview}).Concat(new Component[]{groundController,forestController}))
                        if(PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException(map);
                    File.AppendAllText(output+"/applied.txt",map+" terrain chunks="+land.Length+"\n");
                }
                // Opening a large scene can unload an otherwise unreferenced recipe or profile.
                world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
                world.terrainMaterial=AssetDatabase.LoadAssetAtPath<Material>(Kit+"/SandtableSnow.mat");
                world.terrainDetail=AssetDatabase.LoadAssetAtPath<MapDetailProfile>(Kit+"/SandtableGroundDetail.asset");
                world.vegetation=AssetDatabase.LoadAssetAtPath<PcgForestProfile>(Kit+"/SandtableForest.asset");
                EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
            }finally{EditorSceneManager.OpenScene(activePath);}
            Debug.Log("六边沙盘配方与场景已更新："+output);
        }
    }
}
