using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;

namespace Snowrail.Cards
{
    /// <summary>单张牌的原型表现：点击打出、拖拽到顶部操作区、悬停放大。</summary>
    [DisallowMultipleComponent]
    public sealed class HandCardView : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private CardInstance _card;
        private HandCardHud _hud;
        private RectTransform _rect;
        private CanvasGroup _canvasGroup;
        private Transform _originalParent;
        private int _originalSiblingIndex;
        private bool _dragging;
        private Vector3 _normalScale;
        private Image _background;

        public CardInstance Card => _card;
        public HandCardHud Hud => _hud;

        public void Configure(CardInstance card, HandCardHud hud, Color color)
        {
            _card = card;
            _hud = hud;
            _rect = (RectTransform)transform;
            _canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            _background = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            _background.color = color;
            _background.raycastTarget = true;
            _normalScale = Vector3.one;
            name = "Card_" + (card != null ? card.Id : "Empty");
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_dragging || eventData.button != PointerEventData.InputButton.Left) return;
            _hud?.PlayCard(_card);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_dragging) return;
            _normalScale = transform.localScale;
            transform.localScale = _normalScale * 1.08f;
            transform.SetAsLastSibling();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_dragging) transform.localScale = _normalScale;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_card == null || _hud == null) return;
            _dragging = true;
            _originalParent = transform.parent;
            _originalSiblingIndex = transform.GetSiblingIndex();
            transform.SetParent(_hud.DragLayer, true);
            transform.SetAsLastSibling();
            _canvasGroup.alpha = 0.82f;
            _canvasGroup.blocksRaycasts = false;
            transform.localScale = _normalScale * 1.08f;
            _hud.BeginDrag(this);
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _hud.DragLayer, eventData.position, eventData.pressEventCamera, out var localPoint);
            _rect.localPosition = localPoint;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            _canvasGroup.alpha = 1f;
            _canvasGroup.blocksRaycasts = true;
            transform.localScale = _normalScale;
            _hud.EndDrag(this);

            // 没有被 DropZone 接受时回原位。被接受时 HUD 会在刷新中销毁本视图。
            if (this != null && gameObject != null && transform.parent == _hud.DragLayer)
            {
                transform.SetParent(_originalParent, false);
                transform.SetSiblingIndex(Mathf.Clamp(_originalSiblingIndex, 0, transform.parent.childCount - 1));
            }
        }

        internal void Rebind(CardInstance card, HandCardHud hud)
        {
            _card = card;
            _hud = hud;
        }
    }
}
