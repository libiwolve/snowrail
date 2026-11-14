using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

namespace Snowrail.ArtTools
{
    internal static class MainSandboxPlayerBuild
    {
        internal const string LastFolderKey = "Snowrail.MainSandboxPlayerBuild.LastFolder";
        [MenuItem("Snowrail/开发诊断/构建原主沙盘运行版本")]
        static void Build() => BuildPlayer(true);
        [MenuItem("Snowrail/开发诊断/构建主沙盘非开发观察版本")]
        static void BuildReleaseObservation() => BuildPlayer(false);
        static void BuildPlayer(bool development)
        {
            const string source="Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity";
            var scene=EditorSceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode||scene.isDirty||scene.path!=source||EditorSceneManager.sceneCount!=1)
                throw new InvalidOperationException("需要已保存的主沙盘编辑场景。");
            if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("当前平台须为 Windows 64 位；不自动修改共享构建平台。");
            string folder=Path.GetFullPath("../../美术/主项目集成-2026-11-13/main-player/"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(folder);string before=PcgGenerationFingerprint.HashFile(source);
            var baseline = MainSandboxDriveTimingMenu.CaptureBaseline();
            File.WriteAllText(folder+"/started.txt","Build exact saved main scene from original project; no scene injection, no project/player settings changes. Scene SHA256="+before);
            try{
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{source},locationPathName=folder+"/Snowrail.exe",
                    target=BuildTarget.StandaloneWindows64,options=BuildOptions.CompressWithLz4|(development?BuildOptions.Development:BuildOptions.None),
                    extraScriptingDefines=development?Array.Empty<string>():new[]{"SNOWRAIL_DRIVE_OBSERVATION"}});
                bool unchanged=before==PcgGenerationFingerprint.HashFile(source);
                File.WriteAllText(folder+"/build.txt",$"{report.summary.result}; errors={report.summary.totalErrors}; warnings={report.summary.totalWarnings}; bytes={report.summary.totalSize}; sceneUnchanged={unchanged}; development={development}; options={report.summary.options}");
                if(report.summary.result!=BuildResult.Succeeded||!unchanged)throw new Exception("主场景构建失败或场景文件改变，见 build.txt。");
                if (UnityEngine.JsonUtility.ToJson(baseline) != UnityEngine.JsonUtility.ToJson(MainSandboxDriveTimingMenu.CaptureBaseline()))
                    throw new Exception("构建期间场景或正常行驶配置改变；不发布诊断基线。");
                File.WriteAllText(Path.Combine(folder, MainSandboxDriveTiming.BaselineFile), UnityEngine.JsonUtility.ToJson(baseline, true));
                SessionState.SetString(LastFolderKey, folder);
            }catch(Exception e){File.WriteAllText(folder+"/failure.txt",e.ToString());throw;}
        }
    }
}
