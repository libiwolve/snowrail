using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class PcgArchivedForestBuild
    {
        public static void Run()
        {
            const string folder="Assets/LocalSandboxCache/ArchivedForestLoad";
            string evidence=Environment.GetEnvironmentVariable("P1_ARCHIVED_LOAD");
            try{
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||string.IsNullOrEmpty(evidence))throw new Exception("Independent Editor and output required");
                Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                var recipe=AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(folder+"/Recipe.asset");
                if(!recipe){
                    var catalog=ScriptableObject.CreateInstance<MapNativeChunkCatalog>();
                    AssetDatabase.CreateAsset(catalog,folder+"/Catalog.asset");
                    recipe=ScriptableObject.CreateInstance<MapNativeMeshBakeRecipe>();recipe.catalog=catalog;
                    recipe.relativeFiles=new[]{"LongJourneyFinal/Forest032.bytes","LongJourneyFinal/Forest298.bytes"};
                    AssetDatabase.CreateAsset(recipe,folder+"/Recipe.asset");AssetDatabase.SaveAssets();
                }
                var baked=MapNativeMeshBaker.Bake(recipe);
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var probe=new GameObject("Archived forest loads").AddComponent<ArchivedForestLoadProbe>();
                probe.catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>(folder+"/Catalog.asset");
                probe.material=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldTerrainReview.ProfilePath).terrainMaterial;
                if(!probe.material||!probe.catalog||probe.catalog.entries.Length!=2)throw new Exception("Unbound inputs");
                string scenePath=folder+"/ArchivedForest.unity";
                if(!EditorSceneManager.SaveScene(scene,scenePath))throw new IOException("Scene save failed");
                string exe=Path.GetFullPath("Builds/ArchivedForestLoad/ArchivedForest.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(exe));
                var r=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scenePath},locationPathName=exe,target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                if(r.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed");
                File.WriteAllText(Path.Combine(evidence,"build.txt"),"Player built; archived mesh bundles built="+baked.built+", reused="+baked.reused+"; errors="+r.summary.totalErrors+"; warnings="+r.summary.totalWarnings+"; exe="+exe);EditorApplication.Exit(0);
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(evidence))File.WriteAllText(Path.Combine(evidence,"build-failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
