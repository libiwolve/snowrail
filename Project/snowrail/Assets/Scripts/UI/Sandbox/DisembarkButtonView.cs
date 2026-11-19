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
        }

        private void OnEnable()
        {
            Apply();
        }

        private void Update()
        {
            Apply();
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
        // Disembark = back to the cabin, play the door sequence (IntroOutroDirector), which then loads Exploration.
        public void OnClick()
        {
            var director = Snowrail.Core.Services.Director;
            if (director == null)
            {
                Debug.LogWarning($"[UI] {name}: no ICameraDirector (SceneFlowManager), can't disembark.");
                return;
            }
            Snowrail.Intro.IntroCabinDisembarkButton.PlayOnArrival = true;
            director.RequestSwitch(Snowrail.Core.GameSceneId.IntroCabin, Color.black);
        }
    }
}
