using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    internal static class WinterPacingLegRun
    {
        static WinterPacingLegRun(){EditorApplication.update+=()=>{
            if(EditorApplication.isPlaying&&!string.IsNullOrEmpty(SessionState.GetString(PacingLegReview.Key,"")))EditorApplication.QueuePlayerLoopUpdate();
        };}
        [MenuItem("Snowrail/旅行节奏/实跑当前两镇站间段")]
        static void Run()
        {
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||EditorSceneManager.sceneCount!=1||scene.path!="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在单个已保存主沙盘编辑状态运行。");
            var journey=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<PcgTrainJourney>(true)).Single();
            journey.profile.Validate();if(!journey.profile.departureStop||!journey.profile.arrivalStop)throw new InvalidOperationException("请先接入两镇停靠源。");
            string output=Path.GetFullPath("../../美术/主项目集成-2026-11-13/journey-pacing/leg-run-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(output);SessionState.SetString(PacingLegReview.Key,output);EditorApplication.EnterPlaymode();
        }
    }
}
