// =============================================================================
// HandCardHud.cs - 手牌表现（挂在场景节点上，不再自己建 Canvas）
//
// ★ 2026-09-29 改造（计划：Assets/Scripts/UI/Plan/2026-09-29-HandCardHud-Host.md）：
//   - 不再全局 AutoBoot、不再 DontDestroyOnLoad：**场景里不放这个节点 = 该场景没有手牌 UI**；
//   - 不再按名字搜索场景容器：面板/卡牌容器/投放区/拖拽层全部走 [SerializeField] 显式引用；
//   - 运行时**只生成卡牌视图**，其余 UI（面板、投放区、拖拽层）都在 Editor 里摆好。
//
// 数据仍然只有一份（GameState.Cards.Hand，由持久的 HandCardSystem 维护），
// 所以切场景不会复制或清空手牌；想在新场景显示手牌，在那个场景里再放一份本节点即可。
//
// 节点结构（在 Editor 里摆）：
//   HandCardHud（本脚本；面板本体）
//     ├─ Cards      ← 卡牌视图的父节点（_cardRoot），布局组挂它
//     └─ DropZones  ← PLAY / DISCARD / EQUIP（各自 HandCardDropZone）
//   DragLayer       ← 挂在 Canvas 下、铺满全屏、Canvas 的最后一个子节点（_dragLayer）
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;

namespace Snowrail.Cards
{
    [DefaultExecutionOrder(-8000)]
    [DisallowMultipleComponent]
    public sealed class HandCardHud : MonoBehaviour
    {
        public static HandCardHud Instance { get; private set; }

        [Header("场景里的引用（Inspector 拖）")]
        [Tooltip("手牌面板 = 挂着本脚本的节点。留空 = 用自身。")]
        [SerializeField] private RectTransform _panel;
        [Tooltip("卡牌容器：卡牌视图的父节点（布局组挂它）。留空 = 用 _panel。")]
        [SerializeField] private RectTransform _cardRoot;
        [Tooltip("投放区（PLAY / DISCARD / EQUIP）。留空 = 拖拽时不会高亮，投放也不生效。")]
        [SerializeField] private HandCardDropZone[] _dropZones;
        [Tooltip("拖拽层：拖拽中的卡牌临时挂到这里。★ 必须是 Canvas 下铺满全屏的节点。")]
        [SerializeField] private RectTransform _dragLayer;

        [Tooltip("拖拽层的嵌套 Canvas 排序值。★ 要比牌桌窗口（EventPile 的 110）高，" +
                 "否则拖着牌经过牌桌时卡片会被面板盖住看不见。留 130。")]
        [SerializeField] private int _dragLayerSortingOrder = 130;

        private readonly List<HandCardView> _views = new List<HandCardView>();

        /// <summary>
        /// 临时不画的手牌（如已经摆到事件牌桌上）。
        /// ★ 只影响**画**，不动手牌数据 —— 手牌数量、横置、弃牌都跟这个无关。
        /// </summary>
        private readonly HashSet<CardInstance> _hiddenCards = new HashSet<CardInstance>();

        private IHandCardSystem _hand;
        private bool _isBound;
        private HandCardView _dragging;

        /// <summary>面板本体（_panel 没拖时 = 本节点）。</summary>
        public RectTransform Panel => _panel != null ? _panel : (RectTransform)transform;

        /// <summary>卡牌视图的父节点（_cardRoot 没拖时 = 面板自身）。</summary>
        public RectTransform CardRoot => _cardRoot != null ? _cardRoot : Panel;

        /// <summary>拖拽层；没拖时退化用卡牌容器（拖拽会被布局组拉回，但不会崩）。</summary>
        public RectTransform DragLayer => _dragLayer != null ? _dragLayer : CardRoot;

        private void Awake()
        {
            // 场景里只允许一份；第二份自己退场，避免两个 HUD 抢同一份手牌数据。
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"[Cards] 场景里已有 HandCardHud（{Instance.name}），本份 {name} 会被忽略。");
                Destroy(this);
                return;
            }

            Instance = this;

            if (_panel == null) _panel = (RectTransform)transform;
            if (_cardRoot == null) _cardRoot = _panel;

            ConfigureCardLayout(_cardRoot);   // 卡牌容器缺布局组就补一个；场景里配好的不动

            if (_dragLayer == null)
                Debug.LogWarning("[Cards] _dragLayer 没拖：拖拽中的卡牌会留在卡牌容器里，可能被布局组拉回原位。");
            else
                EnsureDragLayerOnTop();
            if (_dropZones == null || _dropZones.Length == 0)
                Debug.LogWarning("[Cards] _dropZones 没拖：拖拽时不会高亮，也不能投放（PLAY/DISCARD/EQUIP 失效）。");
        }

        /// <summary>
        /// ★ 2026-10-21：把拖拽层抬到所有 UI 之上（嵌套 Canvas + overrideSorting）。
        /// 为什么：牌桌窗口的 Canvas 是 110，手牌 HUD 在 InteriorUI 的 100 —— 不抬的话，
        /// 拖着牌经过牌桌区域时卡片会被面板盖住，玩家看不见自己手里那张。
        /// 只影响 DragLayer 里的东西（= 正在拖的那张卡），不动其他 UI。
        /// </summary>
        private void EnsureDragLayerOnTop()
        {
            var canvas = _dragLayer.GetComponent<Canvas>();
            if (canvas == null) canvas = _dragLayer.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;          // 脱离父 Canvas 的排序，用自己的 sortingOrder
            canvas.sortingOrder = _dragLayerSortingOrder;
        }

        private void Start() => Refresh();

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // HandCardSystem 在某些启动顺序下会比 HUD 晚一帧注册；只在未绑定时重试。
            if (!_isBound) RebindHand();
        }

        private void OnEnable() => SubscribeDropZones(true);

        private void OnDisable() => SubscribeDropZones(false);

        /// <summary>投放区的 DropRequested 只在这里订阅/退订（场景里它们的引用是固定的）。</summary>
        private void SubscribeDropZones(bool subscribe)
        {
            if (_dropZones == null) return;

            for (int i = 0; i < _dropZones.Length; i++)
            {
                var zone = _dropZones[i];
                if (zone == null) continue;

                if (subscribe) zone.DropRequested += OnDropRequested;
                else zone.DropRequested -= OnDropRequested;
            }
        }

        /// <summary>手牌数据变了 / 场景就绪：重画手牌。外部也可以手动调。</summary>
        public void Refresh()
        {
            // 场景里多放的那份在 Awake 里已经决定退场（Destroy(this) 是帧末生效），
            // 这一步防止它在本帧的 Start() 里再画一套牌出来。
            if (Instance != this) return;

            RebindHand();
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

        /// <summary>
        /// 卡牌容器上得有布局组才能排牌。★ 场景里已经配好的布局组**一律不动它**（间距/内边距由美术定），
        /// 只有代码新建时才写一套默认值。占位子节点 Hint 已废弃，不用再管。
        /// </summary>
        private void ConfigureCardLayout(RectTransform panel)
        {
            if (panel == null) return;
            if (panel.GetComponent<HorizontalLayoutGroup>() != null) return;

            var layout = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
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
            var root = CardRoot;
            if (root == null || _hand == null) return;
            ClearViews();

            var cards = _hand.Hand;
            PruneHidden(cards);
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null || card.Data == null) continue;
                if (_hiddenCards.Contains(card)) continue;   // 已摆到牌桌上 ⇒ 不画
                var view = CreateCardView(card, root);
                _views.Add(view);
            }
        }

        /// <summary>
        /// 临时把某张牌从手牌区拿掉 / 放回去（例如摆到事件牌桌上）。
        /// ★ 不动手牌数据；牌被真消耗掉后这层隐藏会自动失效（<see cref="PruneHidden"/>）。
        /// </summary>
        public void SetCardHidden(CardInstance card, bool hidden)
        {
            if (card == null) return;

            bool changed = hidden ? _hiddenCards.Add(card) : _hiddenCards.Remove(card);
            if (changed) RefreshCards();
        }

        /// <summary>手牌里已经没有的隐藏项要扔掉，否则牌被消耗后“隐藏”会一直挂着。</summary>
        private void PruneHidden(IReadOnlyList<CardInstance> cards)
        {
            if (_hiddenCards.Count == 0) return;

            _hiddenCards.RemoveWhere(card => card == null || cards == null || !ContainsReference(cards, card));
        }

        private static bool ContainsReference(IReadOnlyList<CardInstance> cards, CardInstance target)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (ReferenceEquals(cards[i], target)) return true;
            }
            return false;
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
            // 两条路都走"实物重载"：TryPlay(string) 是按图纸 id 找第一张可用的，
            // 同图纸有多张时会打错牌（玩家点的是右边那张、横置的却是左边那张）。
            bool ok = system != null
                ? system.TryPlayInstance(card)
                : (_hand != null && _hand.TryPlayInstance(card));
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
            var layer = DragLayer;
            if (view == null || layer == null) return;

            _dragging = view;
            view.transform.SetParent(layer, true);
            view.transform.SetAsLastSibling();
            view.SetDraggingVisual();
            layer.SetAsLastSibling();

            // ★ 必须判空：场景里可能忘了拖 _dropZones，没判会在拖第一张牌时 NRE
            if (_dropZones != null)
            {
                for (int i = 0; i < _dropZones.Length; i++)
                    if (_dropZones[i] != null) _dropZones[i].SetHovered(false);
            }

            OnCardDragged(view, eventData);
        }

        private void OnCardDragged(HandCardView view, PointerEventData eventData)
        {
            var layer = DragLayer;
            if (view == null || !view.IsDragging || eventData == null || layer == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                layer, eventData.position, eventData.pressEventCamera, out var localPoint);
            view.Rect.localPosition = localPoint;
        }

        private void OnCardEndDrag(HandCardView view, PointerEventData eventData)
        {
            if (view == null) return;
            view.RestoreDragVisual();
            if (_dragging == view) _dragging = null;

            // DropZone 先处理投放，成功时 RefreshCards 会销毁旧视图；只有仍存在时才回原位。
            var layer = DragLayer;
            if (view != null && view.gameObject != null && layer != null &&
                view.transform.parent == layer)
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
