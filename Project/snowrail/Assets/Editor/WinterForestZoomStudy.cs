using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class WinterForestZoomStudy
    {
        const string Kit="Assets/Art/WinterZoom", Saved="Assets/LocalWinterZoom";
        public const string ScenePath=Saved+"/G1cSnowJourney.unity";
        [MenuItem("Snowrail/冬季群落旅程/打开渐变缩放版")]
        public static void Open()
        {
            if(Application.isPlaying||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(ScenePath)){
                var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
                if(!p)throw new InvalidOperationException("缺渐变缩放源配方。");
                PcgSourceWorldBuilder.Build(p,Saved,"WinterZoom",Debug.Log);
            }
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(ScenePath));
        }
        public static void BuildAndRun()
        {
            if(Directory.Exists(Kit)||Directory.Exists(Saved))throw new IOException("保留已有渐变配置和场景。");
            var old=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>("Assets/Art/WinterBirch/Presentation.asset");
            using(var lease=new PcgGenerationAssetLease(old)){
                Directory.CreateDirectory(Kit);Directory.CreateDirectory(Saved);AssetDatabase.Refresh();
                var p=Object.Instantiate(old);var forest=Object.Instantiate(p.vegetation);var detail=Object.Instantiate(forest.detail);
                detail.blendForestRepresentations=true;detail.forestBlendSeconds=.35f;
                forest.detail=detail;p.vegetation=forest;
                AssetDatabase.CreateAsset(detail,Kit+"/ForestDetail.asset");AssetDatabase.CreateAsset(forest,Kit+"/Forest.asset");AssetDatabase.CreateAsset(p,Kit+"/Presentation.asset");AssetDatabase.SaveAssets();
                var scene=EditorSceneManager.OpenScene(WinterBirchJourney.ScenePath);
                var stream=Object.FindObjectsOfType<MapStreamController>().Single(s=>s.chunks.Any(c=>c.forestInstances));
                stream.detail.profile=detail;
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new IOException("渐变场景保存失败");
                var journey=Object.FindObjectOfType<PcgTrainJourney>(true);
                journey.profile=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>("Assets/LocalWinterBirch/ClassroomTiming.asset");
                if(!EditorSceneManager.SaveScene(scene,Saved+"/G1cClassroomDemo.unity"))throw new IOException("渐变课堂保存失败");
            }
            Environment.SetEnvironmentVariable("SNOWRAIL_ZOOM_SCENE",ScenePath);Run();
        }
        public static void RelightAndRun()
        {
            var p=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(Kit+"/Presentation.asset");
            using(var lease=new PcgGenerationAssetLease(p)){
                p.vegetation.relightOverview=true;
                var material=PcgForestViewAtlas.Bake(p.vegetation,Kit+"/Relit");
                PcgForestMaterialContract.Validate(p.vegetation,material,true);
                p.vegetation.overviewMaterial=material;p.groundForestOverviewMaterial=material;
                EditorUtility.SetDirty(p.vegetation);EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
                foreach(var path in new[]{ScenePath,Saved+"/G1cClassroomDemo.unity"}){
                    var scene=EditorSceneManager.OpenScene(path);
                    var forest=Object.FindObjectsOfType<MapStreamController>().Single(s=>s.chunks.Any(c=>c.forestInstances));
                    foreach(var chunk in forest.chunks)chunk.overview.sharedMaterial=material;
                    if(!EditorSceneManager.SaveScene(scene,path))throw new IOException("远景光照场景保存失败");
                    PcgSavedWorldScene.Verify(scene);
                }
            }
            Environment.SetEnvironmentVariable("SNOWRAIL_ZOOM_SCENE",ScenePath);Run();
        }
        public static void Drive()
        {
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(ScenePath));
            EditorApplication.EnterPlaymode();
        }
        public static void Run()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SNOWRAIL_ZOOM_STUDY"))) throw new InvalidOperationException("需要缩放证据目录。");
            PcgSavedWorldScene.Verify(EditorSceneManager.OpenScene(Environment.GetEnvironmentVariable("SNOWRAIL_ZOOM_SCENE")??WinterBirchJourney.ScenePath));
            EditorApplication.EnterPlaymode();
        }
    }
}
