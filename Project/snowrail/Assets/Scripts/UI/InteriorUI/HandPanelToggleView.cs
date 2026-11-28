// =============================================================================
//  HandPanelToggleView.cs —— 行为层：手牌区「展开 / 收起」
//  归属：UI/Interior（表现层）。
//
//  ★ 这一层只管"点了以后干什么"。点击从哪里来？订阅同节点 HudInteractView 的 Clicked。
//    （所以本节点上必须有 HudInteractView；Button.onClick 留空，别再挂一遍。）
//  和图标图标节点结构完全一样：Image + Button + HudInteractView + 本脚本。
//
//  行为：点一下 = 展开手牌区，再点一下 = 收起（面板在两个 anchoredPosition 之间滑动）。
//        ★ 展开/收起**只改面板位置**，不关交互：收起时露出的那一小段仍然可点、可拖牌、可接收 drop。
//          （2026-11-26 用户决定：交互恒开，否则收起状态下连拖出仓库的卡都接不住。）
//  不干什么：**不碰 IHandCardSystem、不增删牌** —— 手牌内容归 Cards 子系统。
//  别人怎么用：手牌表现层订阅 ExpandedChanged，收起时屏蔽拖拽即可。
// =============================================================================
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public class HandPanelToggleView : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("同节点的交互组件。留空 = 自动找（推荐留空）。")]
        [SerializeField] private HudInteractView _interact;
        [Tooltip("要推来推去的面板：手牌区的根节点。")]
        [SerializeField] private RectTransform _panel;
        [Tooltip("按钮上的文字（可选）：显示「展开 / 收起」。")]
        [SerializeField] private TMP_Text _label;
        [Tooltip("按钮上的图标（可选）。留空 = 自动找子节点 Icon。")]
        [SerializeField] private Image _icon;
        [Tooltip("展开中的图标。★ 表达「点一下会收起」，所以是叠齐的牌堆，和文案 Hide Hand 一致。")]
        [SerializeField] private Sprite _iconWhenExpanded;
        [Tooltip("收起时的图标。★ 表达「点一下会展开」，所以是展开的扇形牌，和文案 Show Hand 一致。")]
        [SerializeField] private Sprite _iconWhenCollapsed;

        [Header("两个位置（面板的 anchoredPosition）")]
        [Tooltip("展开时面板在哪。默认 (0,0) = 面板底部贴着屏幕下沿（面板是底部锚点）。")]
        [SerializeField] private Vector2 _expandedPosition = new Vector2(0f, 0f);
        [Tooltip("收起时屏幕上仍保留的面板高度（px）。★ 留一段可见，玩家才看得出自己手里有牌；" +
                 "按卡牌上沿算，默认 170 ≈ 露出卡顶。")]
        [SerializeField] private float _collapsedPeek = 170f;

        [Header("手感")]
        [Tooltip("滑动速度（像素/秒）。0 = 瞬间到位（先这样也行，不接 Tween 也能跑）。")]
        [SerializeField] private float _slideSpeed = 3000f;
        [Tooltip("开局是否展开。★ 默认收起：玩家点按钮才展开（策划 2026-09-29 定）。")]
        [SerializeField] private bool _startExpanded = false;
        // ★ 文案用英文：TMP 默认字体（LiberationSans）没有汉字，中文会变方块。要中文就得上中文字体资产。
        [SerializeField] private string _labelWhenExpanded = "Hide Hand";
        [SerializeField] private string _labelWhenCollapsed = "Show Hand";

        [Header("快捷键")]
        [Tooltip("展开 / 收起手牌。KeyCode.None = 不绑定。默认 Tab（视角切换已解绑）。")]
        [SerializeField] private KeyCode _toggleKey = KeyCode.Tab;

        [Header("底板不透明度")]
        [Tooltip("展开时手牌底板的不透明度。")]
        [SerializeField] private float _backdropAlphaExpanded = 0.55f;
        [Tooltip("收起时手牌底板的不透明度。★ 比展开时更实一点，玩家才看得出\"这是收起\"而不是\"空\"。")]
        [SerializeField] private float _backdropAlphaCollapsed = 0.8f;

        /// <summary>当前是否展开。</summary>
        public bool IsExpanded { get; private set; }
        private Snowrail.Events.EventSystem _events;

        /// <summary>
        /// 收起位置：把面板往下推，但**保留 <see cref="_collapsedPeek"/> 的高度在屏幕内**，
        /// 让玩家始终能看到卡牌上沿，知道手里有没有牌、大概有几张。
        /// </summary>
        public Vector2 CollapsedPosition
        {
            get
            {
                float height = 0f;
                if (_panel != null)
                {
                    height = _panel.rect.height;
                    if (height <= 0f) height = _panel.sizeDelta.y;   // 布局还没跑时的兜底
                }

                float peek = Mathf.Clamp(_collapsedPeek, 0f, Mathf.Max(0f, height - 1f));
                return new Vector2(_expandedPosition.x, _expandedPosition.y - (height - peek));
            }
        }

        /// <summary>展开状态变了（true = 展开）。★ 手牌表现层订阅这个来开关拖拽。</summary>
        public event Action<bool> ExpandedChanged;
        public event Action Clicked;

        private void Awake()
        {
            if (_interact == null) _interact = GetComponent<HudInteractView>();
            if (_interact == null)
                Debug.LogWarning($"[UI] {name} 上没有 HudInteractView，这个按钮点了不会有反应。");

            // 图标节点由美术套用工具建在子节点 Icon 上，名字固定，没连线也能自己找到
            if (_icon == null)
            {
                var iconTransform = transform.Find("Icon");
                if (iconTransform != null) _icon = iconTransform.GetComponent<Image>();
            }

            ApplyPanelBackdrop();

        }

        private void OnEnable()
        {
            if (_interact != null) _interact.Clicked += OnInteractClicked;

            // 开局先摆好位置。注意这里会触发一次 ExpandedChanged，
            // 订阅方（手牌表现层）在自己的 OnEnable 里订阅完后读一次 IsExpanded 对状态，
            // 别指望能收到"开局那一次"。
            // PR88 can reactivate this HUD after the table has already opened.
            var table = FindObjectOfType<EventTableWindowView>();
            SetExpanded(_startExpanded || table != null, instant: true);
        }

        private void OnDisable()
        {
            if (_interact != null) _interact.Clicked -= OnInteractClicked;
            if (_events != null) _events.ChainFinished -= OnChainFinished;
            _events = null;
        }

        private void OnChainFinished(string instanceId) => Collapse();

        private void Update()
        {
            if (_events == null && Snowrail.Events.EventSystem.Instance != null)
            {
                _events = Snowrail.Events.EventSystem.Instance;
                _events.ChainFinished += OnChainFinished;
            }
            if (_panel == null) return;

            if (_toggleKey != KeyCode.None && Input.GetKeyDown(_toggleKey) && CanToggleByKey())
                Toggle();

            var target = IsExpanded ? _expandedPosition : CollapsedPosition;
            if (_slideSpeed <= 0f)
            {
                _panel.anchoredPosition = target;
                return;
            }
            _panel.anchoredPosition = Vector2.MoveTowards(
                _panel.anchoredPosition, target, _slideSpeed * Time.unscaledDeltaTime);
        }

        private HandCardHud _hud;

        private void OnInteractClicked(HudInteractView _)
        {
            Clicked?.Invoke();
            Toggle();
        }

        /// <summary>切换展开 / 收起（也可以挂到 HudInteractView 的 _onClicked 上）。</summary>
        public void Toggle() => SetExpanded(!IsExpanded);

        /// <summary>展开。</summary>
        public void Expand() => SetExpanded(true);

        /// <summary>收起。</summary>
        public void Collapse() => SetExpanded(false);

        public void SetExpanded(bool expanded, bool instant = false)
        {
            bool changed = IsExpanded != expanded;
            IsExpanded = expanded;

            if (instant && _panel != null)
                _panel.anchoredPosition = expanded ? _expandedPosition : CollapsedPosition;

            if (_label != null)
                _label.text = expanded ? _labelWhenExpanded : _labelWhenCollapsed;

            if (_icon != null)
            {
                var sprite = expanded ? _iconWhenExpanded : _iconWhenCollapsed;
                if (sprite != null) _icon.sprite = sprite;   // 没配图就不动，保持美术摆好的样子
            }

            ApplyPanelBackdrop();
            ApplyHoverHint(expanded);

            if (changed) ExpandedChanged?.Invoke(expanded);

            // TODO（UI 同学）：想加"抽牌时自动展开 / 摇一摇按钮 / 声音"，
            //                 订阅 Cards 子系统的 OnHandChanged 后调 Expand() 即可。
            //                 别在这里判断"有几张牌该不该展开" —— 那是玩法判断。
        }

        /// <summary>
        /// 快捷键什么时候不该响应：**有卡牌正在拖动** —— 面板这时滑走会把投放区一起带走。
        /// ★ 不要因为「事件牌桌开着」就拦：牌桌开着时按钮照样能点，
        ///   拦住 Tab 只会让键盘和鼠标行为不一致（2026-11-28 用户实测发现）。
        /// </summary>
        private bool CanToggleByKey()
        {
            if (_hud == null) _hud = GetComponentInParent<HandCardHud>();
            return _hud == null || !_hud.IsDragging;
        }

        /// <summary>
        /// 悬停提示的文案：标题固定「手牌」，正文随展开/收起切换。
        /// 具体显示由 UiHoverHintView（HUD 悬停提示框）负责，这里只写内容。
        /// </summary>
        private void ApplyHoverHint(bool expanded)
        {
            if (_interact == null) return;
            _interact.TitleText = "手牌";

            string action = expanded ? "收起手牌" : "展开手牌";
            _interact.Hint = _toggleKey == KeyCode.None ? action : action + "（Tab）";
        }

        /// <summary>
        /// 底板不透明度：展开 / 收起两档。
        /// 收起时面板只露出顶部一段，九宫格的上边框正好成了一条"这里还有手牌"的分界线。
        /// </summary>
        private void ApplyPanelBackdrop()
        {
            if (_panel == null) return;
            var image = _panel.GetComponent<Image>();
            if (image == null) return;

            Color color = image.color;
            color.a = IsExpanded ? _backdropAlphaExpanded : _backdropAlphaCollapsed;
            image.color = color;
        }

    }
}
