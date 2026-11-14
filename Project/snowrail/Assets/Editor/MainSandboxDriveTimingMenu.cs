using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Snowrail.Map.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Snowrail.ArtTools
{
    [InitializeOnLoad]
    internal static class MainSandboxDriveTimingMenu
    {
        static MainSandboxDriveTimingMenu()
        {
            EditorApplication.update += () =>
            {
                if (EditorApplication.isPlaying && !string.IsNullOrEmpty(SessionState.GetString(MainSandboxDriveTiming.Key, "")))
                    EditorApplication.QueuePlayerLoopUpdate();
            };
        }
        [MenuItem("Snowrail/开发诊断/记录主沙盘108秒行车负载")]
        static void Run() => Begin(false);

        [MenuItem("Snowrail/开发诊断/记录主沙盘全程行车负载")]
        static void RunFullRoute() => Begin(true);

        [MenuItem("Snowrail/开发诊断/定位主沙盘后半程停顿")]
        static void RunThreadTrace() => Begin(true, true);

        static void Begin(bool fullRoute, bool threadTrace = false)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.sceneCount != 1 || scene.isDirty || scene.path != "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请在已保存的主沙盘编辑状态运行。");
            string folder = Path.GetFullPath("../../美术/主项目集成-2026-11-13/main-drive-timing/" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(folder);
            var baseline = CaptureBaseline();
            var layers=UnityEngine.Object.FindObjectsOfType<MapStreamController>();
            File.WriteAllLines(folder+"/scene-composition.txt",layers.Select(s=>s.name+": "+s.chunks.Length+" chunks"));
            SessionState.SetString(MainSandboxDriveTiming.BaselineKey, JsonUtility.ToJson(baseline));
            SessionState.SetString(MainSandboxDriveTiming.Key, folder);
            SessionState.SetBool(MainSandboxDriveTiming.FullRouteKey, fullRoute);
            SessionState.SetBool(MainSandboxThreadTrace.Key, threadTrace);
            if (threadTrace) SessionState.SetString(MainSandboxThreadTrace.LastFolderKey, folder);
            EditorApplication.EnterPlaymode();
        }

        internal static MainSandboxDriveTiming.Baseline CaptureBaseline()
        {
            var scene = EditorSceneManager.GetActiveScene();
            var journey = UnityEngine.Object.FindObjectOfType<PcgTrainJourney>(true);
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || EditorSceneManager.sceneCount != 1 ||
                string.IsNullOrEmpty(scene.path) || !journey || !journey.profile || journey.profile.useDemoTiming)
                throw new InvalidOperationException("需要已保存的正常旅程配置与单个编辑场景。");
            journey.profile.Validate();
            var layers=UnityEngine.Object.FindObjectsOfType<MapStreamController>();
            if(layers.Length==0||layers.Any(s=>!s.profile||!s.detail||s.chunks.Any(c=>!c)))
                throw new InvalidOperationException("当前场景加载层未完整接线。");
            int chunks=layers.Sum(s=>s.chunks.Length);
            if(layers.SelectMany(s=>s.chunks).Distinct().Count()!=chunks)
                throw new InvalidOperationException("同一分块被重复登记到加载层。");
            return new MainSandboxDriveTiming.Baseline { layers = layers.Length, chunks = chunks,
                normalSpeed = journey.profile.speed, sceneName = scene.name, sceneSha256 = PcgGenerationFingerprint.HashFile(scene.path) };
        }
    }
}
