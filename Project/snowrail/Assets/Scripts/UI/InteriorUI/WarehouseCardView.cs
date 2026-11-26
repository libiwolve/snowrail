using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.Cards;

namespace Snowrail.UI
{
    /// <summary>仓库网格里的单张卡：负责拖出仓库，拖到手牌区由 HandAreaDropZone 接收。</summary>
    [DisallowMultipleComponent]
    public sealed class WarehouseCardView : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private static readonly Dictionary<CardData, Sprite> FaceCache = new Dictionary<CardData, Sprite>();

        private CardInstance _card;
        private WarehouseWindowView _owner;
        private RectTransform _rect;
        private RectTransform _dragLayer;
        private CanvasGroup _group;
        private Transform _originalParent;
        private int _originalIndex;
        private bool _dragging;

        public CardInstance Card => _card;
        public void TakeToHand() => _owner?.TryTakeFromWarehouse(this);

        public void Configure(CardInstance card, WarehouseWindowView owner, RectTransform dragLayer)
        {
            _card = card;
            _owner = owner;
            _dragLayer = dragLayer;
            _rect = (RectTransform)transform;
            _group = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            name = "WarehouseCard_" + (card != null ? card.Id : "Empty");

            var image = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            image.color = KindColor(card != null ? card.Kind : CardKind.Item);
            image.raycastTarget = true;

            Sprite face = card != null && card.Data != null ? FaceFor(card.Data) : null;
            if (face != null)
            {
                var faceRt = NewRect("Face", transform);
                faceRt.anchorMin = Vector2.zero;
                faceRt.anchorMax = Vector2.one;
                faceRt.offsetMin = new Vector2(4f, 4f);
                faceRt.offsetMax = new Vector2(-4f, -4f);
                var faceImage = faceRt.gameObject.AddComponent<Image>();
                faceImage.sprite = face;
                faceImage.color = Color.white;
                faceImage.preserveAspect = false;
                faceImage.type = Image.Type.Simple;
                faceImage.raycastTarget = false;

                if (card.StackCount > 1)
                {
                    var stack = NewText("Stack", 16, Color.white, TextAnchor.LowerRight);
                    stack.rectTransform.offsetMin = new Vector2(10f, 10f);
                    stack.rectTransform.offsetMax = new Vector2(-10f, -10f);
                    stack.text = "×" + card.StackCount;
                }
            }
            else
            {
                var title = NewText("Title", 18, Color.white, TextAnchor.UpperLeft);
                title.text = card != null ? card.DisplayName : "(空卡)";
                title.rectTransform.offsetMin = new Vector2(10f, 42f);
                title.rectTransform.offsetMax = new Vector2(-10f, -10f);

                var meta = NewText("Meta", 14, new Color(1f, 1f, 1f, 0.85f), TextAnchor.LowerLeft);
                meta.text = card != null ? $"{card.Kind}  ×{card.StackCount}" : "";
                meta.rectTransform.offsetMin = new Vector2(10f, 10f);
                meta.rectTransform.offsetMax = new Vector2(-10f, -10f);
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

            // ★ 拖到本窗口之外松手 = 拿牌。
            //   判定用窗口的**实时**矩形（WarehouseWindowView.WindowRect），窗口挪位置/换分辨率都不受影响。
            if (IsOutsideOwnerWindow(eventData) && _owner != null && _owner.TryTakeFromWarehouse(this))
                return;   // 取牌成功：Refresh 会重建网格，本视图已经不需要回位

            if (_originalParent != null && transform.parent == _dragLayer)
            {
                transform.SetParent(_originalParent, false);
                transform.SetSiblingIndex(Mathf.Clamp(
                    _originalIndex, 0, Mathf.Max(0, transform.parent.childCount - 1)));
            }
        }

        private bool IsOutsideOwnerWindow(PointerEventData eventData)
        {
            if (eventData == null || _owner == null) return false;
            var window = _owner.WindowRect;
            if (window == null) return false;
            return !RectTransformUtility.RectangleContainsScreenPoint(
                window, eventData.position, eventData.pressEventCamera);
        }

        private void MoveTo(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _dragLayer, eventData.position, eventData.pressEventCamera, out var local);
            _rect.localPosition = local;
        }

        private Text NewText(string name, int size, Color color, TextAnchor anchor)
        {
            var rt = NewRect(name, transform);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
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

        /// <summary>从 CardData.ModelPrefab 的 CardFront 材质取真实卡面，缓存成 Sprite。</summary>
        internal static Sprite FaceFor(CardData data)
        {
            if (data == null || data.ModelPrefab == null) return null;
            if (FaceCache.TryGetValue(data, out Sprite cached)) return cached;

            Texture texture = null;
            var renderers = data.ModelPrefab.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length && texture == null; i++)
            {
                var materials = renderers[i] != null ? renderers[i].sharedMaterials : null;
                if (materials == null) continue;
                for (int j = 0; j < materials.Length; j++)
                {
                    var mat = materials[j];
                    if (mat == null) continue;
                    if (!string.IsNullOrEmpty(mat.name) &&
                        mat.name.IndexOf("CardFront", System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    texture = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : mat.mainTexture;
                    if (texture != null) break;
                }
            }

            var texture2D = texture as Texture2D;
            if (texture2D == null)
            {
                FaceCache[data] = null;
                return null;
            }

            var sprite = Sprite.Create(
                texture2D,
                new Rect(0f, 0f, texture2D.width, texture2D.height),
                new Vector2(0.5f, 0.5f));
            FaceCache[data] = sprite;
            return sprite;
        }

        private static Color KindColor(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.Item: return new Color(0.34f, 0.30f, 0.24f, 0.98f);
                case CardKind.Equipment: return new Color(0.22f, 0.32f, 0.40f, 0.98f);
                default: return new Color(0.24f, 0.24f, 0.27f, 0.98f);
            }
        }
    }
}
