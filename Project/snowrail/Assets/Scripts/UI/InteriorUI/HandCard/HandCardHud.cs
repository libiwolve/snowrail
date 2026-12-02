// =============================================================================
// HandCardHud.cs - 手牌表现（挂在场景节点上，不再自己建 Canvas）
//
// ★ 2026-09-29 改造（计划：Assets/Scripts/UI/Plan/2026-09-29-HandCardHud-Host.md）：
//   - 不再全局 AutoBoot、不再 DontDestroyOnLoad：**场景里不放这个节点 = 该场景没有手牌 UI**；
//   - 不再按名字搜索场景容器：面板/卡牌容器/投放区/拖拽层全部走 [SerializeField] 显式引用；
//   - 运行时**只生成卡牌视图**，其余 UI（面板、投放区、拖拽层）都在 Editor 里摆好。
//
// 数据仍然只有一份（CharacterState.Cards.Hand，由持久的 HandCardSystem 维护），
// 所以切场景不会复制或清空手牌；想在新场景显示手牌，在那个场景里再放一份本节点即可。
//
// 节点结构（在 Editor 里摆）：
//   HandCardHud（本脚本；面板本体）
//     ├─ Cards      ← 卡牌视图的父节点（_cardRoot），布局组挂它
//     └─ DropZones  ← PLAY / DISCARD / EQUIP（各自 HandCardDropZone）
//   DragLayer       ← 挂在 Canvas 下、铺满全屏、Canvas 的最后一个子节点（_dragLayer）
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.Cards;

namespace Snowrail.UI
{
    [DefaultExecutionOrder(-8000)]
    [DisallowMultipleComponent]
    public sealed class HandCardHud : MonoBehaviour, IScrollHandler
    {
        public static HandCardHud Instance { get; private set; }
        public event Action<CardInstance> ContainerOpened;
        public event Action<CardInstance> ReadingOpened;
        public event Action<HandCardView> CardShown;
        public event Action<CardInstance, CardInstance> HandUseSucceeded;
        public event Action<bool> StackingChanged;
        public event Action HandScrolled;
        public event Action<HandScrollZone> ScrollZoneHovered;

        [Header("场景里的引用（Inspector 拖）")]
        [Tooltip("手牌面板 = 挂着本脚本的节点。留空 = 用自身。")]
        [SerializeField] private RectTransform _panel;
        [Tooltip("卡牌容器：卡牌视图的父节点（布局组挂它）。留空 = 用 _panel。")]
        [SerializeField] private RectTransform _cardRoot;
        [Tooltip("投放区（PLAY / DISCARD / EQUIP）。留空 = 拖拽时不会高亮，投放也不生效。")]
        [SerializeField] private HandCardDropZone[] _dropZones;
        [Tooltip("拖拽层：拖拽中的卡牌临时挂到这里。★ 必须是 Canvas 下铺满全屏的节点。")]
        [SerializeField] private RectTransform _dragLayer;
        private RectTransform _resolvedDragLayer;

        [Tooltip("拖拽层的嵌套 Canvas 排序值。★ 要比牌桌窗口（UISortingOrder.EventUI）高，" +
                 "否则拖着牌经过牌桌时卡片会被面板盖住看不见。默认 UISortingOrder.DragLayer(130)。")]
        [SerializeField] private int _dragLayerSortingOrder = UISortingOrder.DragLayer;

        [Header("手牌布局（设计：Docs/CleverXiaobai/设计-手牌区布局-2026-11-13.md）")]
        [Tooltip("布局参数资产（Assets/Settings/Cards/HandCardLayoutSettings.asset）。留空 = 默认参数、不能卷动。")]
        [SerializeField] private HandCardLayoutSettings _layoutSettings;
        [Tooltip("左卷动感应区（放在显示区左侧外，约 2×peek + 外扩）。留空 = 不能往左卷。")]
        [SerializeField] private HandScrollZone _scrollLeft;
        [Tooltip("右卷动感应区。留空 = 不能往右卷。")]
        [SerializeField] private HandScrollZone _scrollRight;
        [Tooltip("算显示区容量用的宽度；留空 = CardRoot。")]
        [SerializeField] private RectTransform _viewport;

        private readonly List<HandCardView> _views = new List<HandCardView>();

        /// <summary>
        /// <summary>—— 已移除 ——
        /// 曾经有个 <c>CardFilter</c> 钩子给事件牌桌"隐藏已摆上桌的牌"。
        /// 现在牌拖上桌时**真的**从手牌分区挪到 <c>CardZone.Pickable</c>，
        /// 手牌本来就看不见它，不再需要过滤器。
        /// </summary>

        private IHandCardSystem _hand;
        private bool _isBound;
        private HandCardView _dragging;
        private bool _droppedThisDrag;
        private HandCardView _hovered;
        private Text _actionFeedback;
        private float _feedbackUntil;

        /// <summary>
        /// 三个投放区当前是否显示。★ 预置 true：预制体里它们本来就是常显的，
        /// 第一次 Update 对账时必须先把它们收起来（否则 Start 没跑到就永远亮着）。
        /// </summary>
        private bool _dropZonesShown = true;

        // ---- 表现层分工 ----
        // 布局（算槽位 + 写 RectTransform + 摆感应区）→ HandCardLayoutView
        // 3D 卡（渲染层 + 模型）→ HandCardModelPresenter
        private HandCardLayoutView _layoutView;
        private readonly HandCardModelPresenter _modelPresenter = new HandCardModelPresenter();
        private bool _wasStacked;
        private bool _scrollZonesHooked;

        // ---- 3D 化（见 UI/Plan/2026-11-06-手牌3D化设计.md）----
        // 每张手牌 = 透明 UI 代理（管点击/拖拽）+ 一个 3D 卡实例（管好看）
        internal static readonly Color Transparent = new Color(0f, 0f, 0f, 0f);
        internal const float CardWidth = 224f;    // 与事件卡同尺寸（EventPileView.CardSize 也是 224×300）
        internal const float CardHeight = 300f;

        public bool IsStacked =>
            _layoutView != null &&
            _layoutView.Window != null &&
            _layoutView.Window.MaxFirst > 0;

        /// <summary>面板本体（_panel 没拖时 = 本节点）。</summary>
        public RectTransform Panel => _panel != null ? _panel : (RectTransform)transform;

        /// <summary>卡牌视图的父节点（_cardRoot 没拖时 = 面板自身）。</summary>
        public RectTransform CardRoot => _cardRoot != null ? _cardRoot : Panel;
        public HandScrollZone ScrollLeftZone => _scrollLeft;
        public HandScrollZone ScrollRightZone => _scrollRight;

        /// <summary>拖拽层；没拖时退化用卡牌容器（拖拽会被布局组拉回，但不会崩）。</summary>
        public RectTransform DragLayer
        {
            get
            {
                if (_dragLayer != null) return _dragLayer;
                if (_resolvedDragLayer != null) return _resolvedDragLayer;

                var service = GetComponentInParent<CardDragLayer>(true);
                if (service != null) _resolvedDragLayer = service.Layer;
                return _resolvedDragLayer != null ? _resolvedDragLayer : CardRoot;
            }
        }

        /// <summary>诊断用：当前手牌的渲染层（见 Card 3D：④ 渲染层诊断）。</summary>
        public CardStageRenderer Stage => _modelPresenter.Stage;

        /// <summary>诊断用：布局视图是否已接线。</summary>
        public bool HasLayout => _layoutView != null && _layoutView.Configured;

        /// <summary>现在有没有卡牌正在被拖动（拖牌时不该让面板收起来，否则投放区会跟着跑）。</summary>
        public bool IsDragging => _dragging != null;

        /// <summary>诊断用：布局跑过多少帧（0 = Update 没跑到布局）。</summary>
        public int LayoutTicks => _layoutView != null ? _layoutView.LayoutTicks : 0;

        public void OnScroll(PointerEventData eventData)
        {
            if (eventData == null || _dragging || !isActiveAndEnabled) return;
            var toggle = FindObjectOfType<HandPanelToggleView>();
            if (toggle && !toggle.IsExpanded) return;
            float delta = Mathf.Abs(eventData.scrollDelta.x) > Mathf.Abs(eventData.scrollDelta.y)
                ? eventData.scrollDelta.x : -eventData.scrollDelta.y;
            if (Mathf.Abs(delta) < .001f) return;
            _layoutView?.ScrollWheel(delta);
            HandScrolled?.Invoke();
            eventData.Use();
        }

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

            // 布局交给 HandCardLayoutView：禁用旧布局组、读配置、订阅感应区
            _layoutView = new HandCardLayoutView();
            _layoutView.Configure(_layoutSettings, CardRoot, _viewport, _scrollLeft, _scrollRight);

            if (DragLayer == null || DragLayer == CardRoot)
                Debug.LogWarning("[Cards] 找不到拖拽层：拖拽中的卡牌会留在卡牌容器里，可能被布局组拉回原位。");
            else
                EnsureDragLayerOnTop();
            if (_dropZones == null || _dropZones.Length == 0)
                Debug.LogWarning("[Cards] _dropZones 没拖：拖拽时不会高亮，也不能投放（PLAY/DISCARD/EQUIP 失效）。");

            EnsureStage();
        }

        /// <summary>
        /// 建一块手牌专属的渲染层：正交相机 → RT → 透明 RawImage。
        /// ★ RawImage 挂在 Canvas 根下（不是 _cardRoot）：布局组会把它当成一张卡排进去。
        /// </summary>
        private void EnsureStage()
        {
            var canvas = GetComponentInParent<Canvas>();
            var surfaceParent = canvas != null ? canvas.transform as RectTransform : null;
            if (surfaceParent == null)
            {
                Debug.LogError("[Cards] 找不到父 Canvas，3D 卡无处可贴。");
                return;
            }

            _modelPresenter.EnsureStage(surfaceParent);
        }

        /// <summary>
        /// ★ 2026-10-21：把拖拽层抬到所有 UI 之上（嵌套 Canvas + overrideSorting）。
        /// 为什么：牌桌窗口的 Canvas 是 110，手牌 HUD 在 InteriorUI 的 100 —— 不抬的话，
        /// 拖着牌经过牌桌区域时卡片会被面板盖住，玩家看不见自己手里那张。
        /// 只影响 DragLayer 里的东西（= 正在拖的那张卡），不动其他 UI。
        /// </summary>
        private void EnsureDragLayerOnTop()
        {
            RectTransform layer = DragLayer;
            if (layer == null) return;
            var canvas = layer.GetComponent<Canvas>();
            if (canvas == null) canvas = layer.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;          // 脱离父 Canvas 的排序，用自己的 sortingOrder
            canvas.sortingOrder = _dragLayerSortingOrder;
        }

        private void Start()
        {
            // ★ 顺序很重要：先收投放区，再刷手牌。
            //   以前是「先 Refresh 再收」，Refresh 里任何一次异常都会把收的动作跳过，
            //   三个投放区就会一直挂在屏幕上。
            SetDropZonesVisible(false);
            _dropZonesShown = false;

            Refresh();
        }

        private void Update()
        {
            if (Instance != this) return;
            if (_actionFeedback && Time.unscaledTime > _feedbackUntil) _actionFeedback.transform.parent.gameObject.SetActive(false);
            if (!GetComponent<HandCapacityView>()) gameObject.AddComponent<HandCapacityView>();

            // HandCardSystem 在某些启动顺序下会比 HUD 晚一帧注册；只在未绑定时重试。
            if (!_isBound) RebindHand();
            _layoutView?.TickAndApply(_views, Time.deltaTime);

            bool stacked = IsStacked;
            if (stacked != _wasStacked)
            {
                _wasStacked = stacked;
                StackingChanged?.Invoke(stacked);
            }

            // ★ 投放区显隐每帧对账（唯一真相 = 当前是否在拖牌）。
            SyncDropZoneVisibility();
        }

        /// <summary>
        /// 把三个投放区的显隐对到「当前是否在拖牌」。
        /// <para>
        /// 为什么不能只靠 BeginDrag / EndDrag 两个事件：投放成功时 <c>OnDrop</c> 会走
        /// <see cref="HandleDrop"/>，那张牌随即从手牌移除，卡牌对象被 <c>Destroy</c>；
        /// Unity 之后不再给已销毁的对象派发 <c>OnEndDrag</c> ⇒ EndDrag 里那句
        /// <c>SetDropZonesVisible(false)</c> 永远不执行，三个投放区就留在屏幕上了。
        /// 改成每帧对账后，只要 <c>_dragging</c> 被清空（<see cref="RemoveViewAt"/> 里会清），
        /// 下一帧就自动收起。
        /// </para>
        /// </summary>
        private void SyncDropZoneVisibility()
        {
            bool show = _dragging != null && !EventTableWindowView.IsAnyOpen;
            if (show == _dropZonesShown) return;
            _dropZonesShown = show;
            SetDropZonesVisible(show);
        }

        private void OnEnable()
        {
            SubscribeDropZones(true);
            SubscribeScrollZones(true);
        }

        private void OnDisable()
        {
            SubscribeDropZones(false);
            SubscribeScrollZones(false);

            // 停用期间没人对账，别把投放区留在屏幕上。
            SetDropZonesVisible(false);
            _dropZonesShown = false;
        }

        private void OnDestroy()
        {
            // The hand service survives scene changes; this scene-owned HUD does not.
            UnbindHand();
            SubscribeScrollZones(false);
            _layoutView?.Dispose();
            _modelPresenter.Dispose();

            if (Instance == this) Instance = null;
        }

        private void SubscribeScrollZones(bool subscribe)
        {
            if (subscribe == _scrollZonesHooked) return;
            _scrollZonesHooked = subscribe;
            if (_scrollLeft != null)
            {
                if (subscribe) _scrollLeft.HoverChanged += OnScrollZoneHoverChanged;
                else _scrollLeft.HoverChanged -= OnScrollZoneHoverChanged;
            }
            if (_scrollRight != null)
            {
                if (subscribe) _scrollRight.HoverChanged += OnScrollZoneHoverChanged;
                else _scrollRight.HoverChanged -= OnScrollZoneHoverChanged;
            }
        }

        private void OnScrollZoneHoverChanged(HandScrollZone zone, bool hovered)
        {
            if (hovered && zone != null) ScrollZoneHovered?.Invoke(zone);
        }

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
            _hand.CardsChanged += OnCardsChanged;
            _isBound = true;
        }

        private void UnbindHand()
        {
            if (_hand != null) _hand.CardsChanged -= OnCardsChanged;
            _hand = null;
            _isBound = false;
        }

        private void OnCardsChanged(List<CardInstance> _)
        {
            RefreshCards();
        }

        private void SetDropZonesVisible(bool visible)
        {
            if (_dropZones == null) return;
            for (int i = 0; i < _dropZones.Length; i++)
                if (_dropZones[i] != null) _dropZones[i].SetVisible(visible);
        }

        /// <summary>
        /// 增量同步：按 CardInstance 对齐视图，只增删变化的部分。
        /// ★ 卷动/排序需要稳定视图：不能每次整套 Destroy/Instantiate（会闪、会打断动画）。
        /// </summary>

        private HandCardView _useTarget;

        private void RefreshCards()
        {
            var root = CardRoot;
            if (root == null) return;

            var cards = _hand != null ? _hand.GetHandWithTemporary(ResolveCharacterId()) : null;
            if (cards == null)
            {
                ClearViews();
                return;
            }

            // Temporary choices lead the shared view; ordinary inventory order stays unchanged.
            var display = new List<CardInstance>(cards.Count);
            foreach (var card in cards) if (card != null && card.Zone == CardZone.Temporary) display.Add(card);
            foreach (var card in cards) if (card != null && card.Zone != CardZone.Temporary) display.Add(card);
            cards = display;
            bool newAction = false;
            foreach (var card in cards)
                if (card.Zone == CardZone.Temporary && FindView(card) == null) newAction = true;

            // ① 删掉已经不在手牌里的视图
            for (int i = _views.Count - 1; i >= 0; i--)
            {
                var view = _views[i];
                if (view == null || view.Card == null || IndexOf(cards, view.Card) < 0)
                    RemoveViewAt(i);
            }

            // ② 补上新增的牌
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null || card.Data == null) continue;
                var existing = FindView(card);
                if (existing != null)
                {
                    if (existing.DisplayedData != card.Data)
                    {
                        _modelPresenter.Forget(existing);
                        existing.Configure(card, Transparent);
                        _modelPresenter.Spawn(existing);
                    }
                    continue;
                }
                _views.Add(CreateCardView(card, root));
            }

            // ③ 按手牌顺序重排视图（sibling 只影响兜底射线；真正的层级由 HandSlot.depth 决定）
            var ordered = new List<HandCardView>(cards.Count);
            for (int i = 0; i < cards.Count; i++)
            {
                var view = FindView(cards[i]);
                if (view != null) ordered.Add(view);
            }
            _views.Clear();
            _views.AddRange(ordered);

            for (int i = 0; i < _views.Count; i++)
            {
                var v = _views[i];
                if (v != null && v.transform.parent == root) v.transform.SetSiblingIndex(i);
            }

            _layoutView?.Invalidate();
            _layoutView?.TickAndApply(_views, 0f);
            if (newAction)
            {
                _layoutView?.RevealFirst();
                _layoutView?.TickAndApply(_views, 0f);
            }
        }

        private static int IndexOf(IReadOnlyList<CardInstance> cards, CardInstance card)
        {
            for (int i = 0; i < cards.Count; i++)
                if (ReferenceEquals(cards[i], card)) return i;
            return -1;
        }

        public bool TryGetCardView(CardInstance card, out HandCardView view)
        {
            view = FindView(card);
            return view != null;
        }

        public bool TryGetCardView(CardData data, out HandCardView view)
        {
            view = null;
            if (data == null) return false;
            for (int i = 0; i < _views.Count; i++)
            {
                var candidate = _views[i];
                if (candidate != null && candidate.DisplayedData == data)
                {
                    view = candidate;
                    return true;
                }
            }
            return false;
        }

        public bool TryGetCardView(string cardId, out HandCardView view)
        {
            view = null;
            if (string.IsNullOrEmpty(cardId)) return false;
            for (int i = 0; i < _views.Count; i++)
            {
                var candidate = _views[i];
                if (candidate != null && candidate.Card?.Data != null &&
                    candidate.Card.Data.Id == cardId)
                {
                    view = candidate;
                    return true;
                }
            }
            return false;
        }

        public bool TryGetDropZone(HandCardDropAction action, out RectTransform rect)
        {
            rect = null;
            if (_dropZones == null) return false;
            for (int i = 0; i < _dropZones.Length; i++)
            {
                var zone = _dropZones[i];
                if (zone != null && zone.Action == action)
                {
                    rect = (RectTransform)zone.transform;
                    return true;
                }
            }
            return false;
        }

        private HandCardView FindView(CardInstance card)
        {
            for (int i = 0; i < _views.Count; i++)
            {
                var view = _views[i];
                if (view != null && ReferenceEquals(view.Card, card)) return view;
            }
            return null;
        }

        private void RemoveViewAt(int index)
        {
            var view = _views[index];
            _views.RemoveAt(index);
            if (view == null) return;

            _layoutView?.Forget(view);
            if (_hovered == view) _hovered = null;
            if (_dragging == view) _dragging = null;
            UnsubscribeFromView(view);
            _modelPresenter.Forget(view);
            Destroy(view.gameObject);
        }

        /// <summary>
        /// 建一张手牌 = 透明 UI 代理（负责点击 / 拖拽 / 投放）+ 一个 3D 卡实例（负责好看）。
        /// ★ 代理的 Image 是 alpha=0 但 raycastTarget=true —— 它本身就是命中区，
        ///   所以 HandCardView / HandCardDropZone 一行都不用改。
        /// </summary>
        private HandCardView CreateCardView(CardInstance card, Transform parent)
        {
            var go = new GameObject("Card_" + card.Id, typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(CardWidth, CardHeight);

            var layout = go.GetComponent<LayoutElement>();
            layout.preferredWidth = CardWidth;
            layout.preferredHeight = CardHeight;
            layout.minWidth = CardWidth;
            layout.minHeight = CardHeight;

            var view = go.AddComponent<HandCardView>();
            view.Configure(card, Transparent);   // 透明代理：看得见的是 RT 里的 3D 卡
            go.AddComponent<HandCardRoleCue>().Bind(view);
            SubscribeToView(view);

            _modelPresenter.Spawn(view);
            CardShown?.Invoke(view);
            return view;
        }

        public void PlayCard(CardInstance card)
        {
            if (EventTableWindowView.IsAnyOpen) return;
            var system = HandCardSystem.Instance;
            // 两条路都走"实物重载"：TryPlay(string) 是按图纸 id 找第一张可用的，
            // 同图纸有多张时会打错牌（玩家点的是右边那张、打出的却是左边那张）。
            bool ok = system != null
                ? system.TryPlayInstance(ResolveCharacterId(), card)
                : (_hand != null && _hand.TryPlayInstance(ResolveCharacterId(), card));
            if (ok) Debug.Log($"[Cards] 打出手牌：{card.DisplayName}");
        }

        private void SubscribeToView(HandCardView view)
        {
            if (view == null) return;
            view.PointerEntered += OnCardPointerEntered;
            view.PointerExited += OnCardPointerExited;
            view.PointerClicked += OnCardPointerClicked;
            view.FlipRequested += OnCardFlipRequested;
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
            view.FlipRequested -= OnCardFlipRequested;
            view.BeginDragRequested -= OnCardBeginDrag;
            view.Dragged -= OnCardDragged;
            view.EndDragRequested -= OnCardEndDrag;
        }

        private void OnCardPointerEntered(HandCardView view, PointerEventData eventData)
        {
            view?.SetHoverVisual(true);
            _hovered = view;
            // ★ 不再 SetAsLastSibling：在 HorizontalLayoutGroup 下它会改变排列顺序（悬停时牌跳位）。
            //   需要“盖在最上面”的语义，由 HandCardLayoutView.OrderOf() 的层级表达。
        }

        private void OnCardPointerExited(HandCardView view, PointerEventData eventData)
        {
            view?.SetHoverVisual(false);
            if (_hovered == view) _hovered = null;
        }

        private void OnCardFlipRequested(HandCardView view)
        {
            if (_dragging != null || view == null) return;
            if (view.Card == null || view.Card.IsFaceDown) return;
            if (TryOpenCardContainer(view)) { CardSfx.PlayClick(view.Card.Data); return; }
            if (view.Card.Data != null && view.Card.Data.Reading != null)
            {
                _modelPresenter.ShowFront(view);
                if (CardReadingWindow.Show(view.Card, GetComponentInParent<Canvas>()))
                {
                    CardSfx.PlayFlip();
                    ReadingOpened?.Invoke(view.Card);
                }
                return;
            }
            if (_modelPresenter.ToggleFlip(view)) CardSfx.PlayFlip();
        }

        private bool TryOpenCardContainer(HandCardView view)
        {
            if (view?.Card?.Contents == null || view.Card.Zone != CardZone.Hand) return false;
            _modelPresenter.ShowFront(view);
            if (!InteractWindowHost.ShowContainer(view.Card.Contents, view.Card.DisplayName, view.Card))
                CardContainerWindow.Show(view.Card.Contents, view.Card.DisplayName, view.Card);
            ContainerOpened?.Invoke(view.Card);
            return true;
        }

        private void OnCardPointerClicked(HandCardView view, PointerEventData eventData)
        {
            _modelPresenter.ShowFront(view);
            if (TryOpenCardContainer(view)) return;
            // Reading is never a play/consume action, including an exploratory left click.
            if (view?.Card?.Data?.Reading != null) return;
            // Consumables are committed by dropping into PLAY, not an exploratory click.
            if (view != null && !(view.Card?.Data?.HydrationOnUse > 0) && !(view.Card?.Data?.SatietyOnUse > 0)) PlayCard(view.Card);
        }

        private void OnCardBeginDrag(HandCardView view, PointerEventData eventData)
        {
            var layer = DragLayer;
            if (view == null || layer == null) return;

            _modelPresenter.ShowFront(view);
            _dragging = view;
            _droppedThisDrag = false;
            _layoutView?.StopAndSnap();      // 卷动与拖拽互斥
            _layoutView?.Invalidate();
            view.transform.SetParent(layer, true);
            view.transform.SetAsLastSibling();
            view.SetDraggingVisual();
            layer.SetAsLastSibling();
            _modelPresenter.SetElevated(true);   // ★ 整块 RT 抬到 140：拖出牌桌时也能看见

            // ★ 必须判空：场景里可能忘了拖 _dropZones，没判会在拖第一张牌时 NRE
            if (_dropZones != null)
            {
                for (int i = 0; i < _dropZones.Length; i++)
                    if (_dropZones[i] != null) _dropZones[i].SetHovered(false);
            }

            SyncDropZoneVisibility();   // 拖牌时才显示 PLAY / DISCARD / EQUIP

            OnCardDragged(view, eventData);
        }

        private void OnCardDragged(HandCardView view, PointerEventData eventData)
        {
            var layer = DragLayer;
            if (view == null || !view.IsDragging || eventData == null || layer == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                layer, eventData.position, eventData.pressEventCamera, out var localPoint);
            view.Rect.localPosition = localPoint;
            SetUseTarget(FindUseTarget(view, eventData));
        }

        private void OnCardEndDrag(HandCardView view, PointerEventData eventData)
        {
            if (view == null) return;

            var target = FindUseTarget(view, eventData);
            bool combined = !_droppedThisDrag && target != null &&
                TryUseOnTarget(view, target);
            if (combined) HandUseSucceeded?.Invoke(view.Card, target.Card);
            SetUseTarget(null);
            bool dropped = _droppedThisDrag || combined;
            _droppedThisDrag = false;

            view.RestoreDragVisual();
            if (_dragging == view) _dragging = null;
            _modelPresenter.SetElevated(false);
            SyncDropZoneVisibility();

            // ★ Unity 的 OnDrop 在 OnEndDrag 之前触发：真正投放时 HandleDrop 已经置了标记，
            //   这里不要再把同一次拖拽当成排序处理一遍。
            if (!dropped) TryReorder(view, eventData);

            var layer = DragLayer;
            if (view.gameObject != null && layer != null && view.transform.parent == layer)
                view.RestoreOriginalParent();

            RefreshCards();
        }

        /// <summary>
        /// 拖回手牌区 = 调整顺序（设计 §五）。
        /// 落点在显示区里按"落点 vs 每张牌中心"算插入位；落在左右堆叠区 = 插到最前 / 最后。
        /// </summary>
        private HandCardView FindUseTarget(HandCardView source, PointerEventData pointer)
        {
            if (pointer == null || HandCardSystem.Instance == null) return null;
            var hits = new List<RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current?.RaycastAll(pointer, hits);
            foreach (var hit in hits)
            {
                var target = hit.gameObject.GetComponentInParent<HandCardView>();
                if (target == source) continue;
                // Never combine through a table, menu or unrelated UI covering the hand.
                if (!target) return null;
                return HandCardSystem.Instance.FindHandUse(ResolveCharacterId(), source.Card, target.Card) != null
                    ? target : null;
            }
            return null;
        }

        private bool TryUseOnTarget(HandCardView source, HandCardView target) => target &&
            HandCardSystem.Instance.TryUseOnHand(ResolveCharacterId(), source.Card, target.Card);

        private void SetUseTarget(HandCardView target)
        {
            if (_useTarget == target) return;
            if (_useTarget) _useTarget.GetComponent<HandCardRoleCue>()?.SetInteractionHint(null);
            _useTarget = target;
            if (target && _dragging)
            {
                var use = HandCardSystem.Instance.FindHandUse(ResolveCharacterId(), _dragging.Card, target.Card);
                target.GetComponent<HandCardRoleCue>()?.SetInteractionHint(use?.Label);
            }
        }

        private void TryReorder(HandCardView view, PointerEventData eventData)
        {
            if (view == null || _hand == null || _layoutView == null || eventData == null) return;

            var root = CardRoot;
            if (root == null) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    root, eventData.position, eventData.pressEventCamera, out var local))
                return;

            if (!root.rect.Contains(local)) return;   // 拖到 UI 外 = 取消

            _layoutView.MarkUserInteracted();
            int displayedIndex = _layoutView.ComputeInsertIndex(local.x, _views);
            int inventoryIndex = 0;
            for (int i = 0; i < displayedIndex && i < _views.Count; i++)
                if (_views[i].Card.Zone != CardZone.Temporary) inventoryIndex++;
            _hand.MoveInHand(ResolveCharacterId(), view.Card, inventoryIndex);
        }

        private void OnDropRequested(HandCardView view, HandCardDropAction action,
                                     PointerEventData eventData)
        {
            HandleDrop(view, action);
        }

        public void HandleDrop(HandCardView view, HandCardDropAction action)
        {
            if (EventTableWindowView.IsAnyOpen) return;
            if (view == null || view.Card == null) return;
            bool accepted = false;
            var system = HandCardSystem.Instance;
            if (system == null) return;

            switch (action)
            {
                case HandCardDropAction.Play:
                    accepted = system.TryPlayInstance(ResolveCharacterId(), view.Card);
                    break;
                case HandCardDropAction.Discard:
                    accepted = DiscardCard(system, view.Card);
                    break;
                case HandCardDropAction.Equip:
                    accepted = system.Equip(view.Card, ResolveCharacterId());
                    break;
            }

            if (accepted)
            {
                CardSfx.PlayDrop(view.Card.Data);
                _droppedThisDrag = true;
                RefreshCards();
            }
            else if (!string.IsNullOrEmpty(system.LastFailure)) ShowActionFeedback(system.LastFailure);
        }

        private void ShowActionFeedback(string message)
        {
            if (!_actionFeedback)
            {
                var box = new GameObject("手牌操作提示", typeof(RectTransform), typeof(Canvas), typeof(Image));
                box.transform.SetParent(transform, false);
                var rect = (RectTransform)box.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1);
                rect.anchoredPosition = new Vector2(0, 65); rect.sizeDelta = new Vector2(620, 52);
                var canvas = box.GetComponent<Canvas>(); canvas.overrideSorting = true; canvas.sortingOrder = UISortingOrder.CardReading - 1;
                var bg = box.GetComponent<Image>(); bg.color = new Color(.12f, .16f, .16f, .97f); bg.raycastTarget = false;
                var label = new GameObject("正文", typeof(RectTransform), typeof(Text)); label.transform.SetParent(rect, false);
                var textRect = (RectTransform)label.transform; textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
                textRect.offsetMin = new Vector2(12, 4); textRect.offsetMax = new Vector2(-12, -4);
                _actionFeedback = label.GetComponent<Text>(); _actionFeedback.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _actionFeedback.fontSize = 22; _actionFeedback.color = new Color(.97f, .88f, .65f);
                _actionFeedback.alignment = TextAnchor.MiddleCenter; _actionFeedback.raycastTarget = false;
            }
            _actionFeedback.text = message; _actionFeedback.transform.parent.gameObject.SetActive(true);
            _feedbackUntil = Time.unscaledTime + 4;
        }

        private bool DiscardCard(HandCardSystem system, CardInstance card)
        {
            if (system == null || card == null) return false;
            string characterId = ResolveCharacterId();
            var hand = system.GetHandList(characterId);
            if (hand != null && hand.Contains(card)) return system.Discard(card, hand);
            var temporary = system.GetTemporaryList(characterId);
            return temporary != null && temporary.Contains(card) && system.Discard(card, temporary);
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
            _hovered = null;
            _layoutView?.ResetViews();
            _modelPresenter.Clear();
        }

        /// <summary>
        /// 每帧把代理的位置/尺寸写给 3D 卡。
        /// 因为一切都从代理算，所以布局组、悬停放大、拖拽、面板收放都自动跟随，不需要另外同步任何状态。
        /// </summary>
        private void LateUpdate()
        {
            if (Instance != this || _layoutView == null) return;
            _modelPresenter.PlaceAll(view => _layoutView.OrderOf(view, _hovered));
        }
    }
}
