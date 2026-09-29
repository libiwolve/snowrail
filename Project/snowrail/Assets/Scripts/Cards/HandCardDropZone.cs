using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Snowrail.Cards
{
    public enum HandCardDropAction
    {
        Play,
        Discard,
        Equip
    }

    /// <summary>手牌拖拽目标：只发布投放事件，不直接依赖 HUD。</summary>
    [DisallowMultipleComponent]
    public sealed class HandCardDropZone : MonoBehaviour, IDropHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        public event Action<HandCardView, HandCardDropAction, PointerEventData> DropRequested;

        [SerializeField] private HandCardDropAction _action;
        private Image _image;
        private Color _normalColor;
        private Color _hoverColor;

        public HandCardDropAction Action => _action;

        public void Configure(HandCardDropAction action, Color normalColor, Color hoverColor)
        {
            _action = action;
            _normalColor = normalColor;
            _hoverColor = hoverColor;
            EnsureImage();
            _image.color = _normalColor;
        }

        public void OnDrop(PointerEventData eventData)
        {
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
            EnsureImage();
            _image.color = hovered ? _hoverColor : _normalColor;
        }

        private void EnsureImage()
        {
            if (_image != null) return;
            _image = GetComponent<Image>();
            if (_image == null) _image = gameObject.AddComponent<Image>();
            _image.raycastTarget = true;
        }
    }
}
