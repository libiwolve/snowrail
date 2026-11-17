using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Regions;
using Object=UnityEngine.Object;

namespace Snowrail.ArtTools.Regions
{
    public static class SandboxPlayTools
    {
        public const string SetupPath="Assets/Resources/Sandbox/TrainSetup.asset";
        public static void Attach(RegionAtlasJourney journey)
        {
            var setup=AssetDatabase.LoadAssetAtPath<SandboxTrainSetup>(SetupPath);
            if(!setup)throw new InvalidOperationException("缺少试玩列车源配置："+SetupPath);
            var session=journey.GetComponent<SandboxPlaySession>();
            if(!session)session=journey.gameObject.AddComponent<SandboxPlaySession>();
            session.journey=journey;session.setup=setup;
        }
        [MenuItem("Snowrail/沙盘/列车外观与驾驶配置")]
        public static void Configure()=>Selection.activeObject=AssetDatabase.LoadAssetAtPath<SandboxTrainSetup>(SetupPath);
        public static void InstallSaved()
        {
            string path=File.ReadAllText(CurrentSandbox.Local+"/latest.txt").Trim();
            string backup="../../tmp/sandbox-play/"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            Directory.CreateDirectory(backup);File.Copy(path,backup+"/Expedition.unity");
            CurrentSandbox.Open();
            var journey=Object.FindObjectOfType<RegionAtlasJourney>();Attach(journey);
            if(!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()))throw new IOException("试玩入口保存失败。");
            Debug.Log("SANDBOX_PLAY_INSTALLED "+path);
        }
    }
}
