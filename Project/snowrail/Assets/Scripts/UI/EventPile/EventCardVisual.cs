// =============================================================================
//  EventCardVisual.cs —— 卡面绘制工厂（卡牌 / 槽位 / 奖励牌共用一套）
//  归属：UI（表现层）。原来卡面在 4 个地方各写一遍，改一次字号要改四处。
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

        /// <summary>给这个矩形本身挂一个 Text。</summary>
        public static Text Label(RectTransform rt, string content, int size, Color color, TextAnchor anchor)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UiFont;
            t.text = content ?? string.Empty;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>画一张卡面：底图 + 标题 +（可选）描述。返回底图 Image（要 Button 的拿它当 targetGraphic）。</summary>
        public static Image Card(RectTransform rt, string title, string description,
                                 Color background, Color ink, bool raycastTarget,
                                 int titleSize = 20, int descSize = 14)
        {
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = background;
            bg.raycastTarget = raycastTarget;

            Label(Child(rt, "Title", new Vector2(8f, 0f), new Vector2(-8f, -8f)),
                  title, titleSize, ink, TextAnchor.UpperLeft);

            if (!string.IsNullOrEmpty(description))
            {
                Label(Child(rt, "Desc", new Vector2(8f, 8f), new Vector2(-8f, -40f)),
                      description, descSize, WithAlpha(ink, 0.75f), TextAnchor.UpperLeft);
            }

            return bg;
        }

        public static Color WithAlpha(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }
    }
}
