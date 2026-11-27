// =============================================================================
//  StatIconView.cs —— 状态图标（饥荒式：背景 + 数值条 + 贴图 + 数字）
//  归属：UI/Interior（表现层）。
//
//  ★ 四个部件（Inspector 里拖）：
//      背景    _background   子节点 Background。常显；Button 的高亮打在它身上
//      数值条  _bar          子节点 Bar。★ 常显（水位圆，竖切从下往上）；悬停时保留，
//                            只是图标让位给数字。fillAmount = 当前值 / _maxValue
//                            ★ 这个 Image 的 Type 要设成 Filled（横条 / 竖条 / 圆环都行）
//      贴图    _art          子节点 Art。普通状态显示；颜色随数值（低于阈值变红）
//      数字    _valueText    子节点 ValueText。★ 只有悬停时才显示
//    本节点自身的 Image 只是"透明点击区域"（接收射线 + 给 Button 用），不是美术层。
//
//  ★ 两种状态（饥荒的做法：悬停看精确数字，贴图让位）：
//      普通：背景 + 数值条 + 贴图
//      hover：背景 + 数值条 + 数字          ← 由同节点 HudInteractView 的悬停事件驱动
//
//  数据流：InteriorHud 订阅 GameEvents → 调 Refresh() → 本类只负责"画"。
//  不干什么：**不算数值、不管死亡判定、不写玩法规则**。
//  用法：挂在"一个图标"节点上（同节点需有 HudInteractView 才有悬停联动）；
//        数字格式 / 上限 / 阈值 / 配色全在 Inspector 调，不要写死在代码里。
// =============================================================================
using Snowrail.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>图标显示哪个数值。★ 只列 UI 用到的，别把玩法枚举往这里塞。</summary>
    public enum HudStatKind
    {
        Health = 0,          // 生命值
        Satiety = 1,         // 饱食度
        Hydration = 2,       // 饥渴度
        BodyTemperature = 3  // 体温
    }

    public class StatIconView : HudWidgetBase
    {
        [Header("显示哪个数值")]
        [SerializeField] private HudStatKind _kind = HudStatKind.Health;

        [Header("四个部件（拖节点进来）")]
        [Tooltip("背景。常显。一般拖本节点自己的 Image。")]
        [SerializeField] private Image _background;
        [Tooltip("数值条。常显。★ Type 设成 Filled（Fill Method 横/竖/径向随你）。")]
        [SerializeField] private Image _bar;
        [Tooltip("贴图。普通状态显示，悬停时让位给数字。颜色随数值变化。")]
        [SerializeField] private Image _art;
        [Tooltip("数字文字。★ 只有悬停时才显示。")]
        [SerializeField] private TMP_Text _valueText;

        [Header("数值换算")]
        [Tooltip("满值 = 多少。GameState 里只存数值不存上限，所以上限暂由 UI 这边定（先 100）。")]
        [SerializeField] private float _maxValue = 100f;
        [Tooltip("数字保留几位小数。")]
        [SerializeField] private int _decimals = 0;
        [Tooltip("数字后面的单位，例如 ° / %。默认字体会缺字符的（比如 ℃）别用。")]
        [SerializeField] private string _suffix = "";

        [Header("低值警告（纯表现，不是玩法）")]
        [Tooltip("低于这个比例时贴图/数字变色。0 = 关闭警告。")]
        [SerializeField, Range(0f, 1f)] private float _lowRatio = 0.25f;
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _lowColor = new Color(0.85f, 0.25f, 0.2f, 1f);

        [Header("分档换图（贴图随数值换档）")]
        [Tooltip("三档贴图：0 = 高档，1 = 中档，2 = 低档。留空 = 用 Art 上原本那张不动。")]
        [SerializeField] private Sprite[] _artByStage = new Sprite[3];
        [Tooltip("各档下界（比例），★ 必须从高到低，和 _artByStage 一一对应。默认 0.66 / 0.33 / 0。")]
        [SerializeField] private float[] _stageThresholds = { 0.66f, 0.33f, 0f };

        [Header("悬停行为")]
        [Tooltip("悬停时是否把贴图藏起来（饥荒的做法：看数字时贴图让位）。")]
        [SerializeField] private bool _hideArtOnHover = true;
        [Tooltip("编辑时的预览开关：勾上 = 一直显示数字，方便对位置。正式跑请关掉。")]
        [SerializeField] private bool _previewNumber = false;

        /// <summary>当前显示的比例（0~1）。给别的表现脚本（呼吸灯 / 抖动）读。</summary>
        public float Ratio { get; private set; }

        /// <summary>上一次贴的是第几档（-1 = 还没贴过）。</summary>
        private int _stageIndex = -1;

        /// <summary>当前显示的原始数值。</summary>
        public float CurrentValue { get; private set; }

        /// <summary>最近一次画出来的文本（含单位），例如 "32°"。</summary>
        public string FormattedText { get; private set; } = "";

        /// <summary>现在是不是在显示数字（悬停中 / 预览开关打开）。</summary>
        public bool IsShowingNumber { get; private set; }

        /// <summary>
        /// 这个图标的显示名，用于悬停提示，例如「体温」。
        /// 提示框用的是思源黑体（UiHoverHintView 指定），所以这里可以写中文。
        /// </summary>
        public string DisplayName
        {
            get
            {
                switch (_kind)
                {
                    case HudStatKind.Health: return "生命";
                    case HudStatKind.Satiety: return "饱食";
                    case HudStatKind.Hydration: return "饮水";
                    case HudStatKind.BodyTemperature: return "体温";
                    default: return _kind.ToString();
                }
            }
        }

        /// <summary>
        /// 悬停提示里显示的数值：比例类补上 %（生命/饱食/饮水），体温直接带单位。
        /// 数字本身仍由 <see cref="FormattedText"/> 负责，这里只是给提示用。
        /// </summary>
        public string HintValue
        {
            get
            {
                string text = FormattedText;
                if (string.IsNullOrEmpty(text)) return string.Empty;
                if (_kind == HudStatKind.BodyTemperature) return text;
                return text.TrimEnd('%') + "%";
            }
        }

        /// <summary>本部件显示的是哪个数值（子类用）。</summary>
        protected HudStatKind Kind => _kind;

        /// <summary>背景部件（常显，脚本目前不改它；留给子类或别的表现脚本用）。</summary>
        protected Image Background => _background;

        private HudInteractView _interact;

        private void Awake()
        {
            // 悬停事件来自"统一交互层"，本部件只订阅，不自己去接指针事件
            _interact = GetComponent<HudInteractView>();
        }

        private void OnEnable()
        {
            if (_interact != null)
            {
                _interact.HoverEnter += OnHoverEnter;
                _interact.HoverExit += OnHoverExit;
            }

            // 开局对齐一次（包括 _previewNumber 打开的情况）
            ApplyNumberVisibility(_interact != null && _interact.IsHovered, force: true);
        }

        private void OnDisable()
        {
            if (_interact != null)
            {
                _interact.HoverEnter -= OnHoverEnter;
                _interact.HoverExit -= OnHoverExit;
            }
        }

        /// <summary>手动控制"显示数字"（例如键盘选中、新手引导、常显模式）。</summary>
        public void SetNumberVisible(bool visible) => ApplyNumberVisibility(visible, force: true);

        // ---------------------------------------------------------------------
        //  画
        // ---------------------------------------------------------------------

        protected override void OnRefresh(CharacterState character)
        {
            float value = ReadValue(character);
            CurrentValue = value;
            Ratio = _maxValue > 0f ? Mathf.Clamp01(value / _maxValue) : 0f;
            FormattedText = FormatValue(value);

            if (_bar != null) _bar.fillAmount = Ratio;
            if (_valueText != null) _valueText.text = FormattedText;

            ApplyStageSprite(Ratio);

            var tint = (_lowRatio > 0f && Ratio < _lowRatio) ? _lowColor : _normalColor;
            if (_art != null) _art.color = tint;
            if (_valueText != null) _valueText.color = tint;

            OnValueChanged(value, Ratio);
        }

        /// <summary>
        /// ★ 数值刷新完的钩子（子类重写）。
        /// 想加"贴图按阶段换图 / 按阈值换色阶 / 低值抖动"，在这里做，别去动上面的数值来源。
        /// </summary>
        protected virtual void OnValueChanged(float value, float ratio) { }

        /// <summary>按比例挑第几档贴图（从高到低找第一个满足的下界）。没配阈值返回 -1。</summary>
        private int StageIndexOf(float ratio)
        {
            if (_artByStage == null || _stageThresholds == null) return -1;

            int n = Mathf.Min(_artByStage.Length, _stageThresholds.Length);
            for (int i = 0; i < n; i++)
                if (ratio >= _stageThresholds[i]) return i;

            return n - 1;
        }

        /// <summary>换档（档没变就不动 sprite，避免每帧重设）。</summary>
        private void ApplyStageSprite(float ratio)
        {
            if (_art == null) return;

            int index = StageIndexOf(ratio);
            if (index < 0 || index == _stageIndex) return;

            var sprite = _artByStage[index];
            if (sprite == null) return;      // 这一档还没配图 → 保留当前图

            _stageIndex = index;
            _art.sprite = sprite;
        }

        /// <summary>★ 唯一从 GameState 取数的地方。要加新数值就在这里加一个 case。</summary>
        protected virtual float ReadValue(CharacterState character)
        {
            if (character == null) return 0f;

            switch (_kind)
            {
                case HudStatKind.Health: return character.Health;
                case HudStatKind.Satiety: return character.Satiety;
                case HudStatKind.Hydration: return character.Hydration;
                case HudStatKind.BodyTemperature: return character.BodyTemperature;
                default: return 0f;
            }
        }

        private string FormatValue(float value)
        {
            return value.ToString("F" + Mathf.Clamp(_decimals, 0, 3)) + _suffix;
        }

        // ---------------------------------------------------------------------
        //  状态切换（普通 ⇄ 悬停）
        // ---------------------------------------------------------------------

        private void OnHoverEnter(HudInteractView _) => ApplyNumberVisibility(true);
        private void OnHoverExit(HudInteractView _) => ApplyNumberVisibility(false);

        private void ApplyNumberVisibility(bool showNumber, bool force = false)
        {
            showNumber |= _previewNumber;

            if (!force && IsShowingNumber == showNumber) return;
            IsShowingNumber = showNumber;

            if (_valueText != null) _valueText.gameObject.SetActive(showNumber);
            if (_art != null && _hideArtOnHover) _art.gameObject.SetActive(!showNumber);

            // TODO（UI 同学）：想加"悬停时数字弹一下 / 贴图淡出而不是硬切"，
            //   在这里换成 CanvasGroup.alpha 或 DOTween；现在是 SetActive 硬切，先跑通。
        }
    }
}
