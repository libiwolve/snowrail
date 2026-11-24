using System;
using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.Editor
{
    public static class OpeningStationSceneSetup
    {
        const string Scene = "Assets/Scenes/ExpeditionDiorama.unity";

        [MenuItem("Snowrail/探险/打开工业区起点")]
        public static void Industrial() => Open(false);

        [MenuItem("Snowrail/探险/打开湖畔第一站")]
        public static void Lakeside() => Open(true);

        static void Open(bool lakeside)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出 Play。");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene);
            var mapCamera = Camera.main;
            if (!mapCamera) throw new InvalidOperationException("探险场景缺少主相机，无法配置声音监听。");
            if (!mapCamera.GetComponent<AudioListener>()) mapCamera.gameObject.AddComponent<AudioListener>();
            var generator = UnityEngine.Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (!generator) throw new InvalidOperationException("探险场景缺少 Harry 的生成器。");
            var entry = generator.GetComponent<ExpeditionStationEntry>();
            if (!entry) entry = generator.gameObject.AddComponent<ExpeditionStationEntry>();
            entry.previewLakeside = lakeside;
            var serialized = new SerializedObject(generator);
            serialized.FindProperty("_worldArt").boolValue = true;
            serialized.FindProperty("_worldArtAsset").objectReferenceValue = Resources.Load<ExpeditionWorldArt>("Expedition/ExpeditionWorld");
            foreach (var field in new[] { "_snowTexture", "_forestTexture", "_paperTexture", "_cabinSprite", "_lakeSprite", "_slopeSprite" })
                serialized.FindProperty(field).objectReferenceValue = null;
            foreach (var field in new[] { "_treeSprites", "_forestClumps", "_rockSprites", "_mountainSprites", "_tinySlopes", "_poiSprites", "_poiLabels" })
                serialized.FindProperty(field).ClearArray();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int index = scenes.FindIndex(s => s.path == Scene);
            if (index < 0) scenes.Add(new EditorBuildSettingsScene(Scene, true));
            else scenes[index].enabled = true;
            EditorBuildSettings.scenes = scenes.ToArray();
            // The industrial start is the checked-in default. Lakeside is an unsaved preview selection.
            if (!lakeside) EditorSceneManager.SaveScene(generator.gameObject.scene);
            Selection.activeGameObject = entry.gameObject;
            Debug.Log("点击 Play 查看固定地区；A1～B5 剧情入口按配置对接，未提供的剧情不以随机事件替代。");
        }
    }
}
