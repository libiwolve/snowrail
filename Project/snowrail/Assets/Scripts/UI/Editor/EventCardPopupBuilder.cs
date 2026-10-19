// =============================================================================
//  EventCardPopupBuilder.cs —— 把「事件牌弹窗」的 UI 层级补进当前场景的 Canvas
//  归属：UI/Editor（只在编辑器里跑，不进构建包）。
//
//  用法：先打开目标场景（本项目是 Assets/Scenes/SandboxMap.unity），
//        菜单 Tools/Snowrail/构建 / 补齐事件牌弹窗（当前场景）。
//
//  ★ 非破坏式：已存在的同名节点会被复用，只补缺的组件、重连引用；
//    **数值只在新建节点时写默认值**，已有节点上的手调参数不会被覆盖
//    （跟 UI/Editor/InteriorHudBuilder.cs 一个规矩）。
//  ★ 布局不用 LayoutGroup，全部显式 anchor + anchoredPosition（同上）。
//  ★ 文案用旧版 UI.Text + LegacyRuntime.ttf，跟手牌 HUD 一致：
//    TMP 的默认字体没有汉字，卡名/描述会变方块 □。
//
//  生成的结构（挂在 Canvas 下，排在最上层）：
//    EventCardPopup            ← 挂 EventCardSlideInView（全屏拉伸、自己不画东西）
//    └── Card                  ← 会滑动的那张卡（Image 底 + CanvasGroup + Button）
//        ├── Accent            ← 顶部一条高亮细线
//        ├── Title             ← 卡名
//        ├── Kind              ← 大类标签
//        ├── Icon              ← 卡面图标
//        ├── Description       ← 卡面描述
//        └── Hint              ← 底部提示
//    EventCardTestButton       ← ★ 左上角的测试按钮（点一下 = TestRoll）
//                                只是开发期的手动触发入口，交付前用「清除」菜单一并删掉。
//                                ★「点击卡面后列车/时钟才停」这条还没接，口径见
//                                  Assets/Docs/变更记录-2026-09-17.md 第三节①。
// =============================================================================
using System.Collections.Generic;
using Snowrail.UI;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Snowrail.UI.EditorTools
{
    public static class EventCardPopupBuilder
    {
        private const string RootName = "EventCardPopup";
        private const string TestButtonName = "EventCardTestButton";
        private const string TestButtonLabel = "TEST: Roll Event";

        // 新建时才写的默认值（已有节点不动）
        private static readonly Vector2 CardSize = new Vector2(300f, 400f);
        private static readonly Vector2 RestMargin = new Vector2(28f, 28f);

        // 测试按钮：卡从右上角下来，所以按钮放左上角，两者不打架
        private static readonly Vector2 TestButtonSize = new Vector2(170f, 44f);
        private static readonly Vector2 TestButtonMargin = new Vector2(28f, 28f);

        private static readonly Color CardBackground = new Color(0.11f, 0.14f, 0.20f, 0.96f);
        private static readonly Color AccentColor = new Color(0.55f, 0.78f, 0.95f, 1f);
        private static readonly Color TitleColor = new Color(0.95f, 0.97f, 1f, 1f);
        private static readonly Color BodyColor = new Color(0.82f, 0.87f, 0.93f, 1f);
        private static readonly Color HintColor = new Color(0.55f, 0.60f, 0.68f, 1f);
        private static readonly Color TestButtonColor = new Color(0.86f, 0.55f, 0.18f, 0.94f);

        // ═════════════════════════════════════════════════════════════════════
        //  菜单
        // ═════════════════════════════════════════════════════════════════════

        [MenuItem("Tools/Snowrail/构建 / 补齐事件牌弹窗（当前场景）")]
        public static void Build()
        {
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("事件牌弹窗", "当前场景里没有 Canvas。先建一个 Canvas 再跑这个菜单。", "好");
                return;
            }

            BuildInto(canvas);
        }

        [MenuItem("Tools/Snowrail/清除事件牌弹窗（当前场景）")]
        public static void RemoveGenerated()
        {
            var canvas = Object.FindObjectOfType<Canvas>();
            if (canvas == null) return;

            int removed = 0;
            if (RemoveIfExists(canvas.transform, RootName)) removed++;
            if (RemoveIfExists(canvas.transform, TestButtonName)) removed++;

            if (removed == 0)
            {
                Debug.Log($"[UI] 当前场景没有 {RootName} / {TestButtonName}，不用清。");
                return;
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[UI] 已删除 {removed} 个节点（{RootName} / {TestButtonName}）。");
        }

        private static bool RemoveIfExists(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing == null) return false;

            Undo.DestroyObjectImmediate(existing.gameObject);
            return true;
        }

        // ═════════════════════════════════════════════════════════════════════
        //  构建
        // ═════════════════════════════════════════════════════════════════════

        /// <summary>把弹窗补进指定 Canvas（非破坏式，可反复跑）。</summary>
        public static EventCardSlideInView BuildInto(Canvas canvas)
        {
            RectTransform root = EnsureRect(canvas.transform, RootName, false);
            Place(root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.SetAsLastSibling();   // 画在所有按钮之上

            // ── Card：真正滑动的那张卡（右上角锚点 + pivot (1,1)）──────────
            RectTransform card = EnsureRect(root, "Card", false);
            Place(card,
                  anchorMin: Vector2.one, anchorMax: Vector2.one, pivot: Vector2.one,
                  position: new Vector2(-RestMargin.x, -RestMargin.y), size: CardSize);

            Image cardImage = EnsureComponent<Image>(card.gameObject);
            if (cardImage.sprite == null)
            {
                cardImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                cardImage.type = Image.Type.Sliced;
                cardImage.color = CardBackground;
            }
            cardImage.raycastTarget = true;   // 点卡面收起要用它接射线

            EnsureComponent<CanvasGroup>(card.gameObject);
            EnsureComponent<Button>(card.gameObject);

            // ── Accent（顶部高亮细线）────────────────────────────────────
            RectTransform accent = EnsureRect(card, "Accent", false);
            Place(accent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f));
            Image accentImage = EnsureComponent<Image>(accent.gameObject);
            accentImage.color = accentImage.sprite == null ? AccentColor : accentImage.color;
            accentImage.raycastTarget = false;

            // ── Title / Kind ────────────────────────────────────────────
            RectTransform title = EnsureRect(card, "Title", false);
            Place(title, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(-32f, 30f));
            Text titleText = EnsureText(title, 20, TitleColor, TextAnchor.MiddleCenter);
            titleText.fontStyle = FontStyle.Bold;

            RectTransform kind = EnsureRect(card, "Kind", false);
            Place(kind, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(-32f, 16f));
            EnsureText(kind, 11, AccentColor, TextAnchor.MiddleCenter);

            // ── Icon ────────────────────────────────────────────────────
            RectTransform icon = EnsureRect(card, "Icon", false);
            Place(icon, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(58f, -74f), new Vector2(84f, 84f));
            Image iconImage = EnsureComponent<Image>(icon.gameObject);
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            // ── Description ─────────────────────────────────────────────
            RectTransform desc = EnsureRect(card, "Description", false);
            Place(desc, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(-32f, 200f));
            Text descText = EnsureText(desc, 14, BodyColor, TextAnchor.UpperCenter);
            descText.horizontalOverflow = HorizontalWrapMode.Wrap;
            descText.verticalOverflow = VerticalWrapMode.Truncate;

            // ── Hint ────────────────────────────────────────────────────
            RectTransform hint = EnsureRect(card, "Hint", false);
            Place(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(260f, 24f));
            EnsureText(hint, 12, HintColor, TextAnchor.MiddleCenter);

            // ── 连线 ────────────────────────────────────────────────────
            var view = EnsureComponent<EventCardSlideInView>(root.gameObject);
            var so = new SerializedObject(view);
            so.FindProperty("_card").objectReferenceValue = card;
            so.FindProperty("_group").objectReferenceValue = card.GetComponent<CanvasGroup>();
            so.FindProperty("_icon").objectReferenceValue = iconImage;
            so.FindProperty("_title").objectReferenceValue = titleText;
            so.FindProperty("_kind").objectReferenceValue = kind.GetComponent<Text>();
            so.FindProperty("_description").objectReferenceValue = descText;
            so.FindProperty("_hint").objectReferenceValue = hint.GetComponent<Text>();
            so.FindProperty("_restMargin").vector2Value = RestMargin;
            ApplySlideEase(so.FindProperty("_slideEase"));
            so.ApplyModifiedPropertiesWithoutUndo();

            // ── 测试按钮（左上角；只为开发期手动触发）───────────────────
            BuildTestButton(canvas.transform, view);

            // 场景里得有 UnityEngine.EventSystems.EventSystem，Button 才点得动。
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                Debug.LogWarning("[UI] 当前场景里没有 EventSystem（UnityEngine.EventSystems）—— Button 点不动。"
                                 + "菜单 GameObject / UI / Event System 加一个。");
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = root.gameObject;
            SceneView.RepaintAll();

            Debug.Log($"[UI] 事件牌弹窗已补齐：{GetPath(root)}（卡面 {CardSize.x}×{CardSize.y}，静止内边距 {RestMargin}）；"
                      + $"测试按钮：{RootName}/{TestButtonName}。");
            return view;
        }

        /// <summary>
        /// 左上角那个「点一下弹一张牌」的测试按钮。
        /// ★ 只是开发期的手动触发入口 —— 交付前用「清除事件牌弹窗」菜单连同弹窗一起删掉。
        /// </summary>
        private static Button BuildTestButton(Transform canvas, EventCardSlideInView view)
        {
            RectTransform root = EnsureRect(canvas, TestButtonName, false);
            Place(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(TestButtonMargin.x, -TestButtonMargin.y), TestButtonSize);
            root.SetAsLastSibling();   // 压在别人上面，永远点得到

            Image background = EnsureComponent<Image>(root.gameObject);
            if (background.sprite == null)
            {
                background.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                background.type = Image.Type.Sliced;
                background.color = TestButtonColor;
            }
            background.raycastTarget = true;

            Button button = EnsureComponent<Button>(root.gameObject);
            button.targetGraphic = background;

            RectTransform label = EnsureRect(root, "Label", false);
            Place(label, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Text text = EnsureText(label, 13, TitleColor, TextAnchor.MiddleCenter);
            if (string.IsNullOrEmpty(text.text)) text.text = TestButtonLabel;

            // ★ 重连而不是追加：反复跑这个菜单，不会在 onClick 上挂出一串重复回调。
            button.onClick.RemoveAllListeners();
            UnityEventTools.AddPersistentListener(button.onClick, view.TestRoll);
            EditorUtility.SetDirty(button);

            return button;
        }

        /// <summary>偏「快落慢停」的缓出曲线：t=0 起手快，落到位置时几乎停住。</summary>
        private static void ApplySlideEase(SerializedProperty curveProperty)
        {
            if (curveProperty == null) return;

            var curve = new AnimationCurve(
                new Keyframe(0f, 0f, 0f, 3.2f),
                new Keyframe(0.45f, 0.86f),
                new Keyframe(0.75f, 0.97f),
                new Keyframe(1f, 1f, 0f, 0f));

            for (int i = 0; i < curve.length; i++)
            {
                curve.SmoothTangents(i, 0f);
            }

            curveProperty.animationCurveValue = curve;
        }

        // ═════════════════════════════════════════════════════════════════════
        //  小工具（非破坏式）
        // ═════════════════════════════════════════════════════════════════════

        private static RectTransform EnsureRect(Transform parent, string name, bool addImage)
        {
            Transform existing = parent.Find(name);
            GameObject go;

            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
                Undo.RegisterCreatedObjectUndo(go, $"创建 {name}");
            }

            if (addImage) EnsureComponent<Image>(go);
            return (RectTransform)go.transform;
        }

        private static T EnsureComponent<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        private static Text EnsureText(RectTransform rect, int fontSize, Color color, TextAnchor anchor)
        {
            Text text = EnsureComponent<Text>(rect.gameObject);

            // Unity 2022.3 的内置 UI 字体已更名；写 Arial.ttf 会抛异常。
            if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (text.fontSize <= 0) text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            return text;
        }

        private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax,
                                  Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        private static string GetPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null)
            {
                parts.Insert(0, t.name);
                t = t.parent;
            }

            return string.Join("/", parts);
        }
    }
}
