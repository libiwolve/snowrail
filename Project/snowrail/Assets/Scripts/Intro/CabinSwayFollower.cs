// =============================================================================
//  CabinSwayFollower.cs —— 【开始界面】车厢里的悬挂物：跟着车晃，但慢半拍
//  归属：Scripts/Intro/（开场界面专属）
//
//  用户需求（2026-10-06）原话：「里面所有的摇晃都是要和我们的车本身摄像机那个摇晃
//  挂钩的，但是可能因为惯性会有点延时」
//
//  ---------------------------------------------------------------------------
//  ★ 第一件事：这节车厢**其实没有动**
//
//    `CabinShakeDriver` 晃的是**相机的父物体** —— 等于「把整个世界摇给你看」，
//    好让你读作「我在被颠」。车壁、煤油灯、窗外的树其实都还在原地。
//
//    ⇒ 所以**物理引擎完全不知道"车在晃"**：你给挂着的枪加 Rigidbody + HingeJoint，
//      它一动不动 —— 在物理世界看来，世界是静止的。
//      （要让物理真的晃，得有人每帧给车喂一个**假的加速度**，那套又贵又不稳，本项目不用。）
//
//    ⇒ 本脚本的做法：每帧去问 `CabinShakeDriver`「你现在晃到哪儿了」，
//      拿这个值当**目标姿态**，再让自己的姿态**慢半拍地追上去**。这个"慢半拍"就是延迟感。
//
//  ★ 第二件事：「慢半拍」不能做成「读 0.3 秒前的值」
//
//    那样物件就和人**不在一个拍子上**了 —— 车已经晃到最左边，它还停在中途，
//    看上去像卡顿、像掉帧。
//    正确做法 = **二阶跟随**（弹簧 + 阻尼，就是中学那个受迫振动）：
//        角加速度 = ω² × (目标 − 当前) − 2ζω × 角速度
//      · 频率和车**完全一致**（同一个数据源喂的）⇒ 永远同步，不会越晃越乱；
//      · 只是**相位落后**一点 ⇒ 看上去就是「它有重量、它慢半拍」。
//
//  ★ 两个旋钮就能调出全部手感（都在「惯性」那一栏）：
//      `_followHz`  跟随的自然频率。**调到和车晃同频（默认 0.55）时滞后最明显**
//                   （约滞后四分之一周期 ≈ 0.45 秒，看着最"沉"）；
//                   调 2~3 = 几乎贴着车动（显得轻）；0.15 = 沉甸甸地甩。
//      `_damping`   阻尼比。0.1 左右车停了它还会多晃两下（像挂在钩子上）；0.7 以上干脆利落。
//
//  ★ 「幅度太小」怎么办（被问过，2026-10-06）：
//    车厢的读数本身就很小 —— 左右摇只有 ±1.2°、点头 ±0.55° ⇒ 挂载时「跟多少」常常要填
//    **5~8**，而不是 1（填 1 = 严格 1:1，等于门在 27cm 处只挪 5mm，几乎看不见）。
//    配套两个手感旋钮：跟随频率降到 0.4~0.55（滞后更明显）、阻尼降到 0.15~0.25（多晃两下）。
//
//  ★ 一个脚本管两种物件（`_mode`）：
//      SwingOnAxis   绕轴摆动 —— 柜门 / 衣服旁的枪 / 门口的马灯
//      RollOnFloor   前后滚动 —— 躺在地上的罐头（位移 = 半径 × 转角，滚起来才不打滑）
//
//  ★ 只在 Play 模式跑（和 `CabinShakeDriver` 一个道理：编辑模式下自己动会让场景每帧变脏）；
//    退出时把姿态还原 ⇒ 场景里存下来的永远是「没晃过的」那个姿态。
//
//  ★ 本脚本**只写自己这个物体的 localPosition / localRotation** ——
//    不碰别的组件，也不碰灯的强度或颜色（那些分别归 CabinShakeDriver / 光照驱动 / FlameFlicker）。
//  ---------------------------------------------------------------------------
//  用法（每个要晃的物体两步）：
//    ① 摆好它，并**把原点放在"它绕着转的那个点"上**：
//         柜门 = 合页那条竖边；挂枪 = 挂钩/挂绳的位置；马灯 = 吊环；罐头 = 它的圆心。
//       （检查方法：选中物体 → Scene 视图左上角切到 Pivot → 看那个小圆圈在不在该在的地方。）
//    ② 挂上本脚本 →「车厢摇晃」留空会自动找 → 选 `_mode` → 选「跟车的哪个动作」
//       → 选「我绕哪根轴转」→ 改「跟多少」→ Play。
//       滚动的罐头要额外填「半径」（米）—— 它决定转多少圈、挪多少路。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/车厢摇摆跟随 (CabinSwayFollower)")]
    public class CabinSwayFollower : MonoBehaviour
    {
        /// <summary>物件怎么晃。</summary>
        public enum SwayMode
        {
            /// <summary>绕某根轴摆 —— 柜门 / 挂枪 / 马灯。</summary>
            SwingOnAxis = 0,

            /// <summary>在地上滚 —— 罐头。</summary>
            RollOnFloor = 1,
        }

        /// <summary>跟车的哪个动作。</summary>
        public enum DriveChannel
        {
            /// <summary>左右摇（roll）—— 幅度最大、最像火车。拿不准就选它。</summary>
            Sway = 0,

            /// <summary>点头（pitch）—— 过轨缝那一下的起伏。</summary>
            Nod = 1,

            /// <summary>摇头（yaw）—— 三个里最轻微的。</summary>
            Turn = 2,

            /// <summary>车的前后位移（米）—— 滚动的罐头用这个。</summary>
            ShiftZ = 3,

            /// <summary>车的上下颠（米）。</summary>
            BobY = 4,
        }

        /// <summary>一根局部轴。</summary>
        public enum LocalAxis
        {
            X = 0,
            Y = 1,
            Z = 2,
        }

        // 自己带换算常数，不依赖 Mathf 的那两个属性（少一个依赖少一个坑）
        private const float DegToRad = 0.0174532925f;
        private const float RadToDeg = 57.2957795f;

        // ---------------------------------------------------------------------
        //  数据源
        // ---------------------------------------------------------------------
        [Header("数据源")]
        [Tooltip("车厢的摇晃（挂着 CabinShakeDriver 的那个物体，场景里叫 CabinShake）。\n" +
                 "★ 留空 = 自动在场景里找一个，通常不用填。\n" +
                 "找不到时会打印一条警告，物体静止不动（不会报错）。")]
        [SerializeField] private CabinShakeDriver _source;

        // ---------------------------------------------------------------------
        //  怎么晃
        // ---------------------------------------------------------------------
        [Header("怎么晃")]
        [Tooltip("SwingOnAxis = 绕某根轴摆（柜门 / 挂枪 / 马灯）。\n" +
                 "RollOnFloor = 在地上前后滚（罐头），挪多远由「半径」推出。")]
        [SerializeField] private SwayMode _mode = SwayMode.SwingOnAxis;

        [Tooltip("跟车的哪个动作：\n" +
                 "· 左右摇 = 幅度最大、最像火车（默认，先试它）；\n" +
                 "· 点头 = 过轨缝那一下的起伏；\n" +
                 "· 摇头 = 最轻微；\n" +
                 "· 前后位移（米）= 给滚动的罐头用；\n" +
                 "· 上下颠（米）= 想让它跟着颠。")]
        [SerializeField] private DriveChannel _drive = DriveChannel.Sway;

        [Tooltip("跟多少倍。0 = 完全不跟（可以拿它对照「没挂上是什么样」）。\n" +
                 "★ 负数 = 往反方向动（罐头滚错方向时，把这里改成负数就行）。\n" +
                 "★★ 常见值大多**大于 1** —— 车厢读数本身很小：左右摇只有 ±1.2°、点头 ±0.55°。\n" +
                 "   填 1 = 严格 1:1 ⇒ 一扇 27cm 的门在 1.2° 下门边只挪 5.7mm，几乎看不见。\n" +
                 "   参考：柜门 5~8（门边能挪 3~4cm）／挂枪 2~4／马灯 3~6／罐头 1~2。")]
        [SerializeField] private float _amount = 1f;

        // ---------------------------------------------------------------------
        //  惯性
        // ---------------------------------------------------------------------
        [Header("惯性（「延时」就是从这两个数来的）")]
        [Tooltip("跟随的自然频率（Hz）。\n" +
                 "★ 调到和车晃同频（车默认 0.55Hz）时滞后最明显 —— 约滞后四分之一周期\n" +
                 "（≈0.45 秒），看上去最沉、最有重量。\n" +
                 "调 2~3 = 几乎贴着车动（显得轻）；0.15~0.3 = 沉甸甸地甩。")]
        [SerializeField] private float _followHz = 0.55f;

        [Tooltip("阻尼比。\n" +
                 "0.1 左右 = 车停了它还会多晃两下（像挂在钩子上）；\n" +
                 "0.3 = 有惯性但不啰嗦（推荐）；\n" +
                 "0.8 以上 = 干脆利落，几乎看不出惯性。")]
        [Range(0.05f, 1.5f)]
        [SerializeField] private float _damping = 0.3f;

        // ---------------------------------------------------------------------
        //  两种模式各自的参数
        // ---------------------------------------------------------------------
        [Header("只给「绕轴摆动」用")]
        [Tooltip("我绕自己的哪根轴转。\n" +
                 "· 柜门（合页是竖直的）= Y；\n" +
                 "· 挂着的枪 = 看它怎么挂 —— 摆起来时绕的那根轴就是它（多半是 Z 或 X）；\n" +
                 "· 马灯（吊环）= Z 或 X。\n" +
                 "★ 拿不准就各试一个：Play 的时候换一下这个下拉，马上看得出来。")]
        [SerializeField] private LocalAxis _outputAxis = LocalAxis.Y;

        [Header("只给「前后滚动」用（罐头）")]
        [Tooltip("绕自己的哪根轴滚 —— 罐子躺倒时，就是垂直于它圆柱轴线的那根轴。")]
        [SerializeField] private LocalAxis _rollAxis = LocalAxis.X;

        [Tooltip("沿自己的哪根轴挪 —— 它滚出去的方向（和上面那根轴垂直）。")]
        [SerializeField] private LocalAxis _moveAxis = LocalAxis.Z;

        [Tooltip("半径（米）。★ 它决定「转多少圈换多少路」：不打滑 = 位移 = 半径 × 转角。\n" +
                 "参考：常见铁皮罐头 ≈ 0.033；小罐 ≈ 0.025；大口瓶 ≈ 0.04。")]
        [SerializeField] private float _radius = 0.033f;

        // ---------------------------------------------------------------------
        //  运行
        // ---------------------------------------------------------------------
        [Header("运行")]
        [Tooltip("Play 模式下自己晃。")]
        [SerializeField] private bool _playing = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private Vector3 _basePos;
        private Quaternion _baseRot;
        private bool _captured;

        private float _angle;      // 当前摆到的角度（度）
        private float _angVel;     // 角速度（度/秒）—— 二阶跟随要用它
        private bool _warned;

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------
        public bool IsPlaying { get => _playing; set => _playing = value; }
        public SwayMode Mode { get => _mode; set => _mode = value; }
        public DriveChannel Drive { get => _drive; set => _drive = value; }
        public float Amount { get => _amount; set => _amount = value; }
        public float FollowHz { get => _followHz; set => _followHz = Mathf.Clamp(value, 0.02f, 4f); }
        public float Damping { get => _damping; set => _damping = Mathf.Clamp(value, 0.02f, 2f); }
        public float Radius { get => _radius; set => _radius = Mathf.Max(0.001f, value); }

        /// <summary>车厢摇晃（面板/联调用）。换数据源时清掉"警告过"的标记。</summary>
        public CabinShakeDriver Source
        {
            get => _source;
            set { _source = value; _warned = false; }
        }

        /// <summary>当前摆到多少度。Play 时看它就知道有没有在动。</summary>
        public float CurrentAngle => _angle;

        /// <summary>一行摘要（挂上去之后想确认有没有在跑，看这个）。</summary>
        public string OneLine()
        {
            string what = (_mode == SwayMode.SwingOnAxis)
                ? $"绕 {_outputAxis} 摆"
                : $"绕 {_rollAxis} 滚 · 沿 {_moveAxis} 挪 · r={_radius * 1000f:0.#}mm";

            return (Application.isPlaying ? "" : "（非 Play 模式，不会动）") +
                   $"{((_mode == SwayMode.SwingOnAxis) ? "绕轴摆动" : "前后滚动")} · " +
                   $"跟{DriveName(_drive)} × {_amount:0.##} · {what} · " +
                   $"惯性 {_followHz:0.##}Hz ζ{_damping:0.##} · " +
                   (_source == null ? "⚠ 还没找到车厢摇晃" : $"当前 {_angle:0.##}°");
        }

        /// <summary>通道的中文名（只给摘要用）。</summary>
        public static string DriveName(DriveChannel c)
        {
            switch (c)
            {
                case DriveChannel.Nod: return "点头";
                case DriveChannel.Turn: return "摇头";
                case DriveChannel.ShiftZ: return "前后位移";
                case DriveChannel.BobY: return "上下颠";
                default: return "左右摇";
            }
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            Recapture();
            _angle = 0f;
            _angVel = 0f;
        }

        /// <summary>退出时把姿态还原 —— 场景里存下来的永远是「没晃过的」那个姿态。</summary>
        private void OnDisable()
        {
            if (!_captured) return;
            transform.localPosition = _basePos;
            transform.localRotation = _baseRot;
        }

        private void OnValidate()
        {
            _followHz = Mathf.Clamp(_followHz, 0.02f, 4f);
            _damping = Mathf.Clamp(_damping, 0.02f, 2f);
            if (_radius < 0.001f) _radius = 0.033f;
        }

        /// <summary>把**当前**姿态记成基准（摆动的中心）。摆好位置之后可以点一次这个菜单。</summary>
        [ContextMenu("把当前姿态记为基准（摆动的中心）")]
        public void Recapture()
        {
            _basePos = transform.localPosition;
            _baseRot = transform.localRotation;
            _captured = true;
        }

        private void LateUpdate()
        {
            // 编辑模式下不动（会让场景每帧变脏）。要看效果就 Play。
            if (!Application.isPlaying) return;
            if (!_playing) return;

            if (!_captured) Recapture();

            // ★ 在 LateUpdate 里读车厢的读数：永远读到"本帧最新的值"，
            //   和 CabinShakeDriver 的执行顺序无关（和火苗 vs 灯亮度是同一套规矩）。
            if (_source == null) _source = FindObjectOfType<CabinShakeDriver>();

            if (_source == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning($"「{name}」上的 CabinSwayFollower 没找到车厢摇晃（CabinShakeDriver）——" +
                                     "把场景里的 CabinShake 拖进「车厢摇晃」字段，它就会开始晃。", this);
                }
                return;
            }

            Follow(DriveValue(_source) * _amount, Time.deltaTime);
            Apply();
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        /// <summary>从车厢那里取"这一帧要跟多少度"。</summary>
        private float DriveValue(CabinShakeDriver s)
        {
            switch (_drive)
            {
                case DriveChannel.Nod: return s.CurrentPitchDegrees;
                case DriveChannel.Turn: return s.CurrentYawDegrees;
                case DriveChannel.ShiftZ: return MetersToDegrees(s.CurrentOffset.z);
                case DriveChannel.BobY: return MetersToDegrees(s.CurrentOffset.y);
                default: return s.CurrentRollDegrees;
            }
        }

        /// <summary>把「沿地面挪了多少米」换算成「该转多少度」—— 不打滑：转角 = 位移 ÷ 半径。</summary>
        private float MetersToDegrees(float meters)
        {
            return meters / Mathf.Max(0.001f, Mathf.Abs(_radius)) * RadToDeg;
        }

        /// <summary>
        /// 二阶跟随（弹簧 + 阻尼）：让它**同频**地追上车，但相位落后一点点 = 惯性。
        /// 用半隐式欧拉（先更新速度、再更新位置）—— 比反过来稳。
        /// ★ 刻意不用随机数 ⇒ 确定性：同一时刻永远同一个姿态，可复现、截图可对稿。
        /// </summary>
        private void Follow(float targetDeg, float dt)
        {
            if (dt <= 0f) return;

            float hz = Mathf.Clamp(_followHz, 0.02f, 4f);
            float w = Mathf.PI * 2f * hz;
            float zeta = Mathf.Clamp(_damping, 0.02f, 2f);

            float acc = w * w * (targetDeg - _angle) - 2f * zeta * w * _angVel;
            _angVel += acc * dt;

            // 卡帧（dt 突然很大）时别把数值炸掉
            _angVel = Mathf.Clamp(_angVel, -10000f, 10000f);
            _angle += _angVel * dt;
        }

        /// <summary>把角度落到 transform 上（只写自己这个物体）。</summary>
        private void Apply()
        {
            if (_mode == SwayMode.SwingOnAxis)
            {
                // 绕轴摆：位置不动，只转
                transform.localRotation = _baseRot * Quaternion.Euler(EulerFor(_outputAxis, _angle));
                transform.localPosition = _basePos;
                return;
            }

            // 在地上滚：一边转一边挪，且「位移 = 半径 × 转角」⇒ 看着才不打滑
            transform.localRotation = _baseRot * Quaternion.Euler(EulerFor(_rollAxis, _angle));
            float meters = _angle * DegToRad * Mathf.Max(0.001f, Mathf.Abs(_radius));
            // ★ localPosition 是**本地单位**，会被父级的缩放整体乘一遍 ⇒
            //   父级 Scale ≠ 1 时（模型导入 Scale Factor 没填对、外面又套了个 ×100 的空物体），
            //   「罐子往前滑 3.6 毫米」会变成往前滑 36 厘米。这里换算回本地单位。
            meters /= ParentScaleAlong(_moveAxis);
            transform.localPosition = _basePos + UnitFor(_moveAxis) * meters;
        }

        /// <summary>绕某根轴转多少度 = 对应那个欧拉分量。</summary>
        private static Vector3 EulerFor(LocalAxis a, float degrees)
        {
            switch (a)
            {
                case LocalAxis.X: return new Vector3(degrees, 0f, 0f);
                case LocalAxis.Y: return new Vector3(0f, degrees, 0f);
                default: return new Vector3(0f, 0f, degrees);
            }
        }

        /// <summary>父级沿某根轴的世界缩放（没有父级 = 1）。
        /// 用途：把「我想要的世界位移（米）」换算成 localPosition 该写的本地单位。</summary>
        private float ParentScaleAlong(LocalAxis a)
        {
            Transform p = transform.parent;
            Vector3 s = (p != null) ? p.lossyScale : Vector3.one;
            Vector3 u = UnitFor(a);
            float k = Mathf.Abs(s.x * u.x + s.y * u.y + s.z * u.z);
            return (k > 1e-6f) ? k : 1f;
        }

        /// <summary>某根轴的单位向量。</summary>
        private static Vector3 UnitFor(LocalAxis a)
        {
            switch (a)
            {
                case LocalAxis.X: return new Vector3(1f, 0f, 0f);
                case LocalAxis.Y: return new Vector3(0f, 1f, 0f);
                default: return new Vector3(0f, 0f, 1f);
            }
        }
    }
}
