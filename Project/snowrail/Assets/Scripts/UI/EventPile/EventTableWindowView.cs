// =============================================================================
//  EventTableWindowView.cs —— 事件牌桌窗口（点事件卡后弹出的那个小窗口）
//  归属：UI（表现层）。**由 EventPileView 在运行时创建**，挂在 [EventTableWindow] 上。
//
//  ★ 它只做两件事：
//      ① 开合 —— 打开 = 显示 + 抬到最后一个 sibling；关闭 = **只隐藏不销毁**
//         （内容里的东西重建要走一遍布局，反复开合不该重来）
//      ② 留一块内容区 [Content] 给别人往里塞（目前塞的是 EventChainBoardView）
//
//  ★ 点击拦截（2026-10-20 用户明确）：**只拦自己这块区域内的输入**，不铺全屏遮罩。
//    做法就是面板本身是一张 raycastTarget 的 Image ⇒ 落在面板上的点击不会再穿到后面；
//    面板以外（比如底部手牌区）什么都不盖，所以手牌照旧可点、可拖。
//    ⇒ 也因此面板**不能压在手牌区上**：底部留 HandAreaHeight 的高度给手牌。
//
//  ★ 为什么每次 Open 都要 SetAsLastSibling：
//      [Pile] 和 [EventTableWindow] 是同一个 Canvas 下的兄弟节点，而 [Pile] 是后创建的
//      ⇒ 不抬一下，窗口会被牌堆压住（往 Canvas 里加新节点时也一样）。
//
//  ★ 不碰事件逻辑：不知道 IEventRegistry，也不调 Focus / Respond。那全是调用方的事。
// =============================================================================
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventTableWindowView : MonoBehaviour
    {
        [Header("布局")]
        [Tooltip("面板宽度。竖直方向自动铺满「手牌区以上」的空间，不用手动填高。")]
        public float PanelWidth = 1500f;

        [Tooltip("底部给手牌区留出的高度（像素）：面板不侵入这条带，手牌区就始终可点、可拖。" +
                 "手牌面板展开时约 380~430，按实际情况调。")]
        public float HandAreaHeight = 430f;

        [Header("外观")]
        public Color PanelColor = new Color(0.16f, 0.17f, 0.20f, 0.98f);
        public Color TitleColor = new Color(0.96f, 0.94f, 0.88f, 1f);
        public string TitleText = "Event";

        [Header("调试")]
        public bool Log = true;

        private RectTransform _content;

        /// <summary>内容区：往这里塞东西（EventPileView 会在这里建 EventChainBoardView）。</summary>
        public RectTransform Content => _content;

        private void Awake() => Build();

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();   // 牌堆是后建的，不抬就被压住
            if (Log) Debug.Log("[Events][UI] 牌桌窗口：打开。");
        }

        public void Close()
        {
            gameObject.SetActive(false);
            if (Log) Debug.Log("[Events][UI] 牌桌窗口：关闭。");
        }

        // ---------------------------------------------------------------------
        //  建 UI（一次，之后只开合）
        // ---------------------------------------------------------------------
        private void Build()
        {
            var self = (RectTransform)transform;
            self.anchorMin = Vector2.zero;
            self.anchorMax = Vector2.one;
            self.offsetMin = Vector2.zero;
            self.offsetMax = Vector2.zero;
            self.localScale = Vector3.one;

            // ---- 面板：★ 不再铺全屏遮罩，只拦自己这块区域内的点击 ----
            var panel = NewImage("Panel", self, PanelColor);
            panel.raycastTarget = true;      // ← 这就是“拦截”：落在面板上的点击不会再穿到后面
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = new Vector2(0.5f, 0f);
            prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            // 竖直方向铺满「手牌区以上」：底部让出 HandAreaHeight，顶部留 16
            prt.offsetMin = new Vector2(-PanelWidth * 0.5f, HandAreaHeight + 16f);
            prt.offsetMax = new Vector2(PanelWidth * 0.5f, -16f);

            // ---- 标题 ----
            var titleRt = NewRect("Title", prt);
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.offsetMin = new Vector2(28f, -74f);
            titleRt.offsetMax = new Vector2(-96f, -14f);
            var title = NewText(titleRt, TitleText, 34, TitleColor, TextAnchor.MiddleLeft);

            // ---- 关闭按钮 ----
            var closeRt = NewRect("Btn_Close", prt);
            closeRt.anchorMin = closeRt.anchorMax = closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-14f, -14f);
            closeRt.sizeDelta = new Vector2(56f, 56f);

            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.color = new Color(0.78f, 0.30f, 0.28f, 0.95f);

            var closeBtn = closeRt.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(Close);

            var closeLabel = NewRect("Label", closeRt);
            FullStretch(closeLabel);
            NewText(closeLabel, "×", 40, Color.white, TextAnchor.MiddleCenter);

            // ---- 内容区（留空，等 EventPileView 往里建 EventChainBoardView） ----
            _content = NewRect("Content", prt);
            _content.anchorMin = Vector2.zero;
            _content.anchorMax = Vector2.one;
            _content.offsetMin = new Vector2(24f, 24f);
            _content.offsetMax = new Vector2(-24f, -96f);

            gameObject.SetActive(false);   // 默认收起
        }

        // ---------------------------------------------------------------------
        //  小工具
        // ---------------------------------------------------------------------
        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static Text NewText(RectTransform rt, string text, int size, Color color, TextAnchor anchor)
        {
            var t = rt.gameObject.AddComponent<Text>();
            // ★ 旧版 UnityEngine.UI.Text + LegacyRuntime.ttf：TMP 默认字体没有汉字，会变方块 □
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        private static void FullStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
