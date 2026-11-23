using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Snowrail.Train;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>First-machine generation from shipped recipe/assets; existing local worlds are opened by the normal entry.</summary>
    public static class PcgLongJourneyGeneration
    {
        public static void BuildFresh()
        {
            if(Application.isPlaying)throw new InvalidOperationException("请退出运行模式再首次生成长途沙盘。");
            PcgTerrainPublication.RequireSettled();
            foreach(string folder in new[]{PcgWorldTerrainReview.Cache,"Assets/LocalP1World",PcgWorldTerrainReview.Chunks,
                PcgWorldRailSurface.Chunks,"Assets/StreamingAssets/WildernessChunks/P1ForestLocal","Assets/StreamingAssets/WildernessChunks/P1Engineering","Assets/StreamingAssets/WildernessChunks/P1SharedSurface"})
                if(Directory.Exists(folder)&&Directory.GetFiles(folder,"*",SearchOption.AllDirectories).Any(p=>!p.EndsWith(".meta",StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("首次生成发现已有本地缓存，未覆盖。请恢复对应完整场景，或先备份已有版本："+folder);
            if(File.Exists(PcgLandmarkScene.ScenePath))throw new InvalidOperationException("已有完整长途沙盘，请直接打开。");
            // Refuse existing caches cheaply, then validate shipped inputs before generating or changing scenes.
            var recipe=PcgColdWorldRecipe.Load();ValidateInputs(recipe);
            var input=PcgGenerationFingerprint.Capture(recipe,recipe.sharedSurface,recipe.groundForestOverviewMaterial,null);
            Directory.CreateDirectory("Assets/LocalP1World");
            PcgGenerationFingerprint.SaveNew("Assets/LocalP1World/first-generation-inputs.json",input);
            PcgWorldTerrainReview.BuildPersistent(recipe);
            PcgWorldEnvironment.Build(PcgColdWorldRecipe.Path);
            string engineeringPath=AssetDatabase.GetAssetPath(PcgWorldRailEngineering.BuildOrVerify());
            EditorSceneManager.OpenScene(PcgWorldEnvironment.ScenePath,OpenSceneMode.Single);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(engineeringPath);
            var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
            var camera=Camera.main;var focus=GameObject.Find("P1 Environment Focus");
            if(!camera||!focus||Object.FindObjectOfType<PcgRailEngineeringLayer>())throw new InvalidOperationException("新环境的相机、焦点或工程层不符合首次生成状态。");
            var engineering=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            engineering.transform.position=world.world.mapSource.RootOffset;
            var detail=engineering.GetComponent<MapDetailController>();detail.observers=new[]{camera};detail.detailFoci=new[]{focus.transform};
            PrefabUtility.RecordPrefabInstancePropertyModifications(detail);
            var prepared=world.world.LoadMapData();world.world.LoadFinalRail(prepared);
            var cascades=PcgFrozenCascadeAssets.InstantiateVerified(null,world.world,prepared);
            if(cascades)cascades.transform.position=world.world.mapSource.RootOffset;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            PcgTrainJourneyScene.Build();
            PcgLandmarkScene.EnsureGenerated();
            EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath,OpenSceneMode.Single);
            if(Object.FindObjectsOfType<PcgRailEngineeringLayer>().Length!=1||Object.FindObjectsOfType<MapStreamController>().Length!=4)
                throw new InvalidOperationException("首次生成后的地形/生态/轨面/工程层不完整。");
            recipe=PcgColdWorldRecipe.Load();
            PcgGenerationFingerprint.RequireSame(input,PcgGenerationFingerprint.Capture(recipe,recipe.sharedSurface,recipe.groundForestOverviewMaterial,null));
            PcgColdWorldRecipe.Publish(recipe,input.digest);
            Debug.Log("长途沙盘首次生成完成。本地场景与缓存将长期保留；后续打开与Play复用现有结果。");
        }

        public static void ValidateInputs(PcgWorldPresentation requested=null)
        {
            var world=requested?requested:PcgColdWorldRecipe.Load();
            var profile=AssetDatabase.LoadAssetAtPath<PcgRailEngineeringProfile>(PcgBridgePreview.ProfilePath);
            if(!world||!world.world||!world.terrainMaterial||!world.terrainDetail||!world.terrainBudget||!world.vegetation||
                !world.railSurface||!world.stationPlatform||!world.townSiting||world.settlements==null||world.settlements.Length==0||!profile)
                throw new InvalidOperationException("长途沙盘配方或美术配置缺失。请带齐已配置资产与.meta，不从另一套地图猜默认值。");
            profile.Validate();
            world.railSurface.Validate();world.stationPlatform.Validate();
            var forest=world.vegetation;
            var journey=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(PcgTrainJourneyScene.ProfilePath);
            var landmarks=AssetDatabase.LoadAssetAtPath<PcgLandmarkProfile>(PcgLandmarkKit.ProfilePath);
            if(!forest.detail||!forest.budget||!forest.nearMaterial||!forest.overviewMaterial||forest.variants==null||
                forest.variants.Length!=3||forest.variants.Any(m=>!m)||!journey||!landmarks)
                throw new InvalidOperationException("首次生成缺少植被模型、列车或沿途景观配置。");
            journey.Validate();landmarks.Validate();
            if(world.chunkCells<8||world.chunkCells>64||world.overviewStride<1||world.chunkCells%world.overviewStride!=0)
                throw new InvalidOperationException("地形分块尺寸与远景采样不匹配。");
            if(profile.railSurface!=world.railSurface)throw new InvalidOperationException("铁路工程与可见轨面必须使用同一配置。");
            var map=world.world.LoadMapData();var rail=world.world.LoadFinalRail(map);world.world.LoadStations(map,rail);
            PcgFrozenCascadeAssets.VerifyPrefab(world.world,map);
            if(profile.roadbedFootHalfWidth>world.world.settings.clearance.trackHalfWidth||world.railSurface.HalfWidth>world.world.settings.clearance.trackHalfWidth)
                throw new InvalidOperationException("铁路表现超出共享净空。");
            var crossings=PcgBridgeInput.Read(world.world,rail,out _);
            var curve=rail.Curves.Single();var points=new Vector3[curve.p.Length/3];
            for(int i=0;i<points.Length;i++)points[i]=new Vector3(curve.p[3*i],curve.p[3*i+1],curve.p[3*i+2])-rail.RootOffset;
            var spline=new TrainRailSpline(points,curve.step,1,0,0,0);
            PcgEngineeringValidation.Inputs(map,spline,rail.RailTopOffset,rail.RootOffset,profile,crossings.crossings);
        }

        public static void ValidateInputsBatch()
        {
            const string output="Library/P1FirstGenerationInputs";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode)throw new Exception("Batch input inspection requires batch mode.");
                ValidateInputs();File.WriteAllText(output+"/verified.txt","PASS: first-generation published input preflight. This is not cold generation acceptance.\n");EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","REJECTED\n"+error);EditorApplication.Exit(1);}
        }

        public static void BuildFreshBatch()
        {
            const string output="Library/P1FirstGeneration";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent batch project required.");
                BuildFresh();File.WriteAllText(output+"/verified.txt","PASS: first generation saved and reopened a four-stream daily scene. Runtime journey and repeat-open validation remain separate.\n");EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","REJECTED OR INCOMPLETE: existing files preserved for diagnosis; no automatic cleanup.\n"+error);EditorApplication.Exit(1);}
        }
    }
}
