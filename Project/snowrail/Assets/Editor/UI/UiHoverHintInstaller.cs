// =============================================================================
//  UiHoverHintInstaller.cs —— 按当前方案整理 HUD 按钮的悬停反馈
//  归属：UI/Editor。
//
//  用法：Tools/Snowrail/UI/整理 HUD 悬停反馈（手牌/切场景放大，状态栏移除）
//
//  方案（2026-11-27 第三版）：
//    · 手牌按钮、切场景按钮：挂 UiHoverFocus，悬停时图案放大（focus）；
//    · 状态栏四个盘：**不要**任何悬停缩放/提亮/描边（它们悬停时自己会显示数字）。
//
//  幂等：重复跑不会叠加组件。
// =============================================================================
using UnityEditor;
using UnityEngine;

namespace Snowrail.UI.EditorTools
{
    public static class UiHoverHintInstaller
    {
        /// <summary>需要"悬停放大的按钮"。</summary>
        private static readonly string[] FocusPrefabs =
        {
            "Assets/Prefabs/UI/Modules/HandCardBar.prefab",
            "Assets/Prefabs/UI/Modules/SceneSwitchButton.prefab",
        };

        /// <summary>需要"移除悬停效果"的模块（状态盘自己会显示数字，不需要缩放）。</summary>
        private static readonly string[] StripPrefabs =
        {
            "Assets/Prefabs/UI/Modules/StatusBar.prefab",
        };

        [MenuItem("Tools/Snowrail/UI/整理 HUD 悬停反馈（手牌/切场景放大，状态栏移除）")]
        public static void Run()
        {
            int added = 0;
            int kept = 0;
            int removed = 0;

            foreach (string path in FocusPrefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                try
                {
                    foreach (var view in root.GetComponentsInChildren<HudInteractView>(true))
                    {
                        if (view == null) continue;
                        if (view.GetComponent<UiHoverFocus>() != null) { kept++; continue; }
                        view.gameObject.AddComponent<UiHoverFocus>();
                        added++;
                    }
                }
                finally
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            foreach (string path in StripPrefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                try
                {
                    foreach (var outline in root.GetComponentsInChildren<UiHoverFocus>(true))
                    {
                        if (outline == null) continue;
                        Object.DestroyImmediate(outline);
                        removed++;
                    }
                }
                finally
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[UI] 悬停反馈整理完成：新增 {added}，保留 {kept}，从状态栏移除 {removed}。");
        }
    }
}
