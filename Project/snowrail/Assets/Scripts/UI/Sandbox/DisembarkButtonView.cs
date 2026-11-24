// =============================================================================
//  DisembarkButtonView.cs —— 表现层：沙盘上的「下车探险」按钮（只管显隐）
//  归属：UI/Sandbox（表现层）。场景：SandboxMap.unity，挂在 Canvas/disembark 上。
//
//  ★ 本脚本只做一件事：列车停住时让按钮出现，没停住时让它消失。
//    按钮点下去要干什么**不在这里** —— 见下面 OnClick 的 TODO（由外出探险的同学填）。
//
//  ★ 为什么脚本挂在常驻的 disembark 上、而真正 SetActive 的是它的子节点 button：
//    如果脚本和被它 SetActive(false) 的是同一个 GameObject，脚本自己也会一起被停掉，
//    之后就再没有任何人能把按钮打开 —— 隐藏一次、永远回不来。
//    所以"开关"必须打在子节点上，脚本本身所在的节点要一直活着。
//
//  ★ 为什么每帧读 Train.isStop：
//    Train（Assets/Scripts/Train/Train.cs）目前不广播任何事件，而本次任务不改列车逻辑，
//    所以只能轮询这一个 bool。等 Train 接上 ITrainSystem / GameEvents.TrainStopped 之后，
//    把 Update 换成订阅即可（TODO 见文件末尾）。
//    这里只在"值真的变了"才写 SetActive，不会每帧都动 UI。
// =============================================================================
using UnityEngine;
using UnityEngine.UI;
using Snowrail.Exploration;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public class DisembarkButtonView : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("列车。★ 场景里已显式拖好（SandboxMap 的 Train 节点）。")]
        [SerializeField] private global::Train _train;

        [Tooltip("真正被显示 / 隐藏的按钮节点。留空 = 取第一个子节点。")]
        [SerializeField] private GameObject _buttonRoot;

        [Header("显隐规则")]
        [Tooltip("勾上 = 列车停住（Train.isStop）时显示按钮；取消勾选则反过来（只有没停住才显示）。")]
        [SerializeField] private bool _visibleWhenTrainStopped = true;

        [Header("下车提示")]
        [Tooltip("显示「此位置不适合下车」的状态文字；留空 = 运行时自动创建在按钮下方。")]
        [SerializeField] private Text _statusText;

        [Tooltip("重新检查位置的间隔（秒）。快照捕获较重，别每帧查。")]
        [SerializeField] private float _statusRefreshSeconds = 1f;

        private Button _button;
        private float _nextCheckTime;
        private bool _suitable = true;

        /// <summary>最近一次检查的提示文字（给外部/日志用）。</summary>
        public string LastNote { get; private set; } = string.Empty;

        /// <summary>按钮当前是否可见。给别的表现层读，不要自己反推。</summary>
        public bool IsButtonVisible { get; private set; }

        private void Awake()
        {
            if (_buttonRoot == null && transform.childCount > 0)
            {
                _buttonRoot = transform.GetChild(0).gameObject;
            }

            if (_train == null)
            {
                // 兜底：SandboxMap 里只有一台列车。★ 正常走上面显式拖的引用。
                _train = FindObjectOfType<global::Train>();
            }

            if (_train == null)
            {
                Debug.LogWarning($"[UI] {name}：找不到 Train，按钮显隐不会生效。", this);
            }

            if (_buttonRoot == null)
            {
                Debug.LogWarning($"[UI] {name}：没有可显示 / 隐藏的按钮节点。", this);
            }

            _button = _buttonRoot != null ? _buttonRoot.GetComponentInChildren<Button>(true) : GetComponentInChildren<Button>(true);
            if (_statusText == null && _buttonRoot != null) _statusText = CreateStatusText();
        }

        Text CreateStatusText()
        {
            var go = new GameObject("DisembarkStatus", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(_buttonRoot.transform.parent != null ? _buttonRoot.transform.parent : transform, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = 24;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.color = new Color(1f, 0.82f, 0.75f, 1f);
            var rect = (RectTransform)go.transform;
            var buttonRect = (RectTransform)_buttonRoot.transform;
            rect.sizeDelta = new Vector2(460f, 72f);
            rect.anchoredPosition = buttonRect.anchoredPosition + new Vector2(0f, -46f);
            text.text = string.Empty;
            return text;
        }

        private void OnEnable()
        {
            Apply();
        }

        private void Update()
        {
            Apply();
            if (IsButtonVisible && _train != null && Time.unscaledTime >= _nextCheckTime)
            {
                _nextCheckTime = Time.unscaledTime + Mathf.Max(0.2f, _statusRefreshSeconds);
                RefreshSuitability();
            }
        }

        /// <summary>重新检查当前位置能否下车，并刷新文字/按钮可点状态。</summary>
        public void RefreshSuitability()
        {
            if (_train == null) return;
            bool ok = ExpeditionDeparture.TryExplainSuitability(_train.transform.position, out string reason);
            _suitable = ok;
            LastNote = ok ? "可以下车探险" : reason;
            if (_statusText != null)
            {
                _statusText.text = LastNote;
                _statusText.color = ok ? new Color(0.85f, 0.92f, 0.85f, 1f) : new Color(1f, 0.75f, 0.65f, 1f);
            }
            if (_button != null) _button.interactable = ok;
        }

        /// <summary>立刻按当前列车状态刷一次显隐（外部想主动同步时也可以调）。</summary>
        public void Apply()
        {
            bool stopped = _train != null && _train.isStop;
            bool visible = _visibleWhenTrainStopped ? stopped : !stopped;

            // 状态没变就不碰 UI（注意还要看 activeSelf：别的代码动过也要拉回来）。
            if (visible == IsButtonVisible && (_buttonRoot == null || _buttonRoot.activeSelf == visible))
            {
                return;
            }

            IsButtonVisible = visible;

            if (_buttonRoot != null)
            {
                _buttonRoot.SetActive(visible);
            }
        }

        // ---------------------------------------------------------------------
        //  点击回调：★ 故意留空，只打一条日志。
        //
        //  TODO（外出探险的同学）：接上「下车 → 进入探险地图」。
        //    在 Unity 里把本方法拖到 Button.onClick 上即可（现在**没挂**，
        //    所以点击"什么都不发生"，符合本次任务的验收）。
        //    接的时候走 Services 那一套（架构文档「流程 A」），例如
        //    Services.Exploration / Services.Events.RequestStopActions；
        //    不要在这里自己加载场景，也不要 FindObjectOfType。
        //
        //  TODO（列车/UI 同学）：Train 接上 ITrainSystem 并广播 GameEvents.TrainStopped 后，
        //    把上面的 Update 轮询换成订阅，把本文件的 Update 删掉。
        // ---------------------------------------------------------------------
        public void OnClick()
        {
            RefreshSuitability();
            if (!_suitable)
            {
                Debug.LogWarning($"[UI] {name}：{LastNote}");
                return;
            }

            bool captured = ExpeditionDeparture.TryCapture(_train != null ? _train.transform.position : transform.position);
            Debug.Log(captured
                ? $"[UI] {name}：已捕获下车上下文，可以进入探险场景。"
                : $"[UI] {name}：{LastNote}");
        }
    }
}
