// =============================================================================
//  EventCardSlideInView.cs —— 事件牌弹窗：从画面「右上角」沿 Y 轴「向下滑落」
//  归属：UI（表现层）。
//
//  【它做什么】
//    把一张 CardData 画成"事件牌"：从画面上边界**之上**起步，沿 Y 轴滑落到右上角的静止位，
//    停在那儿等玩家点掉（或到 _holdSeconds 自动收），再上滑 + 淡出。多张牌排队依次显示。
//
//  【它刻意不做的事】
//    - 不实现 IUISystem：那是 UI 同学按 Figma 填的（见 Docs/Architecture.md），
//      这里只是一个独立组件，将来要合并/替换都容易。
//    - 不碰事件流程：不开链、不结算、不发奖励、不动手牌 —— 只负责"把这张牌画出来、动起来"。
//    - 不发明触发规则：什么时候 roll 由调用方决定（见下）。
//
//  【怎么被调用】
//    ① 程序：EventSystem.RollTravelEvent() 抽到牌后会走 EventSystem.TravelEventPresenter，
//       本组件在 OnEnable 里把自己登记进去，于是自动弹出来。
//    ② 手动测试：Play 模式下按 _testKey（默认 F9），走的是**同一条** RollTravelEvent 路径。
//
//  【为什么用旧版 UnityEngine.UI.Text 而不是 TextMeshPro】
//    TMP 的默认字体（LiberationSans SDF）**没有汉字**，卡名/描述会渲染成方块 □；
//    而本工程的手牌 HUD（Scripts/Cards/HandCardHud.cs）一直用旧版 Text + LegacyRuntime.ttf，
//    中文是正常的。弹窗跟它保持一致。
//
//  【动画为什么用 unscaledDeltaTime】
//    事件弹出来的时候游戏时间很可能被暂停（弹窗期间 timeScale = 0）。
//    用缩放时间的话卡片会当场定住不动，所以这里一律用 Time.unscaledDeltaTime。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Core;
using Snowrail.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>
    /// 事件牌弹窗：从画面右上角沿 Y 轴向下滑落，停留后点掉。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EventCardSlideInView : MonoBehaviour
    {
        // ─────────────────────────────────────────────────────────────────────
        //  引用（由 Editor 构建脚本连线；运行时也允许改）
        // ─────────────────────────────────────────────────────────────────────
        [Header("引用")]
        [Tooltip("真正会滑动的那张卡。★ 必须锚在右上角、pivot = (1, 1)，滑落才符合「从上往下落」。")]
        [SerializeField] private RectTransform _card;

        [Tooltip("卡的 CanvasGroup，用来淡入淡出。留空就只滑不淡。")]
        [SerializeField] private CanvasGroup _group;

        [Tooltip("卡面图标（CardData.Icon）。没配图标时这个节点会被隐藏。")]
        [SerializeField] private Image _icon;

        [Tooltip("卡名（CardData.DisplayName）。")]
        [SerializeField] private Text _title;

        [Tooltip("大类标签（事件 / 物品 / 行动 …）。")]
        [SerializeField] private Text _kind;

        [Tooltip("卡面描述（CardData.Description）。")]
        [SerializeField] private Text _description;

        [Tooltip("底部提示文字（例如「点击卡牌继续」）。")]
        [SerializeField] private Text _hint;

        // ─────────────────────────────────────────────────────────────────────
        //  滑落
        // ─────────────────────────────────────────────────────────────────────
        [Header("滑落（从画面上边界之上沿 Y 轴向下落）")]
        [Tooltip("静止时卡片右上角距屏幕右上角的内边距（像素）。★ 本场景 Canvas 是 Constant Pixel Size，所以就是真实像素。")]
        [SerializeField] private Vector2 _restMargin = new Vector2(28f, 28f);

        [Tooltip("滑落时长（秒）。")]
        [SerializeField] private float _slideDuration = 0.45f;

        [Tooltip("起步位置比静止位置再高多少像素。★ 运行时会自动抬高到「整张卡都在画面上边界之上」，给小了也不会露馅。")]
        [SerializeField] private float _startRise = 420f;

        [Tooltip("起步位置在画面上边界之上再多留多少像素（免得卡片边缘正好贴着上边界）。")]
        [SerializeField] private float _startPad = 24f;

        [Tooltip("滑落缓动：x = 归一化时间 0→1，y = 归一化位移 0→1。默认偏「快落慢停」。")]
        [SerializeField] private AnimationCurve _slideEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Tooltip("淡入时长（秒）。0 = 不淡入，直接出现。")]
        [SerializeField] private float _fadeInDuration = 0.18f;

        [Tooltip("收起（上滑 + 淡出）时长（秒）。")]
        [SerializeField] private float _exitDuration = 0.22f;

        // ─────────────────────────────────────────────────────────────────────
        //  停留
        // ─────────────────────────────────────────────────────────────────────
        [Header("停留")]
        [Tooltip("自动收起前的停留秒数。0 = 一直停着，等玩家点击或程序调用 Dismiss()。")]
        [SerializeField] private float _holdSeconds;

        [Tooltip("点一下卡面是否收起。")]
        [SerializeField] private bool _clickToDismiss = true;

        [Tooltip("排队上限：正在显示的那张之外，最多再排几张。超出直接丢弃并打警告。")]
        [SerializeField] private int _maxQueued = 8;

        // ─────────────────────────────────────────────────────────────────────
        //  手动测试
        // ─────────────────────────────────────────────────────────────────────
        [Header("手动测试（触发规则还没定，先用这个演示）")]
        [Tooltip("Play 模式下按测试键，走一遍真实的 RollTravelEvent → 弹窗 路径。")]
        [SerializeField] private bool _enableTestKey = true;

        [SerializeField] private KeyCode _testKey = KeyCode.F9;

        // ─────────────────────────────────────────────────────────────────────
        //  状态
        // ─────────────────────────────────────────────────────────────────────
        private enum Phase { Idle, SlideIn, Hold, SlideOut }

        private static EventCardSlideInView _instance;

        /// <summary>场景里当前这个弹窗；没有就为 null。</summary>
        public static EventCardSlideInView Instance => _instance;

        private readonly Queue<CardData> _queue = new Queue<CardData>();
        private Phase _phase = Phase.Idle;
        private float _phaseTime;
        private float _restY;
        private float _startY;
        private CardData _current;

        /// <summary>正在显示的事件牌（空闲时为 null）。</summary>
        public CardData Current => _current;

        /// <summary>是否正在显示 / 正在动。</summary>
        public bool IsBusy => _phase != Phase.Idle;

        // ─────────────────────────────────────────────────────────────────────
        //  生命周期
        // ─────────────────────────────────────────────────────────────────────
        private void Awake()
        {
            if (_card == null) _card = transform as RectTransform;
            if (_group == null && _card != null) _group = _card.GetComponent<CanvasGroup>();

            // 点卡面收起：在代码里接线，不往场景里存 onClick（跟 DisembarkButtonView 一个做法）。
            if (_clickToDismiss && _card != null && _card.GetComponent<Button>() == null)
            {
                _card.gameObject.AddComponent<Button>();
            }

            HideImmediate();
        }

        private void OnEnable()
        {
            _instance = this;

            // 登记到事件系统的"展示通道"：RollTravelEvent 抽到牌就弹到这里。
            EventSystem.TravelEventPresenter += Show;
        }

        private void OnDisable()
        {
            EventSystem.TravelEventPresenter -= Show;
            if (_instance == this) _instance = null;
        }

        // ─────────────────────────────────────────────────────────────────────
        //  驱动
        // ─────────────────────────────────────────────────────────────────────
        private void Update()
        {
            if (_enableTestKey && Input.GetKeyDown(_testKey)) TestRoll();

            if (_phase == Phase.Idle) return;

            // ★ 用 unscaled：弹窗期间游戏可能被暂停（timeScale = 0），动画照样得走。
            _phaseTime += Time.unscaledDeltaTime;

            switch (_phase)
            {
                case Phase.SlideIn: TickSlideIn(); break;
                case Phase.Hold: TickHold(); break;
                case Phase.SlideOut: TickSlideOut(); break;
            }
        }

        private void TickSlideIn()
        {
            float t = _slideDuration > 0f ? Mathf.Clamp01(_phaseTime / _slideDuration) : 1f;
            SetCardY(Mathf.LerpUnclamped(_startY, _restY, Ease(t)));

            if (_group != null && _fadeInDuration > 0f)
            {
                _group.alpha = Mathf.Clamp01(_phaseTime / _fadeInDuration);
            }

            if (t < 1f) return;

            SetCardY(_restY);
            if (_group != null) _group.alpha = 1f;

            _phase = Phase.Hold;
            _phaseTime = 0f;
        }

        private void TickHold()
        {
            if (_holdSeconds > 0f && _phaseTime >= _holdSeconds) Dismiss();
        }

        private void TickSlideOut()
        {
            float t = _exitDuration > 0f ? Mathf.Clamp01(_phaseTime / _exitDuration) : 1f;
            float k = Ease(t);

            SetCardY(Mathf.LerpUnclamped(_restY, _startY, k));
            if (_group != null) _group.alpha = 1f - k;

            if (t < 1f) return;

            HideImmediate();
            _current = null;
            _phase = Phase.Idle;
            _phaseTime = 0f;
            ShowNextQueued();
        }

        // ─────────────────────────────────────────────────────────────────────
        //  对外
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>弹一张事件牌。正在显示别的牌时会排队。</summary>
        public void Show(CardData card)
        {
            if (card == null)
            {
                Debug.LogWarning("[Events] 事件牌弹窗收到一张空卡，已忽略。");
                return;
            }

            if (_phase == Phase.Idle)
            {
                Begin(card);
                return;
            }

            if (_queue.Count >= _maxQueued)
            {
                Debug.LogWarning($"[Events] 事件牌弹窗排队已满（上限 {_maxQueued}），丢弃「{DisplayNameOf(card)}」。");
                return;
            }

            _queue.Enqueue(card);
            Debug.Log($"[Events] 事件牌「{DisplayNameOf(card)}」已排队（当前第 {_queue.Count} 位）。");
        }

        /// <summary>收起当前这张（走完上滑淡出后，自动显示下一张排队的）。</summary>
        public void Dismiss()
        {
            if (_phase == Phase.Idle || _phase == Phase.SlideOut) return;

            _phase = Phase.SlideOut;
            _phaseTime = 0f;
        }

        /// <summary>清掉排队并立刻收起（切场景 / 调试用）。</summary>
        public void Clear()
        {
            _queue.Clear();

            if (_phase == Phase.Idle) return;

            HideImmediate();
            _current = null;
            _phase = Phase.Idle;
            _phaseTime = 0f;
        }

        /// <summary>手动测试：走一遍真实的 RollTravelEvent 路径（抽牌 → 展示通道 → 本弹窗）。</summary>
        [ContextMenu("测试：弹一张随机事件牌")]
        public void TestRoll()
        {
            var system = EventSystem.Instance;
            if (system == null)
            {
                Debug.LogWarning("[Events] 测试弹卡失败：事件系统还没初始化"
                                 + "（检查 Assets/Resources/EventData/EventDeck.asset 在不在）。");
                return;
            }

            system.RollTravelEvent();
        }

        // ─────────────────────────────────────────────────────────────────────
        //  内部
        // ─────────────────────────────────────────────────────────────────────
        private void Begin(CardData card)
        {
            _current = card;
            ApplyContent(card);
            RecalcPositions();

            _card.gameObject.SetActive(true);
            SetCardY(_startY);
            if (_group != null) _group.alpha = _fadeInDuration > 0f ? 0f : 1f;

            _phase = Phase.SlideIn;
            _phaseTime = 0f;

            Debug.Log($"[Events] 事件牌滑入：「{DisplayNameOf(card)}」（{card.Id}）。");
        }

        private void ShowNextQueued()
        {
            if (_queue.Count == 0) return;
            Begin(_queue.Dequeue());
        }

        private void HideImmediate()
        {
            if (_card == null) return;

            SetCardY(_restY);
            if (_group != null) _group.alpha = 0f;
            _card.gameObject.SetActive(false);
        }

        /// <summary>
        /// 算静止 Y 与起步 Y。
        /// ★ 起步位置会自动抬高到「整张卡都在 Canvas 上边界之上」：卡是右上角锚点 + pivot (1,1)，
        ///   所以它从静止 Y 再往下挂 cardHeight 像素。想整体出画，静止 Y 之上至少还要 cardHeight + 边距。
        /// </summary>
        private void RecalcPositions()
        {
            _restY = -_restMargin.y;

            float cardHeight = _card != null ? _card.rect.height : 0f;
            float mustRise = cardHeight + _restMargin.y + _startPad;
            _startY = _restY + Mathf.Max(_startRise, mustRise);
        }

        private void SetCardY(float y)
        {
            if (_card == null) return;

            Vector2 p = _card.anchoredPosition;
            p.x = -_restMargin.x;
            p.y = y;
            _card.anchoredPosition = p;
        }

        private float Ease(float t)
        {
            if (_slideEase == null || _slideEase.length < 2) return t;
            return _slideEase.Evaluate(t);
        }

        private void ApplyContent(CardData card)
        {
            if (_title != null) _title.text = DisplayNameOf(card);
            if (_kind != null) _kind.text = KindLabel(card.Kind);
            if (_description != null)
            {
                _description.text = string.IsNullOrWhiteSpace(card.Description)
                    ? "（这张牌还没写描述）"
                    : card.Description;
            }

            // ★ CardData.Icon 已随 3D 化删除（见 UI/Plan/2026-11-06-手牌3D化设计.md）：
            //   这个沙盒弹窗本来也没配过图标，保持隐藏即可。
            if (_icon != null) _icon.enabled = false;

            if (_hint != null) _hint.text = _clickToDismiss ? "点击卡牌继续" : string.Empty;
        }

        private static string DisplayNameOf(CardData card)
        {
            if (card == null) return "(空卡)";
            return string.IsNullOrWhiteSpace(card.DisplayName) ? card.Id : card.DisplayName;
        }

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
    }
}
