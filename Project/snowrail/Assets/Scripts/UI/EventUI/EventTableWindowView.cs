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
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventTableWindowView : MonoBehaviour
    {
        static readonly System.Collections.Generic.HashSet<EventTableWindowView> openWindows = new System.Collections.Generic.HashSet<EventTableWindowView>();
        public static bool IsAnyOpen => openWindows.Count > 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOpenWindows() => openWindows.Clear();
        void OnEnable() => openWindows.Add(this);
        [Header("布局")]
        [Tooltip("面板宽度（像素）。")]
        public float PanelWidth = 1500f;

        [Tooltip("面板高度（像素）。小牌桌的可视区域 = 它减掉标题栏和底部条。")]
        public float PanelHeight = 620f;

        [Tooltip("底部给手牌区留出的高度（像素）：窗口的初始位置放在这条带之上。")]
        public float HandAreaHeight = 430f;

        [Tooltip("打开窗口或画面尺寸变化时，将牌桌收进屏幕并保留底部手牌空间；不改变卡牌缩放。")]
        public bool FitOnScreen = true;
        [Min(0f)] public float ScreenMargin = 12f;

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

        private void Awake() => EnsureBuilt();

        private Vector2 _lastParentSize;

        private void Update()
        {
            var parent = transform.parent as RectTransform;
            if (parent != null && parent.rect.size != _lastParentSize) FitWindowToScreen();
        }

        private void FitWindowToScreen()
        {
            var self = (RectTransform)transform;
            var parent = self.parent as RectTransform;
            if (parent == null) return;
            bool parentChanged = parent.rect.size != _lastParentSize;
            Vector2 previousSize = self.rect.size;
            _lastParentSize = parent.rect.size;
            if (!FitOnScreen || parent.rect.width <= 0f || parent.rect.height <= 0f) return;

            float margin = Mathf.Min(ScreenMargin, Mathf.Min(parent.rect.width, parent.rect.height) * .1f);
            // Keep the authored hand space where possible, even on a wide, short canvas.
            float reserved = Mathf.Min(HandAreaHeight + 16f,
                Mathf.Max(margin, parent.rect.height - HeaderHeight - FooterHeight - 120f - margin));
            var area = Rect.MinMaxRect(parent.rect.xMin + margin, parent.rect.yMin + reserved,
                parent.rect.xMax - margin, parent.rect.yMax - margin);
            self.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(self.rect.width, area.width));
            self.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Min(self.rect.height, area.height));
            var lower = (Vector2)parent.InverseTransformPoint(self.TransformPoint(self.rect.min));
            var upper = (Vector2)parent.InverseTransformPoint(self.TransformPoint(self.rect.max));
            self.anchoredPosition += new Vector2(
                Mathf.Clamp(lower.x, area.xMin, area.xMax - (upper.x - lower.x)) - lower.x,
                Mathf.Clamp(lower.y, area.yMin, area.yMax - (upper.y - lower.y)) - lower.y);
            // Layout can shrink the viewport; reveal its current step after the new bounds settle.
            if (parentChanged || self.rect.size != previousSize)
                _table?.GetComponent<EventTableView>()?.RevealCurrentStep();
        }

        private bool _timePauseHeld;

        /// <summary>打开/关闭事件桌时暂停/恢复游戏时钟（只影响自动 Tick）。</summary>
        private void SetTimePauseHeld(bool held)
        {
            if (_timePauseHeld == held) return;
            _timePauseHeld = held;

            var manager = GameManager.Instance;
            if (manager != null) manager.SetTimePause(held, "event-table");
        }

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();   // 牌堆是后建的，不抬就被压住
            Canvas.ForceUpdateCanvases();
            FitWindowToScreen();
            SetTimePauseHeld(true);
            // The response cards must be visible when the player opens an event.
            FindObjectOfType<HandPanelToggleView>()?.Expand();
            if (Log) Debug.Log("[Events][UI] 牌桌窗口：打开。");
        }

        public void Close()
        {
            SetTimePauseHeld(false);
            gameObject.SetActive(false);
            if (Log) Debug.Log("[Events][UI] 牌桌窗口：关闭。");
        }

        private void OnDisable() { openWindows.Remove(this); SetTimePauseHeld(false); }

        /// <summary>底部那行状态字（缺哪个槽位、被拒原因…）。</summary>
        public void SetStatus(string text)
        {
            if (_status != null) _status.text = text ?? string.Empty;
        }

        public void SetConfirmInteractable(bool on)
        {
            if (_confirm != null) _confirm.interactable = on;
            ApplyConfirmLabelColor();
        }

        /// <summary>
        /// 确认按钮的文字颜色要跟着底板走：
        /// 可点 + 有奶油色贴图 ⇒ 深墨字；不可点（ColorBlock 会压暗底板）或没有贴图（代码兜底的纯色底）⇒ 白字。
        /// </summary>
        private void ApplyConfirmLabelColor()
        {
            if (_confirmLabel == null) return;

            var plate = _confirm != null ? _confirm.targetGraphic as Image : null;
            bool lightPlate = _confirm != null
                              && _confirm.interactable
                              && plate != null
                              && plate.sprite != null;

            _confirmLabel.color = lightPlate ? new Color(0.10f, 0.12f, 0.16f, 1f) : Color.white;
        }

        public void SetConfirmLabel(string text)
        {
            if (_confirmLabel != null) _confirmLabel.text = text;
        }

        // ---------------------------------------------------------------------
        //  建 UI（**幂等**：预制体里已经摆好的就直接认领，没有才建）
        // ---------------------------------------------------------------------

        /// <summary>
        /// 确保窗口结构存在。★ 两份来源：预制体里手摆的（优先） / 代码新建的（兜底）。
        /// 两边的名字必须一致（Panel / TitleBar / Viewport / Table / Footer / Btn_Confirm …）。
        /// </summary>
        public void EnsureBuilt()
        {
            bool bound = transform.childCount > 0 && TryBindExisting();
            if (!bound) Build();

            // ★ 两条路径都要补：从预制体认领来的窗口也要能拖右下角改大小
            EnsureResizeGrip();
        }

        /// <summary>
        /// 窗口右下角的拉伸把手（拖动改窗口大小）。
        /// 运行时自建、幂等：预制体里有没有都行。
        /// ★ 现在挂的是一块很淡的占位方块（alpha 0.08），等美术出「拉伸把手」贴图后
        ///   直接换 Image.sprite 即可，代码不用动。
        /// </summary>
        private void EnsureResizeGrip()
        {
            Transform panel = transform.Find("Panel");
            if (panel == null) return;

            const string gripName = "Grip_Resize";
            Transform existing = panel.Find(gripName);
            RectTransform grip;
            if (existing == null)
            {
                var go = new GameObject(gripName, typeof(RectTransform), typeof(Image));
                grip = (RectTransform)go.transform;
                grip.SetParent(panel, false);
            }
            else grip = (RectTransform)existing;

            grip.anchorMin = grip.anchorMax = new Vector2(1f, 0f);
            grip.pivot = new Vector2(1f, 0f);
            grip.anchoredPosition = new Vector2(-2f, 2f);
            grip.sizeDelta = new Vector2(32f, 32f);
            grip.SetAsLastSibling();          // 盖在页脚按钮上，角落优先响应拉伸

            var image = grip.GetComponent<Image>();
            if (image != null)
            {
                // 有美术图就用原色；没有才拿淡白方块顶着
                image.color = image.sprite != null ? Color.white : new Color(1f, 1f, 1f, 0.08f);
                image.raycastTarget = true;
            }

            var handle = grip.GetComponent<WindowResizeHandle>();
            if (handle == null) handle = grip.gameObject.AddComponent<WindowResizeHandle>();
            handle.Configure((RectTransform)transform, new Vector2(900f, 420f), new Vector2(1860f, 1020f));
        }

        /// <summary>认领预制体里已经摆好的子节点。拿不全就返回 false（⇒ 交给 <see cref="Build"/>）。</summary>
        private bool TryBindExisting()
        {
            Transform table = transform.Find("Panel/Viewport/Table");
            Transform status = transform.Find("Panel/Footer/Status");
            Transform confirm = transform.Find("Panel/Footer/Btn_Confirm");
            if (table == null || status == null || confirm == null) return false;

            _table = table as RectTransform;
            _status = status.GetComponent<Text>();
            _confirm = confirm.GetComponent<Button>();
            _confirmLabel = confirm.Find("Label") != null ? confirm.Find("Label").GetComponent<Text>() : null;

            if (_confirm != null)
            {
                _confirm.onClick.RemoveAllListeners();      // 幂等：不叠回调
                _confirm.onClick.AddListener(() => Confirmed?.Invoke());
            }

            Transform close = transform.Find("Panel/TitleBar/Btn_Close");
            var closeBtn = close != null ? close.GetComponent<Button>() : null;
            if (closeBtn != null)
            {
                closeBtn.onClick.RemoveAllListeners();
                closeBtn.onClick.AddListener(Close);
            }

            EnsureTitleBarDrag();
            ApplyConfirmLabelColor();

            return _table != null && _status != null && _confirm != null;
        }

        /// <summary>
        /// 保证标题栏能拖动窗口。
        /// ★ 2026-10-21：窗口结构现在会进预制体，运行时走的是“认领”而不是 <see cref="Build"/>，
        ///   而 <c>WindowDragHandle._target</c> 是非序列化字段 —— 预制体存不下来。
        ///   不在这里补一手，从预制体来的窗口就“拖不动”（只有代码新建的才能拖）。
        /// </summary>
        private void EnsureTitleBarDrag()
        {
            Transform titleBar = transform.Find("Panel/TitleBar");
            if (titleBar == null) return;

            // 拖动必须由“被按住的物体”接管 ⇒ 那一层得有 Graphic 当射线目标
            if (titleBar.GetComponent<Graphic>() == null)
            {
                var hit = titleBar.gameObject.AddComponent<Image>();
                hit.color = new Color(1f, 1f, 1f, 0.001f);
                hit.raycastTarget = true;
            }

            var drag = titleBar.GetComponent<WindowDragHandle>();
            if (drag == null) drag = titleBar.gameObject.AddComponent<WindowDragHandle>();
            drag.Configure((RectTransform)transform);
        }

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
}
