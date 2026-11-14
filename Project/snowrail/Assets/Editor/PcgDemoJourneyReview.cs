using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;
namespace Snowrail.ArtTools
{
    public static class PcgDemoJourneyReview
    {
        const string Folder="Assets/LocalSandboxCache/ClassroomDemo";
        public static void Run(){
            string output=Environment.GetEnvironmentVariable("P1_DEMO_REPORT");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))throw new Exception("Independent project required");
                var source=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(PcgTrainJourneyScene.ProfilePath);
                var hash=PcgGenerationFingerprint.HashFile(PcgTrainJourneyScene.ProfilePath);
                var sourceSceneHash=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath);
                var scene=EditorSceneManager.OpenScene(PcgLandmarkScene.ScenePath);
                var journey=Object.FindObjectOfType<PcgTrainJourney>(true);
                Directory.CreateDirectory(Folder);AssetDatabase.Refresh();
                if(File.Exists(Folder+"/DemoJourney.unity"))throw new IOException("Use saved demonstration scene");
                // Reload after OpenScene/Refresh because an unreferenced ScriptableObject may unload.
                source=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(PcgTrainJourneyScene.ProfilePath);
                var demo=Object.Instantiate(source);demo.name="ClassroomJourneyTiming";demo.useDemoTiming=true;demo.targetJourneySeconds=90;demo.Validate();
                AssetDatabase.CreateAsset(demo,Folder+"/ClassroomJourneyTiming.asset");journey.profile=demo;
                AssetDatabase.SaveAssets();if(!EditorSceneManager.SaveScene(scene,Folder+"/DemoJourney.unity"))throw new Exception("Save failed");
                EditorSceneManager.OpenScene(Folder+"/DemoJourney.unity");
                journey=Object.FindObjectOfType<PcgTrainJourney>(true);
                if(!journey||journey.profile!=demo||hash!=PcgGenerationFingerprint.HashFile(PcgTrainJourneyScene.ProfilePath)||sourceSceneHash!=PcgGenerationFingerprint.HashFile(PcgLandmarkScene.ScenePath))throw new Exception("Source or bindings changed");
                File.WriteAllText(Path.Combine(output,"configured.txt"),"Reopened isolated DemoJourney scene with 90-second timing asset. Original normal profile and scene hashes unchanged. Actual Play follows.");
                EditorApplication.EnterPlaymode();
            }catch(Exception e){Debug.LogException(e);if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"entry-failed.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
