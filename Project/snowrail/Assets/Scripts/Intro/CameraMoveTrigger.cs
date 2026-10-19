// =============================================================================
//  CameraMoveTrigger.cs —— ★【点击开始】点屏幕任意处，才开始飞那段运镜
//  归属：Scripts/Intro/
//
//  用户 2026-09-25：「咱们应该是点击屏幕任意处（因为是开始界面）才会有哪一段运镜，
//                    所以可能需要把那个按钮从inspector里面复现到屏幕上」
//    → Inspector 里那个「▶ 播放运镜」按钮是给**你调参**用的；
//      玩家在开始界面看到的应该只有画面，**点一下屏幕**才开始运镜。
//    → 本组件就是那个"屏幕上的按钮"。
//
//  ---------------------------------------------------------------------------
//  ★ 它挂在哪、要配什么
//
//      新建空物体「[点击开始]」 ← **本组件**
//          _move → 留空自动找（CameraMoveDriver）
//          _hintToHide → （可选）你想加的「点击任意处开始」提示物件，触发时自动隐藏
//
//  ★⚠️ 必须做的一件事：把 `CameraMoveDriver` 上的 **「一进 Play 就自己飞」(`_playOnStart`)
//     取消勾选** —— 否则一进 Play 就飞完了，点击根本看不出效果。
//     （没取消的话，本组件会在 Console 提醒你一句。）
//
//  ★ 分工一句话：
//      CameraMoveDriver  = 怎么飞（曲线 / 端点 / 时长）
//      CameraMoveTrigger = 什么时候飞（点哪里、什么时候算数）
//      CameraFocusDriver = 飞的时候焦点跟在哪
//
//  ★ 输入：本工程用的是**旧 Input Manager**（ProjectSettings 里 activeInputHandler: 0），
//    所以这里直接用 UnityEngine.Input，不需要接新 Input System。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/点击开始运镜 (CameraMoveTrigger)")]
    public class CameraMoveTrigger : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  接线
        // ---------------------------------------------------------------------
        [Header("接线")]
        [Tooltip("要触发的运镜驱动。留空 = 自动在场景里找。")]
        [SerializeField] private CameraMoveDriver _move;

        [Tooltip("（可选）你那块「点击任意处开始」的提示物件 —— 触发时自动隐藏它。留空就不管。")]
        [SerializeField] private GameObject _hintToHide;

        // ---------------------------------------------------------------------
        //  怎么算一次点击
        // ---------------------------------------------------------------------
        [Header("怎么算一次点击")]
        [Tooltip("鼠标左键点屏幕任意处。")]
        [SerializeField] private bool _mouseClick = true;

        [Tooltip("手指点屏幕（触屏）也算。")]
        [SerializeField] private bool _touch = true;

        [Tooltip("键盘也算：空格 / 回车 / 小键盘回车。给你自己测试用，正式开始界面建议关掉。")]
        [SerializeField] private bool _keys;

        [Tooltip("开场后先「禁点」这么多秒。\n用来吃掉你点 Game 视图、把它切到前台的那一下 —— 否则那一下会立刻被当成开始。")]
        [SerializeField] private float _armDelay = 0.35f;

        [Tooltip("只触发一次。开始界面就该只飞一次。")]
        [SerializeField] private bool _onlyOnce = true;

        [Tooltip("触发时在 Console 报一句。")]
        [SerializeField] private bool _log = true;

        [Tooltip("Play 时如果发现运镜驱动的「一进 Play 就自己飞」还勾着，提醒一句。")]
        [SerializeField] private bool _warnIfPlayOnStart = true;

        // ---------------------------------------------------------------------
        //  运行态 / 读数
        // ---------------------------------------------------------------------
        private float _armedAt;

        /// <summary>已经触发过没有。</summary>
        public bool HasFired { get; private set; }

        /// <summary>现在还认不认点击（在 Play 里、没触发过、过了禁点时间）。</summary>
        public bool IsArmed => Application.isPlaying && !(_onlyOnce && HasFired) && Time.time >= _armedAt;

        public string OneLine()
        {
            string who = _move != null ? "运镜已接线" : "运镜没接线（会在场景里自动找）";
            string when = Application.isPlaying
                ? (IsArmed ? "正在等点击" : (HasFired ? "已经触发过" : "还在禁点时间里"))
                : "（不在 Play）";
            return $"点击开始：{who} ｜ {when} ｜ 禁点 {_armDelay:0.##}s ｜ 只触发一次 {(_onlyOnce ? "是" : "否")}";
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------
        private void OnEnable()
        {
            _armedAt = Time.time + Mathf.Max(0f, _armDelay);
            HasFired = false;
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            Resolve();
            if (_move == null)
            {
                Debug.LogWarning("[点击开始] 没接线运镜驱动，场景里也没找到 ⇒ 点了不会有反应。新建空物体挂 CameraMoveDriver，或把它拖到 _move 上。");
                return;
            }
            if (_warnIfPlayOnStart && _move.PlayOnStart)
            {
                Debug.LogWarning("[点击开始] CameraMoveDriver 上的「一进 Play 就自己飞」还勾着 ⇒ 一进 Play 就飞完了，点击看不出效果。建议把它取消勾选。");
            }
            if (!_move.enabled)
            {
                Debug.LogWarning("[点击开始] CameraMoveDriver 这个**组件现在是禁用的**（Inspector 里组件标题左边那个勾没打）⇒ 点了只会跳到起点、不会飞（Play() 能调用，但 Update 不跑）。请把那个勾打上。");
            }
        }

        private void Update()
        {
            if (!IsArmed) return;
            if (!Clicked()) return;
            Fire();
        }

        // ---------------------------------------------------------------------
        //  触发
        // ---------------------------------------------------------------------
        /// <summary>立刻触发一次（也可以从别的脚本调）。</summary>
        public void Fire()
        {
            Resolve();
            if (_move == null)
            {
                Debug.LogWarning("[点击开始] 运镜驱动没接线也没找到 ⇒ 触发不了。");
                return;
            }

            HasFired = true;
            if (_hintToHide != null && _hintToHide.activeSelf) _hintToHide.SetActive(false);
            _move.Play();

            if (_log) Debug.Log($"[点击开始] 触发运镜（{_move.OneLine()}）");
        }

        /// <summary>
        /// ★ 2026-10-11 新增：**跳过这次"点击开始"**（不再等玩家点）。
        /// 给场景侧用：从别的场景切回开场场景时，相机直接摆到终点 ⇒ 这里标记成"已经触发过"
        /// 并随手藏掉提示物，免得玩家看见"点击任意处开始"、点了却没反应。
        /// ★ 不动运镜本身：正在飞的照飞。要停请调 `CameraMoveDriver.Stop()`。
        /// </summary>
        public void Skip()
        {
            bool already = HasFired;
            HasFired = true;
            if (_hintToHide != null && _hintToHide.activeSelf) _hintToHide.SetActive(false);
            if (_log) Debug.Log($"[点击开始] 已跳过（运镜不再由点击触发）{(already ? "（之前已经触发/跳过过）" : "")}");
        }

        /// <summary>重新武装 —— 又能再点一次（调参时有用）。</summary>
        public void Rearm()
        {
            HasFired = false;
            _armedAt = Time.time + Mathf.Max(0f, _armDelay);
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------
        private void Resolve()
        {
            if (_move == null) _move = FindObjectOfType<CameraMoveDriver>();
        }

        private bool Clicked()
        {
            if (_mouseClick && Input.GetMouseButtonDown(0)) return true;

            if (_touch && Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    if (Input.GetTouch(i).phase == TouchPhase.Began) return true;
                }
            }

            if (_keys && (Input.GetKeyDown(KeyCode.Space)
                       || Input.GetKeyDown(KeyCode.Return)
                       || Input.GetKeyDown(KeyCode.KeypadEnter))) return true;

            return false;
        }

        // ---------------------------------------------------------------------
        //  右键菜单
        // ---------------------------------------------------------------------
        [ContextMenu("现在触发一次")]
        private void FireNow() { Rearm(); Fire(); }

        [ContextMenu("重新武装（可以再点一次）")]
        private void RearmNow()
        {
            Rearm();
            Debug.Log($"[点击开始] 已重新武装：{OneLine()}");
        }

#if UNITY_EDITOR
        [ContextMenu("打印当前状态")]
        private void PrintNow() => Debug.Log($"[点击开始] {OneLine()}");
#endif
    }
}
