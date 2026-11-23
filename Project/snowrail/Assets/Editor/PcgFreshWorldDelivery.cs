using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgFreshWorldDelivery
    {
        public static void VerifyAndBuild()
        {
            const string output="Library/P1FreshWorldDelivery";Directory.CreateDirectory(output);
            try
            {
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required.");
                var before=Snapshot();
                bool reuseOnly=Environment.GetCommandLineArgs().Contains("-p1VerifyReuseOnly");
                if(reuseOnly)
                {
                    bool rejected=false;
                    try { PcgLongJourneyGeneration.BuildFresh(); }
                    catch(InvalidOperationException error) { if(!error.Message.Contains("已有本地缓存"))throw; rejected=true; }
                    if(!rejected)throw new Exception("First generation did not refuse existing local caches.");
                    Equal(before,Snapshot());
                }
                for(int attempt=0;attempt<2;attempt++)
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    PcgLandmarkScene.OpenCurrent();
                    if(UnityEngine.SceneManagement.SceneManager.sceneCount!=1||EditorSceneManager.GetActiveScene().path!=PcgLandmarkScene.ScenePath)
                        throw new Exception("Current entry did not open exactly the persistent daily scene.");
                    var streams=Object.FindObjectsOfType<MapStreamController>();
                    if(streams.Length!=4||Object.FindObjectsOfType<PcgRailEngineeringLayer>().Length!=1||Object.FindObjectsOfType<PcgFrozenCascadeLayer>().Length!=1)
                        throw new Exception("Cold-generated scene lost engineering, cascades or base streams.");
                    foreach(var stream in streams)
                        if(!stream.detail||stream.detail.observers.Length!=1||!stream.detail.observers[0]||stream.detail.detailFoci.Length!=1||!stream.detail.detailFoci[0])
                            throw new Exception("Cold-generated stream lost observer/focus references.");
                    var world=AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(PcgWorldEnvironment.ProfilePath);
                    var map=world.world.LoadMapData();world.world.LoadFinalRail(map);
                    PcgFrozenCascadeAssets.VerifyPrefab(world.world,map);
                    PcgWorldRailEngineering.BuildOrVerify();
                }
                Equal(before,Snapshot());
                File.WriteAllText(output+"/reopen-verified.txt",$"PASS: two independent opens reuse the persistent cold-generated scene; four streams, published engineering and configured frozen cascade present; observer/focus references intact; {before.Count} generated/source files byte-identical.\n");
                if(reuseOnly)
                {
                    File.WriteAllText(output+"/reuse-only-verified.txt",$"PASS: existing cache rejected by first-generation entry; two opens reuse the saved world; {before.Count} files unchanged. No Player build or regeneration.\n");
                    EditorApplication.Exit(0);return;
                }
                string binary=Path.GetFullPath("Builds/P1FreshPublished/P1FreshPublished.exe");Directory.CreateDirectory(Path.GetDirectoryName(binary));
                var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{PcgLandmarkScene.ScenePath},locationPathName=binary,
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                if(build.summary.result!=BuildResult.Succeeded)throw new Exception("Player build failed: "+build.summary.result);
                Equal(before,Snapshot());
                File.WriteAllText(output+"/verified.txt",$"PASS: repeated reuse and Player built from the saved cold-generated scene, with no build-only injection or scene rewrite. FilesChecked={before.Count}; bytes={build.summary.totalSize}; errors={build.summary.totalErrors}; warnings={build.summary.totalWarnings}. Runtime journey remains separate.\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);Debug.LogException(error);EditorApplication.Exit(1);}
        }
        static Dictionary<string,string> Snapshot()
        {
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(string folder in new[]{"Assets/LocalP1World","Assets/LocalP1Terrain","Assets/StreamingAssets/WildernessChunks/P1TerrainLocal",
                "Assets/StreamingAssets/WildernessChunks/P1RailSurfaceLocal","Assets/StreamingAssets/WildernessChunks/P1ForestLocal","Assets/StreamingAssets/WildernessChunks/P1Engineering",
                "Assets/Art/P1WaterTransitions","Assets/Settings/LongJourneyP1"})
            foreach(string file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories))result.Add(file,PcgEngineeringStreamWriter.Hash(file));
            result.Add(PcgLandmarkScene.ScenePath,PcgEngineeringStreamWriter.Hash(PcgLandmarkScene.ScenePath));
            return result;
        }
        static void Equal(Dictionary<string,string> before,Dictionary<string,string> after)
        {
            if(before.Count!=after.Count||before.Any(p=>!after.TryGetValue(p.Key,out string hash)||p.Value!=hash))throw new Exception("Reopen/build altered persistent inputs or generated files.");
        }
    }
}
