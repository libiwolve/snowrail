// =============================================================================
//  CabinShakeDriver.cs —— 【开始界面】车厢行驶时的摇晃
//  归属：Scripts/Intro/（开场界面专属）
//
//  用户需求（2026-09-23）：「火车车厢行驶过程中摇摇晃晃的感觉」
//
//  ---------------------------------------------------------------------------
//  ★ 为什么晃的是【画面】，而不是车厢里的家具
//
//    坐在行驶的车厢里，你和车厢是【同一个参考系】—— 车厢里的东西相对你的眼睛是静止的。
//    真正在晃的是**你自己**。在游戏里，"你自己"就是屏幕。
//    ⇒ 所以正确做法是让**整个画面一起低频摇晃**（窗框、煤油灯、外景全部一起动），
//      这才读作「我在车上被颠」；反过来只晃外景、窗框不动，读起来是"醉汉看世界"。
//
//  ★ 为什么挂在【一个空的父物体】上，而不是直接挂在相机上
//
//    只改自己的 localPosition / localRotation —— **相机本身的 transform 一个字节都不动**。
//    这样「运镜 / 相机 Director」和摇晃可以**各写一层**，互不覆盖。
//
//    ⚠️ 2026-09-23 **更正一句原来写错的话**：这里曾写"运镜可以照常写相机的**世界坐标**，互不打架"。
//      **那是错的。** 写世界坐标 = 反算出 local ⇒ 等于把父物体的位移**扣掉** ⇒
//      **摇晃会当场消失**（谁后跑谁赢，而运镜每帧都在写）。
//      ⇒ **运镜必须写相机的 `localPosition` / `localRotation`（相对本物体）**，抖动才叠得上去。
//
//  ★ 「游戏画面不晃」（用户 2026-09-23）：
//    运镜的终点是**游戏画面**（俯视沙盘干活那个视角），那里镜头**不该晃**。
//    所以本脚本提供了一个 0~1 的 **`Weight`（摇晃强度）**：
//      · 开始界面阶段 = 1（正常晃）
//      · 运镜期间由运镜脚本按进度把它压到 0 ⇒ 落定时**正好静止**（`1 − t`）
//    `Weight = 0` 时本脚本**完全不写 transform**（直接把姿态钉回基准），所以不会和运镜抢写。
//
//  ★ 绝不碰任何 Light 的 transform —— 用户定的规矩：光源的位置由人摆，系统不许动。
//    （注意区分：那条规矩管的是「**时间**不许驱动灯的 transform」。
//      摇晃是车厢在动，车厢里的灯**本来就该跟着一起晃** —— 因为它们就在这节车厢里。）
//
//  ★ 只在 Play 模式跑，**不加 [ExecuteAlways]** —— 编辑模式下自己抖会让场景每帧变脏。
//    要看效果就点 Play；停下 Unity 会自己还原相机位置。
//
//  ★ 没做「编辑模式预览滑块」—— 摇晃这种东西，静止画面上看不出来，必须动起来才有意义。
//  ---------------------------------------------------------------------------
//
//  用法（两步）：
//    ① 在 Hierarchy 里选中 `Main Camera`
//       → 菜单 `GameObject → Create Empty Parent`（快捷键 Ctrl+Shift+G）
//       —— Unity 会自动把新父物体摆好，**相机的世界坐标不变**。
//    ② 把新父物体改名 `[CabinShake]`，挂上本脚本 → Play。
//
//  ⚠️ 做完第 ① 步先核对一眼：相机 Transform 的 Position 应该**和原来一样**。
//     如果变了，把相机 Position 归零、把原坐标填到 `[CabinShake]` 的 Position 上。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/车厢摇晃 (CabinShakeDriver)")]
    public class CabinShakeDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  幅度
        // ---------------------------------------------------------------------
        [Header("幅度（先用默认值 Play 一眼，再一个一个调）")]
        [Tooltip("左右摇（绕 Z 轴 roll）的幅度，单位「度」。\n" +
                 "★ 这是「像火车」的主要来源 —— 火车的晃首先是你整个人左右摆。\n" +
                 "参考：0.5 = 几乎看不出／1.2 = 明显但不晕／2.5 以上会开始晕。")]
        [SerializeField] private float _rollDegrees = 1.2f;

        [Tooltip("点头（绕 X 轴 pitch）的幅度，度。比 roll 小一号，像过轨缝时车头的起伏。")]
        [SerializeField] private float _pitchDegrees = 0.55f;

        [Tooltip("摇头（绕 Y 轴 yaw）的幅度，度。最小，只是让左右摇不那么「纯」。")]
        [SerializeField] private float _yawDegrees = 0.35f;

        [Tooltip("位置晃动幅度（米）。0 = 只转不晃。\n" +
                 "给一点点（0.01 左右）比纯旋转更有「被颠」的体感。")]
        [SerializeField] private float _positionMeters = 0.012f;

        // ---------------------------------------------------------------------
        //  频率
        // ---------------------------------------------------------------------
        [Header("频率（Hz）")]
        [Tooltip("左右摇的主频。低频（0.4~0.9）像长车厢的悬挂；调到 3 以上会变成「发抖」不是「晃」。")]
        [SerializeField] private float _swayHz = 0.55f;

        [Tooltip("上下颠的频。比左右摇快一点。")]
        [SerializeField] private float _bobHz = 1.9f;

        [Tooltip("不规则叠加的频。\n" +
                 "★ 三个频率取**不成整数比**的值（0.55 / 1.9 / 0.37），叠加起来才很久看不出周期。\n" +
                 "如果把它们调成 1 : 2 : 4 这种整数比，几秒后你就会发现「哦，它在循环」—— 立刻就假了。")]
        [SerializeField] private float _driftHz = 0.37f;

        // ---------------------------------------------------------------------
        //  过轨缝的「哐当」
        // ---------------------------------------------------------------------
        [Header("过轨缝的「哐当」（这是「火车」和「船」的区别）")]
        [Tooltip("每隔一段时间来一下短促的冲击。关掉就只剩匀速的晃 —— 会像在船上。")]
        [SerializeField] private bool _joltEnabled = true;

        [Tooltip("每隔多少秒来一下。真实列车过轨缝大约是 1~3 秒一次。")]
        [SerializeField] private float _joltIntervalSeconds = 2.2f;

        [Tooltip("这一下的幅度（度）。")]
        [SerializeField] private float _joltDegrees = 0.7f;

        [Tooltip("这一下衰减掉用多久（秒）。越短越「脆」，越长越「软」。0.15~0.35 之间比较像。")]
        [SerializeField] private float _joltDecaySeconds = 0.25f;

        // ---------------------------------------------------------------------
        //  运行控制
        // ---------------------------------------------------------------------
        [Header("运行")]
        [Tooltip("Play 模式下自己晃。")]
        [SerializeField] private bool _playing = true;

        [Tooltip("整体时间倍率。1 = 正常；改成 0 会停住（但保留当前姿态）；2 = 加快一倍。")]
        [SerializeField] private float _timeScale = 1f;

        [Tooltip("★ 摇晃强度 0~1（默认 1 = 正常晃）。\n" +
                 "**运镜会按进度把它压到 0** ⇒ 进入游戏画面后镜头完全静止（用户要求「游戏画面不该有 CabinShake」）。\n" +
                 "调 0 = 立刻不晃（并且**完全不写 transform**，不会和运镜抢）。\n" +
                 "在 Inspector 里拖它可以单独试「晃多少才合适」。")]
        [Range(0f, 1f)]
        [SerializeField] private float _weight = 1f;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private Vector3 _basePos;
        private Quaternion _baseRot;
        private float _time;
        private bool _captured;

        /// <summary>
        /// ★ 当前这一帧算出来的摇晃量（给车厢里的**悬挂物**读 —— 见 `CabinSwayFollower`）。
        /// 它们和相机是**同一个数据源** ⇒ 永远同步；各自的"惯性延时"由它们自己算。
        /// 存的是**未乘 Weight** 的原始值，读的时候再乘（这样 Weight 一变立刻生效）。
        /// </summary>
        private float _rollDeg, _pitchDeg, _yawDeg;
        private Vector3 _offset;

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------

        public bool IsPlaying { get => _playing; set => _playing = value; }
        public float TimeScale { get => _timeScale; set => _timeScale = Mathf.Max(0f, value); }

        /// <summary>
        /// ★ 摇晃强度 0~1。**运镜每帧把它设成「1 − 进度」** ⇒ 落定时正好静止。
        /// 0 = 完全不写 transform（姿态被钉回基准），所以运镜期间不会两边抢写。
        /// </summary>
        public float Weight { get => _weight; set => _weight = Mathf.Clamp01(value); }

        /// <summary>是不是已经完全不晃了（运镜/流程想判断"可以接管了"时用）。</summary>
        public bool IsStilled => _weight <= 0.0001f;

        // ---------------------------------------------------------------------
        //  ★ 当前摇晃读数（给车厢里的悬挂物用 —— 它们读这个，不自己造波形）
        //    已经乘过 Weight ⇒ 进游戏画面（Weight→0）时它们会自动归位。
        //    ⚠️ 读的一方请在 **LateUpdate** 里读：那样永远读到"本帧最新的值"，
        //       和两个脚本的先后顺序无关（和火苗 vs 灯亮度是同一套规矩）。
        // ---------------------------------------------------------------------

        /// <summary>当前左右摇的角度（度）。</summary>
        public float CurrentRollDegrees => _rollDeg * _weight;

        /// <summary>当前点头的角度（度）。</summary>
        public float CurrentPitchDegrees => _pitchDeg * _weight;

        /// <summary>当前摇头的角度（度）。</summary>
        public float CurrentYawDegrees => _yawDeg * _weight;

        /// <summary>当前的位置晃动偏移（米，本物体局部空间）。</summary>
        public Vector3 CurrentOffset => _offset * _weight;

        /// <summary>一行摘要（挂载后想确认它有没有在跑，看这个）。</summary>
        public string OneLine()
            => $"{(Application.isPlaying ? "" : "（非 Play 模式，不会动）")}" +
               $"晃 {(_playing ? "开" : "关")} / 强度 {_weight:0.##} / " +
               $"roll {_rollDegrees:0.##}° @ {_swayHz:0.##}Hz / bob {_bobHz:0.##}Hz / " +
               $"位置 {_positionMeters * 1000f:0.#}mm / " +
               $"哐当 {(_joltEnabled ? $"{_joltIntervalSeconds:0.#}s 一次 {_joltDegrees:0.##}°" : "关")}";

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            Recapture();
        }

        /// <summary>退出时把姿态还原 —— 让场景里存下来的永远是"没晃过的"那个相机位置。</summary>
        private void OnDisable()
        {
            if (!_captured) return;
            transform.localPosition = _basePos;
            transform.localRotation = _baseRot;
        }

        private void Update()
        {
            // 编辑模式下不动（会让场景每帧变脏）。要看效果就 Play。
            if (!Application.isPlaying) return;
            if (!_playing) return;

            if (!_captured) Recapture();

            // ★ 强度为 0 = "游戏画面不晃"：把姿态**钉回基准**并且**这一步不再写 transform**，
            //   免得和正在跑的运镜抢写（运镜写相机的 local，本脚本写父物体的 local ——
            //   正常情况下不冲突，但 0 强度时干脆别写，语义最干净）。
            if (_weight <= 0.0001f)
            {
                transform.localPosition = _basePos;
                transform.localRotation = _baseRot;
                _rollDeg = 0f; _pitchDeg = 0f; _yawDeg = 0f;
                _offset = Vector3.zero;
                return;
            }

            _time += Time.deltaTime * Mathf.Max(0f, _timeScale);
            Apply();
        }

        /// <summary>把**当前**姿态记成基准（晃动的中心）。右键菜单/面板用。</summary>
        [ContextMenu("把当前姿态记为基准（晃动的中心）")]
        public void Recapture()
        {
            _basePos = transform.localPosition;
            _baseRot = transform.localRotation;
            _time = 0f;
            _captured = true;
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        /// <summary>
        /// 三个不同频率的正弦叠加。
        /// ★ 刻意不用随机数：正弦是**确定性**的 —— 同一个时刻永远是同一个姿态，
        ///   出问题可以复现，也不会因为帧率不同而"手感变了"。
        /// </summary>
        private void Apply()
        {
            float t = _time;
            float tau = Mathf.PI * 2f;

            float sway = Mathf.Sin(t * tau * _swayHz);                 // 左右
            float bob = Mathf.Sin(t * tau * _bobHz + 0.9f);            // 上下
            float drift = Mathf.Sin(t * tau * _driftHz + 2.1f);        // 不规则

            // 把 drift 混进 sway，避免左右摇太"纯"（纯正弦看久了像机器）
            float mixed = sway * 0.75f + drift * 0.25f;

            float jolt = Jolt(t);

            float roll = _rollDegrees * (mixed * 0.8f + bob * 0.2f) + jolt * _joltDegrees;
            float pitch = _pitchDegrees * (bob * 0.6f + drift * 0.4f) + jolt * _joltDegrees * 0.6f;
            float yaw = _yawDegrees * drift;

            var pos = new Vector3(
                mixed * _positionMeters * 0.5f,
                (bob * 0.6f + jolt * 0.5f) * _positionMeters,
                drift * _positionMeters * 0.3f);

            // ★ 存一份"这一帧晃到哪了"给悬挂物读（同一个数据源 ⇒ 它们和画面永远同步）
            _rollDeg = roll;
            _pitchDeg = pitch;
            _yawDeg = yaw;
            _offset = pos;

            transform.localPosition = _basePos + pos * _weight;
            transform.localRotation = _baseRot * Quaternion.Euler(pitch * _weight, yaw * _weight, roll * _weight);
        }

        /// <summary>
        /// 过轨缝那一下：一个短促的冲击然后衰减掉。
        /// 返回 −1~1 的量，再乘上 `_joltDegrees` 用。
        /// </summary>
        private float Jolt(float t)
        {
            if (!_joltEnabled) return 0f;
            if (_joltIntervalSeconds <= 0.01f) return 0f;

            // 用取模而不是"减一次" —— 万一某帧卡了一下（dt 变大），也不会跳过一个周期
            float phase = Mathf.Repeat(t, _joltIntervalSeconds);
            float decay = Mathf.Max(0.02f, _joltDecaySeconds);
            if (phase >= decay) return 0f;

            float k = 1f - phase / decay;                       // 1 → 0
            // 三下快速摆动后衰减（不是慢慢晃回去）—— 这样听起来才像"哐当"
            return Mathf.Sin(phase / decay * Mathf.PI * 3f) * k * k;
        }
    }
}
