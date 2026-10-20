// =============================================================================
//  EventPileView.cs —— 右上角「事件牌堆」：把已发布的事件摆成一排卡，点一张就进处理
//  归属：UI（表现层）。**纯表现层，不含任何事件逻辑**。
//
//  ★ 它只读两个东西，不推任何规则：
//      · Services.Get<IEventRegistry>().ActiveEvents    —— 现在有哪些事件（★ 每次访问都重建，当场用完）
//      · IEventRegistry.Changed                         —— 唯一的重画信号（**不每帧轮询**，见 IEventRegistry.cs 第 9 行）
//    玩家点击只做一件事：registry.Focus(id) → 打开牌桌窗口（之后怎么回应/领奖是牌桌里的事）
//
//  ★ 它和事件系统（Snowrail.Events.EventSystem）是分离的：
//    事件系统完全不知道有这层 UI；本类也不碰任何内部状态，只走接口。
//
//  ★ 生存在哪（2026-10-20 定）：**它就是 EventUI 预制体上的那个组件** ——
//      · 预制体：Assets/Prefabs/UI/EventUI.prefab（菜单 Tools/Snowrail/生成 EventUI 预制体）
//      · 场景里放一个 `EventUIHost`（拖这个预制体引用）⇒ 运行时 `Services.UI.LoadUIPrefab(prefab)`
//        和 InteriorUI 的加载方式一模一样；没放 host 的场景就没有事件 UI。
//      · 编辑模式在 Hierarchy 里看得见 `[EventUI]`、Inspector 里能直接调参
//      · 预制体里的 Canvas 用 **Constant Pixel Size**（和 InteriorUI 一致）⇒ 字号 = 真实像素，
//        不会因为 Game 视图分辨率小而整体缩小
//    逻辑那层（Snowrail.Events.EventSystem）**仍是全局常驻** —— 事件列表要跨场景存活。
//    逻辑那层（Snowrail.Events.EventSystem）**仍是全局常驻** —— 事件列表要跨场景存活。
//
//  ★ 布局（用户 2026-10-20 明确）：
//    卡片**同一 y 高度、纯横向重叠**，靠 z（sibling 渲染顺序）压叠 —— 像摊开的一手扑克牌，
//    **不是**上下错位。越靠右越后画 ⇒ 右边那张盖在左边那张上面。
//
//  ★ 绑定时机：GameManager 在 BeforeSceneLoad 就把事件系统建好了，所以场景 OnEnable 时
//    Services.Get<IEventRegistry>() 正常已经可用。为防万一（比如你在编辑器里手动换过牌库），
//    TryBind 仍会在 Start / Update 里重试，拿到就订阅并停掉重试。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;     // HandCardDropZone / HandCardDropAction（牌桌的回应投放区）
using Snowrail.Core;      // Services
using Snowrail.Events;    // IEventRegistry / IEventSnapshot / EventStatus
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class EventPileView : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  可调参数
        // ---------------------------------------------------------------------
        [Header("牌堆布局")]
        [Tooltip("相邻两张卡的水平步长（像素）。卡宽 300 - 步长 110 = 190 是重叠部分。")]
        public float StepX = 110f;

        [Tooltip("单张事件卡的尺寸（像素）。")]
        public Vector2 CardSize = new Vector2(300f, 400f);

        [Tooltip("距屏幕右上角的边距（像素）。")]
        public Vector2 Margin = new Vector2(60f, 60f);

        [Tooltip("最多能摆几张（= 事件系统的 DefaultMaxConcurrentEvents）。容器宽度按它算死，" +
                 "这样新卡只往右长、旧卡不会被往左挤。超过的会排到屏幕右边之外。")]
        public int MaxCards = 5;

        [Header("牌桌（窗口内容）")]
        [Tooltip("EventChainBoardView 的卡片容器缩放。窗口竖直方向铺满“手牌区以上”，可用高度约 430~620，" +
                 "它的卡片按 Constant Pixel Size 调的，拿不准就进 Play 眼调。")]
        [Range(0.3f, 1f)] public float BoardScale = 0.85f;

        [Header("Canvas")]
        [Tooltip("要低于转场黑幕（32767），高于 UIManager 的 [UILayer]（100）。")]
        public int SortingOrder = 110;

        [Header("配色")]
        public Color CardColorPublished = new Color(0.93f, 0.90f, 0.82f, 0.97f);
        public Color CardColorResponding = new Color(1.00f, 0.85f, 0.42f, 1.00f);   // 焦点高亮
        public Color CardColorRewards = new Color(1.00f, 0.95f, 0.78f, 0.97f);
        public Color InkColor = new Color(0.10f, 0.11f, 0.14f, 1f);

        [Header("调试")]
        public bool Log = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private IEventRegistry _registry;
        private RectTransform _pileRoot;
        private EventTableWindowView _window;
        private EventChainBoardView _board;      // 窗口内容区里那个看板（首次开窗时现建）

        /// <summary>卡片节点（按 InstanceId 复用，不整批销毁重建）。</summary>
        private readonly Dictionary<string, CardRefs> _cards = new Dictionary<string, CardRefs>();
        private readonly List<string> _scratchIds = new List<string>();       // 复用的小缓冲，避免每次分配
        private readonly List<IEventSnapshot> _visible = new List<IEventSnapshot>();

        private static Font _uiFont;

        /// <summary>一张卡的几个引用（避免每次 GetComponentInChildren）。</summary>
        private sealed class CardRefs
        {
            public GameObject Root;
            public RectTransform Rt;
            public Image Bg;
            public Image Icon;
            public Text Title;
            public Text Description;
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void Awake()
        {
            EnsureCanvas();
            BuildPileRoot();
            BuildWindow();
        }

        private void OnEnable() => TryBind();

        private void Start()
        {
            // ★ UIManager.LoadUIPrefab 会在 Instantiate **之后**把根 Canvas 的 sortingOrder
            //   改成它自己的 LayerSortingOrder（100）⇒ Awake 里设的 110 会被盖掉，这里再补一次。
            var canvas = GetComponent<Canvas>();
            if (canvas != null) canvas.sortingOrder = SortingOrder;

            TryBind();
            // ★ 输入用的 EventSystem 只能在这时候查：Awake / OnEnable 期间场景还没就绪，
            //   FindObjectOfType 一定返回 null，放那里就是每次都误报。
            WarnIfNoInputEventSystem();
        }

        private void OnDisable() => Unbind();

        // ---------------------------------------------------------------------
        //  绑定 / 解绑（拿不到就重试，见 TryBind）
        // ---------------------------------------------------------------------
        private void TryBind()
        {
            if (_registry != null) return;

            _registry = Services.Get<IEventRegistry>();
            if (_registry == null) return;

            _registry.Changed += Rebuild;
            Rebuild();
            if (Log) Debug.Log("[Events][UI] 牌堆已绑定事件系统。");
        }

        private void Unbind()
        {
            if (_registry == null) return;
            _registry.Changed -= Rebuild;
            _registry = null;
        }

        // ---------------------------------------------------------------------
        //  重画（Changed 回调走的就是它）
        // ---------------------------------------------------------------------
        private void Rebuild()
        {
            if (_registry == null || _pileRoot == null) return;

            // ★ ActiveEvents 每次访问都重建（内部复用同一个缓冲），只能当场用完。
            var all = _registry.ActiveEvents;

            // ① 该显示哪些：除了 Resolved 都画
            //    ★ 必须包含 Responding —— 否则你点开处理的那张会从牌堆上消失，关掉窗口就回不去了。
            _visible.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var snap = all[i];
                if (snap == null || snap.Status == EventStatus.Resolved) continue;
                _visible.Add(snap);
            }

            // ② 多退：已经不在列表里的卡销毁
            _scratchIds.Clear();
            foreach (var pair in _cards)
            {
                bool keep = false;
                for (int i = 0; i < _visible.Count; i++)
                {
                    if (_visible[i].InstanceId == pair.Key) { keep = true; break; }
                }
                if (!keep) _scratchIds.Add(pair.Key);
            }
            for (int i = 0; i < _scratchIds.Count; i++)
            {
                if (_cards.TryGetValue(_scratchIds[i], out var dead) && dead.Root != null) Destroy(dead.Root);
                _cards.Remove(_scratchIds[i]);
            }

            // ③ 少补 + 复用 + 排列（右边压左边 = sibling 顺序递增）
            if (_visible.Count > MaxCards)
            {
                if (Log) Debug.LogWarning($"[Events][UI] 事件 {_visible.Count} 条 > 上限 {MaxCards} 张" +
                                          " ⇒ 多出来的会排到屏幕右边之外（把 MaxCards 改大，或减少并发事件）。");
            }

            for (int i = 0; i < _visible.Count; i++)
            {
                var snap = _visible[i];
                if (!_cards.TryGetValue(snap.InstanceId, out var card) || card.Root == null)
                {
                    card = BuildCard(snap.InstanceId);
                    _cards[snap.InstanceId] = card;
                }

                ApplyCard(card, snap, i);
            }

            // ④ 容器宽度**固定**（按 MaxCards 算），张数变化时不动 ⇒ 新卡往右长、旧卡不左移。
            //    ★ 但也不能铺满屏幕：宽度别超过 (MaxCards-1)*StepX + CardSize.x，否则会盖住左边的 UI。
            _pileRoot.sizeDelta = new Vector2(MaxPileWidth, CardSize.y);
            _pileRoot.anchoredPosition = new Vector2(-(Margin.x + MaxPileWidth), -Margin.y);
        }

        // ---------------------------------------------------------------------
        //  一张卡
        // ---------------------------------------------------------------------
        private CardRefs BuildCard(string instanceId)
        {
            var refs = new CardRefs();

            refs.Root = new GameObject("Card_" + instanceId, typeof(RectTransform));
            refs.Rt = (RectTransform)refs.Root.transform;
            refs.Rt.SetParent(_pileRoot, false);
            refs.Rt.anchorMin = refs.Rt.anchorMax = new Vector2(0f, 1f);   // 容器左上角起排
            refs.Rt.pivot = new Vector2(0f, 1f);
            refs.Rt.sizeDelta = CardSize;
            refs.Rt.localScale = Vector3.one;

            refs.Bg = refs.Root.AddComponent<Image>();
            refs.Bg.color = CardColorPublished;

            var button = refs.Root.AddComponent<Button>();
            button.targetGraphic = refs.Bg;
            button.onClick.AddListener(() => OnCardClicked(instanceId));   // id 永远不变，闭包安全

            // 图标（有才显示）
            var iconRt = NewRect("Icon", refs.Rt);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 1f);
            iconRt.pivot = new Vector2(0.5f, 1f);
            iconRt.anchoredPosition = new Vector2(0f, -20f);
            iconRt.sizeDelta = new Vector2(128f, 128f);
            refs.Icon = iconRt.gameObject.AddComponent<Image>();
            refs.Icon.raycastTarget = false;
            refs.Icon.preserveAspect = true;

            // 标题（★ 字号 30：之前 22 太小，看不清）
            var titleRt = NewRect("Title", refs.Rt);
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -156f);
            titleRt.sizeDelta = new Vector2(-24f, 72f);
            refs.Title = NewText(titleRt, 30, TextAnchor.MiddleCenter, 2);

            // 描述（★ 字号 22：之前 16 太小；只给 3~4 行，溢出裁掉）
            var descRt = NewRect("Description", refs.Rt);
            descRt.anchorMin = new Vector2(0f, 0f);
            descRt.anchorMax = new Vector2(1f, 1f);
            descRt.offsetMin = new Vector2(18f, 20f);
            descRt.offsetMax = new Vector2(-18f, -240f);
            refs.Description = NewText(descRt, 22, TextAnchor.UpperLeft, 0);

            return refs;
        }

        private void ApplyCard(CardRefs card, IEventSnapshot snap, int index)
        {
            // 排列：同一高度，纯横向 + sibling 递增（z 轴压叠）
            card.Rt.anchoredPosition = new Vector2(index * StepX, 0f);
            card.Rt.SetSiblingIndex(index);

            CardData data = snap.Blueprint != null ? snap.Blueprint : snap.CurrentCard;
            card.Title.text = data != null && !string.IsNullOrEmpty(data.DisplayName)
                ? data.DisplayName
                : snap.InstanceId;
            card.Description.text = data != null ? data.Description : string.Empty;

            if (data != null && data.Icon != null)
            {
                card.Icon.gameObject.SetActive(true);
                card.Icon.sprite = data.Icon;
            }
            else
            {
                card.Icon.gameObject.SetActive(false);
            }

            card.Bg.color = StatusColor(snap.Status);
        }

        private Color StatusColor(EventStatus status)
        {
            switch (status)
            {
                case EventStatus.Responding: return CardColorResponding;    // 焦点高亮
                case EventStatus.RewardsOffered: return CardColorRewards;
                default: return CardColorPublished;
            }
        }

        // ---------------------------------------------------------------------
        //  点击：Focus → 开窗（之后的一切在牌桌里）
        // ---------------------------------------------------------------------
        private void OnCardClicked(string instanceId)
        {
            var registry = Services.Get<IEventRegistry>();
            if (registry == null)
            {
                Debug.LogWarning("[Events][UI] 点卡时事件系统还没就绪，忽略。");
                return;
            }

            if (!registry.Focus(instanceId))
            {
                Debug.LogWarning($"[Events][UI] Focus({instanceId}) 被拒绝 —— 可能已结算，或当前状态不允许切换焦点。");
                return;
            }

            if (_window == null)
            {
                Debug.LogWarning("[Events][UI] 牌桌窗口没建出来（[EventTableWindow] 丢了？）。");
                return;
            }

            _window.Open();     // 先开（激活层级），再建看板 —— 看板的 OnEnable/布局都要在激活态下跑
            EnsureBoard();
        }

        // ---------------------------------------------------------------------
        //  牌桌内容：首次开窗时现建 EventChainBoardView
        // ---------------------------------------------------------------------
        private void EnsureBoard()
        {
            if (_board != null || _window == null) return;

            var content = _window.Content;
            if (content == null)
            {
                Debug.LogWarning("[Events][UI] 牌桌窗口没有内容区 [Content]，看板建不出来。");
                return;
            }

            // ① 卡片父节点（看板把它当“画板”，卡片都往它里画）
            var cards = NewRect("Cards", content);
            cards.anchorMin = Vector2.zero;
            cards.anchorMax = Vector2.one;
            cards.offsetMin = Vector2.zero;
            cards.offsetMax = Vector2.zero;
            // ★ 看板的尺寸是按 Constant Pixel Size 调的，这里整体缩一下（见 BoardScale 的注释）
            cards.localScale = new Vector3(BoardScale, BoardScale, 1f);

            // ② 顶部状态文字
            var titleRt = NewRect("BoardTitle", content);
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = Vector2.zero;
            titleRt.sizeDelta = new Vector2(0f, 28f);
            var title = NewText(titleRt, 16, TextAnchor.MiddleLeft, 0f);
            title.color = new Color(0.84f, 0.86f, 0.90f, 1f);

            // ③ 底部投放区：拖手牌进来 = 回应这条事件
            var dropRt = NewRect("DropZone", content);
            dropRt.anchorMin = new Vector2(0f, 0f);
            dropRt.anchorMax = new Vector2(1f, 0f);
            dropRt.pivot = new Vector2(0.5f, 0f);
            dropRt.anchoredPosition = Vector2.zero;
            dropRt.sizeDelta = new Vector2(0f, 72f);

            var dropImg = dropRt.gameObject.AddComponent<Image>();
            dropImg.color = new Color(0.15f, 0.18f, 0.24f, 0.92f);

            var dropZone = dropRt.gameObject.AddComponent<HandCardDropZone>();
            // ★ Custom：走 DropRequested 自己处理，不连 HandCardHud 的 _dropZones
            dropZone.Configure(HandCardDropAction.Custom, dropImg.color, new Color(0.22f, 0.30f, 0.42f, 1f));

            // ④ 看板自己：挂在内容区上，然后把三个引用塞进去
            _board = content.gameObject.AddComponent<EventChainBoardView>();
            _board.Bind(cards, title, dropZone);

            if (Log) Debug.Log("[Events][UI] 牌桌看板已建好（EventChainBoardView.Bind）。");
        }

        // ---------------------------------------------------------------------
        //  Unity 输入用 EventSystem 的体检（★ 必须在场景加载完之后查，见 Start）
        // ---------------------------------------------------------------------
        private void WarnIfNoInputEventSystem()
        {
            // ★ 注意这里说的是 UnityEngine.EventSystems.EventSystem（管"点得动"），
            //   和 Snowrail.Events.EventSystem（管事件内容）是两个东西。
            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;

            Debug.LogWarning("[Events][UI] 当前场景里没有 UnityEngine.EventSystems.EventSystem " +
                             "⇒ 牌堆和牌桌窗口都点不动。请在场景里放一个（本计划 D6 暂不统一管它）。");
        }

        // ---------------------------------------------------------------------
        //  建骨架
        // ---------------------------------------------------------------------
        private void EnsureCanvas()
        {
            var self = (RectTransform)transform;
            self.anchorMin = Vector2.zero;
            self.anchorMax = Vector2.one;
            self.offsetMin = Vector2.zero;
            self.offsetMax = Vector2.zero;
            self.localScale = Vector3.one;

            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // ★ sortingOrder 必须由脚本设：UIManager.LoadUIPrefab 会在 Instantiate 之后
            //   把它改成 LayerSortingOrder(100)，所以 Start 里还会再补一次。
            canvas.sortingOrder = SortingOrder;          // 盖在 [UILayer](100) 上，低于转场黑幕(32767)

            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            // ★ CanvasScaler 的**模式交给预制体**（EventUI.prefab 用 Constant Pixel Size，和 InteriorUI 一致）。
            //   这里只保证组件存在，**不覆盖**它的设置 —— 脚本每次 Awake 去改会和预制体打架。
            if (GetComponent<CanvasScaler>() == null) gameObject.AddComponent<CanvasScaler>();
        }

        private void BuildPileRoot()
        {
            var go = new GameObject("[Pile]", typeof(RectTransform));
            _pileRoot = (RectTransform)go.transform;
            _pileRoot.SetParent(transform, false);
            _pileRoot.anchorMin = _pileRoot.anchorMax = new Vector2(1f, 1f);
            // ★ pivot = (0,1)：容器的**左边缘**固定在“离右边距 MaxPileWidth”处。
            //   宽度又是按 MaxCards 算死的 ⇒ 新出的事件牌只往右长，**旧的不会被往左挤**。
            _pileRoot.pivot = new Vector2(0f, 1f);
            _pileRoot.anchoredPosition = new Vector2(-(Margin.x + MaxPileWidth), -Margin.y);
            _pileRoot.sizeDelta = new Vector2(MaxPileWidth, CardSize.y);
            _pileRoot.localScale = Vector3.one;
        }

        /// <summary>容器宽度：按上限张数算 ⇒ 张数变化时左边缘不动。</summary>
        private float MaxPileWidth => Mathf.Max(1, MaxCards - 1) * StepX + CardSize.x;

        private void BuildWindow()
        {
            // ★ 窗口必须是 Canvas 的**独立子节点**，不能挂在 Canvas 根（[EventUILayer]）上，
            //   否则 SetAsLastSibling 作用到 Canvas 根本身，排序就没意义了。
            var go = new GameObject("[EventTableWindow]", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.localScale = Vector3.one;

            _window = go.AddComponent<EventTableWindowView>();   // 它自己的 Awake 建内容并默认收起
        }

        // ---------------------------------------------------------------------
        //  小工具
        // ---------------------------------------------------------------------
        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        private Text NewText(RectTransform rt, int size, TextAnchor anchor, float lineSpacing)
        {
            var t = rt.gameObject.AddComponent<Text>();
            // ★ 旧版 UnityEngine.UI.Text + LegacyRuntime.ttf：TMP 默认字体没有汉字，会变方块 □
            if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.font = _uiFont;
            t.fontSize = size;
            t.color = InkColor;
            t.alignment = anchor;
            t.lineSpacing = lineSpacing;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }
    }
}
