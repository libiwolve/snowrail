using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.Cards;

namespace Snowrail.UI
{
    /// <summary>仓库窗口内容：All / Item / Equipment + 4 列网格 + 滚动条。</summary>
    [DisallowMultipleComponent]
    public sealed class WarehouseWindowView : MonoBehaviour, IDropHandler
    {
        private enum Filter
        {
            All,
            Item,
            Equipment,
        }

        private const float TabHeight = 52f;
        private const float CardWidth = 150f;
        private const float CardHeight = 210f;
        private const float Gap = 16f;
        private const float ScrollbarWidth = 18f;

        [SerializeField] private Color _tabNormal = new Color(0.16f, 0.17f, 0.20f, 0.98f);
        [SerializeField] private Color _tabActive = new Color(0.30f, 0.38f, 0.34f, 0.98f);
        [Header("复用窗口 UI")]
        [SerializeField] private Sprite _tabNormalSprite;
        [SerializeField] private Sprite _tabActiveSprite;

        [Header("贴图（留空 = 退回程序纯色）")]
        [SerializeField] private Sprite _scrollTrackSprite;
        [SerializeField] private Sprite _scrollHandleSprite;
        [SerializeField] private Sprite _emptySprite;

        private Image _emptyImage;
        private RectTransform _windowRect;
        private HandPanelToggleView _handToggle;

        /// <summary>
        /// 本窗口的外框（向上找 WindowShell，**运行时读取**，不写死坐标）。
        /// "拖到窗口外"的判定用它，窗口挪位置/改尺寸后自动跟着变。
        /// </summary>
        public RectTransform WindowRect
        {
            get
            {
                if (_windowRect != null) return _windowRect;

                Transform t = transform;
                while (t != null)
                {
                    if (t.name == "WindowShell")
                    {
                        _windowRect = (RectTransform)t;
                        return _windowRect;
                    }
                    t = t.parent;
                }

                Debug.LogWarning($"[Facilities][Warehouse] {name} 的父级里没有 WindowShell，拖出判定退回用自身矩形。");
                _windowRect = (RectTransform)transform;
                return _windowRect;
            }
        }

        private sealed class TabView
        {
            public Button Button;
            public Image Image;
            public Text Label;
        }

        private System.Func<CardInstance,string> storeItem, takeItem;
        private System.Action<string> feedback;
        public void BindContainer(WarehouseState state, System.Func<CardInstance,string> store,
            System.Func<CardInstance,string> take, System.Action<string> status)
        {
            Unsubscribe(); _facilities=null; _warehouse=state; storeItem=store; takeItem=take; feedback=status;
            EnsureBuilt(); BindHandDropTarget(); Refresh();
        }
        [System.NonSerialized] private WarehouseState _warehouse;
        private IFacilitySystem _facilities;
        private Filter _filter = Filter.All;
        private bool _built;
        private bool _subscribed;

        private RectTransform _content;
        private ScrollRect _scrollRect;
        private Text _emptyLabel;
        private RectTransform _dragLayer;
        private TabView _allTab;
        private TabView _itemTab;
        private TabView _equipmentTab;
        private readonly List<WarehouseCardView> _cards = new List<WarehouseCardView>();
        public event System.Action<CardInstance> CardTaken;

        public void Bind(FacilityState state, IFacilitySystem facilities)
        {
            storeItem=takeItem=null; feedback=null;
            _warehouse = state as WarehouseState;
            _facilities = facilities;
            EnsureBuilt();
            Subscribe();
            Refresh();
        }

        private void OnEnable()
        {
            if (_built) Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData == null || eventData.pointerDrag == null || (_facilities == null && storeItem == null))
                return;
            var handCard = eventData.pointerDrag.GetComponent<HandCardView>();
            if (handCard == null || handCard.Card == null) return;

            string reason = storeItem != null ? storeItem(handCard.Card) :
                (_facilities.TryStore(CurrentCharacterId(), handCard.Card, out string why) ? null : why);
            if (reason != null)
            {
                feedback?.Invoke(reason);
                Debug.LogWarning($"[Facilities][Warehouse] 存入失败：{reason}");
                return;
            }

            if (_filter != Filter.All && _filter != FilterFor(handCard.Card.Kind))
                SetFilter(Filter.All);
            CardSfx.PlayDrop(handCard.Card.Data);
            Refresh();
        }

        /// <summary>把一张仓库卡拿到手上；成功返回 true。</summary>
        public bool TryTakeFromWarehouse(WarehouseCardView view)
        {
            if (view == null || view.Card == null || (_facilities == null && takeItem == null)) return false;

            string reason = takeItem != null ? takeItem(view.Card) :
                (_facilities.TryTake(CurrentCharacterId(), view.Card, out string why) ? null : why);
            if (reason != null)
            {
                feedback?.Invoke(reason);
                Debug.LogWarning($"[Facilities][Warehouse] 取牌失败：{reason}");
                return false;
            }

            CardInstance taken = view.Card;
            Refresh();
            RevealHandIfCollapsed();
            CardTaken?.Invoke(taken);
            return true;
        }

        public bool TryGetCardView(string cardId, out WarehouseCardView view)
        {
            view = null;
            if (string.IsNullOrEmpty(cardId)) return false;
            for (int i = 0; i < _cards.Count; i++)
            {
                var candidate = _cards[i];
                if (candidate == null || candidate.Card == null ||
                    candidate.Card.Data == null) continue;
                if (candidate.Card.Data.Id != cardId) continue;
                view = candidate;
                return true;
            }
            return false;
        }

        public void ShowAllCards()
        {
            SetFilter(Filter.All);
        }

        /// <summary>拿到牌后，如果手牌区是收起的，自动展开，玩家才看得见牌去哪了。</summary>
        private void RevealHandIfCollapsed()
        {
            if (_handToggle == null) _handToggle = FindObjectOfType<HandPanelToggleView>(true);
            if (_handToggle != null && !_handToggle.IsExpanded) _handToggle.Expand();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            var bg = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.001f);
            bg.raycastTarget = true;

            BuildTabs(rect);
            BuildScroll(rect);
            BuildDragLayer(rect);
            BindHandDropTarget();
        }

        private void BuildTabs(RectTransform root)
        {
            var bar = NewRect("TabBar", root);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(0f, TabHeight);
            bar.anchoredPosition = Vector2.zero;

            _allTab = CreateTab(bar, "All", 0f, () => SetFilter(Filter.All));
            _itemTab = CreateTab(bar, "Item", 122f, () => SetFilter(Filter.Item));
            _equipmentTab = CreateTab(bar, "Equipment", 244f, () => SetFilter(Filter.Equipment));
        }

        private TabView CreateTab(RectTransform parent, string label, float x, UnityEngine.Events.UnityAction onClick)
        {
            var rt = NewRect("Tab_" + label, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(116f, 40f);

            var image = rt.gameObject.AddComponent<Image>();
            image.type = Image.Type.Sliced;
            image.color = _tabNormal;
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var textRt = NewRect("Label", rt);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = textRt.offsetMax = Vector2.zero;
            var text = textRt.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 20;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = label;
            text.raycastTarget = false;
            return new TabView { Button = button, Image = image, Label = text };
        }

        private void BuildScroll(RectTransform root)
        {
            var scrollGo = NewRect("ScrollView", root);
            scrollGo.anchorMin = Vector2.zero;
            scrollGo.anchorMax = Vector2.one;
            scrollGo.offsetMin = new Vector2(0f, 0f);
            scrollGo.offsetMax = new Vector2(-ScrollbarWidth, -TabHeight);

            var scrollBg = scrollGo.gameObject.AddComponent<Image>();
            scrollBg.color = new Color(0f, 0f, 0f, 0.001f);
            scrollBg.raycastTarget = true;

            var viewport = NewRect("Viewport", scrollGo);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(8f, 8f);
            viewport.offsetMax = new Vector2(-8f, -8f);
            var viewportMask = viewport.gameObject.AddComponent<RectMask2D>();
            viewportMask.padding = Vector4.zero;
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.001f);
            viewportImage.raycastTarget = true;

            _content = NewRect("Content", viewport);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(0f, CardHeight);

            var grid = _content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CardWidth, CardHeight);
            grid.spacing = new Vector2(Gap, Gap);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.UpperLeft;

            var fitter = _content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollbarGo = NewRect("Scrollbar", root);
            scrollbarGo.anchorMin = new Vector2(1f, 0f);
            scrollbarGo.anchorMax = new Vector2(1f, 1f);
            scrollbarGo.pivot = new Vector2(1f, 0.5f);
            scrollbarGo.offsetMin = new Vector2(-ScrollbarWidth, 0f);
            scrollbarGo.offsetMax = new Vector2(0f, -TabHeight);
            var scrollbarBg = scrollbarGo.gameObject.AddComponent<Image>();
            if (_scrollTrackSprite != null)
            {
                scrollbarBg.sprite = _scrollTrackSprite;
                scrollbarBg.type = Image.Type.Sliced;
                scrollbarBg.color = Color.white;
            }
            else
            {
                scrollbarBg.color = new Color(0.10f, 0.11f, 0.13f, 0.9f);
            }

            var handle = NewRect("Handle", scrollbarGo);
            handle.anchorMin = new Vector2(0f, 0f);
            handle.anchorMax = new Vector2(1f, 1f);
            handle.offsetMin = new Vector2(3f, 3f);
            handle.offsetMax = new Vector2(-3f, -3f);
            var handleImage = handle.gameObject.AddComponent<Image>();
            if (_scrollHandleSprite != null)
            {
                handleImage.sprite = _scrollHandleSprite;
                handleImage.type = Image.Type.Sliced;
                handleImage.color = Color.white;
            }
            else
            {
                handleImage.color = new Color(0.55f, 0.60f, 0.62f, 0.95f);
            }

            var scrollbar = scrollbarGo.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            _scrollRect = scrollGo.gameObject.AddComponent<ScrollRect>();
            _scrollRect.viewport = viewport;
            _scrollRect.content = _content;
            _scrollRect.vertical = true;
            _scrollRect.horizontal = false;
            _scrollRect.verticalScrollbar = scrollbar;
            _scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.scrollSensitivity = 30f;

            _emptyLabel = NewText("Empty", root, "仓库是空的", 22,
                new Color(0.75f, 0.77f, 0.80f, 1f), TextAnchor.MiddleCenter);
            _emptyLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            _emptyLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            _emptyLabel.rectTransform.offsetMin = new Vector2(0f, 0f);
            _emptyLabel.rectTransform.offsetMax = new Vector2(0f, -TabHeight);

            // 空仓插图：有贴图才建，放在文字上方
            if (_emptySprite != null)
            {
                _emptyImage = NewRect("EmptyArt", root).gameObject.AddComponent<Image>();
                _emptyImage.sprite = _emptySprite;
                _emptyImage.color = Color.white;
                _emptyImage.raycastTarget = false;
                var artRt = (RectTransform)_emptyImage.transform;
                artRt.anchorMin = artRt.anchorMax = new Vector2(0.5f, 0.5f);
                artRt.pivot = new Vector2(0.5f, 0.5f);
                artRt.anchoredPosition = new Vector2(0f, 40f);
                artRt.sizeDelta = new Vector2(256f, 256f);
                _emptyImage.gameObject.SetActive(false);
            }
        }

        private void BuildDragLayer(RectTransform root)
        {
            var layer = NewRect("WarehouseDragLayer", root);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            var canvas = layer.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = UISortingOrder.DragLayer;
            layer.gameObject.AddComponent<GraphicRaycaster>();
            _dragLayer = layer;
        }

        private void BindHandDropTarget()
        {
            var hud = HandCardHud.Instance != null ? HandCardHud.Instance : FindObjectOfType<HandCardHud>();
            if (hud == null || hud.Panel == null)
            {
                Debug.LogWarning("[Facilities][Warehouse] 找不到手牌区，仓库牌无法拖回手牌。");
                return;
            }

            var panel = hud.Panel;
            if (panel.GetComponent<Graphic>() == null)
            {
                var image = panel.gameObject.AddComponent<Image>();
                image.color = new Color(0f, 0f, 0f, 0.001f);
                image.raycastTarget = true;
            }

            var target = panel.GetComponent<WarehouseHandDropTarget>();
            if (target == null) target = panel.gameObject.AddComponent<WarehouseHandDropTarget>();
            target.Bind(this);
        }

        private void SetFilter(Filter filter)
        {
            _filter = filter;
            UpdateTabVisual();
            Refresh();
        }

        private void UpdateTabVisual()
        {
            SetTabVisual(_allTab, _filter == Filter.All);
            SetTabVisual(_itemTab, _filter == Filter.Item);
            SetTabVisual(_equipmentTab, _filter == Filter.Equipment);
        }

        private void SetTabVisual(TabView tab, bool active)
        {
            if (tab == null || tab.Image == null) return;

            Sprite sprite = active ? _tabActiveSprite : _tabNormalSprite;
            if (sprite != null)
            {
                tab.Image.sprite = sprite;
                tab.Image.type = Image.Type.Sliced;
                tab.Image.color = Color.white;
            }
            else
            {
                tab.Image.color = active ? _tabActive : _tabNormal;
            }

            if (tab.Label != null)
                tab.Label.color = active ? new Color(0.14f, 0.15f, 0.17f, 1f) : Color.white;
        }

        private void Refresh()
        {
            if (!_built || _warehouse == null) return;

            ClearCards();
            int shown = 0;
            var cards = _warehouse.Cards;
            if (cards != null)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    CardInstance card = cards[i];
                    if (card == null || card.Data == null) continue;
                    if (_filter != Filter.All && FilterFor(card.Kind) != _filter) continue;
                    CreateCard(card);
                    shown++;
                }
            }

            if (_emptyLabel != null) _emptyLabel.gameObject.SetActive(shown == 0);
            if (_emptyImage != null) _emptyImage.gameObject.SetActive(shown == 0);
            UpdateTabVisual();
            if (_content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
        }

        private void CreateCard(CardInstance card)
        {
            var go = new GameObject("Card", typeof(RectTransform), typeof(CanvasGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_content, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.sizeDelta = new Vector2(CardWidth, CardHeight);
            var view = go.AddComponent<WarehouseCardView>();
            view.Configure(card, this, _dragLayer);
            _cards.Add(view);
        }

        private void ClearCards()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] != null) Destroy(_cards[i].gameObject);
            }
            _cards.Clear();
        }

        private void Subscribe()
        {
            if (_subscribed || _facilities == null) return;
            _facilities.Changed += OnFacilityChanged;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            if (_facilities != null) _facilities.Changed -= OnFacilityChanged;
            _subscribed = false;
        }

        private void OnFacilityChanged(FacilityState state)
        {
            if (state is WarehouseState) Refresh();
        }

        private static Filter FilterFor(CardKind kind)
        {
            return kind == CardKind.Equipment ? Filter.Equipment : Filter.Item;
        }

        private static string CurrentCharacterId()
        {
            var manager = GameManager.Instance;
            return manager != null && manager.State != null ? manager.State.ControlledCharacterId : null;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Text NewText(string name, Transform parent, string value, int size, Color color, TextAnchor anchor)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var text = rt.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            return text;
        }
    }
}
