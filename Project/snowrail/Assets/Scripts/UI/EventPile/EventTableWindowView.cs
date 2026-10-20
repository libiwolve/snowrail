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
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventTableWindowView : MonoBehaviour
    {
        [Header("布局")]
        [Tooltip("面板宽度（像素）。")]
        public float PanelWidth = 1500f;

        [Tooltip("面板高度（像素）。小牌桌的可视区域 = 它减掉标题栏和底部条。")]
        public float PanelHeight = 620f;

        [Tooltip("底部给手牌区留出的高度（像素）：窗口的初始位置放在这条带之上。")]
        public float HandAreaHeight = 430f;

        [Header("外观")]
        public Color PanelColor = new Color(0.16f, 0.17f, 0.20f, 0.98f);
        public Color TitleColor = new Color(0.96f, 0.94f, 0.88f, 1f);
        public string TitleText = "Event";

        [Header("子区域高度")]
        public float HeaderHeight = 84f;
        public float FooterHeight = 96f;

        [Header("调试")]
        public bool Log = true;

        // 运行时（Build 时创建）
        private RectTransform _table;
        private Button _confirm;
        private Text _confirmLabel;
        private Text _status;

        /// <summary>小牌桌的坐标系：卡牌 / 箭头都往这里画。</summary>
        public RectTransform Table => _table;

        /// <summary>底部「确认 / 继续」按钮。</summary>
        public Button Confirm => _confirm;

        /// <summary>按钮被点（EventTableView 订阅它去做 Respond）。</summary>
        public event Action Confirmed;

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

        /// <summary>底部那行状态字（缺哪个槽位、被拒原因…）。</summary>
        public void SetStatus(string text)
        {
            if (_status != null) _status.text = text ?? string.Empty;
        }

        public void SetConfirmInteractable(bool on)
        {
            if (_confirm != null) _confirm.interactable = on;
        }

        public void SetConfirmLabel(string text)
        {
            if (_confirmLabel != null) _confirmLabel.text = text;
        }

        // ---------------------------------------------------------------------
        //  建 UI（一次，之后只开合）
        // ---------------------------------------------------------------------
        private void Build()
        {
            var self = (RectTransform)transform;

            // ★ 窗口根是**固定尺寸**（不是全屏拉伸）：这样才能用 anchoredPosition 拖动。
            self.anchorMin = self.anchorMax = new Vector2(0.5f, 0f);
            self.pivot = new Vector2(0.5f, 0f);
            self.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            self.anchoredPosition = new Vector2(0f, HandAreaHeight + 16f);
            self.localScale = Vector3.one;

            // ---- 面板：★ 不铺全屏遮罩，只拦自己这块区域内的点击 ----
            var panel = NewImage("Panel", self, PanelColor);
            panel.raycastTarget = true;      // ← 这就是“拦截”：落在面板上的点击不会再穿到后面
            var prt = (RectTransform)panel.transform;
            FullStretch(prt);

            // ---- 标题栏（可拖动）----
            var header = NewRect("TitleBar", prt);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(0f, -HeaderHeight);
            header.offsetMax = Vector2.zero;

            // 标题栏得自己吃得下点击，拖拽才能开始（几乎透明，不改观感）
            var headerImg = header.gameObject.AddComponent<Image>();
            headerImg.color = new Color(1f, 1f, 1f, 0.03f);
            header.gameObject.AddComponent<WindowDragHandle>().Configure(self);

            var titleRt = NewRect("Title", header);
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(28f, 0f);
            titleRt.offsetMax = new Vector2(-96f, 0f);
            NewText(titleRt, TitleText, 34, TitleColor, TextAnchor.MiddleLeft);

            // ---- 关闭按钮 ----
            var closeRt = NewRect("Btn_Close", header);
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

            // ---- 视口（裁剪）→ 小牌桌（坐标系） ----
            var viewport = NewRect("Viewport", prt);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, FooterHeight + 8f);
            viewport.offsetMax = new Vector2(-12f, -(HeaderHeight + 6f));
            viewport.gameObject.AddComponent<RectMask2D>();
            // ★ RectMask2D 不是 Graphic，收不到拖拽/滚轮 —— 必须再放一张（几乎透明的）Image
            //   当射线目标，平移/缩放才有地方落。子物体（卡牌、槽位）会先吃掉自己的点击。
            var viewportHit = viewport.gameObject.AddComponent<Image>();
            viewportHit.color = new Color(0f, 0f, 0f, 0.001f);
            viewportHit.raycastTarget = true;

            _table = NewRect("Table", viewport);
            _table.anchorMin = _table.anchorMax = new Vector2(0.5f, 0.5f);
            _table.pivot = new Vector2(0.5f, 0.5f);
            _table.anchoredPosition = Vector2.zero;
            _table.sizeDelta = new Vector2(PanelWidth, PanelHeight);

            // ---- 底部：确认 / 继续 + 状态字 ----
            var footer = NewRect("Footer", prt);
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.offsetMin = new Vector2(16f, 12f);
            footer.offsetMax = new Vector2(-16f, FooterHeight - 8f);

            var statusRt = NewRect("Status", footer);
            statusRt.anchorMin = Vector2.zero;
            statusRt.anchorMax = Vector2.one;
            statusRt.offsetMin = Vector2.zero;
            statusRt.offsetMax = new Vector2(-280f, 0f);
            _status = NewText(statusRt, string.Empty, 22, new Color(0.86f, 0.88f, 0.92f, 1f), TextAnchor.MiddleLeft);

            var btnRt = NewRect("Btn_Confirm", footer);
            btnRt.anchorMin = btnRt.anchorMax = btnRt.pivot = new Vector2(1f, 0.5f);
            btnRt.anchoredPosition = Vector2.zero;
            btnRt.sizeDelta = new Vector2(240f, 64f);

            var btnImg = btnRt.gameObject.AddComponent<Image>();
            btnImg.color = new Color(0.30f, 0.52f, 0.34f, 0.95f);

            _confirm = btnRt.gameObject.AddComponent<Button>();
            _confirm.targetGraphic = btnImg;
            _confirm.onClick.AddListener(() => Confirmed?.Invoke());

            _confirmLabel = NewText(NewRect("Label", btnRt), "确认出牌", 26, Color.white, TextAnchor.MiddleCenter);
            FullStretch((RectTransform)_confirmLabel.transform);

            SetConfirmInteractable(false);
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

    /// <summary>
    /// 只让标题栏能拖动窗口（挂在 [TitleBar] 上，**不是**挂在窗口根上）。
    /// 为什么要单独一个组件：拖拽必须由"被按住的那个物体"上的 handler 接管，
    /// 挂在窗口根上就变成"整个面板都能拖"，牌桌上的卡牌/槽位就没法点了。
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class WindowDragHandle : MonoBehaviour, IDragHandler
    {
        private RectTransform _target;

        public void Configure(RectTransform target) => _target = target;

        public void OnDrag(PointerEventData eventData)
        {
            if (_target == null) return;
            // ★ EventUI 的 Canvas 是 Constant Pixel Size（scaleFactor = 1）
            //   ⇒ 屏幕像素 == 本地单位，可以直接加 delta。
            _target.anchoredPosition += eventData.delta;
        }
    }
}
