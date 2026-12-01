using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.Cards;

namespace Snowrail.UI
{
    /// <summary>
    /// 单张牌的交互表现。这里只发布本地 UI 事件并维护自身拖拽状态，
    /// 不依赖 HandCardHud；具体行为由表现层订阅者决定。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandCardView : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public event Action<HandCardView, PointerEventData> PointerEntered;
        public event Action<HandCardView, PointerEventData> PointerExited;
        public event Action<HandCardView, PointerEventData> PointerClicked;
        public event Action<HandCardView> FlipRequested;
        public event Action<HandCardView, PointerEventData> BeginDragRequested;
        public event Action<HandCardView, PointerEventData> Dragged;
        public event Action<HandCardView, PointerEventData> EndDragRequested;

        private CardInstance _card;
        private RectTransform _rect;
        private CanvasGroup _canvasGroup;
        private Transform _originalParent;
        private int _originalSiblingIndex;
        private bool _dragging;
        private bool _pressed;
        private bool _hovered;
        private Vector3 _normalScale;
        private Image _background;

        public CardInstance Card => _card;
        public CardData DisplayedData { get; private set; }
        public RectTransform Rect => _rect;
        public bool IsDragging => _dragging;
        public bool IsPressed => _pressed;
        public bool IsInteracting => _dragging || _pressed;

        /// <summary>透明代理的 Image（HUD 用它开关射线：堆叠区的牌不可点）。</summary>
        internal Image Background => _background;

        /// <summary>代理的 CanvasGroup（HUD 用它整体开关射线）。</summary>
        internal CanvasGroup Group => _canvasGroup;

        internal Transform OriginalParent => _originalParent;
        internal int OriginalSiblingIndex => _originalSiblingIndex;

        public void Configure(CardInstance card, Color color)
        {
            _card = card;
            DisplayedData = card != null ? card.Data : null;
            _rect = (RectTransform)transform;
            _canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            _background = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            _background.color = color;
            _background.raycastTarget = true;
            _normalScale = transform.localScale;
            _hovered = false;
            _dragging = false;
            _pressed = false;
            name = "Card_" + (card != null ? card.Id : "Empty");
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Left)
                _pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pressed = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_dragging || eventData == null) return;
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                FlipRequested?.Invoke(this);
                return;
            }
            if (eventData.button != PointerEventData.InputButton.Left) return;
            CardSfx.PlayClick(_card != null ? _card.Data : null);
            PointerClicked?.Invoke(this, eventData);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_dragging || eventData == null || eventData.dragging) return;
            PointerEntered?.Invoke(this, eventData);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData == null) return;
            PointerExited?.Invoke(this, eventData);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_dragging || _card == null || eventData == null ||
                eventData.button != PointerEventData.InputButton.Left) return;

            _dragging = true;
            _originalParent = transform.parent;
            _originalSiblingIndex = transform.GetSiblingIndex();
            BeginDragRequested?.Invoke(this, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || eventData == null) return;
            Dragged?.Invoke(this, eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            EndDragRequested?.Invoke(this, eventData);
            _dragging = false;
        }

        /// <summary>由订阅者调用的悬停视觉反馈，不包含业务逻辑。</summary>
        internal void SetHoverVisual(bool hovered)
        {
            if (_dragging) return;
            if (hovered && !_hovered)
            {
                _normalScale = transform.localScale;
                transform.localScale = _normalScale * 1.08f;
                _hovered = true;
            }
            else if (!hovered && _hovered)
            {
                transform.localScale = _normalScale;
                _hovered = false;
            }
        }

        /// <summary>由拖拽订阅者调用，统一设置拖拽时的视觉状态。</summary>
        internal void SetDraggingVisual()
        {
            _canvasGroup.alpha = 0.82f;
            _canvasGroup.blocksRaycasts = false;
            transform.localScale = _normalScale * 1.08f;
        }

        /// <summary>由拖拽订阅者调用，恢复普通视觉状态。</summary>
        internal void RestoreDragVisual()
        {
            _canvasGroup.alpha = 1f;
            _canvasGroup.blocksRaycasts = true;
            transform.localScale = _normalScale;
            _hovered = false;
        }

        /// <summary>未被 DropZone 接受时由订阅者调用，返回原来的布局位置。</summary>
        internal void RestoreOriginalParent()
        {
            if (this == null || gameObject == null || _originalParent == null) return;
            if (transform.parent != _originalParent)
            {
                transform.SetParent(_originalParent, false);
                transform.SetSiblingIndex(Mathf.Clamp(
                    _originalSiblingIndex, 0, Mathf.Max(0, transform.parent.childCount - 1)));
            }
        }

        private void OnDisable()
        {
            _pressed = false;
            _dragging = false;
        }
    }
}
