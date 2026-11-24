using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Map.Regions;

namespace Snowrail.UI
{
    /// <summary>
    /// 沙盘「火车操控」：左侧刹车摇杆（上=开车 / 下=停车）+ 顶部道岔拉杆（横排各方向）。
    /// <para>
    /// 只读 <see cref="RegionAtlasJourney"/>，动作只有 <c>SetDriving(bool)</c> 与 <c>Choose(decision, choice)</c>，
    /// 不写任何玩法状态。所有图标都是 <see cref="Sprite"/> 字段，留空则退化成纯色占位。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainControlView : MonoBehaviour
    {
        // ---- 图标 ----
        [Header("图标（UI_Sandbox_*，留空则纯色占位）")]
        public Sprite LeverTrack;
        public Sprite LeverKnob;
        public Sprite DirStraight;
        public Sprite DirLeft;
        public Sprite DirRight;
        public Sprite Junction;
        public Sprite Unknown;
        public Sprite Broken;

        [Header("复用 EventUI 面板")]
        public Sprite PanelBg;
        public Sprite OptionBg;

        // ---- 布局常量（UI 单位，1920×1080）----
        private const float LeverW = 96f, LeverTrackW = 32f, LeverTrackH = 192f, KnobSize = 96f, LabelH = 32f;
        private const float LeverX = 64f, LeverY = -80f;

        private const float PanelW = 576f, PanelH = 264f;
        /// <summary>
        /// 面板落位：状态栏右沿 832／事件牌堆左沿 1120 之间的顶带只有 288 宽，576 的面板塞不进去，
        /// 所以往下让 192、往左让 144 ⇒ 实际占 x 528~1104、y 608~872：
        /// 上沿 872 &lt; 状态栏下沿 888 ✓（不压 Health 盘）、右沿 1104 &lt; 牌堆左沿 1120 ✓。
        /// </summary>
        private const float PanelX = -144f, PanelY = -208f;
        private const float TrackW = 512f, TrackH = 32f;
        private const float TitleH = 48f, NameH = 72f, StatusH = 48f, HotkeyH = 24f;
        private const float NotchW = 160f, ArrowSize = 48f;
        private const float NoticeSeconds = 18f;

        // ---- 颜色 ----
        private static readonly Color ColorRun = new Color(0.82f, 0.44f, 0.23f, 1f);   // #D2703A
        private static readonly Color ColorStop = new Color(0.62f, 0.83f, 0.91f, 1f);  // #9FD3E8
        private static readonly Color ColorIdle = new Color(0.54f, 0.58f, 0.65f, 1f);  // #8A93A6
        private static readonly Color ColorTrack = new Color(0.10f, 0.11f, 0.13f, 1f);
        private static readonly Color ColorPanel = new Color(0.06f, 0.07f, 0.09f, 0.96f);
        private static readonly Color ColorText = new Color(0.91f, 0.85f, 0.73f, 1f);  // #E7D9BB
        private static readonly Color ColorTextDim = new Color(0.54f, 0.58f, 0.65f, 1f);
        private static readonly Color ColorWarn = new Color(0.85f, 0.35f, 0.37f, 1f);  // #D9585F

        private sealed class Notch
        {
            public RectTransform Root;
            public Image Arrow;
            public Text Name;
            public Text Status;
            public Text Hotkey;
        }

        private RegionAtlasView _region;
        private RegionAtlasJourney _journey;

        // 摇杆
        private RectTransform _leverRoot, _leverTrack, _leverKnob;
        private Image _leverKnobImage;
        private Text _leverLabel;
        private float _leverT = 1f;
        private bool _leverDragging;

        // 选路
        private RectTransform _panel, _switchTrack, _switchKnob;
        private Text _title, _countdown;
        private readonly List<Notch> _notches = new List<Notch>();
        private int _decision = -1;
        private float _slide, _switchT;
        private bool _switchDragging;

        private bool _built;

        // ------------------------------------------------------------------ 构建

        private void Awake()
        {
            Build();
        }

        private void Build()
        {
            if (_built) return;
            _built = true;

            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            BuildLever(root);
            BuildPanel(root);
        }

        private void BuildLever(RectTransform root)
        {
            _leverRoot = NewRect("BrakeLever", root);
            _leverRoot.anchorMin = _leverRoot.anchorMax = new Vector2(0f, 0.5f);
            _leverRoot.pivot = new Vector2(0f, 0.5f);
            _leverRoot.sizeDelta = new Vector2(LeverW, LeverTrackH + LabelH + 8f);
            _leverRoot.anchoredPosition = new Vector2(LeverX, LeverY);

            _leverTrack = NewRect("Track", _leverRoot);
            _leverTrack.anchorMin = _leverTrack.anchorMax = new Vector2(0.5f, 1f);
            _leverTrack.pivot = new Vector2(0.5f, 1f);
            _leverTrack.sizeDelta = new Vector2(LeverTrackW, LeverTrackH);
            _leverTrack.anchoredPosition = Vector2.zero;

            var trackImage = _leverTrack.gameObject.AddComponent<Image>();
            ApplyIcon(trackImage, LeverTrack, Color.white, true);
            trackImage.raycastTarget = true;
            var trackHit = _leverTrack.gameObject.AddComponent<TrainLeverKnob>();
            trackHit.Owner = this; trackHit.Track = _leverTrack; trackHit.Horizontal = false;

            _leverKnob = NewRect("Knob", _leverRoot);
            _leverKnob.anchorMin = _leverKnob.anchorMax = new Vector2(0.5f, 1f);
            _leverKnob.pivot = new Vector2(0.5f, 0.5f);
            _leverKnob.sizeDelta = new Vector2(KnobSize, KnobSize);
            _leverKnobImage = _leverKnob.gameObject.AddComponent<Image>();
            ApplyIcon(_leverKnobImage, LeverKnob, ColorRun, false);
            _leverKnobImage.raycastTarget = true;
            var knobHit = _leverKnob.gameObject.AddComponent<TrainLeverKnob>();
            knobHit.Owner = this; knobHit.Track = _leverTrack; knobHit.Horizontal = false;

            _leverLabel = NewText("Label", _leverRoot, "行驶中", 20, ColorText, TextAnchor.MiddleCenter);
            var labelRt = _leverLabel.rectTransform;
            labelRt.anchorMin = labelRt.anchorMax = new Vector2(0.5f, 0f);
            labelRt.pivot = new Vector2(0.5f, 0f);
            labelRt.sizeDelta = new Vector2(LeverW, LabelH);
            labelRt.anchoredPosition = Vector2.zero;

            MoveLeverKnob(_leverT);
        }

        private void BuildPanel(RectTransform root)
        {
            _panel = NewRect("SwitchPanel", root);
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 1f);
            _panel.pivot = new Vector2(0.5f, 1f);
            _panel.sizeDelta = new Vector2(PanelW, PanelH);
            _panel.anchoredPosition = new Vector2(PanelX, PanelY);

            var bg = _panel.gameObject.AddComponent<Image>();
            ApplyIcon(bg, PanelBg, ColorPanel, true);
            bg.raycastTarget = true;

            // 标题行
            var titleRow = NewRect("TitleRow", _panel);
            SetTopBar(titleRow, TitleH);

            var icon = NewRect("Junction", titleRow);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(32f, 32f);
            icon.anchoredPosition = new Vector2(16f, 0f);
            var iconImage = icon.gameObject.AddComponent<Image>();
            ApplyIcon(iconImage, Junction, ColorText, false);
            iconImage.raycastTarget = false;

            _title = NewText("Title", titleRow, "前方岔路", 24, ColorText, TextAnchor.MiddleLeft);
            var titleRt = _title.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0f); titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.offsetMin = new Vector2(56f, 0f); titleRt.offsetMax = new Vector2(-160f, 0f);

            _countdown = NewText("Countdown", titleRow, "", 18, ColorTextDim, TextAnchor.MiddleRight);
            var cdRt = _countdown.rectTransform;
            cdRt.anchorMin = new Vector2(0f, 0f); cdRt.anchorMax = new Vector2(1f, 1f);
            cdRt.offsetMin = new Vector2(PanelW - 200f, 0f); cdRt.offsetMax = new Vector2(-16f, 0f);

            // 轨道
            _switchTrack = NewRect("Track", _panel);
            _switchTrack.anchorMin = _switchTrack.anchorMax = new Vector2(0.5f, 1f);
            _switchTrack.pivot = new Vector2(0.5f, 1f);
            _switchTrack.sizeDelta = new Vector2(TrackW, TrackH);
            _switchTrack.anchoredPosition = new Vector2(0f, -(TitleH + NameH));

            var switchTrackImage = _switchTrack.gameObject.AddComponent<Image>();
            ApplyIcon(switchTrackImage, LeverTrack, ColorTrack, true);
            switchTrackImage.raycastTarget = true;
            var switchHit = _switchTrack.gameObject.AddComponent<TrainLeverKnob>();
            switchHit.Owner = this; switchHit.Track = _switchTrack; switchHit.Horizontal = true;

            _switchKnob = NewRect("Knob", _switchTrack);
            _switchKnob.anchorMin = _switchKnob.anchorMax = new Vector2(0.5f, 0.5f);
            _switchKnob.pivot = new Vector2(0.5f, 0.5f);
            _switchKnob.sizeDelta = new Vector2(KnobSize, KnobSize);
            var switchKnobImage = _switchKnob.gameObject.AddComponent<Image>();
            ApplyIcon(switchKnobImage, LeverKnob, ColorRun, false);
            switchKnobImage.raycastTarget = true;
            var switchKnobHit = _switchKnob.gameObject.AddComponent<TrainLeverKnob>();
            switchKnobHit.Owner = this; switchKnobHit.Track = _switchTrack; switchKnobHit.Horizontal = true;

            _panel.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ 每帧

        private void Update()
        {
            if (!_journey)
            {
                ResolveJourney();
                if (!_journey)
                {
                    // 本模块只属于沙盘（SandboxMap 才有 RegionAtlasView）。
                    // 万一被放进别的场景，3 秒后自行隐藏，避免出现两根无处可用的杆。
                    _missingRegionSeconds += Time.unscaledDeltaTime;
                    if (_missingRegionSeconds > 3f) gameObject.SetActive(false);
                    return;
                }
            }

            TickLever();
            TickSwitch();
            TickKeys();
        }

        private float _missingRegionSeconds;

        private void ResolveJourney()
        {
            if (_region == null) _region = FindObjectOfType<RegionAtlasView>(true);
            if (_region != null && _region.journey != null) _journey = _region.journey;
        }

        private bool CanDrive => _journey != null && _journey.Convoy != null
                                 && !_journey.AtMineLoader && !_journey.Convoy.Stopped;

        // ---------------- 刹车摇杆

        private void TickLever()
        {
            bool enabledNow = CanDrive || _journey.IsStationary;
            float target = _journey.IsStationary ? 0f : 1f;

            if (!_leverDragging)
                _leverT = Mathf.MoveTowards(_leverT, target, Time.unscaledDeltaTime * 3f);

            MoveLeverKnob(_leverT);

            Color tint = !enabledNow ? ColorIdle : (_journey.IsStationary ? ColorStop : ColorRun);
            if (_leverKnobImage != null) _leverKnobImage.color = tint;

            if (_leverLabel != null)
            {
                _leverLabel.text = _journey.WaitingForRegion ? "等待前方地区"
                    : _journey.AtMineLoader ? "装车台"
                    : _journey.IsStationary ? "已停稳"
                    : _journey.Paused ? "正在停车"
                    : "行驶中";
                _leverLabel.color = enabledNow ? ColorText : ColorTextDim;
            }
        }

        private void MoveLeverKnob(float t)
        {
            if (_leverKnob == null) return;
            float travel = LeverTrackH - KnobSize;                     // 96
            _leverKnob.anchoredPosition = new Vector2(0f, -(KnobSize * 0.5f) - (1f - t) * travel);
        }

        // ---------------- 道岔拉杆

        private void TickSwitch()
        {
            int decision = _journey.FindDecision(out float left);
            _decision = decision;

            bool near = decision >= 0;
            if (near)
            {
                float speed = _journey.Convoy != null ? Mathf.Max(_journey.Convoy.CurrentSpeed, _journey.NormalSpeed) : 0f;
                near = (_journey.Convoy != null && _journey.Convoy.Stopped)
                       || left <= Mathf.Max(speed, 0.01f) * NoticeSeconds;
            }

            float targetSlide = near ? 1f : 0f;
            _slide = Mathf.MoveTowards(_slide, targetSlide, Time.unscaledDeltaTime * 3.5f);

            if (_slide <= 0.001f)
            {
                if (_panel != null && _panel.gameObject.activeSelf) _panel.gameObject.SetActive(false);
                return;
            }

            if (_panel != null && !_panel.gameObject.activeSelf) _panel.gameObject.SetActive(true);
            _panel.anchoredPosition = new Vector2(PanelX,
                Mathf.Lerp(PanelH + 32f, PanelY, Mathf.SmoothStep(0f, 1f, _slide)));

            if (decision < 0) return;

            int count = Mathf.Max(1, _journey.ChoiceCount(decision));
            EnsureNotches(count);
            LayoutNotches(count);

            for (int i = 0; i < _notches.Count; i++)
            {
                var notch = _notches[i];
                bool used = i < count;
                if (notch.Root.gameObject.activeSelf != used) notch.Root.gameObject.SetActive(used);
                if (!used) continue;

                bool selected = _journey.ChoiceSelected(decision, i);
                notch.Name.text = _journey.ChoiceName(decision, i);
                notch.Status.text = _journey.ChoiceStatus(decision, i);
                notch.Arrow.sprite = ArrowFor(i, count);
                notch.Arrow.color = selected ? ColorText : ColorTextDim;
                notch.Name.color = selected ? ColorText : ColorTextDim;
                notch.Status.color = selected ? ColorText : ColorTextDim;
                notch.Hotkey.text = selected ? "当前" : (i + 1).ToString();
                notch.Hotkey.color = selected ? ColorRun : ColorTextDim;
            }

            if (!_switchDragging)
            {
                int selectedIndex = SelectedIndex(decision, count);
                _switchT = count <= 1 ? 0.5f : selectedIndex / (float)(count - 1);
                MoveSwitchKnob(_switchT);
            }

            _countdown.text = left > 0f ? $"距锁定 {Mathf.RoundToInt(left)} m" : "即将锁定";
            _countdown.color = left < 50f ? ColorWarn : (left < 200f ? ColorRun : ColorTextDim);
        }

        private int SelectedIndex(int decision, int count)
        {
            for (int i = 0; i < count; i++)
                if (_journey != null && _journey.ChoiceSelected(decision, i)) return i;
            return 0;
        }

        private void EnsureNotches(int count)
        {
            while (_notches.Count < count)
            {
                var root = NewRect($"Notch{_notches.Count}", _panel);
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
                root.pivot = new Vector2(0.5f, 1f);
                root.sizeDelta = new Vector2(NotchW, NameH + TrackH + StatusH + HotkeyH);

                var arrow = NewRect("Arrow", root);
                arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 1f);
                arrow.pivot = new Vector2(0.5f, 1f);
                arrow.sizeDelta = new Vector2(ArrowSize, ArrowSize);
                arrow.anchoredPosition = new Vector2(0f, 0f);
                var arrowImage = arrow.gameObject.AddComponent<Image>();
                arrowImage.raycastTarget = false;
                ApplyIcon(arrowImage, DirStraight, ColorText, false);

                var name = NewText("Name", root, "", 18, ColorText, TextAnchor.UpperCenter);
                var nameRt = name.rectTransform;
                nameRt.anchorMin = nameRt.anchorMax = new Vector2(0.5f, 1f);
                nameRt.pivot = new Vector2(0.5f, 1f);
                nameRt.sizeDelta = new Vector2(NotchW, NameH - ArrowSize);
                nameRt.anchoredPosition = new Vector2(0f, -ArrowSize);

                var status = NewText("Status", root, "", 16, ColorTextDim, TextAnchor.MiddleCenter);
                var statusRt = status.rectTransform;
                statusRt.anchorMin = statusRt.anchorMax = new Vector2(0.5f, 1f);
                statusRt.pivot = new Vector2(0.5f, 1f);
                statusRt.sizeDelta = new Vector2(NotchW, StatusH);
                statusRt.anchoredPosition = new Vector2(0f, -(NameH + TrackH));

                var hotkey = NewText("Hotkey", root, "", 16, ColorTextDim, TextAnchor.MiddleCenter);
                var hotkeyRt = hotkey.rectTransform;
                hotkeyRt.anchorMin = hotkeyRt.anchorMax = new Vector2(0.5f, 1f);
                hotkeyRt.pivot = new Vector2(0.5f, 1f);
                hotkeyRt.sizeDelta = new Vector2(NotchW, HotkeyH);
                hotkeyRt.anchoredPosition = new Vector2(0f, -(NameH + TrackH + StatusH));

                _notches.Add(new Notch { Root = root, Arrow = arrowImage, Name = name, Status = status, Hotkey = hotkey });
                root.SetAsLastSibling();
            }
        }

        private void LayoutNotches(int count)
        {
            float travel = TrackW - KnobSize;                          // 416
            for (int i = 0; i < count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                var notch = _notches[i];
                notch.Root.anchoredPosition = new Vector2(-travel * 0.5f + travel * t, -TitleH);
            }
        }

        private void MoveSwitchKnob(float t)
        {
            if (_switchKnob == null) return;
            float travel = TrackW - KnobSize;
            _switchKnob.anchoredPosition = new Vector2(-travel * 0.5f + travel * Mathf.Clamp01(t), 0f);
        }

        private Sprite ArrowFor(int index, int count)
        {
            if (count == 2) return index == 0 ? DirStraight : Junction;
            if (index == 0) return DirLeft;
            if (index == 1) return DirStraight;
            if (index == 2) return DirRight;
            return Junction;
        }

        // ------------------------------------------------------------------ 输入回调

        /// <summary>由 <see cref="TrainLeverKnob"/> 调用：拖动中只跟手，不提交。</summary>
        public void OnKnobMoved(TrainLeverKnob knob, float t)
        {
            if (knob == null || knob.Track == null) return;

            if (knob.Horizontal)
            {
                _switchDragging = true;
                _switchT = t;
                MoveSwitchKnob(t);
            }
            else
            {
                _leverDragging = true;
                _leverT = t;
                MoveLeverKnob(t);
            }
        }

        /// <summary>松手才提交。</summary>
        public void OnKnobReleased(TrainLeverKnob knob, float t, bool dragged)
        {
            if (knob == null) return;

            if (knob.Horizontal)
            {
                _switchDragging = false;
                CommitSwitch(t);
            }
            else
            {
                _leverDragging = false;
                CommitLever(t);
            }
        }

        private void CommitLever(float t)
        {
            if (!CanDrive && !_journey.IsStationary) return;

            bool wantRun = t > 0.5f;
            if (wantRun && _journey.IsStationary) _journey.SetDriving(true);
            else if (!wantRun && !_journey.IsStationary) _journey.SetDriving(false);
        }

        private void CommitSwitch(float t)
        {
            if (_decision < 0) return;

            int count = Mathf.Max(1, _journey.ChoiceCount(_decision));
            if (count <= 1) return;

            int index = Mathf.Clamp(Mathf.RoundToInt(t * (count - 1)), 0, count - 1);
            if (!_journey.ChoiceSelected(_decision, index)) _journey.Choose(_decision, index);
        }

        /// <summary>
        /// 只保留选路的数字快捷键。
        /// <para>
        /// ★ 刹车摇杆**不绑键盘**：W/S 与上下键已被地图相机和第一人称移动占用
        /// （RegionAtlasView 的相机平移、ExpeditionMapCameraRig、PlayerMoveTest），
        /// 绑上去等于按一下既走相机又开火车。摇杆只接受拖拽/点击。
        /// </para>
        /// </summary>
        private void TickKeys()
        {
            if (_decision < 0 || _slide <= 0.5f) return;

            int count = Mathf.Max(1, _journey.ChoiceCount(_decision));
            for (int i = 0; i < count && i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) && !_journey.ChoiceSelected(_decision, i))
                    _journey.Choose(_decision, i);
        }

        // ------------------------------------------------------------------ 小工具

        private static void ApplyIcon(Image image, Sprite sprite, Color fallback, bool sliced)
        {
            if (image == null) return;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sliced && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                image.color = Color.white;
            }
            else
            {
                image.color = fallback;
            }
        }

        private static void SetTopBar(RectTransform rt, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, height);
            rt.anchoredPosition = Vector2.zero;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Text NewText(string name, Transform parent, string text, int size, Color color, TextAnchor anchor)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.font = BuiltinFont();
            return t;
        }

        private static Font _font;
        private static Font BuiltinFont()
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _font;
        }
    }
}
