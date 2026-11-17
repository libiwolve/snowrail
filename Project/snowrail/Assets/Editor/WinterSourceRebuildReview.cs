using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Snowrail.Map.PCG;
using Snowrail.Map.Presentation;
using Object = UnityEngine.Object;

namespace Snowrail.ArtTools
{
    public static class WinterSourceRebuildReview
    {
        const string Target = "Assets/LocalWinterFoodRebuildV01";
        const string Stream = "WinterFoodRebuildV01";
        const string Classroom = WinterFoodWorldSource.Folder + "/ClassroomJourney.asset";
        static readonly string[] Scenes = { "G1cSnowJourney.unity", "G1cClassroomDemo.unity", "GrainDelivery.unity", "G1cExplorationJourney.unity" };

        [MenuItem("Snowrail/开发诊断/查看源复现沙盘实景")]
        public static void Capture()
        {
            var current = SceneManager.GetActiveScene();
            if (Application.isPlaying || SceneManager.sceneCount != 1 || current.isDirty || string.IsNullOrEmpty(current.path))
                throw new InvalidOperationException("请先保存当前场景并退出运行。");
            if (!File.Exists(Target + "/complete.txt")) throw new InvalidDataException("尚无完整源生成结果。");
            string original = current.path, previous = Environment.GetEnvironmentVariable("SNOWRAIL_VIEWS");
            string output = Path.GetFullPath("../../美术/主项目集成-2026-11-12/source-rebuild/views");
            Directory.CreateDirectory(output);
            GameObject cameraRoot = null;
            try
            {
                var scene = EditorSceneManager.OpenScene(Target + "/G1cSnowJourney.unity");
                string verified = PcgSavedWorldScene.Verify(scene);
                var dependencies = AssetDatabase.GetDependencies(scene.path, true);
                if (dependencies.Any(p => p.StartsWith("Assets/Local", StringComparison.Ordinal) && !p.StartsWith(Target + "/", StringComparison.Ordinal)))
                    throw new InvalidDataException("复现场景依赖其他本地地图缓存。");
                var chunks = Object.FindObjectsOfType<MapStreamChunk>();
                if (chunks.Any(c => !c.relativeFile.StartsWith(Stream + "/", StringComparison.Ordinal)))
                    throw new InvalidDataException("复现场景仍在使用另一份分块目录。");
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS", output);
                cameraRoot = new GameObject("源复现临时镜头") { hideFlags = HideFlags.HideAndDontSave };
                var camera = cameraRoot.AddComponent<Camera>(); camera.CopyFrom(Camera.main); camera.enabled = false;
                var recipe = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
                WinterTeamViews.Capture(scene.path, recipe.tracksideLine, camera);
                MainSmallSettlementExterior.Photos(output, "reproduced");
                File.WriteAllText(output + "/verified.txt", verified + "\nNo other local cache dependencies; all " + chunks.Length + " streams use the new output. Editor views, not a runtime driving test.");
            }
            finally
            {
                if (cameraRoot) Object.DestroyImmediate(cameraRoot);
                Environment.SetEnvironmentVariable("SNOWRAIL_VIEWS", previous);
                EditorSceneManager.OpenScene(original);
            }
        }

        [MenuItem("Snowrail/开发诊断/从源复现当前完整沙盘")]
        public static void Run()
        {
            var current = SceneManager.GetActiveScene();
            if (Application.isPlaying || SceneManager.sceneCount != 1 || current.isDirty ||
                current.path != "Assets/LocalWinterFoodWorldV01/G1cSnowJourney.unity")
                throw new InvalidOperationException("请先打开已保存的原正常旅程，保留现役地图后再核对。");
            if (Directory.Exists(Target) || Directory.Exists("Assets/StreamingAssets/WildernessChunks/" + Stream))
                throw new IOException("保留已有复现产物，请先查看结果；不会覆盖重建。");
            string original = current.path;
            string output = Path.GetFullPath("../../美术/主项目集成-2026-11-12/source-rebuild");
            Directory.CreateDirectory(output);
            var originals = Scenes.ToDictionary(s => "Assets/LocalWinterFoodWorldV01/" + s,
                s => PcgGenerationFingerprint.HashFile("Assets/LocalWinterFoodWorldV01/" + s));
            var notes = new List<string>();
            void Note(string message) { File.AppendAllText(output + "/progress.txt", DateTime.Now.ToString("HH:mm:ss ") + message + "\n"); Debug.Log(message); }
            try
            {
                Note("开始同工程源生成；现役四场景保留。不是干净机器安装或性能测试。");
                var recipe = AssetDatabase.LoadAssetAtPath<PcgWorldPresentation>(WinterFoodWorldSource.Presentation);
                PcgSourceWorldBuilder.Build(recipe, Target, Stream, Note, Classroom);
                notes.Add("Normal and classroom generated from current source recipe.");
                Note("建立粮运及探索变体，共用本轮生成环境。");
                WinterFoodBranchScene.Prepare(Target);
                WinterExplorationScene.Prepare(Target);
                foreach (string file in Scenes)
                {
                    var scene = EditorSceneManager.OpenScene(Target + "/" + file);
                    notes.Add(file + ": " + PcgSavedWorldScene.Verify(scene));
                    CheckSourceArt(notes);
                    if (file == "G1cClassroomDemo.unity")
                    {
                        var world = Object.FindObjectOfType<PcgWorldBootstrap>();
                        var journey = world.consumers.GetComponent<PcgTrainJourney>();
                        if (!journey || journey.profile != AssetDatabase.LoadAssetAtPath<PcgTrainJourneyProfile>(Classroom))
                            throw new InvalidDataException("课堂场景没有引用共享时长资产。");
                        notes.Add("Classroom shares source timing: " + journey.profile.targetJourneySeconds + " seconds.");
                    }
                }
                foreach (var entry in originals)
                    if (PcgGenerationFingerprint.HashFile(entry.Key) != entry.Value)
                        throw new InvalidDataException("现役场景内容改变：" + entry.Key);
                notes.Add("Original four scenes byte-identical. No runtime drive, clean import, or performance claim.");
                File.WriteAllLines(output + "/verified.txt", notes);
                Note("四场景源生成及重开完成，恢复原地图。");
            }
            catch (Exception error)
            {
                File.WriteAllText(output + "/failure.txt", error.ToString()); Debug.LogException(error);
                throw;
            }
            finally
            {
                EditorSceneManager.OpenScene(original);
                File.WriteAllText(output + "/restored.txt", SceneManager.GetActiveScene().path);
            }
        }

        static void CheckSourceArt(List<string> notes)
        {
            var world = Object.FindObjectOfType<PcgWorldBootstrap>();
            var transforms = Object.FindObjectsOfType<Transform>(true);
            var sources = world.world.settings.siteAppearances.Concat(world.places.bindings.Select(b => b.appearance));
            foreach (var appearance in sources)
            {
                var instances = transforms.Where(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) &&
                    PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == appearance.prefab).ToArray();
                if (instances.Length != 1) throw new InvalidDataException("来源预制体不唯一：" + appearance.name);
            }
            int roofs = transforms.Count(t => t.name == "四坡雪顶");
            int platforms = transforms.Count(t => t.name == "站台木板与浅色边条");
            if (roofs < 1 || platforms != 2) throw new InvalidDataException("本轮屋顶或两站表面外观没有从源出现。");
            notes.Add("Source appearances all present; hip roofs=" + roofs + "; decorated platforms=" + platforms + ".");
        }
    }
}
