using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Cards;

namespace Snowrail.UI
{
    public enum HandCardDropAction
    {
        Play,
        Discard,
        Equip,

        /// <summary>
        /// 交给订阅者自己处理，HUD 不认。
        /// ★ 用途：事件链看板把「拖进看板 = 回应这条事件」这件事接在自己的投放区上。
        ///   看板订阅 DropRequested 后按自己的逻辑办，<see cref="HandCardHud.HandleDrop"/>
        ///   的 switch 里没有这个分支 —— 所以走这条路的投放区**不该**连到 HUD 的 _dropZones。
        /// </summary>
        Custom
    }

    /// <summary>
    /// 手牌拖拽目标：只发布投放事件，不直接依赖 HUD。
    /// ★ 2026-09-29：投放区改成**在场景里摆好**，所以颜色字段也序列化了 ——
    ///   以前只在 Configure() 里赋值，现在没人调 Configure 的话，两个颜色是透明的，一 hover 就像“投放区消失了”。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandCardDropZone : MonoBehaviour, IDropHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        public event Action<HandCardView, HandCardDropAction, PointerEventData> DropRequested;

        [Tooltip("投放后做什么：Play = 打出 / Discard = 弃掉 / Equip = 装备进背包。")]
        [SerializeField] private HandCardDropAction _action;
        [Tooltip("常态线色（虚线框的颜色）。")]
        [SerializeField] private Color _normalColor = new Color(0.12f, 0.34f, 0.55f, 0.95f);
        [Tooltip("拖拽悬停时的线色。")]
        [SerializeField] private Color _hoverColor = new Color(0.22f, 0.56f, 0.84f, 1f);
        [Tooltip("虚线框（子节点 Frame）。留空 = 自动找/自建。")]
        [SerializeField] private Snowrail.UI.DashedRectGraphic _frame;

        [Header("显眼：呼吸 + 流动（只在投放区可见时跑）")]
        [Tooltip("呼吸频率（Hz）。0 = 不呼吸。")]
        [SerializeField] private float _pulseHz = 0.7f;
        [Tooltip("不悬停时，呼吸最暗处的透明度倍率。")]
        [SerializeField, Range(0f, 1f)] private float _pulseMinAlpha = 0.55f;
        [Tooltip("悬停时，呼吸最暗处的透明度倍率（幅度减半，避免刺眼）。")]
        [SerializeField, Range(0f, 1f)] private float _hoverPulseMinAlpha = 0.75f;
        [Tooltip("虚线流动速度（像素/秒）。0 = 不流动。")]
        [SerializeField] private float _scrollPixelsPerSecond = 18f;

        private Image _image;
        private bool _hovered;
        private bool _animating;

        public HandCardDropAction Action => _action;

        private void Awake()
        {
            // 场景里摆好的投放区：开局就把 Inspector 配的颜色刷上去。
            // ★ 这里**不要**隐藏自己：事件牌桌的回应槽也复用本组件（代码里 AddComponent 后立即 Configure），
            //   它不归 HUD 管；统一在 Awake 里 SetActive(false) 会把回应槽一起关掉。
            //   PLAY/DISCARD/EQUIP 的显隐由 HandCardHud.Start / 拖拽时统一控制。
            EnsureVisual();
            ApplyColor(_normalColor);
        }

        /// <summary>代码里现场造投放区时用；场景里摆好的直接改 Inspector 即可。</summary>
        public void Configure(HandCardDropAction action, Color normalColor, Color hoverColor)
        {
            _action = action;
            _normalColor = normalColor;
            _hoverColor = hoverColor;
            EnsureVisual();
            ApplyColor(_normalColor);
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || (_action != HandCardDropAction.Custom && EventTableWindowView.IsAnyOpen)) return;
            if (eventData != null && eventData.pointerDrag != null)
            {
                var warehouseCard = eventData.pointerDrag.GetComponent<WarehouseCardView>();
                if (warehouseCard != null)
                {
                    var target = GetComponentInParent<WarehouseHandDropTarget>();
                    if (target != null) target.Accept(warehouseCard);
                    SetHovered(false);
                    return;
                }

                var stoveCard = eventData.pointerDrag.GetComponent<StoveFuelCardView>();
                if (stoveCard != null)
                {
                    var stoveTarget = GetComponentInParent<WarehouseHandDropTarget>();
                    if (stoveTarget != null) stoveTarget.AcceptStove(stoveCard);
                    SetHovered(false);
                    return;
                }
            }

            var card = eventData != null && eventData.pointerDrag != null
                ? eventData.pointerDrag.GetComponent<HandCardView>()
                : null;
            if (card == null) return;
            DropRequested?.Invoke(card, _action, eventData);
            SetHovered(false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData != null && eventData.pointerDrag != null) SetHovered(true);
        }

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        public void SetHovered(bool hovered)
        {
            EnsureVisual();
            _hovered = hovered;
            ApplyCurrentColor();
        }

        /// <summary>
        /// 呼吸 + 虚线流动。★ 只在投放区可见（拖牌中）时推进，平时零开销。
        /// </summary>
        private void Update()
        {
            if (!_animating) return;

            ApplyCurrentColor();

            if (_frame != null && _scrollPixelsPerSecond != 0f)
            {
                _frame.Phase += _scrollPixelsPerSecond * Time.unscaledDeltaTime;
                _frame.SetVerticesDirty();
            }
        }

        /// <summary>按"悬停态 + 呼吸"算出当前该用的颜色。不呼吸时就是纯底色。</summary>
        private void ApplyCurrentColor()
        {
            Color color = _hovered ? _hoverColor : _normalColor;

            if (_animating && _pulseHz > 0f)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * _pulseHz * Mathf.PI * 2f);
                float min = _hovered ? _hoverPulseMinAlpha : _pulseMinAlpha;
                color.a *= Mathf.Lerp(min, 1f, k);
            }

            ApplyColor(color);
        }

        /// <summary>
        /// 显隐 + 射线一起切：平时（不拖牌）完全不可见、不可投放；拖牌时由 HUD 打开。
        /// ★ 用 CanvasGroup 而不是 SetActive：后者会打断正在进行的补间/动画。
        /// </summary>
        public void SetVisible(bool visible)
        {
            // ★ 不要在这里动态 AddComponent<CanvasGroup>：HUD 的 Awake 早于本组件自己的 Awake，
            //   在那时加组件会拿到伪空引用（!= null 为 false），下一行就 NRE。
            //   投放区没有补间动画，直接用 SetActive 最稳：不可见 = 不渲染、不接射线。
            _animating = visible;
            if (!visible)
            {
                _hovered = false;
                if (_frame != null) _frame.Phase = 0f;
            }
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        /// <summary>
        /// 投放区是两层：
        ///   ① 本节点 Image —— 只负责接射线（完全透明），没有美术底图；
        ///   ② 子节点 Frame —— 虚线框，真正看得见的那层。
        /// ★ 两者不能挤在同一个 GameObject 上：两个 Graphic 会争一个 CanvasRenderer。
        /// </summary>
        private void EnsureVisual()
        {
            if (_image == null)
            {
                _image = GetComponent<Image>();
                if (_image == null) _image = gameObject.AddComponent<Image>();
                _image.raycastTarget = true;
            }

            if (_frame != null) return;

            var child = transform.Find("Frame");
            RectTransform rt;
            if (child == null)
            {
                rt = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(transform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else rt = (RectTransform)child;

            _frame = rt.GetComponent<Snowrail.UI.DashedRectGraphic>();
            if (_frame == null) _frame = Snowrail.UI.DashedRectGraphic.Attach(rt, _normalColor);
            _frame.transform.SetAsFirstSibling();   // 框画在图标/文字的下面
        }

        /// <summary>颜色刷到虚线框上（没框就刷本节点 Image，保持旧行为不至于全黑）。</summary>
        private void ApplyColor(Color color)
        {
            if (_frame != null) _frame.color = color;
            else if (_image != null) _image.color = color;
        }
    }
}
