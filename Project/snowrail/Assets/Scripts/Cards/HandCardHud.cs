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
using System;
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

        [Tooltip("拖拽层的嵌套 Canvas 排序值。★ 要比牌桌窗口（UISortingOrder.EventUI）高，" +
                 "否则拖着牌经过牌桌时卡片会被面板盖住看不见。默认 UISortingOrder.DragLayer(130)。")]
        [SerializeField] private int _dragLayerSortingOrder = UISortingOrder.DragLayer;

        private readonly List<HandCardView> _views = new List<HandCardView>();

        /// <summary>
        /// 「这张牌现在不该画」的过滤器。外部（如事件牌桌）登记一个，手牌就跳过这些牌。
        ///
        /// ★ 2026-10-21 架构复盘：原来是个 <c>HashSet&lt;CardInstance&gt; _hiddenCards</c>，
        ///   由推方（EventTableView）自己负责恢复 —— 无主状态 + 靠调用方纪律配对，
        ///   漏一条路径就永久丢牌。现在**反转依赖**：手牌去**问**外面，
        ///   登记方消失（OnDisable / 对象被销毁）就自动失效，不需要任何配对。
        /// ★ 只影响**画**，不动手牌数据（数量 / 横置 / 弃牌都跟这个无关）。
        /// </summary>
        public Func<CardInstance, bool> CardFilter;

        private IHandCardSystem _hand;
        private bool _isBound;
        private HandCardView _dragging;

        // ---- 3D 化（见 UI/Plan/2026-11-06-手牌3D化设计.md）----
        // 每张手牌 = 透明 UI 代理（管点击/拖拽）+ 一个 3D 卡实例（管好看）
        private static readonly Color Transparent = new Color(0f, 0f, 0f, 0f);
        private const float CardWidth = 150f;    // 扑克牌比例 0.7143（原来是 180×214 = 0.841）
        private const float CardHeight = 210f;

        private CardStageRenderer _stage;
        private readonly Dictionary<HandCardView, Transform> _models = new Dictionary<HandCardView, Transform>();
        private HandCardView _hovered;
        private static GameObject _placeholderPrefab;

        /// <summary>面板本体（_panel 没拖时 = 本节点）。</summary>
        public RectTransform Panel => _panel != null ? _panel : (RectTransform)transform;

        /// <summary>卡牌视图的父节点（_cardRoot 没拖时 = 面板自身）。</summary>
        public RectTransform CardRoot => _cardRoot != null ? _cardRoot : Panel;

        /// <summary>拖拽层；没拖时退化用卡牌容器（拖拽会被布局组拉回，但不会崩）。</summary>
        public RectTransform DragLayer => _dragLayer != null ? _dragLayer : CardRoot;
        /// <summary>诊断用：当前手牌的渲染层（见 Card 3D：④ 渲染层诊断）。</summary>
        public CardStageRenderer Stage => _stage;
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

            EnsureStage();
        }

        /// <summary>
        /// 建一块手牌专属的渲染层：正交相机 → RT → 透明 RawImage。
        /// ★ RawImage 挂在 Canvas 根下（不是 _cardRoot）：布局组会把它当成一张卡排进去。
        /// </summary>
        private void EnsureStage()
        {
            if (_stage != null) return;

            var canvas = GetComponentInParent<Canvas>();
            var surfaceParent = canvas != null ? canvas.transform as RectTransform : null;
            if (surfaceParent == null)
            {
                Debug.LogError("[Cards] 找不到父 Canvas，3D 卡无处可贴。");
                return;
            }

            _stage = CardStageRenderer.Create("[CardStage-Hand]", surfaceParent, fullscreen: true);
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
            if (_stage != null) Destroy(_stage.gameObject);   // 渲染层跟 HUD 同生共死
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
            var filter = CardFilter;
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                if (card == null || card.Data == null) continue;
                if (filter != null && filter(card)) continue;   // 已摆到牌桌上 ⇒ 不画
                var view = CreateCardView(card, root);
                _views.Add(view);
            }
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
            SubscribeToView(view);

            SpawnModel(view);
            return view;
        }

        /// <summary>给代理背后配一个 3D 卡；没配模型就用占位卡（不能什么都不画，等于牌消失）。</summary>
        private void SpawnModel(HandCardView view)
        {
            if (_stage == null || view == null || view.Card == null || view.Card.Data == null) return;

            var prefab = view.Card.Data.ModelPrefab != null ? view.Card.Data.ModelPrefab : Placeholder;
            if (prefab == null)
            {
                Debug.LogWarning($"[Cards] 卡「{view.Card.Id}」没有 ModelPrefab，也没有占位卡资源" +
                                 "（Assets/Resources/Cards/Card_Placeholder.prefab）。这张牌会看不见。");
                return;
            }

            var model = Instantiate(prefab, _stage.StageRoot, false);
            model.name = "Model_" + view.Card.Id;
            _stage.Track(model.transform);      // Track 会量基准高度 + 设 CardLayer
            _models[view] = model.transform;
        }

        /// <summary>占位卡放在 Resources 下才能被运行时加载。跑一次「① 生成 Prefab」就会生成。</summary>
        private static GameObject Placeholder
        {
            get
            {
                if (_placeholderPrefab == null)
                    _placeholderPrefab = Resources.Load<GameObject>("Cards/Card_Placeholder");
                return _placeholderPrefab;
            }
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
            _hovered = view;
            // ★ 不再 SetAsLastSibling：在 HorizontalLayoutGroup 下它会改变排列顺序（悬停时牌跳位）。
            //   需要“盖在最上面”的语义，已经在 OrderOf() 里用 -1000 表达了。
        }

        private void OnCardPointerExited(HandCardView view, PointerEventData eventData)
        {
            view?.SetHoverVisual(false);
            if (_hovered == view) _hovered = null;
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
            _stage?.SetElevated(true);   // ★ 整块 RT 抬到 140：拖出牌桌时也能看见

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
            _stage?.SetElevated(false);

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
                DestroyModel(view);
                Destroy(view.gameObject);
            }
            _views.Clear();
            _hovered = null;
        }

        /// <summary>销毁代理背后的 3D 卡（并告诉渲染层不用再算了）。</summary>
        private void DestroyModel(HandCardView view)
        {
            if (view == null) return;
            if (!_models.TryGetValue(view, out var model)) return;

            _models.Remove(view);
            if (_stage != null) _stage.Untrack(model);
            if (model != null) Destroy(model.gameObject);
        }

        /// <summary>
        /// 每帧把代理的位置/尺寸写给 3D 卡。
        /// 因为一切都从代理算，所以布局组、悬停放大、拖拽、面板收放都自动跟随，不需要另外同步任何状态。
        /// </summary>
        private void LateUpdate()
        {
            if (_stage == null || _models.Count == 0) return;

            foreach (var pair in _models)
            {
                var view = pair.Key;
                if (view == null || pair.Value == null) continue;
                _stage.Place(pair.Value, view.Rect, OrderOf(view));
            }
        }

        /// <summary>越小越靠前：拖拽中 &gt; 悬停 &gt; 普通（按布局顺序）。</summary>
        private int OrderOf(HandCardView view)
        {
            if (view.IsDragging) return -2000;
            if (view == _hovered) return -1000;
            return view.transform.GetSiblingIndex();
        }
    }
}
