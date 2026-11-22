using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.Cards;

namespace Snowrail.UI
{
    /// <summary>火炉槽位里的待燃木材；可拖回手牌。</summary>
    [DisallowMultipleComponent]
    public sealed class StoveFuelCardView : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private CardInstance _card;
        private StoveWindowView _owner;
        private RectTransform _rect;
        private RectTransform _dragLayer;
        private CanvasGroup _group;
        private Transform _originalParent;
        private int _originalIndex;
        private bool _dragging;

        public CardInstance Card => _card;
        public bool IsDragging => _dragging;

        public void Configure(CardInstance card, StoveWindowView owner, RectTransform dragLayer)
        {
            _card = card;
            _owner = owner;
            _rect = (RectTransform)transform;
            _dragLayer = dragLayer;
            _group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            name = "StoveFuel_" + (card != null ? card.Id : "Empty");

            var image = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            image.color = new Color(0.34f, 0.30f, 0.24f, 0.98f);
            image.raycastTarget = true;

            if (card != null && card.Data != null)
            {
                var face = WarehouseCardView.FaceFor(card.Data);
                if (face != null)
                {
                    var faceRt = NewRect("Face", transform);
                    faceRt.offsetMin = new Vector2(3f, 3f);
                    faceRt.offsetMax = new Vector2(-3f, -3f);
                    var faceImage = faceRt.gameObject.AddComponent<Image>();
                    faceImage.sprite = face;
                    faceImage.color = Color.white;
                    faceImage.preserveAspect = false;
                    faceImage.raycastTarget = false;
                }
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Left)
                CardSfx.PlayClick(_card != null ? _card.Data : null);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_card == null || _dragLayer == null || eventData == null) return;
            _dragging = true;
            _originalParent = transform.parent;
            _originalIndex = transform.GetSiblingIndex();
            CardSfx.PlayDrag(_card != null ? _card.Data : null);
            transform.SetParent(_dragLayer, true);
            transform.SetAsLastSibling();
            _group.blocksRaycasts = false;
            _group.alpha = 0.85f;
            MoveTo(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || eventData == null) return;
            MoveTo(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _dragging = false;
            if (this == null || gameObject == null) return;
            if (_group != null)
            {
                _group.blocksRaycasts = true;
                _group.alpha = 1f;
            }
            if (_originalParent != null && transform.parent == _dragLayer)
            {
                transform.SetParent(_originalParent, false);
                transform.SetSiblingIndex(Mathf.Clamp(
                    _originalIndex, 0, Mathf.Max(0, transform.parent.childCount - 1)));
            }
            if (_owner != null) _owner.OnFuelDragEnd(this);
        }

        private void MoveTo(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _dragLayer, eventData.position, eventData.pressEventCamera, out var local);
            _rect.localPosition = local;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }
    }
}
