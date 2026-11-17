using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgSharedUploadComparison
    {
        const string Folder="Assets/LocalSandboxCache/UploadComparisonV1", Scene=Folder+"/UploadComparison.unity";
        public static void BuildAdmissionRevision()
        {
            string output=Environment.GetEnvironmentVariable("P1_ADMISSION_REVIEW");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!File.ReadAllText(Path.Combine(output,"verified.txt")).StartsWith("PASS:"))throw new Exception("Independent boundary review must pass first.");
                string daily=MapNativeMeshBaker.HashFile(PcgLandmarkScene.ScenePath);
                string scene=MapNativeMeshBaker.HashFile(Scene);
                string binary="Builds/SharedAdmissionV1/SharedAdmission.exe";
                if(File.Exists(binary))throw new IOException("Existing executable preserved.");
                EditorSceneManager.OpenScene(Scene);
                Directory.CreateDirectory(Path.GetDirectoryName(binary));
                var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName=binary,
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                if(result.summary.result!=BuildResult.Succeeded||daily!=MapNativeMeshBaker.HashFile(PcgLandmarkScene.ScenePath)||scene!=MapNativeMeshBaker.HashFile(Scene))throw new Exception("Build failed or changed saved scenes.");
                File.WriteAllText(Path.Combine(output,"build.txt"),$"PASS: saved comparison scene and daily scene unchanged; errors={result.summary.totalErrors}, warnings={result.summary.totalWarnings}. No mesh baking or generation.");
                EditorApplication.Exit(0);
            }
            catch(Exception ex){if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"build-failure.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void Build()
        {
            string report=Environment.GetEnvironmentVariable("P1_UPLOAD_COMPARISON");
            try
            {
                if(!Application.isBatchMode||string.IsNullOrEmpty(report)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent batch project required.");
                var daily=PcgLandmarkScene.ScenePath;string hash=MapNativeMeshBaker.HashFile(daily);
                if(File.Exists(Scene))throw new IOException("Existing comparison scene preserved.");
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                string catalogPath=Folder+"/Meshes.asset",recipePath=Folder+"/Recipe.asset";
                if(!File.Exists(recipePath))
                {
                    if(File.Exists(catalogPath))throw new IOException("Partial recipe preserved.");
                    var cat=ScriptableObject.CreateInstance<MapNativeChunkCatalog>();AssetDatabase.CreateAsset(cat,catalogPath);
                    var r=ScriptableObject.CreateInstance<MapNativeMeshBakeRecipe>();r.catalog=cat;
                    r.relativeFiles=new[]{"P1SharedSurface/Terrain0040.bytes","P1SharedSurface/Forest/Forest0279.bytes"};
                    AssetDatabase.CreateAsset(r,recipePath);AssetDatabase.SaveAssets();
                }
                var result=MapNativeMeshBaker.Bake(AssetDatabase.LoadAssetAtPath<MapNativeMeshBakeRecipe>(recipePath));
                var scene=EditorSceneManager.OpenScene(daily);
                if(!EditorSceneManager.SaveScene(scene,Scene,true))throw new IOException("Cannot stage comparison scene.");
                scene=EditorSceneManager.OpenScene(Scene);
                var catalog=AssetDatabase.LoadAssetAtPath<MapNativeChunkCatalog>(catalogPath);
                int targets=0;
                foreach(var s in Object.FindObjectsOfType<MapStreamController>())
                {
                    int count=s.chunks.Count(c=>catalog.Find(c.relativeFile)!=null);if(count==0)continue;
                    targets+=count;var profile=Object.Instantiate(s.profile);profile.nativeMeshes=catalog;
                    AssetDatabase.CreateAsset(profile,Folder+"/"+s.profile.name+".asset");
                    s.profile=profile;PrefabUtility.RecordPrefabInstancePropertyModifications(s);
                }
                if(targets!=catalog.entries.Length||targets!=2)throw new Exception("Targets are absent or ambiguous.");
                new GameObject("Current mesh upload comparison").AddComponent<MapUploadComparison>().catalog=catalog;
                AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene))throw new IOException("Cannot save comparison.");
                EditorSceneManager.OpenScene(Scene);
                string binary="Builds/SharedUploadComparisonV1/SharedUploadComparison.exe";Directory.CreateDirectory(Path.GetDirectoryName(binary));
                var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName=binary,target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                if(build.summary.result!=BuildResult.Succeeded||MapNativeMeshBaker.HashFile(daily)!=hash)throw new Exception("Failed build or daily scene changed.");
                File.WriteAllText(Path.Combine(report,"build.txt"),$"PASS: comparison built with {targets} actual shared-world targets, built={result.built}, reused={result.reused}; errors={build.summary.totalErrors}, warnings={build.summary.totalWarnings}. Daily scene unchanged: {hash}. Both arms run this one binary. No map generation.");
                EditorApplication.Exit(0);
            }
            catch(Exception ex){if(!string.IsNullOrEmpty(report))File.WriteAllText(Path.Combine(report,"build-failure.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(1);}
        }
    }
}
