using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgNativeMemoryBuild
    {
        public static void Run()
        {
            const string scenePath="Assets/LocalDiagnostics/NativeMemoryReview.unity";
            bool created=false;
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required.");
                if(File.Exists(scenePath))throw new Exception("Refusing to overwrite an existing diagnostic scene.");
                var recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>("Assets/Settings/LongJourneyP1/P1NativeRecipe.asset");
                var baked=MapNativeMeshBaker.Bake(recipe);
                if(baked.built!=0||baked.reused!=2)throw new Exception("Memory review expects existing verified two-bundle recipe.");
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var probe=new GameObject("Native memory review").AddComponent<NativeMemoryReview>();
                probe.catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>("Assets/Settings/LongJourneyP1/P1NativeMeshes.asset");
                probe.material=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath).terrainMaterial;
                Directory.CreateDirectory("Assets/LocalDiagnostics");EditorSceneManager.SaveScene(scene,scenePath);created=true;
                Directory.CreateDirectory("Builds/NativeMemoryReview");
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scenePath},locationPathName="Builds/NativeMemoryReview/NativeMemoryReview.exe",
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Memory Player build failed: "+report.summary.result);
                string output=Environment.GetEnvironmentVariable("P1_MEMORY_BUILD_REPORT");
                if(!string.IsNullOrEmpty(output))File.WriteAllText(output,$"PASS: memory review built, reused={baked.reused}, errors={report.summary.totalErrors}, warnings={report.summary.totalWarnings}. No world generation or production scene load. Runtime separate.\n");
                Cleanup();EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);Cleanup();EditorApplication.Exit(1);}
            void Cleanup(){if(created){EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);AssetDatabase.DeleteAsset(scenePath);created=false;}}
        }
    }
}
