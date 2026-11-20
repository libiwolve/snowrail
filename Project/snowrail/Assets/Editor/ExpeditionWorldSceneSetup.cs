using Snowrail.Exploration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.EditorTools
{
    /// <summary>把探险场景的生成器切到沙盘美术并保存（可回退：再点一次关闭）。</summary>
    public static class ExpeditionWorldSceneSetup
    {
        const string ScenePath = "Assets/Scenes/ExpeditionDiorama.unity";

        [MenuItem("Snowrail/探险/启用沙盘美术并保存场景")]
        public static void EnableAndSave() => Apply(true);

        [MenuItem("Snowrail/探险/关闭沙盘美术（回纸面）并保存")]
        public static void DisableAndSave() => Apply(false);

        static void Apply(bool enabled)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("请退出 Play 再切换。");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var gen = Object.FindObjectOfType<ExpeditionPCGGenerator>();
            if (gen == null) throw new System.InvalidOperationException("场景里没有 ExpeditionPCGGenerator");

            var art = AssetDatabase.LoadAssetAtPath<ExpeditionWorldArt>(ExpeditionWorldArtBuilder.Path);
            if (enabled && art == null)
            {
                ExpeditionWorldArtBuilder.Build();
                art = AssetDatabase.LoadAssetAtPath<ExpeditionWorldArt>(ExpeditionWorldArtBuilder.Path);
            }

            var so = new SerializedObject(gen);
            so.FindProperty("_worldArt").boolValue = enabled;
            so.FindProperty("_worldArtAsset").objectReferenceValue = art;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 相机对齐沙盘：沙盘地图相机是正交 + 俯角 42..76。
            var rig = Object.FindObjectOfType<ExpeditionMapCameraRig>();
            if (rig != null)
            {
                var rso = new SerializedObject(rig);
                rso.FindProperty("_perspective").boolValue = true;   // 与沙盘一致：Perspective FOV22
                rso.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[探险世界] 沙盘美术：{(enabled ? "已开启" : "已关闭")}，场景已保存 {ScenePath}");
        }
    }
}