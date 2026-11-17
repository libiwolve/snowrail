// =============================================================================
//  InteriorUiLayoutGrid.cs —— 把 InteriorUI 的布局尺寸收进 2^n 栅格
//  归属：UI/Editor。
//
//  栅格（用户 2026-11-17 指定：尺寸尽量取 2^n / 2^n 的简单分数）：
//    · 主档 64 / 次档 32 / 细档 8
//    · 允许值集合 = { 2^n } ∪ { 3·2^n }  （32 48 64 96 128 192 256 384 512 768 1024）
//      3·2^n 就是 128 的 0.75/1.5 倍这类「整除得干净」的值，2×/4× 后仍是整数。
//    · 外边界距 64、块间距 32/64、文字块 32
//
//  ★ 只改 RectTransform（锚点 / 轴心 / 尺寸 / 位置），不碰 sprite、颜色、交互字段。
//  ★ 素材 px 不变 ⇒ 显示尺寸变了之后，素材会被缩/放。缩放比与需要的素材尺寸见文档 §11。
//
//  用法：菜单 Tools/Snowrail/UI/应用 UI 尺寸栅格（2^n）
//  ★ 正在 Prefab Mode 里编辑本预制体时就地改（可 Ctrl+Z），否则直接写回资产。
// =============================================================================
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Snowrail.UI.EditorTools
{
    public static class InteriorUiLayoutGrid
    {
        public const string PrefabPath = "Assets/Prefabs/UI/InteriorUI.prefab";

        // ---- 状态面板簇：底盘 128 / 水位 96 / 图标 64 = 4:3:2 ----
        public const float DiskSize = 128f;        // 2^7
        public const float WaterSize = 96f;        // 3·2^5  = 底盘的 3/4
        public const float ArtSize = 64f;          // 2^6    = 底盘的 1/2
        public const float DiskSpacing = 192f;     // 3·2^6  = 底盘的 3/2
        public const float StatusWidth = 768f;     // 3·2^8  = 4 个 128 + 3 个 64
        public const float StatusHeight = 128f;    // 2^7
        public const float StatusMargin = 64f;     // 外边界
        public const float ValueWidth = 96f;
        public const float ValueHeight = 64f;

        // ---- 手牌面板 ----
        /// <summary>面板宽 1408：按钮 192 时安全带是 1408（1920 − 2×(64+192)），6 张 224 加 8 间距 = 1390 刚好放下。</summary>
        public const float HandWidth = 1408f;
        public const float HandHeight = 384f;      // 3·2^7
        public const float StripHeight = 96f;      // 3·2^5

        /// <summary>卡牌尺寸，必须与 HandCardHud.CardWidth / CardHeight 一致。</summary>
        public const float CardWidth = 224f;
        public const float CardHeight = 300f;

        /// <summary>卡牌间距（中央距 = CardWidth + CardGap = 232）。</summary>
        public const float CardGap = 8f;
        public const float CardPitch = CardWidth + CardGap;

        /// <summary>展开时面板底边离屏幕底部的高度（用户指定：一次性固定值 = 原卡牌间距 168−150）。</summary>
        public const float ExpandedBottomMargin = 18f;

        /// <summary>
        /// 收起时屏幕内保留的高度。推导：卡牌贴面板底、高 300；面板高 384；
        /// 收起后卡牌上沿 = −(384 − peek) + 18 + 300 ⇒ 令其 = 300/4 = 75，得 peek = 141。
        /// ★ 改 HandHeight 或 CardHeight 必须重算这个数。
        /// </summary>
        public const float CollapsedPeek = 141f;

        private const string HandLayoutSettingsPath = "Assets/Settings/Cards/HandCardLayoutSettings.asset";

        // ---- 按钮 ----
        /// <summary>按钮 192：图标即按钮；比 256 小 25%，但让底部安全带从 1280 放宽到 1408。</summary>
        public const float ButtonSize = 192f;
        public const float ButtonMargin = 64f;     // 距屏幕边
        /// <summary>图标 = 按钮本体 ⇒ 看得见多大就能点多大。素材请按 192 出、四周不留透明白边。</summary>
        public const float ButtonIconSize = 192f;

        private static readonly string[] Stats = { "Icon_BodyTemperature", "Icon_Water", "Icon_Hunger", "Icon_Health" };

        [MenuItem("Tools/Snowrail/UI/应用 UI 尺寸栅格（2^n）")]
        public static void Run()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();

            if (stage != null && stage.assetPath == PrefabPath)
            {
                Undo.RegisterFullObjectHierarchyUndo(stage.prefabContentsRoot, "UI Grid Layout");
                int n = ApplyAll(stage.prefabContentsRoot.transform);
                EditorSceneManager.MarkSceneDirty(stage.scene);
                Debug.Log($"[栅格] 已在 Prefab Mode 内改好 {n} 个节点，请 Ctrl+S 保存。");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null) { Debug.LogError("[栅格] 读不到预制体：" + PrefabPath); return; }

            int changed = 0;
            try
            {
                changed = ApplyAll(root.transform);
            }
            finally
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[栅格] 已改 {changed} 个节点并保存到 {PrefabPath}。");
        }

        public static int ApplyAll(Transform root)
        {
            int n = 0;

            // ---------- 状态面板 ----------
            var panel = root.Find("StatusPanel") as RectTransform;
            if (panel != null)
            {
                TopLeft(panel, StatusMargin, StatusMargin);
                panel.sizeDelta = new Vector2(StatusWidth, StatusHeight);
                n++;

                for (int i = 0; i < Stats.Length; i++)
                {
                    var icon = panel.Find(Stats[i]) as RectTransform;
                    if (icon == null) continue;

                    icon.anchorMin = new Vector2(0f, 1f);
                    icon.anchorMax = new Vector2(0f, 1f);
                    icon.pivot = new Vector2(0f, 1f);
                    icon.anchoredPosition = new Vector2(DiskSpacing * i, 0f);
                    icon.sizeDelta = new Vector2(DiskSize, DiskSize);

                    CenterOf(icon, "Background", DiskSize, DiskSize);
                    CenterOf(icon, "Bar", WaterSize, WaterSize);
                    CenterOf(icon, "Art", ArtSize, ArtSize);
                    CenterOf(icon, "ValueText", ValueWidth, ValueHeight);
                    n++;
                }
            }

            // ---------- 手牌面板 ----------
            var hud = root.Find("HandCardHud") as RectTransform;
            if (hud != null)
            {
                hud.anchorMin = new Vector2(0.5f, 0f);
                hud.anchorMax = new Vector2(0.5f, 0f);
                hud.pivot = new Vector2(0.5f, 0f);
                hud.anchoredPosition = new Vector2(0f, ExpandedBottomMargin);
                hud.sizeDelta = new Vector2(HandWidth, HandHeight);
                n++;

                var strip = hud.Find("DropZones") as RectTransform;
                if (strip != null)
                {
                    // 抬到面板顶边「之上」：投放区 192 高，若压在面板里会盖住卡牌上半
                    strip.anchorMin = new Vector2(0f, 1f);
                    strip.anchorMax = new Vector2(1f, 1f);
                    strip.pivot = new Vector2(0.5f, 1f);
                    strip.anchoredPosition = new Vector2(0f, StripHeight);
                    strip.sizeDelta = new Vector2(0f, StripHeight);
                    n++;
                }

                var cards = hud.Find("Cards") as RectTransform;
                if (cards != null)
                {
                    // 卡牌容器贴在面板底部、高度正好一张卡：这样「卡牌上沿」= 面板底 + CardHeight，
                    // 收起露 1/4 才有确定解（见 CollapsedPeek 的推导）。
                    cards.anchorMin = new Vector2(0f, 0f);
                    cards.anchorMax = new Vector2(1f, 0f);
                    cards.pivot = new Vector2(0.5f, 0f);
                    cards.anchoredPosition = Vector2.zero;
                    cards.sizeDelta = new Vector2(0f, CardHeight);
                    n++;
                }
            }

            // ---------- 三个投放区（竖排布局由 InteriorDropZoneLayout 负责，这里只定 x） ----------
            n += ApplyDropZones(root);

            // ---------- 两个按钮 ----------
            // 手牌开关在左下、场景切换在右下（保持现有摆位，只把距离收到栅格 64）
            var buttons = root.Find("HUD_Buttons");
            if (buttons != null)
            {
                var hand = buttons.Find("Btn_HandToggle") as RectTransform;
                if (hand != null) { BottomLeft(hand, ButtonMargin, ButtonMargin); n++; BtnIcon(hand); }

                var scene = buttons.Find("Btn_SceneSwitch") as RectTransform;
                if (scene != null) { BottomRight(scene, ButtonMargin, ButtonMargin); n++; BtnIcon(scene); }

                // ---------- 手牌开关：展开位置 + 收起只露卡牌上 1/4 ----------
                var toggle = root.Find("HUD_Buttons/Btn_HandToggle");
                var toggleView = toggle != null ? toggle.GetComponent<Snowrail.UI.HandPanelToggleView>() : null;
                if (toggleView != null)
                {
                    var so = new SerializedObject(toggleView);
                    var pos = so.FindProperty("_expandedPosition");
                    if (pos != null) pos.vector2Value = new Vector2(0f, ExpandedBottomMargin);
                    var peek = so.FindProperty("_collapsedPeek");
                    if (peek != null) peek.floatValue = CollapsedPeek;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    n++;
                }
            }

            // ---------- 手牌间距（独立配置资产） ----------
            n += ApplyHandPitch();

            return n;
        }

        private static int ApplyDropZones(Transform root)
        {
            var zones = root.Find("HandCardHud/DropZones");
            if (zones == null) return 0;

            string[] names = { "PLAY CARD", "DISCARD", "EQUIP" };
            float step = InteriorDropZoneLayout.ZoneWidth + 64f;   // 128 + 64 间距 = 192

            int n = 0;
            for (int i = 0; i < names.Length; i++)
            {
                var zone = zones.Find(names[i]) as RectTransform;
                if (zone == null) continue;
                InteriorDropZoneLayout.ApplyZone(zone, (i - 1) * step);
                n++;
            }
            return n;
        }

        /// <summary>按钮本体尺寸固定，图标改成居中的 2^n 方块（不再铺满）。</summary>
        private static void BtnIcon(RectTransform button)
        {
            button.sizeDelta = new Vector2(ButtonSize, ButtonSize);

            var icon = button.Find("Icon") as RectTransform;
            if (icon == null) return;

            icon.anchorMin = new Vector2(0.5f, 0.5f);
            icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = Vector2.zero;
            icon.sizeDelta = new Vector2(ButtonIconSize, ButtonIconSize);
            icon.SetAsFirstSibling();
        }

        // ---------- 小工具 ----------

        private static void TopLeft(RectTransform rt, float x, float y)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
        }

        /// <summary>右下角对齐：right/bottom 是距屏幕右/下边的距离。</summary>
        private static void BottomRight(RectTransform rt, float right, float bottom)
        {
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-right, bottom);
        }

        /// <summary>左下角对齐：left/bottom 是距屏幕左/下边的距离。</summary>
        private static void BottomLeft(RectTransform rt, float left, float bottom)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(left, bottom);
        }

        private static void CenterOf(RectTransform parent, string child, float w, float h)
        {
            var rt = parent.Find(child) as RectTransform;
            if (rt == null) return;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>手牌间距：写独立配置资产（不是预制体，单独一个 SerializedObject）。</summary>
        private static int ApplyHandPitch()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(HandLayoutSettingsPath);
            if (asset == null)
            {
                Debug.LogWarning("[栅格] 找不到手牌布局配置：" + HandLayoutSettingsPath);
                return 0;
            }

            var so = new SerializedObject(asset);
            var pitch = so.FindProperty("_pitch");
            if (pitch == null)
            {
                Debug.LogWarning("[栅格] " + HandLayoutSettingsPath + " 上没有 _pitch 字段。");
                return 0;
            }

            pitch.floatValue = CardPitch;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return 1;
        }
    }
}
