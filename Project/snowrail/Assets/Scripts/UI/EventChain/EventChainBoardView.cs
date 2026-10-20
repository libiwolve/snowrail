// =============================================================================
//  EventChainBoardView.cs —— 事件链看板：把「一条事件链」画成一排白色卡片 + 箭头
//  归属：UI（表现层）。
//
//  【它做什么】
//    订阅 IEventRegistry.Changed，把当前这条事件链画出来（纯只读）：
//      · 走过的一排：每一步一张牌（EventStep.Card = Event 牌），卡与卡之间一根箭头，
//        箭头上写 EventStep.TakenEdgeLabel（"当时为什么拐到这一步"）。
//      · 下一跳预览：当前节点每根出边（EventEdgeView）各画一张半透明卡（ToCard）。
//        箭头亮 / 灰 = EventEdgeView.Available，灰的时候卡上写 BlockedReason（人话）。
//      · 槽位一行：EventGraphView.Slots —— 显示"这个槽位要什么牌"（Action 牌）。
//      · 奖励一行：状态到 RewardsOffered 时，把 IEventSnapshot.OfferedRewards 三张 Reward 牌摆出来。
//
//  【卡面显示什么】
//    显示**对应类型的真牌**（用户裁定 Q4）：链上是 Event 牌、槽位是待拖入的 Action 牌、
//    末尾是三张 Reward 牌。牌名取 CardData.DisplayName，副行是节点 id / 槽位要求。
//
//  【它刻意不做的事】
//    - 不实现 IUISystem（那是按 Figma 填的，见 Docs/Architecture.md）。
//    - 不碰事件流程：不开链、不回应、不领奖 —— 只读数据、只画。
//    - 不发明触发规则。开发期只有一个手动入口：TEST: Chain 按钮 / F8。
//
//  【为什么只画"实际链"，不画整张图】
//    GetView(instanceId) 给的是「当前节点 + 它的下一跳 + 走过的历史」，正好够画
//    "已经走过的线"和"下一跳预览"。第二跳之后的节点属于整张图，要自己从
//    EventSystem.Catalog 遍历 —— 本轮按 Q2 裁定不做。
//
//  【为什么用旧版 UnityEngine.UI.Text 而不是 TextMeshPro】
//    与 EventCardSlideInView / Cards/HandCardHud.cs 保持一致：TMP 默认字体
//    （LiberationSans SDF）没有汉字，而节点 Label 是中文，会渲染成方块。
//
//  【为什么不每帧轮询】
//    IEventRegistry 明确要求订阅 Changed（见 IEventRegistry.cs 第 9 行）。
//    另外 GetView 的快照在玩家 Respond 之后就作废了，所以每次 Changed 都重新取一份。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Cards;
using Snowrail.Core;
using Snowrail.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>
    /// 事件链看板：把一条事件链画成「走过的白卡 + 箭头 + 下一跳预览 + 槽位 + 奖励」。
    /// ★ 演示级表现层，不含任何玩法逻辑。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EventChainBoardView : MonoBehaviour
    {
        // ─────────────────────────────────────────────────────────────────────
        //  引用（由 Editor 构建脚本连线；运行时也允许改）
        // ─────────────────────────────────────────────────────────────────────
        [Header("引用")]
        [Tooltip("卡片与箭头的父节点。所有卡片的坐标都相对它算，由构建脚本连线。")]
        [SerializeField] private RectTransform _board;

        [Tooltip("顶部那行状态文字。")]
        [SerializeField] private Text _title;

        [Tooltip("卡片背景用的九宫格贴图。留空也能看 —— Image 没有 sprite 时会画成一个纯色方块。")]
        [SerializeField] private Sprite _cardSprite;

        [Tooltip("看板自己的投放区：把手牌拖到这里 = 对当前事件提交一次回应。由构建脚本连线。")]
        [SerializeField] private HandCardDropZone _dropZone;

        // ─────────────────────────────────────────────────────────────────────
        //  尺寸
        //
        //  ★ 2026-10-13 整体放大：这套数字按 1.4 倍调的。原因是 SampleScene 的
        //    Canvas 是 Constant Pixel Size（m_UiScaleMode: 0、m_ScaleFactor: 1），
        //    卡片尺寸就是**真实像素**：原来 150×88 的卡在 1920×1080 下只有 150px 宽，
        //    副行 10px 字号基本看不清。放大后主行 6 张卡宽约 1370px，仍在屏幕内。
        // ─────────────────────────────────────────────────────────────────────
        [Header("尺寸")]
        [SerializeField] private Vector2 _cardSize = new Vector2(210f, 123f);

        [Tooltip("下一跳预览卡 / 槽位卡 / 奖励卡的尺寸。")]
        [SerializeField] private Vector2 _smallSize = new Vector2(196f, 112f);

        [Tooltip("同一行里两张卡之间的水平间距。")]
        [SerializeField] private float _gap = 64f;

        [Tooltip("行与行之间的垂直间距。")]
        [SerializeField] private float _rowGap = 72f;

        [Tooltip("★ 历史最多画几张（EventEngine.MaxPathLength 上限是 64，全画会跑出屏幕）。超出的部分只写一行小字。")]
        [SerializeField] private int _maxVisibleLane = 6;

        // ─────────────────────────────────────────────────────────────────────
        //  配色（卡是白的，所以卡上的字必须是深色）
        // ─────────────────────────────────────────────────────────────────────
        [Header("配色")]
        [SerializeField] private Color _cardColor = new Color(1f, 1f, 1f, 0.97f);
        [SerializeField] private Color _cardColorPast = new Color(1f, 1f, 1f, 0.80f);
        [SerializeField] private Color _ghostColor = new Color(1f, 1f, 1f, 0.34f);
        [SerializeField] private Color _slotColor = new Color(0.86f, 0.93f, 1f, 0.36f);
        [SerializeField] private Color _rewardColor = new Color(1f, 0.93f, 0.70f, 0.97f);
        [SerializeField] private Color _arrowLit = new Color(0.96f, 0.96f, 0.96f, 1f);
        [SerializeField] private Color _arrowDim = new Color(1f, 1f, 1f, 0.26f);
        [SerializeField] private Color _inkColor = new Color(0.10f, 0.12f, 0.16f, 1f);
        [SerializeField] private Color _titleColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        [SerializeField] private Color _hintColor = new Color(0.98f, 0.72f, 0.35f, 1f);

        // ─────────────────────────────────────────────────────────────────────
        //  开发期手动触发
        // ─────────────────────────────────────────────────────────────────────
        [Header("手动触发（开发期）")]
        [Tooltip("允许用键盘发一条链来试看板。")]
        [SerializeField] private bool _enableTestKey = true;

        [Tooltip("发一条链的快捷键。屏幕左上角那颗「开始事件链」按钮走的是同一个方法。")]
        [SerializeField] private KeyCode _testKey = KeyCode.F8;

        [Tooltip("进 Play 就自动发一条链（演示用）。构建脚本会置 true；关掉后只能靠按钮或热键开链。")]
        [SerializeField] private bool _autoStartOnPlay = false;

        // ─────────────────────────────────────────────────────────────────────
        //  运行时
        // ─────────────────────────────────────────────────────────────────────
        private IEventRegistry _registry;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private static Font _uiFont;

        /// <summary>当前画的是哪条事件（没有事件时为空）。</summary>
        public string ShownInstanceId { get; private set; }

        /// <summary>当前画出来的节点数量（验证脚本用它判断"真的画出来了"）。</summary>
        public int SpawnedCount => _spawned.Count;

        // ─────────────────────────────────────────────────────────────────────
        //  运行时绑定（2026-10-20 新增，给 EventPileView 的牌桌窗口用）
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// ★ 把三个引用塞进来，然后立刻画一次。
        /// 为什么需要：本类的引用（`_board` / `_title` / `_cardSprite` / `_dropZone`）全是
        /// <c>[SerializeField] private</c>，由 <c>EventChainBoardBuilder</c> 在编辑器里连好；
        /// **运行时 new 出来的实例四个全是 null**，而 <see cref="Refresh"/> 第一行就是
        /// `if (_board == null) return;` ⇒ 不 Bind 就是"什么都没画"。
        /// ★ 只做绑定 + 画一次：取数（`PickSnapshot`）和绘制逻辑一行都不改。
        /// </summary>
        public void Bind(RectTransform board, Text title, HandCardDropZone dropZone)
        {
            _board = board;
            _title = title;
            _dropZone = dropZone;

            SubscribeDropZone();
            Refresh();
        }

        // ─────────────────────────────────────────────────────────────────────
        //  生命周期
        // ─────────────────────────────────────────────────────────────────────

        private void OnEnable()
        {
            TryBind();
            SubscribeDropZone();
            Refresh();
        }

        private void Start()
        {
            // 事件系统由 GameManager 在 BeforeSceneLoad 引导，正常在 OnEnable 时就绪；
            // 万一没就绪（例如在编辑器里手动 Initialize），这里再试一次。
            TryBind();
            SubscribeDropZone();
            Refresh();

            // ★ 演示用：进 Play 直接起一条链，玩家不用先点按钮或按热键。
            if (_autoStartOnPlay) TestChain();
        }

        private void OnDisable()
        {
            UnsubscribeDropZone();

            if (_registry != null)
            {
                _registry.Changed -= Refresh;
                _registry = null;   // ★ 必须置空，否则 OnEnable 的 TryBind 会以为"没变"而不再订阅
            }
        }

        /// <summary>
        /// 把看板自己的投放区接上。★ 这个区**不**连 HandCardHud 的 _dropZones ——
        /// 它的 HandCardDropAction 是 Custom，HUD 的 switch 里没有这个分支。
        /// </summary>
        private void SubscribeDropZone()
        {
            if (_dropZone == null) return;
            _dropZone.DropRequested -= OnCardDropped;
            _dropZone.DropRequested += OnCardDropped;
        }

        private void UnsubscribeDropZone()
        {
            if (_dropZone == null) return;
            _dropZone.DropRequested -= OnCardDropped;
        }

        private void Update()
        {
            if (_enableTestKey && Input.GetKeyDown(_testKey)) TestChain();
        }

        /// <summary>拿到（或换掉）事件注册表并重新订阅。重复调用是安全的。</summary>
        private void TryBind()
        {
            IEventRegistry registry = Services.Get<IEventRegistry>();
            if (ReferenceEquals(registry, _registry)) return;

            if (_registry != null) _registry.Changed -= Refresh;
            _registry = registry;
            if (_registry != null) _registry.Changed += Refresh;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  对外（也供 Editor 菜单 / 验证脚本调用）
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 开发期入口：发布一条事件并抢到焦点（= 开链），让看板立刻有东西可画。
        /// ★ 只走 IEventRegistry 的公开接口，不碰 EventSystem 内部，也不发明触发规则。
        /// </summary>
        [ContextMenu("测试：发布一条链")]
        public void TestChain()
        {
            IEventRegistry registry = Services.Get<IEventRegistry>();
            if (registry == null)
            {
                Debug.LogWarning("[Events][ChainBoard] 事件系统未初始化，发布不了。");
                return;
            }

            // blueprint 传 null → 由事件系统自己按"当前区域 + 地形"牌池抽一张事件牌。
            string id = registry.Publish(null);
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning("[Events][ChainBoard] 发布失败（未初始化 / 超过并存上限 / 牌库里没有 Kind = Event 的牌）。");
                return;
            }

            registry.Focus(id);
            Debug.Log($"[Events][ChainBoard] 已发布并聚焦：{id}。看板应立刻长出第一张卡。");
        }

        // ─────────────────────────────────────────────────────────────────────
        //  回应：把手牌拖进看板
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// 投放区回调：把拖进来的这张牌作为「回应」提交给当前事件。
        /// ★ 只调 IEventRegistry.Respond，槽位能不能放、出边走哪条都由事件系统自己判 ——
        ///   看板不重写判定（Accept 的逻辑在 EventSlot.Accepts，EventSystem.cs:866 与
        ///   EventEvaluator.cs:285 都调它，UI 不另起一份）。
        /// </summary>
        private void OnCardDropped(HandCardView card, HandCardDropAction action,
                                   UnityEngine.EventSystems.PointerEventData eventData)
        {
            if (card == null || card.Card == null) return;   // 空牌不提交

            IEventRegistry registry = Services.Get<IEventRegistry>();
            if (registry == null)
            {
                SetTitle("事件系统未初始化，拖进来的牌没人接。");
                Debug.LogWarning("[Events][ChainBoard] 拖放失败：事件系统未初始化。");
                return;
            }

            IEventSnapshot snapshot = PickSnapshot();
            if (snapshot == null)
            {
                SetTitle("当前没有事件链，拖进来的牌没人接。先点左上角「开始事件链」（或按 F8）发布一条。");
                return;
            }

            var played = new List<CardInstance>(1) { card.Card };
            bool ok = registry.Respond(snapshot.InstanceId, played);

            if (!ok)
            {
                // 事件系统把拒绝理由只打进了控制台（EventSystem.cs:364 / :372），
                // **没有**对外暴露类似 HandCardSystem.LastFailure 的属性，所以这里拿不到
                // 具体理由。标题行只能给"可能是什么 + 去哪看日志"。
                SetTitle($"『{card.Card.DisplayName}』没能提交。可能是槽位已满、没有槽位收这种牌，" +
                         $"或这条链当前不在回应阶段 —— 具体理由看控制台 [Events] 那两条警告。");
                Debug.LogWarning($"[Events][ChainBoard] 回应被拒绝（事件 {snapshot.InstanceId}）。");
                return;
            }

            // 成功：Respond 内部会触发 Changed，Refresh 由那条回调负责重画。
            // 这里只补一条日志，方便对着 [Events][ChainBoard] 追链。
            Debug.Log($"[Events][ChainBoard] 已提交回应『{card.Card.DisplayName}』（事件 {snapshot.InstanceId}）。");
        }

        /// <summary>
        /// 空回应：不放任何牌，直接往下走一格。
        /// ★ 这是事件系统里已定下的合法路径（EventSystem.cs:837-838：「空回应是合法的（Q8-A）：
        ///   没放满就按空回应结算，走兜底箭头」），看板只是把它接到按钮上。
        /// </summary>
        [ContextMenu("测试：空回应（往下走一格）")]
        public void RespondEmpty()
        {
            IEventRegistry registry = Services.Get<IEventRegistry>();
            if (registry == null)
            {
                SetTitle("事件系统未初始化，空回应没人接。");
                return;
            }

            IEventSnapshot snapshot = PickSnapshot();
            if (snapshot == null)
            {
                SetTitle("当前没有事件链。");
                return;
            }

            if (!registry.Respond(snapshot.InstanceId, null))
            {
                SetTitle("空回应没能提交（可能这条链当前不在回应阶段）—— 理由看控制台 [Events] 警告。");
                return;
            }

            Debug.Log($"[Events][ChainBoard] 已提交空回应（事件 {snapshot.InstanceId}）。");
        }

        /// <summary>清空看板并重画一次（Changed 回调走的就是它）。</summary>
        public void Refresh()
        {
            if (_board == null) return;

            ClearSpawned();

            if (_registry == null)
            {
                ShownInstanceId = null;
                SetTitle("事件系统未初始化（Services.Get<IEventRegistry>() 为空）。");
                return;
            }

            IEventSnapshot snapshot = PickSnapshot();
            if (snapshot == null)
            {
                ShownInstanceId = null;
                SetTitle($"当前没有事件链。点 TEST: Chain（或按 {_testKey}）发布一条。");
                return;
            }

            EventGraphView view = _registry.GetView(snapshot.InstanceId);
            if (view == null)
            {
                ShownInstanceId = null;
                SetTitle($"事件 {snapshot.InstanceId} 取不到图快照（GetView 返回 null）。");
                return;
            }

            ShownInstanceId = snapshot.InstanceId;
            SetTitle(BuildTitle(snapshot, view));

            float nextTop = -(_cardSize.y + _rowGap);
            float afterNextTop = nextTop - (_smallSize.y + _rowGap);

            // ① 走过的一排（含当前节点）
            RectTransform currentCard = BuildLane(view, out int laneCount);

            // ② 当前节点的下一跳预览 —— 奖励阶段不画（那时该看奖励，不是箭头）
            if (snapshot.Status == EventStatus.RewardsOffered)
            {
                BuildRewards(snapshot, nextTop);
            }
            else
            {
                BuildNextRow(view, currentCard, nextTop);

                // 空回应按钮：引擎每张牌都要有一次回应才肯往下走，没有它鼠标就会卡在这里。
                BuildSkipButton(snapshot);
            }

            // ③ 槽位一行
            BuildSlots(view, afterNextTop);

            // ④ 历史被截断时的提示
            if (view.History != null && view.History.Count > laneCount)
            {
                MakeLabel($"前面还有 {view.History.Count - laneCount} 步没画出来",
                          new Vector2(0f, afterNextTop - _rowGap - 24f), 11);
            }
        }

        // ─────────────────────────────────────────────────────────────────────
        //  四块内容
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>画「走过的路」：一排白卡 + 卡间箭头。返回当前节点那张卡，并回传画出来的张数。</summary>
        private RectTransform BuildLane(EventGraphView view, out int shown)
        {
            IReadOnlyList<EventStep> history = view.History;
            int total = history != null ? history.Count : 0;
            int limit = Mathf.Max(1, _maxVisibleLane);
            shown = Mathf.Min(total, limit);
            int first = total - shown;

            float step = _cardSize.x + _gap;
            RectTransform last = null;

            for (int i = 0; i < shown; i++)
            {
                EventStep stepData = history[first + i];
                bool isCurrent = (first + i) == total - 1;
                CardData card = stepData != null ? stepData.Card : null;

                RectTransform rt = MakeCard(
                    $"Step_{first + i}",
                    card,
                    CardTitle(card, stepData != null ? stepData.NodeId : null),
                    KindLabel(card),
                    isCurrent ? "当前节点" : (stepData != null ? stepData.NodeId : null),
                    RowX(i, shown, step),
                    0f,
                    _cardSize,
                    isCurrent ? _cardColor : _cardColorPast);

                if (last != null)
                {
                    // 箭头上写的是「走到这一步时走的那根箭头」
                    string edgeLabel = (stepData != null && !string.IsNullOrEmpty(stepData.TakenEdgeLabel))
                        ? stepData.TakenEdgeLabel
                        : "（空回应）";
                    DrawArrow(last, rt, true, edgeLabel);
                }

                last = rt;
            }

            if (shown == 0)
            {
                // 极端情况：链还没走到任何节点
                last = MakeCard("Step_current", view.Card,
                                CardTitle(view.Card, view.NodeId), KindLabel(view.Card),
                                view.NodeId, 0f, 0f, _cardSize, _cardColor);
                shown = 1;
            }

            return last;
        }

        /// <summary>画「下一跳预览」：当前节点每根出边一张半透明卡 + 一根箭头（亮 / 灰）。</summary>
        private void BuildNextRow(EventGraphView view, RectTransform currentCard, float top)
        {
            IReadOnlyList<EventEdgeView> edges = view.Edges;
            int count = edges != null ? edges.Count : 0;

            if (count == 0 || currentCard == null)
            {
                if (count == 0) MakeLabel("链尾：这个节点没有出边（Edges 为空）", new Vector2(0f, top), 17);
                return;
            }

            float step = _smallSize.x + _gap;

            for (int i = 0; i < count; i++)
            {
                EventEdgeView edge = edges[i];
                CardData toCard = edge.ToCard;

                string sub = string.IsNullOrEmpty(edge.BlockedReason)
                    ? (edge.IsFallback ? "兜底箭头" : null)
                    : (edge.IsFallback ? "兜底箭头 · " + edge.BlockedReason : edge.BlockedReason);

                RectTransform ghost = MakeCard(
                    $"Edge_{i}",
                    toCard,
                    CardTitle(toCard, edge.ToNodeId),
                    KindLabel(toCard),
                    sub,
                    RowX(i, count, step),
                    top,
                    _smallSize,
                    _ghostColor);

                DrawArrow(currentCard, ghost, edge.Available,
                          string.IsNullOrEmpty(edge.Label) ? $"箭头 {edge.Index}" : edge.Label);
            }
        }

        /// <summary>画「槽位」：这个节点要玩家拖什么牌进来。</summary>
        private void BuildSlots(EventGraphView view, float top)
        {
            IReadOnlyList<EventSlotView> slots = view.Slots;
            int count = slots != null ? slots.Count : 0;

            if (count == 0)
            {
                MakeLabel("这个节点不需要回应：按「空回应」往下走", new Vector2(0f, top), 17);
                return;
            }

            EventNode node = EventSystem.Catalog != null ? EventSystem.Catalog.Find(view.NodeId) : null;
            float step = _smallSize.x + _gap;

            for (int i = 0; i < count; i++)
            {
                EventSlotView slotView = slots[i];
                bool filled = slotView.FilledCard != null;
                CardData card = slotView.FilledCard;

                if (card == null) card = ResolveRequiredCard(node, slotView.Index);

                string title = card != null ? CardTitle(card, null) : $"槽位 {slotView.Index}";
                string sub = slotView.Requirement;
                if (string.IsNullOrEmpty(sub)) sub = card != null ? "把这张牌拖进槽位" : "要一张手牌";
                if (slotView.Optional) sub += "（可空）";

                MakeCard($"Slot_{i}", card, title,
                         card != null ? KindLabel(card) : "槽位",
                         sub,
                         RowX(i, count, step),
                         top,
                         _smallSize,
                         filled ? _cardColor : _slotColor);
            }
        }

        /// <summary>画「三选一奖励」。每张奖励卡都挂按钮，点一下 = 领这张。</summary>
        private void BuildRewards(IEventSnapshot snapshot, float top)
        {
            IReadOnlyList<CardData> rewards = snapshot.OfferedRewards;
            int count = rewards != null ? rewards.Count : 0;

            if (count == 0)
            {
                MakeLabel("奖励阶段，但 OfferedRewards 是空的", new Vector2(0f, top), 17);
                return;
            }

            MakeLabel("三选一：点一张领取（IEventRegistry.ClaimReward）", new Vector2(0f, top + 39f), 17);

            float step = _smallSize.x + _gap;
            string instanceId = snapshot.InstanceId;

            for (int i = 0; i < count; i++)
            {
                CardData card = rewards[i];
                RectTransform rt = MakeCard($"Reward_{i}", card, CardTitle(card, null), KindLabel(card),
                                            "点这里领取", RowX(i, count, step), top, _smallSize, _rewardColor);

                // ★ 奖励卡是本文件里唯一可点的东西，所以要把 MakeCard 里关掉的 raycastTarget 打开。
                MakeRewardClickable(rt, instanceId, card);
            }
        }

        /// <summary>
        /// 把一张奖励卡变成按钮。
        /// ★ 为什么不用 UI.Button：卡是运行时 new 出来的，走 Button 还得连着建 Selectable 的
        ///   过渡状态并单独处理 raycast 目标；这里只需要"点一下"，用 EventTrigger 最省。
        /// </summary>
        private void MakeRewardClickable(RectTransform cardRect, string instanceId, CardData reward)
        {
            if (cardRect == null || reward == null) return;

            // 卡面自己得先能接到点击（MakeCard 里给的是 raycastTarget = false）。
            Image background = cardRect.GetComponent<Image>();
            if (background != null) background.raycastTarget = true;

            string cardDataId = reward.Id;
            var trigger = cardRect.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry
            {
                eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick,
            };
            entry.callback.AddListener(_ => OnRewardClicked(instanceId, cardDataId));
            trigger.triggers.Add(entry);
        }

        /// <summary>
        /// 点奖励卡 = 领这张。
        /// ★ 只调 IEventRegistry.ClaimReward，**不再调 Finish** —— EventSystem.cs:457 里
        ///   ClaimReward 成功后自己会 Resolve(runtime, "已领奖")，重复结算没有意义。
        /// </summary>
        private void OnRewardClicked(string instanceId, string cardDataId)
        {
            IEventRegistry registry = Services.Get<IEventRegistry>();
            if (registry == null)
            {
                SetTitle("事件系统未初始化，领不了奖。");
                return;
            }

            if (registry.ClaimReward(instanceId, cardDataId))
            {
                // 成功：ClaimReward 内部 MarkChanged() 会触发 Refresh 重画（看板会清空，
                // 因为这条事件已 Resolved）。这里只补日志。
                Debug.Log($"[Events][ChainBoard] 已领取奖励『{cardDataId}』（事件 {instanceId}）。");
                return;
            }

            // 失败。ClaimReward 把理由只打进了控制台（EventSystem.cs:422 / :428 / :435 / :443 / :450），
            // 没有对外暴露属性，所以这里只能给"可能是什么 + 去哪看日志"。
            SetTitle($"奖励『{cardDataId}』没能领取。可能是手牌系统不可用、手牌已满，" +
                     $"或这条链已经不在领奖阶段 —— 具体理由看控制台 [Events] 的警告。");
            Debug.LogWarning($"[Events][ChainBoard] 领奖被拒绝（事件 {instanceId}，奖励 {cardDataId}）。");
        }

        /// <summary>
        /// 「不回应，直接往下走」按钮。
        /// ★ 为什么必须有它：事件链的推进模型是「**每张牌都要收到一次回应**才往下走一格」，
        ///   哪怕当前节点一个槽位都不需要（或者槽位都是可选的），引擎也会停在 Responding 等回应。
        ///   没有这个按钮，玩家手里没牌、或者本来就不需要放牌时就会永久卡住 —— 鼠标走不完演示。
        ///   （空回应是工程已定下的合法路径，见 EventSystem.cs:837-838 的注释。）
        /// </summary>
        private void BuildSkipButton(IEventSnapshot snapshot)
        {
            RectTransform rt = MakeRect("SkipButton", new Vector2(0f, -540f), new Vector2(460f, 72f),
                                        new Vector2(0.5f, 1f));

            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = _cardSprite;
            if (_cardSprite != null) image.type = Image.Type.Sliced;
            image.color = new Color(0.18f, 0.45f, 0.26f, 1f);
            image.raycastTarget = true;

            // MakeText 出来的 Text 自己就是 raycastTarget = false，射线会落到按钮底图上。
            MakeText(rt, "不回应，直接往下走", 20, _titleColor, TextAnchor.MiddleCenter);

            var trigger = rt.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry
            {
                eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick,
            };
            entry.callback.AddListener(_ => RespondEmpty());
            trigger.triggers.Add(entry);
        }

        // ─────────────────────────────────────────────────────────────────────
        //  数据 → 文案
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>焦点优先；没有焦点就取第一条还没结算的。ActiveEvents 每次访问都重建，当场用完。</summary>
        private IEventSnapshot PickSnapshot()
        {
            IEventSnapshot focused = _registry.Focused;
            if (focused != null) return focused;

            IReadOnlyList<IEventSnapshot> all = _registry.ActiveEvents;
            if (all == null) return null;

            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Status != EventStatus.Resolved) return all[i];
            }

            return null;
        }

        private string BuildTitle(IEventSnapshot snapshot, EventGraphView view)
        {
            string locked = view.ResponseLocked ? "回应已锁" : "等待回应";
            string slots = view.SlotsSatisfied ? "槽位已满足" : "槽位未满足";
            return $"{snapshot.InstanceId} · {StatusLabel(snapshot.Status)} · 第 {snapshot.StepCount} 步"
                 + $" · 节点 {view.NodeId} · {locked} / {slots}";
        }

        private static string CardTitle(CardData card, string fallback)
        {
            if (card != null && !string.IsNullOrEmpty(card.DisplayName)) return card.DisplayName;
            if (card != null && !string.IsNullOrEmpty(card.Id)) return card.Id;
            if (!string.IsNullOrEmpty(fallback)) return fallback;
            return "（这个节点没配牌）";
        }

        private static string StatusLabel(EventStatus status)
        {
            switch (status)
            {
                case EventStatus.Published: return "已发布（排队中）";
                case EventStatus.Responding: return "回应中";
                case EventStatus.RewardsOffered: return "三选一领奖";
                case EventStatus.Resolved: return "已结算";
                default: return status.ToString();
            }
        }

        private static string KindLabel(CardData card)
        {
            return card == null ? "空节点" : KindLabel(card.Kind);
        }

        /// <summary>跟 EventCardSlideInView 的标签保持一致（那边是私有的，这里自备一份）。</summary>
        private static string KindLabel(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.Event: return "事件";
                case CardKind.Item: return "物品";
                case CardKind.Action: return "行动";
                case CardKind.Combat: return "战斗";
                case CardKind.Equipment: return "装备";
                case CardKind.Character: return "人物";
                case CardKind.Location: return "地点";
                case CardKind.Effect: return "效果";
                default: return kind.ToString();
            }
        }

        /// <summary>
        /// 槽位没填时，尽量把「该放哪张 Action 牌」的真牌找出来画在卡面上。
        /// 路径：EventNode.Slots[i].AcceptsCardIds[0] → 在默认牌库的几张表里按 id 找 CardData。
        /// ★ 找不到就退回纯文字（Requirement / "要一张手牌"），不编造牌。
        /// </summary>
        private static CardData ResolveRequiredCard(EventNode node, int slotIndex)
        {
            if (node == null || node.Slots == null) return null;

            EventSlot slot = null;
            for (int i = 0; i < node.Slots.Count; i++)
            {
                if (node.Slots[i] != null && node.Slots[i].Index == slotIndex) { slot = node.Slots[i]; break; }
            }

            if (slot == null || slot.AcceptsCardIds == null || slot.AcceptsCardIds.Count == 0) return null;
            return FindCardData(slot.AcceptsCardIds[0]);
        }

        private static CardData FindCardData(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;

            EventDeckConfig deck = EventSystem.Deck;
            if (deck == null) return null;

            CardData found = FindIn(deck.EventCards, cardId);
            if (found == null) found = FindIn(deck.StopActionCards, cardId);
            if (found == null) found = FindIn(deck.ResponseActionCards, cardId);
            if (found == null) found = FindIn(deck.RewardCards, cardId);
            return found;
        }

        private static CardData FindIn(IReadOnlyList<CardData> cards, string cardId)
        {
            if (cards == null) return null;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].Id == cardId) return cards[i];
            }

            return null;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  画图小工具（全部运行时 new，不依赖编辑器）
        // ─────────────────────────────────────────────────────────────────────

        private void SetTitle(string text)
        {
            if (_title == null) return;
            _title.text = text;
            _title.color = _titleColor;
        }

        private void ClearSpawned()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] == null) continue;

                // ★ Destroy 要到帧末才生效；先 SetActive(false) 免得同一帧里新旧卡片叠在一起。
                _spawned[i].SetActive(false);
                Destroy(_spawned[i]);
            }

            _spawned.Clear();
        }

        /// <summary>一行里第 index 张卡的水平位置（整行以 x = 0 居中）。</summary>
        private static float RowX(int index, int count, float step)
        {
            return (index - (count - 1) * 0.5f) * step;
        }

        /// <summary>挂在 _board 顶边中点下的一个空矩形（pivot 由调用方定）。</summary>
        private RectTransform MakeRect(string name, Vector2 anchoredPos, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_board, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            _spawned.Add(go);
            return rt;
        }

        /// <summary>挂在任意父节点左上角下的一个空矩形。</summary>
        private RectTransform MakeRect(RectTransform parent, string name, Vector2 anchoredPos, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            _spawned.Add(go);
            return rt;
        }

        /// <summary>
        /// 一张卡：白底 + 牌名 + 类型 + 副行。
        /// ★ 卡面显示的是 CardData 本身（对应类型的真牌），nodeLabel / 槽位要求走副行。
        /// </summary>
        private RectTransform MakeCard(string name, CardData card, string title, string kind, string sub,
                                       float x, float top, Vector2 size, Color background)
        {
            RectTransform rt = MakeRect(name, new Vector2(x, top), size, new Vector2(0.5f, 1f));

            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = _cardSprite;
            if (_cardSprite != null) image.type = Image.Type.Sliced;
            image.color = background;
            image.raycastTarget = false;

            float left = 10f;
            float width = size.x - 20f;

            // 有图标才画（现在 CardData.Icon 基本都是空的 → 不占位）
            if (card != null && card.Icon != null)
            {
                RectTransform icon = MakeRect(rt, "Icon", new Vector2(11f, -11f), new Vector2(45f, 45f), new Vector2(0f, 1f));
                Image iconImage = icon.gameObject.AddComponent<Image>();
                iconImage.sprite = card.Icon;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                left = 64f;
                width = size.x - 78f;
            }

            Text titleText = MakeText(MakeRect(rt, "Title", new Vector2(left, -8f), new Vector2(width, 42f), new Vector2(0f, 1f)),
                                      title, 20, _inkColor, TextAnchor.UpperLeft);
            titleText.fontStyle = FontStyle.Bold;

            MakeText(MakeRect(rt, "Kind", new Vector2(left, -53f), new Vector2(width, 20f), new Vector2(0f, 1f)),
                     kind, 14, new Color(_inkColor.r, _inkColor.g, _inkColor.b, 0.62f), TextAnchor.MiddleLeft);

            if (!string.IsNullOrEmpty(sub))
            {
                MakeText(MakeRect(rt, "Sub", new Vector2(left, -76f), new Vector2(width, size.y - 84f), new Vector2(0f, 1f)),
                         sub, 14, new Color(_inkColor.r, _inkColor.g, _inkColor.b, 0.86f), TextAnchor.UpperLeft);
            }

            return rt;
        }

        /// <summary>从一个矩形到另一个矩形画一根带箭头的线（坐标都在 _board 空间里算）。</summary>
        private void DrawArrow(RectTransform from, RectTransform to, bool lit, string label)
        {
            if (from == null || to == null) return;

            // 所有卡片的 pivot 都是 (0.5, 1) → anchoredPosition 就是它的「顶边中点」。
            Vector2 p0 = from.anchoredPosition + new Vector2(0f, -from.sizeDelta.y);  // 起点：下卡底边中点
            Vector2 p1 = to.anchoredPosition;                                        // 终点：上卡顶边中点
            Vector2 delta = p1 - p0;
            float length = delta.magnitude;
            if (length < 1f) return;

            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            Color color = lit ? _arrowLit : _arrowDim;

            RectTransform line = MakeRect("Arrow", (p0 + p1) * 0.5f, new Vector2(length, 3f), new Vector2(0.5f, 0.5f));
            line.localEulerAngles = new Vector3(0f, 0f, angle);
            Image lineImage = line.gameObject.AddComponent<Image>();
            lineImage.sprite = _cardSprite;
            if (_cardSprite != null) lineImage.type = Image.Type.Sliced;
            lineImage.color = color;
            lineImage.raycastTarget = false;

            // 箭头头部：一个小方块，相对线多转 45° 看起来就是个三角头。
            Vector2 direction = delta / length;
            RectTransform head = MakeRect("ArrowHead", p1 - direction * 6f, new Vector2(11f, 11f), new Vector2(0.5f, 0.5f));
            head.localEulerAngles = new Vector3(0f, 0f, angle + 45f);
            Image headImage = head.gameObject.AddComponent<Image>();
            headImage.color = color;
            headImage.raycastTarget = false;

            if (!string.IsNullOrEmpty(label))
            {
                RectTransform labelRect = MakeRect("ArrowLabel", (p0 + p1) * 0.5f + new Vector2(0f, 12f),
                                                   new Vector2(240f, 18f), new Vector2(0.5f, 0.5f));
                MakeText(labelRect, label, 15, color, TextAnchor.MiddleCenter);
            }
        }

        /// <summary>顶部状态行 / 行内提示用的小字（居中、不换行）。</summary>
        private void MakeLabel(string content, Vector2 top, int fontSize)
        {
            RectTransform rt = MakeRect("Label", top, new Vector2(900f, 20f), new Vector2(0.5f, 1f));
            Text text = MakeText(rt, content, fontSize, _hintColor, TextAnchor.MiddleCenter);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>建一个填满 parent 的文字节点。</summary>
        private Text MakeText(RectTransform parent, string content, int fontSize, Color color, TextAnchor align)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;

            _spawned.Add(go);
            return ConfigureText(go, content, fontSize, color, align, true);
        }

        private static Text ConfigureText(GameObject go, string content, int fontSize, Color color,
                                          TextAnchor align, bool overflow)
        {
            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = UiFont;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = align;
            text.horizontalOverflow = overflow ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            text.verticalOverflow = overflow ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static Font UiFont
        {
            get
            {
                // Unity 2022.3 的内置 UI 字体已更名；写 Arial.ttf 会抛异常。
                if (_uiFont == null) _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _uiFont;
            }
        }
    }
}
