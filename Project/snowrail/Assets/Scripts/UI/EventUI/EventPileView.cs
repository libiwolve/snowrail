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
//  ★ 生存在哪（2026-10-22 定：**直接把预制体拖进场景**）：
//      · 预制体：Assets/Prefabs/UI/EventUI.prefab（菜单 Tools/Snowrail/生成 EventUI 预制体）
//      · 哪个场景需要事件 UI，就把这个预制体拖进那个场景的 Canvas 层（= 一个 PrefabInstance，引用而非复制）
//      · 编辑模式在 Hierarchy 里看得见、能直接摆位置、Inspector 里能调参
//      · 预制体里的 Canvas 用 **ScaleWithScreenSize(1920×1080, match 0.5)**（和 InteriorUI 一致），
//        布局按参考分辨率缩放，不会因为 Game 视图分辨率变化而丢失位置
//    逻辑那层（Snowrail.Events.EventSystem）**仍是全局常驻** —— 事件列表要跨场景存活。
//
//  ★ 2026-10-22 删掉了 `EventUIHost`（场景里挂个空节点 + 拖预制体引用，运行时 LoadUIPrefab）。
//    原因：两条并存的路里实际走的是“直接拖”，而 Host 那条还会让**编辑模式看不见内容**
//    （只剩个空节点）—— 正好抵消了“做成预制体就是为了可见可摆”的初衷。
//
//  ★ 布局（用户 2026-10-20 明确）：
//    卡片**同一 y 高度、纯横向重叠**，靠 z（sibling 渲染顺序）压叠 —— 像摊开的一手扑克牌，
//    **不是**上下错位。越靠右越后画 ⇒ 右边那张盖在左边那张上面。
//
//  ★ 绑定时机：GameManager 在 BeforeSceneLoad 就把事件系统建好了，所以场景 OnEnable 时
//    Services.Get<IEventRegistry>() 正常已经可用。为防万一（比如你在编辑器里手动换过牌库），
//    TryBind 仍会在 Start / Update 里重试，拿到就订阅并停掉重试。
// =============================================================================
using System;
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

        [Header("Canvas")]
        [Tooltip("要低于转场黑幕，高于 UIManager 的 [UILayer]。默认取 UISortingOrder.EventUI(110)。")]
        public int SortingOrder = UISortingOrder.EventUI;
        public event Action<string, RectTransform> CardShown;
        public event Action<string> CardOpened;

        [Header("配色")]
        public Color CardColorPublished = new Color(0.93f, 0.90f, 0.82f, 0.97f);
        public Color CardColorResponding = new Color(1.00f, 0.85f, 0.42f, 1.00f);   // 焦点高亮
        public Color CardColorRewards = new Color(1.00f, 0.95f, 0.78f, 0.97f);
        public Color InkColor = new Color(0.10f, 0.11f, 0.14f, 1f);

        [Header("悬挂牌入场（落下、回弹、绕上沿晃停）")]
        [Tooltip("新卡从上方滑到位的时长（秒）。")]
        public float EntranceDuration = 0.65f;

        [Tooltip("起步位置比最终位置高多少像素。")]
        public float EntranceRise = 780f;

        [Min(0)] public float EntranceSwingSeconds = 1.8f;
        [Range(0,25)] public float EntranceSwingDegrees = 12f;
        [Min(0)] public float EntranceBounce = 18f;

        [Tooltip("淡入时长（秒）。★ 3D 卡没有 CanvasGroup，首版固定 0（只留位移）。")]
        public float EntranceFadeDuration = 0f;

        [Tooltip("滑入缓动：x = 归一化时间，y = 归一化位移。")]
        public AnimationCurve EntranceEase = new AnimationCurve(new Keyframe(0,0,0,0),new Keyframe(1,1,2,2));

        [Header("调试")]
        public bool Log = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private IEventRegistry _registry;
        private RectTransform _pileRoot;
        private EventTableWindowView _window;
        private EventTableView _table;           // 窗口里的小牌桌（首次开窗时现建）

        // ---- 3D 化：牌堆自己的渲染层（每方一个，见设计文档三·六）----
        private CardStageRenderer _stage;
        private static GameObject _placeholderPrefab;

        /// <summary>卡片节点（按 InstanceId 复用，不整批销毁重建）。</summary>
        private readonly Dictionary<string, CardRefs> _cards = new Dictionary<string, CardRefs>();
        private readonly List<string> _scratchIds = new List<string>();       // 复用的小缓冲，避免每次分配
        private readonly List<IEventSnapshot> _visible = new List<IEventSnapshot>();

        /// <summary>正在播入场动画的卡（★ 用 Update 推进，不用协程：协程会在组件禁用/未激活时静默不跑）。</summary>
        private readonly List<CardRefs> _entering = new List<CardRefs>();

        /// <summary>一张卡的几个引用（避免每次 GetComponentInChildren）。</summary>
        private sealed class CardRefs
        {
            public GameObject Root;
            public RectTransform Rt;

            /// <summary>代理的命中区（alpha=0，看得见的是 3D 卡）。</summary>
            public Image Bg;

            /// <summary>代理背后的 3D 卡（由 CardStageRenderer 渲染进 RT）。</summary>
            public Transform Model;

            /// <summary>当前模型是按哪份 CardData 建的；事件推进换了卡面时用来判断要不要重建。</summary>
            public CardData ModelSource;

            /// <summary>淡入用。★ 3D 卡没有 CanvasGroup，所以 EntranceFadeDuration 取 0 时它不参与视觉。</summary>
            public CanvasGroup Group;

            /// <summary>正在播入场动画（此时 ApplyCard 不要改 anchoredPosition，否则会打断它）。</summary>
            public bool Entering;

            /// <summary>入场动画的起点（终点 - 上方偏移）。</summary>
            public Vector2 EnterStart;

            /// <summary>入场动画已经跑了多少秒。</summary>
            public float EnterElapsed;
            public int EnterFrame;

            /// <summary>入场动画的终点（= index * StepX）。index 变化时跟着走。</summary>
            public Vector2 TargetPosition;
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void Awake()
        {
            EnsureCanvas();
            EnsureStructure();
            EnsureStage();
        }

        /// <summary>
        /// 牌堆自己的渲染层：正交相机 → RT → 透明 RawImage，覆盖入场经过的屏幕区域。
        /// ★ 和手牌那个 Stage 是两个实例：牌堆在 Canvas 110、手牌在 100，一个 RawImage 做不到两种排序。
        /// </summary>
        private void EnsureStage()
        {
            if (_stage != null || _pileRoot == null) return;
            // The fall starts above the pile. A pile-sized render target clips that motion.
            _stage = CardStageRenderer.Create("[CardStage-Pile]", (RectTransform)transform, fullscreen: true);
            _stage.Surface.transform.SetSiblingIndex(_pileRoot.GetSiblingIndex()+1);
        }

        private void OnDestroy()
        {
            if (_stage != null) Destroy(_stage.gameObject);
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
            for (int i = _scratchIds.Count - 1; i >= 0; i--)
            {
                if (_cards.TryGetValue(_scratchIds[i], out var dead))
                {
                    DestroyModel(dead);
                    if (dead.Root != null) Destroy(dead.Root);
                }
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
                bool isNew = !_cards.TryGetValue(snap.InstanceId, out var card) || card.Root == null;
                if (isNew)
                {
                    card = BuildCard(snap.InstanceId);
                    _cards[snap.InstanceId] = card;
                }

                ApplyCard(card, snap, i);

                // ★ 只有新建的卡播入场动画。已有卡不重播；"前面有卡被移除导致 index 前移"也不播，
                //   否则列表一变就集体滑动，像在发牌。
                if (isNew) BeginEntrance(card);
                if (isNew) CardShown?.Invoke(snap.InstanceId, card.Rt);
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

            // ★ 代理：只负责“占位 + 点击”，本身完全透明（看得见的是 RT 里的 3D 卡）
            refs.Root = new GameObject("Card_" + instanceId, typeof(RectTransform));
            refs.Rt = (RectTransform)refs.Root.transform;
            refs.Group = refs.Root.AddComponent<CanvasGroup>();
            refs.Rt.SetParent(_pileRoot, false);
            refs.Rt.anchorMin = refs.Rt.anchorMax = new Vector2(0f, 1f);   // 容器左上角起排
            refs.Rt.pivot = new Vector2(.5f, 1f);
            refs.Rt.sizeDelta = CardSize;
            refs.Rt.localScale = Vector3.one;

            refs.Bg = refs.Root.AddComponent<Image>();
            refs.Bg.color = new Color(0f, 0f, 0f, 0f);   // alpha=0 但保留 raycast
            refs.Bg.raycastTarget = true;

            var button = refs.Root.AddComponent<Button>();
            button.targetGraphic = refs.Bg;
            button.onClick.AddListener(() => OnCardClicked(instanceId));   // id 永远不变，闭包安全

            return refs;
        }

        /// <summary>给这张事件卡配一个 3D 模型（没配 ModelPrefab 就用占位卡）。</summary>
        private void SpawnModel(CardRefs card, CardData data)
        {
            DestroyModel(card);
            card.ModelSource = data;
            if (_stage == null || data == null) return;

            var prefab = data.ModelPrefab != null ? data.ModelPrefab : Placeholder;
            if (prefab == null) return;

            var model = Instantiate(prefab, _stage.StageRoot, false);
            model.name = "Model_" + data.Id;
            _stage.Track(model.transform);
            card.Model = model.transform;
        }

        private void DestroyModel(CardRefs card)
        {
            if (card == null || card.Model == null) return;

            if (_stage != null) _stage.Untrack(card.Model);
            Destroy(card.Model.gameObject);
            card.Model = null;
        }

        private static GameObject Placeholder
        {
            get
            {
                if (_placeholderPrefab == null)
                    _placeholderPrefab = Resources.Load<GameObject>("Cards/Card_Placeholder");
                return _placeholderPrefab;
            }
        }

        private void ApplyCard(CardRefs card, IEventSnapshot snap, int index)
        {
            // 排列：同一高度，纯横向 + sibling 递增（z 轴压叠）
            card.TargetPosition = new Vector2(index * StepX + CardSize.x*.5f, 0f);

            // ★ 入场动画期间位置由动画接管，这里不能写，否则第一帧就被拽到终点。
            if (!card.Entering) card.Rt.anchoredPosition = card.TargetPosition;

            card.Rt.SetSiblingIndex(index);

            // 卡面：字已经在贴图里，所以只需要“模型跟着卡面走”。
            // ★ 不能只在 BuildCard 时建：事件可能推进到下一张 blueprint，模型得跟着换。
            CardData data = snap.Blueprint != null ? snap.Blueprint : snap.CurrentCard;
            if (data != card.ModelSource) SpawnModel(card, data);
        }

        /// <summary>
        /// 开始入场动画：从上方 <see cref="EntranceRise"/> 处滑到自己的槽位，同时淡入。
        /// 落下后绕上沿衰减摆动；只对新事件播放，不重播已有卡。
        /// ★ 落地后**常驻**：不淡出、不消失、不需要玩家点击 —— 这是牌堆的卡，不是弹窗。
        /// ★ 推进在 <see cref="Update"/> 里做，不用协程。
        /// </summary>
        private void BeginEntrance(CardRefs card)
        {
            if (card == null || card.Rt == null) return;

            card.Entering = true;
            card.EnterElapsed = 0f;
            card.EnterFrame = Time.frameCount;
            card.EnterStart = card.TargetPosition + new Vector2(0f, Mathf.Max(CardSize.y+Margin.y+40, EntranceRise));
            card.Rt.localRotation = Quaternion.identity;

            card.Rt.anchoredPosition = card.EnterStart;
            if (card.Group != null) card.Group.alpha = EntranceFadeDuration > 0f ? 0f : 1f;

            if (!_entering.Contains(card)) _entering.Add(card);

            if (Log) Debug.Log($"[Events][UI] 卡片入场：{card.Root.name}（{EntranceDuration:0.##}s）");
        }

        private void Update()
        {
            if (_entering.Count > 0) StepEntrance();
        }

        /// <summary>
        /// 把每张代理的位置/大小写给它的 3D 卡。
        /// 代理提供位置和绕上沿的旋转；渲染层跟随，同一命中区域也随之摆动。
        /// </summary>
        private void LateUpdate()
        {
            if (_stage == null || _cards.Count == 0) return;

            foreach (var pair in _cards)
            {
                var card = pair.Value;
                if (card == null || card.Model == null || card.Rt == null) continue;
                _stage.Place(card.Model, card.Rt, card.Rt.GetSiblingIndex(), followProxyRoll: true);
            }
        }

        private void StepEntrance()
        {
            // A loading frame can exceed the entire entrance duration. Keep a visible
            // entrance after a stall without changing the game clock or pause behavior.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            float duration = Mathf.Max(0.0001f, EntranceDuration);

            for (int i = _entering.Count - 1; i >= 0; i--)
            {
                CardRefs card = _entering[i];
                if (card == null || card.Rt == null)
                {
                    _entering.RemoveAt(i);
                    continue;
                }

                // The current frame's delta also includes work before this card existed.
                if (Time.frameCount == card.EnterFrame) continue;
                card.EnterElapsed += dt;
                float t = Mathf.Clamp01(card.EnterElapsed / duration);

                // 终点每帧重读：期间可能有别的卡消失导致 index 前移
                float eased = EntranceEase != null ? EntranceEase.Evaluate(t) : t*t;
                card.Rt.anchoredPosition = Vector2.LerpUnclamped(card.EnterStart, card.TargetPosition, eased);
                float settling = Mathf.Max(0, card.EnterElapsed-duration);
                float settleT = Mathf.Clamp01(settling/Mathf.Max(.0001f,EntranceSwingSeconds));
                float envelope = (1-settleT)*(1-settleT);
                float angle = EntranceSwingDegrees*Mathf.Sin(settling*11)*envelope;
                card.Rt.localRotation = Quaternion.Euler(0,0,angle);
                if (t>=1f)
                    card.Rt.anchoredPosition = card.TargetPosition + Vector2.up*(EntranceBounce*Mathf.Sin(settling*15)*Mathf.Exp(-settling*7)*envelope);

                if (card.Group != null && EntranceFadeDuration > 0f)
                    card.Group.alpha = Mathf.Clamp01(card.EnterElapsed / EntranceFadeDuration);

                if (t >= 1f && settling >= EntranceSwingSeconds)
                {
                    card.Rt.anchoredPosition = card.TargetPosition;
                    card.Rt.localRotation = Quaternion.identity;
                    if (card.Group != null) card.Group.alpha = 1f;
                    card.Entering = false;
                    _entering.RemoveAt(i);
                }
            }
        }

        // ★ 原来是 StatusColor(status) 给卡牌底色（Responding 变金色）。
        //   3D 化后代理是全透明的，颜色只能从卡本体来 ——
        //   TODO：状态高亮改成“给 3D 卡加描边/浅色光晕”，或把代理放到 RawImage 之上描边。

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

            _window.Open();                       // 先开（激活层级），再建/绑定小牌桌
            EnsureTable(instanceId);
            CardOpened?.Invoke(instanceId);
        }

        public void OpenEvent(string instanceId) => OnCardClicked(instanceId);

        // ---------------------------------------------------------------------
        //  牌桌内容：首次开窗时现建 EventTableView，之后只换事件
        // ---------------------------------------------------------------------
        private void EnsureTable(string instanceId)
        {
            if (_window == null) return;

            if (_table == null)
            {
                if (_window.Table == null)
                {
                    Debug.LogWarning("[Events][UI] 牌桌窗口没有 [Table] 节点，小牌桌建不出来。");
                    return;
                }

                _table = _window.Table.gameObject.AddComponent<EventTableView>();
                _table.Configure(_window);
                if (Log) Debug.Log("[Events][UI] 小牌桌已建好（EventTableView）。");
            }

            _table.Bind(Services.Get<IEventRegistry>(), instanceId);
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
        //  建骨架（**幂等**：预制体里已经摆好的就直接认领）
        // ---------------------------------------------------------------------

        /// <summary>牌堆容器 / 牌桌窗口节点名。预制体与代码两边必须一致。</summary>
        internal const string PileNodeName = "[Pile]";
        internal const string WindowNodeName = "[EventTableWindow]";

        /// <summary>
        /// 确保 [Pile] / [EventTableWindow] 存在。**编辑器生成预制体时也会调它** ——
        /// 这样这两个节点（以及窗口内部的 Panel/Viewport/Table…）真的会进预制体，
        /// 编辑模式在 Hierarchy 里看得见、能在 Inspector 里摆。
        /// </summary>
        public void EnsureStructure()
        {
            EnsurePileRoot();
            EnsureWindow();
        }

        /// <summary>
        /// 只做"预制体给不了"的那部分：SetActive 之后的 sortingOrder 修正。
        /// ★ 2026-10-21 架构复盘：原来这里还在补 Canvas / GraphicRaycaster / CanvasScaler、
        ///   还把整个 RectTransform 拉成全屏 —— 而这些东西预制体里全都配好了，
        ///   等于同一份结构有两个来源。现在结构以**预制体为准**，这里只：
        ///     · 修正 sortingOrder（<c>UIManager.LoadUIPrefab</c> 会在 Instantiate 之后覆盖它）
        ///     · 缺组件时告警（不悄悄补 —— 悄悄补会掩盖预制体配错）
        /// </summary>
        private void EnsureCanvas()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning($"[Events][UI] {name} 上没有 Canvas —— EventUI 预制体配错了。", this);
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = SortingOrder;
            }

            if (GetComponent<GraphicRaycaster>() == null)
                Debug.LogWarning($"[Events][UI] {name} 上没有 GraphicRaycaster —— 牌堆和窗口会点不动。", this);

            if (GetComponent<CanvasScaler>() == null)
                Debug.LogWarning($"[Events][UI] {name} 上没有 CanvasScaler —— 字号会跟分辨率漂。", this);
        }

        private void EnsurePileRoot()
        {
            Transform found = transform.Find(PileNodeName);
            if (found is RectTransform existing) _pileRoot = existing;
            else
            {
                var go = new GameObject(PileNodeName, typeof(RectTransform));
                _pileRoot = (RectTransform)go.transform;
                _pileRoot.SetParent(transform, false);
            }

            // ★ pivot = (0,1)：容器的**左边缘**固定在“离右边距 MaxPileWidth”处。
            //   宽度又是按 MaxCards 算死的 ⇒ 新出的事件牌只往右长，**旧的不会被往左挤**。
            _pileRoot.anchorMin = _pileRoot.anchorMax = new Vector2(1f, 1f);
            _pileRoot.pivot = new Vector2(0f, 1f);
            _pileRoot.anchoredPosition = new Vector2(-(Margin.x + MaxPileWidth), -Margin.y);
            _pileRoot.sizeDelta = new Vector2(MaxPileWidth, CardSize.y);
            _pileRoot.localScale = Vector3.one;
        }

        /// <summary>容器宽度：按上限张数算 ⇒ 张数变化时左边缘不动。</summary>
        private float MaxPileWidth => Mathf.Max(1, MaxCards - 1) * StepX + CardSize.x;

        private void EnsureWindow()
        {
            // ★ 窗口必须是 Canvas 的**独立子节点**，不能挂在 Canvas 根（[EventUILayer]）上，
            //   否则 SetAsLastSibling 作用到 Canvas 根本身，排序就没意义了。
            Transform found = transform.Find(WindowNodeName);
            RectTransform rt;
            if (found is RectTransform existing) rt = existing;
            else
            {
                var go = new GameObject(WindowNodeName, typeof(RectTransform));
                rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.localScale = Vector3.one;
            }

            _window = rt.GetComponent<EventTableWindowView>();
            if (_window == null) _window = rt.gameObject.AddComponent<EventTableWindowView>();

            // ★ 不依赖 Awake：预制体里的窗口节点可能是 inactive 的，那种情况 Awake 不会跑
            _window.EnsureBuilt();
        }

        // ---------------------------------------------------------------------
        //  小工具
        // ---------------------------------------------------------------------
        // ★ 原来这里有 NewRect / NewText（Icon + 标题 + 描述的 2D 绘制），
        //   3D 化后字已经在 face 贴图里，全部删掉。
    }
}
