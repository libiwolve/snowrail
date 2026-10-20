// =============================================================================
//  EventCardVisual.cs —— 卡面绘制工厂（唯一一套）
//  归属：UI（表现层基础件）。
//
//  ★ 2026-10-21 架构复盘：卡面（底图 + 标题 + 描述）原来在 4 个地方各写了一遍
//    （EventTableView.MakeCard / MakeSlot / MakeRewardCard + EventChainBoardView）。
//    改一次字号要改四处，而且已经踩过（16/20 → 22/30）。
//
//  ★ 所有方法都是**幂等**的：子节点按名字找，找到就更新、找不到才建。
//    这样渲染层可以放心地复用 GameObject，不用先销毁再重建。
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    internal static class EventCardVisual
    {
        private static Font _uiFont;

        /// <summary>
        /// 旧版 <see cref="Text"/> + LegacyRuntime.ttf。
        /// ★ 不用 TextMeshPro：TMP 的默认字体没有汉字，会全变方块 □。
        /// </summary>
        public static Font UiFont =>
            _uiFont != null ? _uiFont : (_uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>新建一个以 **[左中点]** 为锚点的矩形（牌桌坐标系：x 向右、y 向上）。</summary>
        public static RectTransform NewRect(Transform parent, string name, Vector2 size, float x, float y)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            return rt;
        }

        /// <summary>铺满父节点（带内缩）。</summary>
        public static RectTransform Child(RectTransform parent, string name, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void FullStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// 在 <paramref name="parent"/> 下按名字找/建一个 Text 节点并更新它。
        /// ★ 幂等：同一个父节点重复调用不会叠加出两个 Label。
        /// </summary>
        public static Text EnsureText(RectTransform parent, string name, string content, int size, Color color,
                                      TextAnchor alignment,
                                      Vector2 anchorMin, Vector2 anchorMax,
                                      Vector2 offsetMin, Vector2 offsetMax)
        {
            Transform found = parent.Find(name);
            RectTransform rt;
            if (found is RectTransform existing) rt = existing;
            else
            {
                var go = new GameObject(name, typeof(RectTransform));
                rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.localScale = Vector3.one;
            }

            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var text = rt.GetComponent<Text>();
            if (text == null) text = rt.gameObject.AddComponent<Text>();

            text.font = UiFont;
            text.text = content ?? string.Empty;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;

            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
            return text;
        }

        /// <summary>铺满父节点的普通文字（标签 / 提示）。</summary>
        public static Text EnsureOverlayText(RectTransform parent, string name, string content, int size,
                                            Color color, TextAnchor alignment,
                                            Vector2 offsetMin, Vector2 offsetMax)
        {
            return EnsureText(parent, name, content, size, color, alignment,
                              Vector2.zero, Vector2.one, offsetMin, offsetMax);
        }

        /// <summary>直接给这个矩形本身挂（或更新）一个 Text，不建子节点。</summary>
        public static Text AttachText(RectTransform rt, string content, int size, Color color, TextAnchor alignment)
        {
            var text = rt.GetComponent<Text>();
            if (text == null) text = rt.gameObject.AddComponent<Text>();

            text.font = UiFont;
            text.text = content ?? string.Empty;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// 画一张卡面：底图 + 标题 +（可选）描述。
        /// 尺寸由调用方通过 <paramref name="rt"/> 决定；这里只管里面长什么样。
        /// </summary>
        /// <returns>底图 Image（需要 Button 的调用方拿它当 targetGraphic）。</returns>
        public static Image DrawCard(RectTransform rt, string title, string description,
                                     Color background, Color ink, bool raycastTarget,
                                     int titleSize = 20, int descSize = 14)
        {
            var bg = rt.GetComponent<Image>();
            if (bg == null) bg = rt.gameObject.AddComponent<Image>();
            bg.color = background;
            bg.raycastTarget = raycastTarget;

            // 标题：铺满卡面，左上对齐 —— 和改造前完全一致，避免视觉回归
            EnsureOverlayText(rt, "Title", title, titleSize, ink, TextAnchor.UpperLeft,
                              new Vector2(8f, 0f), new Vector2(-8f, -8f));

            // 描述：有才画
            if (!string.IsNullOrEmpty(description))
            {
                EnsureOverlayText(rt, "Desc", description, descSize, WithAlpha(ink, 0.75f), TextAnchor.UpperLeft,
                                  new Vector2(8f, 8f), new Vector2(-8f, -40f));
            }
            else
            {
                HideChild(rt, "Desc");
            }

            return bg;
        }

        /// <summary>按名字把一个子节点藏起来（细节：**不销毁**，下次还能复用）。</summary>
        public static void HideChild(RectTransform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found != null && found.gameObject.activeSelf) found.gameObject.SetActive(false);
        }

        public static Color WithAlpha(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }
    }
}
