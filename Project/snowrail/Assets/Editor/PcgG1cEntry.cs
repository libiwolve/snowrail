using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class PcgG1cEntry
    {
        public const string DemoScene=PcgG1cJourney.Folder+"/G1cClassroomDemo.unity";
        public const string DemoProfile=PcgG1cJourney.Folder+"/ClassroomTiming.asset";
        [MenuItem("Snowrail/打开白雪长途沙盘")]
        public static void Open(){OpenSaved(File.Exists(PcgG1cJourney.ScenePath)?PcgG1cJourney.ScenePath:PcgWhiteWorldGeneration.ScenePath);}
        [MenuItem("Snowrail/课堂展示/打开白雪沙盘演示")]
        public static void OpenDemo(){OpenSaved(File.Exists(DemoScene)?DemoScene:PcgWhiteWorldGeneration.DemoScene);}
        [MenuItem("Snowrail/课堂展示/调整旅程时间")]
        public static void Timing(){
            var profile=AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(File.Exists(DemoProfile)?DemoProfile:PcgWhiteWorldGeneration.DemoProfile);
            if(!profile)throw new InvalidOperationException("请先建立课堂演示场景");
            Selection.activeObject=profile;EditorGUIUtility.PingObject(profile);
        }
        static void OpenSaved(string path){
            if(Application.isPlaying)throw new InvalidOperationException("请先退出运行");
            if(!File.Exists(path))throw new FileNotFoundException("还没有生成这张场景",path);
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(path);
        }
        public static void BuildClassroom(){
            string output=Environment.GetEnvironmentVariable("P1_G1C_JOURNEY");
            try{
                if(!Application.isBatchMode||string.IsNullOrEmpty(output)||!Application.dataPath.Replace('\\','/').Contains("/.unity-riverbend-sandbox/"))
                    throw new Exception("Independent G1c copy required");
                if(File.Exists(DemoScene)||File.Exists(DemoProfile))throw new Exception("Existing classroom copy must be reused");
                var scene=EditorSceneManager.OpenScene(PcgG1cJourney.ScenePath);
                var journey=Object.FindObjectOfType<PcgTrainJourney>(true);
                var profile=Object.Instantiate(journey.profile);profile.name="ClassroomTiming";profile.useDemoTiming=true;profile.targetJourneySeconds=90;
                AssetDatabase.CreateAsset(profile,DemoProfile);journey.profile=profile;AssetDatabase.SaveAssets();
                if(!EditorSceneManager.SaveScene(scene,DemoScene))throw new IOException("Could not save classroom scene");
                File.WriteAllText(Path.Combine(output,"saved-demo.txt"),DemoScene);
                EditorApplication.EnterPlaymode();
            }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());EditorApplication.Exit(1);}
        }
    }
}
