using UnityEngine;
using UnityEngine.UI;
using Snowrail.Core;
using Snowrail.Map.Regions;

namespace Snowrail.UI
{
    /// <summary>
    /// 沙盘「火车操控」：左侧扇形油门 + 顶部道岔拉杆面板。
    /// <para>
    /// ★ 结构是**静态预制体**（和 StatusBar / HandCardBar 一样）：所有节点都在
    /// <c>Assets/Prefabs/UI/Modules/TrainControl.prefab</c> 里，可以在编辑器里直接拖/缩放；
    /// 本脚本只负责**绑定 + 每帧更新**（旋转、文字、显隐、染色），不创建任何节点。
    /// </para>
    /// <para>
    /// 节点用名字绑定：ThrottleQuadrant / Dial / Needle / Arm / Grip / Label、
    /// SwitchPanel / TitleRow / Junction / Title / Countdown / Track / Knob / Notch0..3。
    /// 改名会绑不上，届时 Console 会报错并禁用自身。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/UI/火车操控 (TrainControlView)")]
    public sealed class TrainControlView : MonoBehaviour
    {
        [Header("扇形油门（节点名，留空用默认名）")]
        [SerializeField] private string _throttleNode = "ThrottleQuadrant";
        [SerializeField] private string _dialNode = "Dial";
        [SerializeField] private string _needleNode = "Needle";
        [SerializeField] private string _armNode = "Arm";
        [SerializeField] private string _gripNode = "Grip";
        [SerializeField] private string _throttleLabelNode = "Label";

        [Header("选路面板（节点名）")]
        [SerializeField] private string _panelNode = "SwitchPanel";
        [SerializeField] private string _titleNode = "Title";
        [SerializeField] private string _countdownNode = "Countdown";
        [SerializeField] private string _trackNode = "Track";
        [SerializeField] private string _knobNode = "Knob";
        [SerializeField] private string _notchPrefix = "Notch";

        [Header("行为")]
        [Tooltip("拉杆吸附的角频率；越大越快（46 ≈ 0.12s 到位）。")]
        [SerializeField] private float _armOmega = 46f;
        [Tooltip("阻尼比；<1 才会过冲一下。")]
        [SerializeField] private float _armZeta = 0.72f;
        [Tooltip("指针跟随平滑时间（秒）。")]
        [SerializeField] private float _needleSmooth = 0.15f;
        [Tooltip("提前多少秒（按车速折算）弹出选路面板。")]
        [SerializeField] private float _noticeSeconds = 18f;

        public RectTransform ThrottleRect => _throttleRoot;
        public RectTransform SwitchKnobRect => _switchKnob;
        public bool SwitchPanelVisible => _panel != null && _panel.gameObject.activeSelf;
        public event System.Action ThrottleStarted;
        public event System.Action SwitchPanelShown;
        public event System.Action SwitchPanelHidden;

        private RectTransform _throttleRoot, _dial, _needle, _arm;
        private Image _gripImage;
        private Text _throttleLabel;
        private float _armT, _armVelocity;
        private float _needleT, _needleVelocity;
        private bool _armDragging;
        private bool _commandRun, _commandInitialized;

        // ---- 面板 ----
        private RectTransform _panel, _switchTrack, _switchKnob;
        private Text _title, _countdown;
        private Vector2 _panelShown;
        private float _slide;
        private int _decision = -1;
        private readonly System.Collections.Generic.List<Notch> _notches =
            new System.Collections.Generic.List<Notch>();

        private RegionAtlasView _region;
        private RegionAtlasJourney _journey;

        private sealed class Notch
        {
            public RectTransform Root;
            public Image Arrow;
            public Text Name;
            public Text Status;
            public Text Hotkey;
        }

        private static readonly Color ColorRun = new Color(0.82f, 0.44f, 0.23f, 1f);   // #D2703A
        private static readonly Color ColorStop = new Color(0.62f, 0.83f, 0.91f, 1f);  // #9FD3E8
        private static readonly Color ColorIdle = new Color(0.54f, 0.58f, 0.65f, 1f);  // #8A93A6
        private static readonly Color ColorText = new Color(0.91f, 0.85f, 0.73f, 1f);  // #E7D9BB
        private static readonly Color ColorTextDim = new Color(0.54f, 0.58f, 0.65f, 1f);

        private const float StopZ = 60f;    // 停车档 Z 旋转（指向左下）
        private const float RunZ = -60f;    // 开车档 Z 旋转（指向左上）

        // ------------------------------------------------------------------ 绑定

        private void Awake()
        {

            if (!Bind()) { enabled = false; return; }
            if (_panel != null) _panel.gameObject.SetActive(false);
        }

        private bool Bind()
        {
            var root = (RectTransform)transform;

            _throttleRoot = Find(root, _throttleNode);
            if (_throttleRoot != null)
            {
                _dial = Find(_throttleRoot, _dialNode);
                _needle = Find(_throttleRoot, _needleNode);
                _arm = Find(_throttleRoot, _armNode);
                _throttleLabel = FindText(_throttleRoot, _throttleLabelNode);

                var grip = _arm != null ? Find(_arm, _gripNode) : null;
                _gripImage = grip != null ? grip.GetComponent<Image>() : null;

                RelinkKnob(_needle, true);
                RelinkKnob(_arm, true);
                if (grip != null) RelinkKnob(grip, true);
            }

            _panel = Find(root, _panelNode);
            if (_panel != null)
            {
                _title = FindText(_panel, _titleNode);
                _countdown = FindText(_panel, _countdownNode);
                _switchTrack = Find(_panel, _trackNode);
                _switchKnob = _switchTrack != null ? Find(_switchTrack, _knobNode) : null;
                _panelShown = _panel.anchoredPosition;

                RelinkKnob(_switchTrack, false);
                RelinkKnob(_switchKnob, false);

                for (int i = 0; i < _panel.childCount; i++)
                {
                    var child = _panel.GetChild(i) as RectTransform;
                    if (child == null || !child.name.StartsWith(_notchPrefix)) continue;

                    var notch = new Notch
                    {
                        Root = child,
                        Arrow = child.Find("Arrow")?.GetComponent<Image>(),
                        Name = child.Find("Name")?.GetComponent<Text>(),
                        Status = child.Find("Status")?.GetComponent<Text>(),
                        Hotkey = child.Find("Hotkey")?.GetComponent<Text>(),
                    };
                    if (notch.Arrow != null && notch.Name != null && notch.Status != null && notch.Hotkey != null)
                        _notches.Add(notch);
                }
            }

            if (_throttleRoot == null && _panel == null)
            {
                Debug.LogError("[火车操控] prefab 里找不到 ThrottleQuadrant / SwitchPanel，" +
                               "结构被改过？跑一次 Tools/Snowrail/UI/生成 TrainControl 静态层级。", this);
                return false;
            }
            if (_dial == null || _arm == null || _needle == null)
                Debug.LogWarning("[火车操控] 油门缺 Dial/Needle/Arm，油门部分不会显示。", this);
            return true;
        }

        private static RectTransform Find(RectTransform parent, string name)
        {
            var found = parent.Find(name) as RectTransform;
            if (found == null && !string.IsNullOrEmpty(name))
                Debug.LogWarning($"[火车操控] 找不到子节点 {parent.name}/{name}。");
            return found;
        }

        private static Text FindText(RectTransform parent, string name)
        {
            var found = parent.Find(name);
            return found != null ? found.GetComponent<Text>() : null;
        }

        private void RelinkKnob(RectTransform target, bool angular)
        {
            if (target == null) return;
            var knob = target.GetComponent<TrainLeverKnob>();
            if (knob == null)
            {
                Debug.LogError($"[火车操控] {target.name} 上没有 TrainLeverKnob，prefab 数据不全。", target);
                return;
            }
            knob.Owner = this;
            knob.Track = angular ? _dial : _switchTrack;
            knob.Angular = angular;
            knob.Horizontal = !angular;
        }

        // ------------------------------------------------------------------ 每帧

        private void Update()
        {
            if (!_journey)
            {
                ResolveJourney();
                if (!_journey) return;
            }

            TickThrottle();
            TickSwitch();
            TickKeys();
        }

        private void ResolveJourney()
        {
            if (_region == null) _region = FindObjectOfType<RegionAtlasView>(true);
            if (_region != null && _region.journey != null) _journey = _region.journey;
        }

        private bool CanDrive => _journey != null && _journey.Convoy != null
                                 && !_journey.AtMineLoader && !_journey.Convoy.Stopped;

        // ---------------- 油门 ----------------

        private void TickThrottle()
        {
            if (_throttleRoot == null) return;

            if (!_commandInitialized)
            {
                _commandRun = !_journey.IsStationary;
                _armT = _commandRun ? 1f : 0f;
                _needleT = _armT;
                _commandInitialized = true;
            }

            bool enabledNow = CanDrive || _journey.IsStationary;

            float speed = _journey.Convoy != null ? _journey.Convoy.CurrentSpeed : 0f;
            float normal = Mathf.Max(0.01f, _journey.NormalSpeed);
            float ratio = Mathf.Clamp01(speed / normal);
            _needleT = Mathf.SmoothDamp(_needleT, ratio, ref _needleVelocity, _needleSmooth, 4f, Time.unscaledDeltaTime);

            if (!_armDragging && _commandInitialized)
            {
                float target = _commandRun ? 1f : 0f;
                float dt = Time.unscaledDeltaTime;
                float accel = (target - _armT) * _armOmega * _armOmega - _armVelocity * 2f * _armZeta * _armOmega;
                _armVelocity += accel * dt;
                _armT += _armVelocity * dt;
                _armT = Mathf.Clamp(_armT, -0.08f, 1.08f);
            }

            if (_arm != null) _arm.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(StopZ, RunZ, Mathf.Clamp01(_armT)));
            if (_needle != null) _needle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(StopZ, RunZ, Mathf.Clamp01(_needleT)));

            Color tint = !enabledNow ? ColorIdle : (_commandRun ? ColorRun : ColorStop);
            if (_gripImage != null) _gripImage.color = Color.Lerp(Color.white, tint, 0.55f);

            if (_throttleLabel != null)
            {
                _throttleLabel.text = _journey.WaitingForRegion ? "等待前方地区"
                    : _journey.AtMineLoader ? "装车台"
                    : _journey.IsStationary ? "已停稳"
                    : _journey.Paused ? "正在停车"
                    : "行驶中";
                _throttleLabel.color = enabledNow ? ColorText : ColorTextDim;
            }
        }

        // ---------------- 选路 ----------------

        private void TickSwitch()
        {
            if (_panel == null) return;

            int decision = _journey.FindDecision(out float left);
            _decision = decision;

            bool near = decision >= 0;
            if (near)
            {
                float speed = _journey.Convoy != null ? Mathf.Max(_journey.Convoy.CurrentSpeed, _journey.NormalSpeed) : 0f;
                near = (_journey.Convoy != null && _journey.Convoy.Stopped)
                       || left <= Mathf.Max(speed, 0.01f) * _noticeSeconds;
            }

            _slide = Mathf.MoveTowards(_slide, near ? 1f : 0f, Time.unscaledDeltaTime * 3.5f);

            if (_slide <= 0.001f)
            {
                if (_panel.gameObject.activeSelf)
                {
                    _panel.gameObject.SetActive(false);
                    SwitchPanelHidden?.Invoke();
                }
                return;
            }

            if (!_panel.gameObject.activeSelf)
            {
                _panel.gameObject.SetActive(true);
                SwitchPanelShown?.Invoke();
            }

            float panelH = _panel.rect.height > 1f ? _panel.rect.height : 264f;
            _panel.anchoredPosition = new Vector2(_panelShown.x,
                Mathf.Lerp(_panelShown.y + panelH + 32f, _panelShown.y, Mathf.SmoothStep(0f, 1f, _slide)));

            if (decision < 0) return;

            int count = Mathf.Clamp(_journey.ChoiceCount(decision), 1, Mathf.Max(1, _notches.Count));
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
                notch.Name.color = selected ? ColorText : ColorTextDim;
                notch.Status.color = selected ? ColorText : ColorTextDim;
                notch.Hotkey.text = selected ? "当前" : (i + 1).ToString();
                notch.Hotkey.color = selected ? ColorRun : ColorTextDim;
            }

            if (!_switchKnobDragging) _switchT = count <= 1 ? 0.5f : SelectedIndex(decision, count) / (float)(count - 1);
            MoveKnob(_switchT);

            if (_countdown != null)
            {
                _countdown.text = left > 0f ? $"距锁定 {Mathf.RoundToInt(left)} m" : "即将锁定";
                _countdown.color = left < 50f ? new Color(0.85f, 0.35f, 0.37f, 1f)
                                 : left < 200f ? ColorRun : ColorTextDim;
            }
            if (_title != null) _title.text = "前方岔路";


        }

        private float _switchT;
        private bool _switchKnobDragging;

        private int SelectedIndex(int decision, int count)
        {
            for (int i = 0; i < count; i++)
                if (_journey != null && _journey.ChoiceSelected(decision, i)) return i;
            return 0;
        }

        private void LayoutNotches(int count)
        {
            if (_switchTrack == null || _notches.Count == 0) return;

            float trackWidth = _switchTrack.rect.width;
            float knobWidth = _switchKnob != null ? _switchKnob.rect.width : 96f;
            float travel = Mathf.Max(1f, trackWidth - knobWidth);
            float top = _switchTrack.anchoredPosition.y - _switchTrack.rect.height * 0.5f;

            for (int i = 0; i < count && i < _notches.Count; i++)
            {
                float t = count <= 1 ? 0.5f : i / (float)(count - 1);
                var notch = _notches[i];
                notch.Root.anchoredPosition = new Vector2(-travel * 0.5f + travel * t, top);
            }
        }

        private void MoveKnob(float t)
        {
            if (_switchTrack == null || _switchKnob == null) return;
            float trackWidth = _switchTrack.rect.width;
            float knobWidth = _switchKnob.rect.width;
            float travel = Mathf.Max(1f, trackWidth - knobWidth);
            _switchKnob.anchoredPosition = new Vector2(-travel * 0.5f + travel * Mathf.Clamp01(t), 0f);
        }

        // ------------------------------------------------------------------ 输入回调

        public void OnKnobMoved(TrainLeverKnob knob, float t)
        {
            if (knob == null) return;

            if (knob.Angular)
            {
                _armDragging = true;
                _armVelocity = 0f;
                _armT = t;
                if (_arm != null) _arm.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(StopZ, RunZ, Mathf.Clamp01(_armT)));
            }
            else
            {
                _switchKnobDragging = true;
                _switchT = t;
                MoveKnob(t);
            }
        }

        public void OnKnobReleased(TrainLeverKnob knob, float t, bool dragged)
        {
            if (knob == null) return;

            if (knob.Angular)
            {
                _armDragging = false;
                CommitThrottle(t);
            }
            else
            {
                _switchKnobDragging = false;
                CommitSwitch(t);
            }
        }

        private void CommitThrottle(float t)
        {
            if (!CanDrive && !_journey.IsStationary) return;

            bool wantRun = t > 0.5f;
            bool wasRun = _commandRun;
            _commandRun = wantRun;
            _commandInitialized = true;

            if (wantRun && _journey.IsStationary) _journey.SetDriving(true);
            else if (!wantRun && !_journey.IsStationary) _journey.SetDriving(false);
            if (wantRun && !wasRun) ThrottleStarted?.Invoke();
        }

        private void CommitSwitch(float t)
        {
            if (_decision < 0 || _journey == null) return;

            int count = Mathf.Max(1, _journey.ChoiceCount(_decision));
            if (count <= 1) return;

            int index = Mathf.Clamp(Mathf.RoundToInt(t * (count - 1)), 0, count - 1);
            if (!_journey.ChoiceSelected(_decision, index)) _journey.Choose(_decision, index);
        }

        private void TickKeys()
        {
            if (_journey == null || _decision < 0 || _slide <= 0.5f) return;

            int count = Mathf.Max(1, _journey.ChoiceCount(_decision));
            for (int i = 0; i < count && i < 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) && !_journey.ChoiceSelected(_decision, i))
                    _journey.Choose(_decision, i);
        }
    }
}
