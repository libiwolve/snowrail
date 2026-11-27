// =============================================================================
//  HudInteractView.cs —— ★ 统一交互层（全项目唯一的"可交互"实现）
//  归属：UI/Interior（表现层）。
//
//  ★ 节点结构全项目只有一种：可交互 UI 元素
//        【UI Image 节点】  RectTransform + Image（当底图/点击区域，Raycast Target ✓）
//        + Button           只当"高亮的执行者"（Transition），★ onClick 一律留空
//        + HudInteractView  ← 交互与事件的唯一源头（悬停/点击/能不能点）
//        + StatIconView     ← 可选：有数值要画就挂（状态图标）
//        + XXXBehaviorView  ← 各自的行为脚本（订阅 Clicked，例如切场景/推手牌）
//    图标和按钮的差别**只在后面这两个可选组件**，节点类型完全一样。
//
//  三条铁律：
//    1. 点击只留一个源头 —— 挂了本组件的节点，Button.onClick 留空，
//       行为由行为脚本订阅 Clicked（或 Inspector 接 _onClicked）。
//    2. Interactable 是"能不能交互"的唯一真相 —— 本组件会同步同节点 Button.interactable，
//       拿 Button 的 Disabled 状态当置灰视觉。别人不要自己去改 Button.interactable。
//    3. 高亮只有一个执行者 —— Button.Transition / 共享 Animator，别再用脚本 SetActive 叠一层。
//
//  ★ 悬停提示：本组件**不做提示框**（只负责发 HoverEnter / HoverExit 事件 +
//    暴露 Title / BodyText 文案，东西都摆在台上）。将来的提示系统订阅事件、自己决定怎么展示。
//
//  本文件不依赖任何业务，只认 UnityEngine。
// =============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public class HudInteractView : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [Header("能不能交互（唯一真相）")]
        [Tooltip("取消勾选 = 不可交互：不收悬停/点击，并同步把同节点 Button 置灰。")]
        [SerializeField] private bool _interactable = true;

        [Header("悬停信息（本组件只负责发出去，不负责显示）")]
        [Tooltip("标题。留空 = 自动取同节点 StatIconView 的中文名（生命/饱食/饮水/体温），再不行用节点名。")]
        [SerializeField] private string _title = "";
        [Tooltip("补充说明（策划文案，可空）。")]
        [SerializeField, TextArea(1, 3)] private string _hint = "";
        [Tooltip("把当前数值也拼进正文，例「体温 32℃」。没有数值部件时自动忽略。")]
        [SerializeField] private bool _appendValue = true;

        [Header("调试")]
        [Tooltip("点击时打一条日志。等行为脚本接上以后可以关掉。")]
        [SerializeField] private bool _logClick = true;

        [Header("Inspector 接线用（和下面的 C# 事件二选一，别两边都接）")]
        [SerializeField] private UnityEvent _onHoverEnter;
        [SerializeField] private UnityEvent _onHoverExit;
        [SerializeField] private UnityEvent _onClicked;

        /// <summary>鼠标移上来。</summary>
        public event System.Action<HudInteractView> HoverEnter;
        /// <summary>鼠标移开。</summary>
        public event System.Action<HudInteractView> HoverExit;
        /// <summary>被点了（左键）。</summary>
        public event System.Action<HudInteractView> Clicked;

        /// <summary>现在鼠标是不是停在这个元素上。</summary>
        public bool IsHovered { get; private set; }

        /// <summary>
        /// 悬停提示用的标题（可写）。默认取 <see cref="Title"/> 的自动值；
        /// 行为脚本需要动态文案时（例如手牌按钮的「手牌」）直接赋值。
        /// </summary>
        public string TitleText
        {
            get => ResolveTitle();
            set => _title = value ?? string.Empty;
        }

        /// <summary>
        /// 场景里所有启用中的 HudInteractView（提示框每帧扫它找"谁被悬停"）。
        /// 由 OnEnable / OnDisable 维护，不需要外部注册。
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<HudInteractView> All => _all;

        private static readonly System.Collections.Generic.List<HudInteractView> _all =
            new System.Collections.Generic.List<HudInteractView>();

        /// <summary>能不能交互。★ 唯一真相：改这里就行，同节点 Button 的置灰会跟着变。</summary>
        public bool Interactable
        {
            get => _interactable;
            set
            {
                if (_interactable == value) return;
                _interactable = value;
                if (!value) SetHover(false, notify: true);   // 变灰时把悬停态收掉，别留个假高亮
                SyncButtonInteractable();
            }
        }

        /// <summary>自己的 RectTransform（悬停位置参考 / 给将来的提示系统定位用）。</summary>
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>悬停时的标题（可能来自 StatIconView 的中文名）。</summary>
        public string Title => ResolveTitle();

        /// <summary>悬停时的正文（已拼好的值/说明）。</summary>
        public string BodyText => ComposeBody();

        /// <summary>
        /// 悬停正文里那句“补充说明”（可写）。
        /// 为什么给 setter：同一份预制体被多个场景复用、文案要按场景变时（例：切场景按钮），
        /// 行为脚本可以直接改它，不用每个场景各配一份文案。
        /// </summary>
        public string Hint
        {
            get => _hint;
            set => _hint = value;
        }

        private Button _button;
        private StatIconView _stat;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _stat = GetComponent<StatIconView>();
            SyncButtonInteractable();
        }

        private void OnEnable()
        {
            if (!_all.Contains(this)) _all.Add(this);
        }

        private void OnDisable()
        {
            // 被禁用/切场景时把悬停态清干净（否则切回来还是"悬停中"）
            SetHover(false, notify: true);
            _all.Remove(this);
        }

        // ---------------------------------------------------------------------
        //  指针事件（唯一的输入端）
        // ---------------------------------------------------------------------

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!_interactable) return;
            if (eventData.dragging) return;      // 拖拽中掠过不算悬停
            SetHover(true, notify: true);
        }

        public void OnPointerExit(PointerEventData eventData) => SetHover(false, notify: true);

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_interactable) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;   // 右键留着以后用
            if (eventData.dragging) return;

            if (_logClick)
            {
                string body = BodyText;
                Debug.Log($"[UI] 点击了「{Title}」{(string.IsNullOrEmpty(body) ? "" : body)}");
            }

            Clicked?.Invoke(this);
            _onClicked?.Invoke();

            // TODO：长按 / 右键 / 拖拽 以后在这里加（IPointerDownHandler、IDragHandler），
            //       手牌拖拽也是挂本组件的那天顺手补上 —— 交互逻辑只在这一个文件里长。
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------

        private void SetHover(bool hovered, bool notify)
        {
            if (IsHovered == hovered) return;
            IsHovered = hovered;

            if (!notify) return;
            if (hovered) { HoverEnter?.Invoke(this); _onHoverEnter?.Invoke(); }
            else { HoverExit?.Invoke(this); _onHoverExit?.Invoke(); }
        }

        private void SyncButtonInteractable()
        {
            if (_button != null) _button.interactable = _interactable;
        }

        private string ComposeBody()
        {
            string value = (_appendValue && _stat != null) ? _stat.HintValue : "";

            if (string.IsNullOrEmpty(_hint)) return value;
            if (string.IsNullOrEmpty(value)) return _hint;
            return $"{_hint} · {value}";
        }

        private string ResolveTitle()
        {
            if (!string.IsNullOrEmpty(_title)) return _title;
            if (_stat != null) return _stat.DisplayName;
            return name;   // 兜底：节点名，顺便让你发现"忘了填标题"
        }
    }
}
