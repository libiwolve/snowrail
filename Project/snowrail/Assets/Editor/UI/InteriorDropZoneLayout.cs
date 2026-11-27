// =============================================================================
//  InteriorDropZoneLayout.cs —— 三个投放区（USE / DISCARD / EQUIP）的竖排布局
//  归属：UI/Editor。
//
//  布局规格（用户 2026-11-17 指定）：
//    · 投放区高度向上拉伸，底边不动
//    · Icon 占满投放区的宽度（正方形 ⇒ 高度 = 宽 128）
//    · 文字放 Icon 上方，横向铺满
//    · 尺寸取 2^n 栅格：128 / 32 / 32 ⇒ 合计 128 × 192
//
//  用法：菜单 Tools/Snowrail/UI/投放区：高度向上拉伸 + 图标占满宽度 + 文字在图标上方
//  其他工具（InteriorArtApplier / InteriorHudBuilder）也调用 ApplyZone()，保证「重跑工具」与
//  「手工调好的布局」是同一套值，不会互相打架。
//
//  ★ 尺寸常量都在下面，改完重跑一次菜单即可。
//  ★ 只改 RectTransform 的锚点/轴心/尺寸，不碰 sprite、不碰颜色、不碰交互脚本字段。
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.UI.EditorTools
{
    public static class InteriorDropZoneLayout
    {
        public const string PrefabPath = "Assets/Prefabs/UI/InteriorUI.prefab";

        /// <summary>投放区宽度（用户 2026-11-27 两轮调大：128 → 168 → 200）。</summary>
        public const float ZoneWidth = 200f;

        /// <summary>图标边长 = 投放区宽度 ⇒ 图标铺满宽度且不变形（168）。</summary>
        public const float IconSize = ZoneWidth;

        /// <summary>文字行高（28pt 一行，留出行距）：40。</summary>
        public const float LabelHeight = 40f;

        /// <summary>文字与图标之间的空隙：32（栅格档位之一）。</summary>
        public const float LabelGap = 32f;

        /// <summary>底边相对 DropZones 条底部的位置：0（贴齐条底，只往上长）。</summary>
        public const float BottomInset = 0f;

        public static float ZoneHeight => LabelHeight + LabelGap + IconSize;

        private static readonly string[] ZoneNames = { "USE", "DISCARD", "EQUIP" };

        [MenuItem("Tools/Snowrail/UI/投放区：高度向上拉伸 + 图标占满宽度 + 文字在图标上方")]
        public static void Run()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();

            // ① 正在 Prefab Mode 里编辑这个预制体：就地改，交给用户 Ctrl+S（可 Ctrl+Z 撤回）
            if (stage != null && stage.assetPath == PrefabPath)
            {
                Undo.RegisterFullObjectHierarchyUndo(stage.prefabContentsRoot, "DropZone Layout");
                int changed = ApplyAll(stage.prefabContentsRoot.transform);
                EditorSceneManager.MarkSceneDirty(stage.scene);
                Debug.Log($"[投放区] 已在 Prefab Mode 内改好 {changed} 个（{ZoneWidth} × {ZoneHeight}），请 Ctrl+S 保存。");
                return;
            }

            // ② 预制体没打开：走 LoadPrefabContents，直接写回资产
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                Debug.LogError("[投放区] 读不到预制体：" + PrefabPath);
                return;
            }

            int n = 0;
            try
            {
                n = ApplyAll(root.transform);
            }
            finally
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[投放区] 已改 {n} 个并保存到 {PrefabPath}（{ZoneWidth} × {ZoneHeight}）。场景里的实例会自动跟着变。");
        }

        /// <summary>对 HandCardHud/DropZones 下的三个投放区整体套一遍。</summary>
        public static int ApplyAll(Transform root)
        {
            var hud = root.Find("HandCardHud");
            if (hud == null) { Debug.LogWarning("[投放区] 找不到 HandCardHud。"); return 0; }

            var zones = hud.Find("DropZones");
            if (zones == null) { Debug.LogWarning("[投放区] 找不到 HandCardHud/DropZones。"); return 0; }

            int n = 0;
            foreach (string zoneName in ZoneNames)
            {
                var zone = zones.Find(zoneName) as RectTransform;
                if (zone == null) { Debug.LogWarning("[投放区] 找不到 " + zoneName + "。"); continue; }
                ApplyZone(zone);
                n++;
            }
            return n;
        }

        /// <summary>
        /// 单个投放区：底边不动、高度往上长；Icon 贴底铺满宽度；Label 贴顶铺满宽度。
        /// 幂等：重复调用结果相同。
        /// </summary>
        /// <param name="anchoredX">给定时同时把横向位置定到该值（栅格工具用），否则保留现有 x。</param>
        public static void ApplyZone(RectTransform zone, float? anchoredX = null)
        {
            if (zone == null) return;

            // 投放区：锚到 DropZones 条的下沿，轴心放到底边 ⇒ 改高度只会往上长
            float x = anchoredX ?? zone.anchoredPosition.x;
            zone.anchorMin = new Vector2(0.5f, 0f);
            zone.anchorMax = new Vector2(0.5f, 0f);
            zone.pivot = new Vector2(0.5f, 0f);
            zone.anchoredPosition = new Vector2(x, BottomInset);
            zone.sizeDelta = new Vector2(ZoneWidth, ZoneHeight);

            // 图标：横向铺满（anchor 0→1，sizeDelta.x = 0），贴底，高度 = 宽度
            var icon = zone.Find("Icon") as RectTransform;
            if (icon != null)
            {
                icon.anchorMin = new Vector2(0f, 0f);
                icon.anchorMax = new Vector2(1f, 0f);
                icon.pivot = new Vector2(0.5f, 0f);
                icon.anchoredPosition = Vector2.zero;
                icon.sizeDelta = new Vector2(0f, IconSize);
                icon.SetSiblingIndex(1);
            }

            // 文字：横向铺满，贴在图标上方（贴顶）
            var label = zone.Find("Label") as RectTransform;
            if (label != null)
            {
                label.anchorMin = new Vector2(0f, 1f);
                label.anchorMax = new Vector2(1f, 1f);
                label.pivot = new Vector2(0.5f, 1f);
                label.anchoredPosition = Vector2.zero;
                label.sizeDelta = new Vector2(0f, LabelHeight);
                label.SetSiblingIndex(2);
            }
        }
    }
}
