// =============================================================================
// HandCardHud.cs - 跨场景手牌表现
//
// 自动创建一个持久 Canvas。若当前场景已有 UI/Interior 的 HandPanel，则复用它；
// 否则在自己的 Canvas 中创建面板。因此同一份 GameState.Cards.Hand 会在主场景、
// 剖面和探险场景持续显示，场景切换不会复制或清空数据。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Snowrail.Core;

namespace Snowrail.Cards
{
    [DefaultExecutionOrder(-8000)]
    [DisallowMultipleComponent]
    public sealed class HandCardHud : MonoBehaviour
    {
        public static HandCardHud Instance { get; private set; }

        private Canvas _canvas;
        private RectTransform _persistentPanel;
        private RectTransform _activePanel;
        private RectTransform _dragLayer;
        private HandCardDropZone[] _dropZones;
        private readonly List<HandCardView> _views = new List<HandCardView>();
        private IHandCardSystem _hand;
        private bool _isBound;
        private HandCardView _dragging;

        public RectTransform DragLayer => _dragLayer != null ? _dragLayer : _canvas.transform as RectTransform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("[HandCardHud]");
            go.AddComponent<HandCardHud>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildCanvas();
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameEvents.SceneChanged += OnGameSceneChanged;
        }

        private void Start() => RebindAndRefresh();

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameEvents.SceneChanged -= OnGameSceneChanged;
            if (_dropZones != null)
            {
                for (int i = 0; i < _dropZones.Length; i++)
                    if (_dropZones[i] != null) _dropZones[i].DropRequested -= OnDropRequested;
            }
            UnbindHand();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // HandCardSystem 在某些启动顺序下会比 HUD 晚一帧注册；只在未绑定时重试。
            if (!_isBound) RebindHand();
        }

        private void BuildCanvas()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 500;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            _dragLayer = CreateRect("DragLayer", (RectTransform)transform, Vector2.zero, Vector2.one,
                                    Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            _dragLayer.SetAsLastSibling();
            _persistentPanel = CreatePanel("HandPanel_Runtime", (RectTransform)transform,
                                           new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                                           new Vector2(0.5f, 0f), new Vector2(0f, 28f),
                                           new Vector2(1420f, 250f), new Color(0.02f, 0.04f, 0.07f, 0.88f));
            ConfigureCardLayout(_persistentPanel);
            BuildDropZones();
            _dragLayer.SetAsLastSibling();
        }

        private void BuildDropZones()
        {
            var root = CreateRect("HandDropZones", (RectTransform)transform,
                                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                                  new Vector2(0.5f, 1f), new Vector2(0f, -36f),
                                  new Vector2(720f, 74f), Vector2.zero);
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;

            _dropZones = new HandCardDropZone[3];
            CreateDropZone(root, 0, "PLAY CARD", HandCardDropAction.Play,
                           new Color(0.12f, 0.34f, 0.55f, 0.95f), new Color(0.22f, 0.56f, 0.84f, 1f));
            CreateDropZone(root, 1, "DISCARD", HandCardDropAction.Discard,
                           new Color(0.38f, 0.18f, 0.2f, 0.95f), new Color(0.7f, 0.28f, 0.3f, 1f));
            CreateDropZone(root, 2, "EQUIP", HandCardDropAction.Equip,
                           new Color(0.28f, 0.3f, 0.16f, 0.95f), new Color(0.55f, 0.62f, 0.25f, 1f));
        }

        private void CreateDropZone(RectTransform parent, int index, string label,
                                    HandCardDropAction action, Color normal, Color hover)
        {
            var rect = CreateRect(label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                   new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 64f), Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = normal;
            image.raycastTarget = true;
            var zone = rect.gameObject.AddComponent<HandCardDropZone>();
            zone.Configure(action, normal, hover);
            zone.DropRequested += OnDropRequested;
            AddLabel(rect, label, 18, Color.white);
            _dropZones[index] = zone;
        }

        private void RebindAndRefresh()
        {
            RebindHand();
            RebindPanel();
            RefreshCards();
        }

        private void RebindHand()
        {
            var next = Services.Hand;
            if (ReferenceEquals(next, _hand) && _isBound) return;
            UnbindHand();
            _hand = next;
            if (_hand == null) return;
            _hand.OnHandChanged += RefreshCards;
            _isBound = true;
        }

        private void UnbindHand()
        {
            if (_hand != null) _hand.OnHandChanged -= RefreshCards;
            _hand = null;
            _isBound = false;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RebindAndRefresh();
        private void OnGameSceneChanged(GameSceneId from, GameSceneId to) => RebindAndRefresh();

        private void RebindPanel()
        {
            RectTransform scenePanel = FindSceneHandPanel();
            var next = scenePanel != null ? scenePanel : _persistentPanel;
            if (next == _activePanel) return;

            ClearViews();
            _activePanel = next;
            if (_activePanel == null) return;
            _activePanel.gameObject.SetActive(true);
            ConfigureCardLayout(_activePanel);

            var hint = _activePanel.Find("Hint");
            if (hint != null) hint.gameObject.SetActive(false);
            _persistentPanel.gameObject.SetActive(_activePanel == _persistentPanel);
        }

        private RectTransform FindSceneHandPanel()
        {
            var all = FindObjectsOfType<RectTransform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var candidate = all[i];
                if (candidate == null || candidate == _persistentPanel || candidate.name != "HandPanel") continue;
                if (candidate.gameObject.scene.IsValid() && candidate.gameObject.scene != gameObject.scene)
                    return candidate;
            }
            return null;
        }

        private void ConfigureCardLayout(RectTransform panel)
        {
            var layout = panel.GetComponent<HorizontalLayoutGroup>();
            if (layout == null) layout = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 18f;
            layout.padding = new RectOffset(24, 24, 18, 18);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }

        private void RefreshCards()
        {
            if (_activePanel == null) RebindPanel();
            if (_activePanel == null || _hand == null) return;
            ClearViews();

            var cards = _hand.Hand;
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null || card.Data == null) continue;
                var view = CreateCardView(card, _activePanel);
                _views.Add(view);
            }
        }

        private HandCardView CreateCardView(CardInstance card, Transform parent)
        {
            var go = new GameObject("Card_" + card.Id, typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(180f, 214f);
            var layout = go.GetComponent<LayoutElement>();
            layout.preferredWidth = 180f;
            layout.preferredHeight = 214f;
            layout.minWidth = 180f;
            layout.minHeight = 214f;

            var view = go.AddComponent<HandCardView>();
            view.Configure(card, CardColor(card));
            SubscribeToView(view);

            if (card.Data.Icon != null)
            {
                var icon = CreateRect("Icon", rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                                      new Vector2(0.5f, 0.5f), new Vector2(0f, 28f), new Vector2(92f, 92f), Vector2.zero);
                var image = icon.gameObject.AddComponent<Image>();
                image.sprite = card.Data.Icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }

            AddLabel(rect, string.IsNullOrEmpty(card.DisplayName) ? card.Id : card.DisplayName,
                     20, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                     new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(160f, 42f));
            string body = card.Data.Description;
            if (card.Data.Cost != 0 || card.Data.Value != 0)
                body += $"\nCost {card.Data.Cost}  Value {card.Data.Value}";
            var text = AddLabel(rect, body, 13, new Color(0.86f, 0.9f, 0.95f, 1f),
                                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                                new Vector2(0f, 16f), new Vector2(158f, 70f));
            text.alignment = TextAnchor.UpperCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;

            if (card.IsTapped)
            {
                var tapped = go.GetComponent<Image>().color;
                tapped.a = 0.58f;
                go.GetComponent<Image>().color = tapped;
            }
            return view;
        }

        public void PlayCard(CardInstance card)
        {
            var system = HandCardSystem.Instance;
            bool ok = system != null ? system.TryPlayInstance(card) : (_hand != null && _hand.TryPlay(card != null ? card.Id : null));
            if (ok) Debug.Log($"[Cards] 打出手牌：{card.DisplayName}（已横置，仍在手牌）");
        }

        private void SubscribeToView(HandCardView view)
        {
            if (view == null) return;
            view.PointerEntered += OnCardPointerEntered;
            view.PointerExited += OnCardPointerExited;
            view.PointerClicked += OnCardPointerClicked;
            view.BeginDragRequested += OnCardBeginDrag;
            view.Dragged += OnCardDragged;
            view.EndDragRequested += OnCardEndDrag;
        }

        private void UnsubscribeFromView(HandCardView view)
        {
            if (view == null) return;
            view.PointerEntered -= OnCardPointerEntered;
            view.PointerExited -= OnCardPointerExited;
            view.PointerClicked -= OnCardPointerClicked;
            view.BeginDragRequested -= OnCardBeginDrag;
            view.Dragged -= OnCardDragged;
            view.EndDragRequested -= OnCardEndDrag;
        }

        private void OnCardPointerEntered(HandCardView view, PointerEventData eventData)
        {
            view?.SetHoverVisual(true);
            if (view != null) view.transform.SetAsLastSibling();
        }

        private void OnCardPointerExited(HandCardView view, PointerEventData eventData)
        {
            view?.SetHoverVisual(false);
        }

        private void OnCardPointerClicked(HandCardView view, PointerEventData eventData)
        {
            if (view != null) PlayCard(view.Card);
        }

        private void OnCardBeginDrag(HandCardView view, PointerEventData eventData)
        {
            if (view == null || _dragLayer == null) return;
            _dragging = view;
            view.transform.SetParent(_dragLayer, true);
            view.transform.SetAsLastSibling();
            view.SetDraggingVisual();
            _dragLayer.SetAsLastSibling();
            for (int i = 0; i < _dropZones.Length; i++)
                if (_dropZones[i] != null) _dropZones[i].SetHovered(false);
            OnCardDragged(view, eventData);
        }

        private void OnCardDragged(HandCardView view, PointerEventData eventData)
        {
            if (view == null || !view.IsDragging || eventData == null || _dragLayer == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                _dragLayer, eventData.position, eventData.pressEventCamera, out var localPoint);
            view.Rect.localPosition = localPoint;
        }

        private void OnCardEndDrag(HandCardView view, PointerEventData eventData)
        {
            if (view == null) return;
            view.RestoreDragVisual();
            if (_dragging == view) _dragging = null;

            // DropZone 先处理投放，成功时 RefreshCards 会销毁旧视图；只有仍存在时才回原位。
            if (view != null && view.gameObject != null && _dragLayer != null &&
                view.transform.parent == _dragLayer)
                view.RestoreOriginalParent();
        }

        private void OnDropRequested(HandCardView view, HandCardDropAction action,
                                     PointerEventData eventData)
        {
            HandleDrop(view, action);
        }

        public void HandleDrop(HandCardView view, HandCardDropAction action)
        {
            if (view == null || view.Card == null) return;
            bool accepted = false;
            var system = HandCardSystem.Instance;
            if (system == null) return;

            switch (action)
            {
                case HandCardDropAction.Play:
                    accepted = system.TryPlayInstance(view.Card);
                    break;
                case HandCardDropAction.Discard:
                    accepted = system.DiscardInstance(view.Card);
                    break;
                case HandCardDropAction.Equip:
                    accepted = system.MoveToBackpack(view.Card, ResolveCharacterId());
                    break;
            }

            if (accepted) RefreshCards();
        }

        private string ResolveCharacterId()
        {
            var state = GameManager.Instance != null ? GameManager.Instance.State : null;
            return state != null ? state.ControlledCharacterId : null;
        }

        private void ClearViews()
        {
            for (int i = 0; i < _views.Count; i++)
            {
                var view = _views[i];
                if (view == null) continue;
                UnsubscribeFromView(view);
                Destroy(view.gameObject);
            }
            _views.Clear();
        }

        private static Color CardColor(CardInstance card)
        {
            switch (card.Kind)
            {
                case CardKind.Action: return new Color(0.15f, 0.28f, 0.48f, 0.98f);
                case CardKind.Equipment: return new Color(0.34f, 0.3f, 0.12f, 0.98f);
                case CardKind.Combat: return new Color(0.46f, 0.18f, 0.18f, 0.98f);
                case CardKind.Effect: return new Color(0.25f, 0.18f, 0.4f, 0.98f);
                default: return new Color(0.14f, 0.35f, 0.28f, 0.98f);
            }
        }

        private static RectTransform CreatePanel(string name, RectTransform parent, Vector2 anchorMin,
                                                  Vector2 anchorMax, Vector2 pivot, Vector2 position,
                                                  Vector2 size, Color color)
        {
            var rect = CreateRect(name, parent, anchorMin, anchorMax, pivot, position, size, Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return rect;
        }

        private static RectTransform CreateRect(string name, RectTransform parent, Vector2 anchorMin,
                                                Vector2 anchorMax, Vector2 pivot, Vector2 position,
                                                Vector2 size, Vector2 unused)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Text AddLabel(RectTransform parent, string value, int fontSize, Color color,
                                     Vector2 anchorMin = default(Vector2), Vector2 anchorMax = default(Vector2),
                                     Vector2 pivot = default(Vector2), Vector2 position = default(Vector2),
                                     Vector2 size = default(Vector2))
        {
            // default(Vector2) 只能作为“未传入”的标记；标题和正文都会显式传参。
            if (anchorMin == Vector2.zero && anchorMax == Vector2.zero)
            {
                anchorMin = new Vector2(0.5f, 0.5f);
                anchorMax = new Vector2(0.5f, 0.5f);
                pivot = new Vector2(0.5f, 0.5f);
                size = new Vector2(160f, 42f);
            }
            var rect = CreateRect("Label", parent, anchorMin, anchorMax, pivot, position, size, Vector2.zero);
            var text = rect.gameObject.AddComponent<Text>();
            text.text = value ?? string.Empty;
            // Unity 2022.3 的内置 UI 字体已更名；Arial.ttf 会抛异常并中断 HUD 初始化。
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }
    }
}
