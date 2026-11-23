using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    /// <summary>Injects a validated candidate only into the build copy, preserving the user's saved daily scene.</summary>
    public sealed class PcgEngineeringPlayerBuild : IProcessSceneWithReport
    {
        static string expectedManifest;
        static int injected;
        public int callbackOrder=>100;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(report==null||Array.IndexOf(Environment.GetCommandLineArgs(),"-p1EngineeringCandidate")<0)return;
            if(scene.path!=PcgLandmarkScene.ScenePath)throw new BuildFailedException("Candidate engineering build must contain only the dressed P1 scene.");
            string manifest=PcgWorldRailEngineering.CandidateFolder+"/manifest.json";
            if(string.IsNullOrEmpty(expectedManifest)||PcgEngineeringStreamWriter.Hash(manifest)!=expectedManifest)throw new BuildFailedException("Candidate cache changed after validation.");
            var roots=scene.GetRootGameObjects();
            var journey=roots.SelectMany(r=>r.GetComponentsInChildren<PcgTrainJourney>(true)).Single();
            var camera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).Single(c=>c.CompareTag("MainCamera"));
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PcgWorldRailEngineering.CandidateFolder+"/Engineering.prefab");
            if(!prefab||!journey.detailFocus)throw new BuildFailedException("Candidate prefab or train detail focus missing.");
            var instance=Object.Instantiate(prefab);instance.name="P1 engineering candidate · build only";
            SceneManager.MoveGameObjectToScene(instance,scene);instance.transform.position=journey.world.world.mapSource.RootOffset;
            var detail=instance.GetComponent<MapDetailController>();detail.observers=new[]{camera};detail.detailFoci=new[]{journey.detailFocus};
            if(instance.GetComponent<MapStreamController>().chunks.Length==0)throw new BuildFailedException("Empty engineering stream.");
            injected++;
        }
        public static void Build()
        {
            const string output="Library/P1EngineeringPlayerBuild";Directory.CreateDirectory(output);
            try
            {
                var args=Environment.GetCommandLineArgs();int source=Array.IndexOf(args,"-crossingCandidate");
                if(!Application.isBatchMode||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/")||source<0||Array.IndexOf(args,"-p1EngineeringCandidate")<0)
                    throw new Exception("Explicit candidate build in the independent project required.");
                PcgWorldRailEngineering.PrepareCandidateCache(args[source+1]);
                expectedManifest=PcgEngineeringStreamWriter.Hash(PcgWorldRailEngineering.CandidateFolder+"/manifest.json");injected=0;
                string before=PcgEngineeringStreamWriter.Hash(PcgLandmarkScene.ScenePath);
                string binary=Path.GetFullPath("Builds/P1JourneyEngineering/P1JourneyEngineering.exe");Directory.CreateDirectory(Path.GetDirectoryName(binary));
                var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{PcgLandmarkScene.ScenePath},locationPathName=binary,
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development|BuildOptions.CompressWithLz4});
                if(result.summary.result!=BuildResult.Succeeded||injected!=1||before!=PcgEngineeringStreamWriter.Hash(PcgLandmarkScene.ScenePath))
                    throw new Exception("Candidate build failed, injection count was not one, or saved scene changed.");
                File.WriteAllText(output+"/verified.txt",$"PASS: candidate engineering injected once into build copy; saved daily scene bytes unchanged.\nBytes={result.summary.totalSize}\nErrors={result.summary.totalErrors}\nWarnings={result.summary.totalWarnings}\nManifestSHA256={expectedManifest}\n");
                EditorApplication.Exit(0);
            }
            catch(Exception error){File.WriteAllText(output+"/verified.txt","FAIL\n"+error);EditorApplication.Exit(1);}
            finally{expectedManifest=null;}
        }
    }
}
