// =============================================================================
//  HangSwayDriver.cs —— 【开场车厢】挂着的衣物 / 门帘轻轻左右摇摆
//  归属：Scripts/Intro/（开场界面专属）
//
//  用户需求（2026-09-29）：「衣服左右摇摆的动画」
//  ★ 用户反馈（2026-09-29）：「**衣服的重心不对啊，所有的重心应该在上面**，
//    也就是说它绕着的那根轴默认是中间那根会有点奇怪」⇒ 已改成**默认绕「上端点」转**。
//
//  ---------------------------------------------------------------------------
//  ★ 为什么用脚本，而不是做 6 个 Animation Clip
//
//    ① 场景里有 6 件挂衣（coat_挂衣（待摆） ×6）。做 Clip 就要 6 个，还得各自错开相位，
//       否则 6 件整齐划一地摆 —— 一眼就假。
//    ② 摆动要「很久看不出周期」。Clip 是定长的，看两遍就发现它在循环；
//       正弦叠加可以取**不成整数比**的频率，十几秒都不重复。
//    ③ 本脚本一行都不动你的模型与摆位：它只**读**当前姿态当基准，
//       每帧在基准上叠加一点点，退出时还原。
//
//  ★ 三条硬口径
//
//    ① 只在 Play 模式跑，**不加 [ExecuteAlways]** —— 编辑模式下自己写 transform
//       会把「摆过的姿态」存进场景（和 CabinShakeDriver 同一条理由）。
//    ② 摆动是**叠加**在基准姿态上的：OnEnable 记基准、OnDisable 还原
//       ⇒ 场景里永远存的是「没摆过的」那个姿态。
//    ③ 幅度刻意取小值：挂衣 4° 就够，再大就像衣服在自己跳舞。
//
//  ★ 旋转中心（pivot）：为什么默认绕「上端点」
//
//    挂在钩子上的衣服是**绕钩子摆**的：上端几乎不动，下摆划弧。
//    如果绕物体【原点】（多数灰盒的原点在正中）转，就成了"整件在原地打转"，
//    看着像衣服在自己扭 —— 这就是用户说的「重心不对」。
//
//    公式（pivot 是"从原点指向上端点"的向量，在物体自己的局部空间里）：
//        localRotation = 基准旋转 × q
//        localPosition = 基准位置 + 基准旋转 × (pivot − q × pivot)
//    三种模式（`_pivotMode`）：
//      · **TopOfEachTarget（默认）** 每件自动量高度、取一半 ⇒ 绕自己的上端点，**不用手填**
//      · ObjectOrigin                绕物体原点（某件原点本来就在顶部 / 挂钩处时用这个）
//      · ManualOffset                用 `_pivotOffsetY` 手填（米）
//
//    ★ 自动量法 = 世界 AABB 的半高 ÷ 该件在世界里的竖直缩放 ⇒ 换回局部单位。
//      好处：父级有旋转/缩放、渲染器挂在子物体上，量到的都是"它看起来有多高"；
//      **以后 ④ 换了精细模型，高度变了也会自动重新量**（Recapture 在每次 Play 时重算）。
//
//  ★ 和「车厢摇晃」的关系
//
//    衣服会摆，是因为车在动、有风。`Weight` 这个 0~1 的旋钮就是留给「以后让它跟着
//    车厢摇晃变强」的接口（和 CabinShakeDriver 的 Weight 同款语义）。
//
//  ---------------------------------------------------------------------------
//  用法（两步）：
//    ① 选中挂衣的**父物体**（挂杆 / 挂架），挂上本脚本 —— 它会自动把所有子物体当目标
//       （Inspector 里能看到「目标数」）。想让某一件单独摆，也可以把脚本挂到那一件上。
//    ② Play。默认 4° / 0.33Hz，多件之间自动错开相位。
//
//  ⚠️ 别把脚本挂在 `01_家具` 这种**大容器**上 —— 桌子、书本、瓶瓶罐罐会一起摆。
//     正确做法：框选那 6 件挂衣 → 右键 `Create Empty Parent`（Ctrl+Shift+G）
//     → 新父物体改名 `[HangSway]` → 脚本挂它上面（Ctrl+Shift+G 不挪动任何物件）。
//
//  ⚠️ Inspector 里「目标数」如果是 0，它会把自己当目标并打一条警告 ——
//     那通常意味着脚本挂在了每一件衣服上（也对），或者挂错了物体。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/挂物摇摆 (HangSwayDriver)")]
    public class HangSwayDriver : MonoBehaviour
    {
        /// <summary>摆动的旋转轴。挂杆朝哪个方向，主摆动就绕哪个轴。</summary>
        public enum SwayAxis { X = 0, Y = 1, Z = 2 }

        /// <summary>摆动的旋转中心（绕哪里转）。</summary>
        public enum PivotMode
        {
            /// <summary>每件自动量高度、绕自己的上端点转 —— 像挂在钩子上（默认）。</summary>
            TopOfEachTarget = 0,
            /// <summary>绕物体原点转（某件原点本来就在顶部时用这个）。</summary>
            ObjectOrigin = 1,
            /// <summary>用 `_pivotOffsetY` 手填。</summary>
            ManualOffset = 2,
        }

        // ---------------------------------------------------------------------
        //  摆谁
        // ---------------------------------------------------------------------
        [Header("摆谁")]
        [Tooltip("自动把**子物体**全部当目标（默认开）。关掉就只用下面那份手动列表。")]
        [SerializeField] private bool _autoCollectChildren = true;

        [Tooltip("手动指定目标（留空 = 用自动收集的结果）。")]
        [SerializeField] private List<Transform> _targets = new List<Transform>();

        // ---------------------------------------------------------------------
        //  幅度
        // ---------------------------------------------------------------------
        [Header("幅度（先用默认值 Play 一眼，再一个一个调）")]
        [Tooltip("主摆动幅度（度）。参考：2 = 很轻／4 = 像有风（默认）／8 以上像衣服在自己跳舞。")]
        [SerializeField] private float _swayDegrees = 4f;

        [Tooltip("次摆动幅度（度）：绕另一个轴的轻微扭动，让摆动不「平板」。")]
        [SerializeField] private float _twistDegrees = 1.5f;

        [Tooltip("上下起伏（米）。很小就够（0.005 左右）；0 = 只摆不浮。")]
        [SerializeField] private float _bobMeters = 0.004f;

        // ---------------------------------------------------------------------
        //  旋转中心
        // ---------------------------------------------------------------------
        [Header("旋转中心（绕哪里转）")]
        [Tooltip("★ 默认 = 绕每件自己的「上端点」转 —— 像挂在钩子上摆。自动量，不用手填；\n" +
                 "换了模型高度变了也会自动重新量。\n" +
                 "· 某件的原点**本来就在顶部**（挂钩处）⇒ 选「绕物体原点」，否则会摆过头。\n" +
                 "· 想自己填一个值 ⇒ 选「手填偏移」，填下面的 `_pivotOffsetY`。")]
        [SerializeField] private PivotMode _pivotMode = PivotMode.TopOfEachTarget;

        [Tooltip("只在「手填偏移」模式下用：旋转中心相对物体原点的偏移（米，沿物体自己的 Y 轴）。\n" +
                 "想更像挂在钩子上摆，就填物体高度的一半。")]
        [SerializeField] private float _pivotOffsetY = 0f;

        // ---------------------------------------------------------------------
        //  频率
        // ---------------------------------------------------------------------
        [Header("频率（Hz）")]
        [Tooltip("主摆动频率。低频（0.2~0.5）像被风慢慢带；调到 1.5 以上会变成「抖」。")]
        [SerializeField] private float _swayHz = 0.33f;

        [Tooltip("第二谐波频率。★ 三个频率取**不成整数比**的值（0.33 / 0.83 / 0.21），\n" +
                 "叠加起来才很久看不出周期。调成 1 : 2 : 4 会几秒就露馅。")]
        [SerializeField] private float _secondaryHz = 0.83f;

        [Tooltip("不规则漂移频率（让摆动偶尔大一下、偶尔小一下）。")]
        [SerializeField] private float _driftHz = 0.21f;

        // ---------------------------------------------------------------------
        //  错开相位
        // ---------------------------------------------------------------------
        [Header("错开相位（多件一起摆最容易假）")]
        [Tooltip("每件之间错开多少度。137° 是个「怎么分都分不整齐」的角度（默认）。\n" +
                 "0 = 全部整齐划一（一眼就假）。")]
        [SerializeField] private float _phaseSpreadDegrees = 137f;

        // ---------------------------------------------------------------------
        //  轴向
        // ---------------------------------------------------------------------
        [Header("轴向（= 挂杆的方向）")]
        [Tooltip("主摆动的旋转轴。挂衣挂在沿**车长**的横杆上 ⇒ 选 Z（默认）；挂在**横向**杆上 ⇒ 选 X。")]
        [SerializeField] private SwayAxis _swayAxis = SwayAxis.Z;

        [Tooltip("次摆动的旋转轴（一般跟主轴向错开 90°：主选 Z，这里就选 X）。")]
        [SerializeField] private SwayAxis _twistAxis = SwayAxis.X;

        // ---------------------------------------------------------------------
        //  运行
        // ---------------------------------------------------------------------
        [Header("运行")]
        [Tooltip("Play 模式下自己摆。")]
        [SerializeField] private bool _playing = true;

        [Tooltip("整体时间倍率。1 = 正常；0 = 停住（保留当前姿态）；2 = 快一倍。")]
        [SerializeField] private float _timeScale = 1f;

        [Tooltip("★ 摆动强度 0~1（默认 1）。\n" +
                 "拖到 0 = 立刻停摆，并且**完全不写 transform**（姿态钉回基准）。\n" +
                 "给运镜 / 流程留的接口：以后想让摆动跟着「车厢摇晃」变强，也从这里接。")]
        [Range(0f, 1f)]
        [SerializeField] private float _weight = 1f;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private readonly List<Transform> _live = new List<Transform>();
        private readonly List<Vector3> _basePos = new List<Vector3>();
        private readonly List<Quaternion> _baseRot = new List<Quaternion>();
        private readonly List<float> _phase = new List<float>();
        private readonly List<Vector3> _pivot = new List<Vector3>();
        private float _time;
        private bool _captured;

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------
        public bool IsPlaying { get => _playing; set => _playing = value; }
        public float TimeScale { get => _timeScale; set => _timeScale = Mathf.Max(0f, value); }
        public int TargetCount => _live.Count;

        /// <summary>摆动强度 0~1。0 = 完全不写 transform（姿态钉回基准），语义和 CabinShakeDriver.Weight 一致。</summary>
        public float Weight { get => _weight; set => _weight = Mathf.Clamp01(value); }

        /// <summary>是不是已经完全不摆了。</summary>
        public bool IsStilled => _weight <= 0.0001f;

        /// <summary>一行摘要（挂载后想确认它有没有在跑，看这个）。</summary>
        public string OneLine()
            => $"{(Application.isPlaying ? "" : "（非 Play 模式，不会动）")}" +
               $"摆 {(_playing ? "开" : "关")} / 强度 {_weight:0.##} / 目标 {_live.Count} 件 / " +
               $"主 {_swayDegrees:0.##}° @ {_swayHz:0.##}Hz 绕{_swayAxis} / 错相 {_phaseSpreadDegrees:0.#}° / " +
               $"轴心 {_pivotMode}";

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------
        private void OnEnable() => Recapture();

        /// <summary>退出时还原 —— 让场景里存下来的永远是「没摆过的」那个姿态。</summary>
        private void OnDisable() => Restore();

        private void Update()
        {
            // 编辑模式下不动（会让场景每帧变脏）。要看效果就 Play。
            if (!Application.isPlaying) return;
            if (!_playing) return;

            if (!_captured) Recapture();

            // 强度 0 = 完全停摆：把姿态钉回基准，并且这一步不再写 transform（语义最干净）。
            if (_weight <= 0.0001f)
            {
                Restore();
                return;
            }

            _time += Time.deltaTime * Mathf.Max(0f, _timeScale);
            Apply();
        }

        // ---------------------------------------------------------------------
        //  目标收集 / 基准
        // ---------------------------------------------------------------------

        private List<Transform> CollectTargets()
        {
            var list = new List<Transform>();

            if (_targets != null && _targets.Count > 0)
            {
                foreach (var t in _targets) if (t != null) list.Add(t);
                return list;
            }

            if (_autoCollectChildren && transform.childCount > 0)
            {
                for (int i = 0; i < transform.childCount; i++) list.Add(transform.GetChild(i));
            }

            return list;
        }

        /// <summary>把**当前**姿态记成基准（摆动的中心）。右键菜单 / 面板用。</summary>
        [ContextMenu("把当前姿态记为基准（摆动的中心）")]
        public void Recapture()
        {
            var list = CollectTargets();
            if (list.Count == 0)
            {
                list.Add(transform);
                Debug.LogWarning("[HangSwayDriver] " + name +
                                 "：没找到子物体当目标，就把自己当目标了。" +
                                 "想让一群子物体一起摆的话，请把脚本挂到它们的父物体上。", this);
            }

            _live.Clear();
            _basePos.Clear();
            _baseRot.Clear();
            _phase.Clear();
            _pivot.Clear();

            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                _live.Add(t);
                _basePos.Add(t.localPosition);
                _baseRot.Add(t.localRotation);
                // 相位 = 序号错开 + 名字的稳定偏移（★ 不用 string.GetHashCode：它每次进程都变）
                _phase.Add((i * _phaseSpreadDegrees + StableOffset(t)) * Mathf.Deg2Rad);
                // 旋转中心：默认量到「上端点」（沿该件自己的局部 +Y）
                _pivot.Add(new Vector3(0f, MeasurePivotLocalY(t), 0f));
            }

            _time = 0f;
            _captured = true;
        }

        private void Restore()
        {
            if (!_captured) return;
            for (int i = 0; i < _live.Count; i++)
            {
                if (_live[i] == null) continue;
                _live[i].localPosition = _basePos[i];
                _live[i].localRotation = _baseRot[i];
            }
        }

        /// <summary>由名字算出的稳定角度（同一件每次都一样 ⇒ 出问题可复现）。</summary>
        private static float StableOffset(Transform t)
        {
            string n = t.name;
            int sum = 0;
            for (int i = 0; i < n.Length; i++) sum = (sum * 31 + n[i]) % 9973;
            return sum % 360;
        }

        /// <summary>
        /// 量出「旋转中心」离物体原点有多远（米，该件自己的局部单位）。
        /// 量法：世界 AABB 的半高 ÷ 该件在世界里的竖直缩放。
        /// ⇒ 父级有旋转/缩放、渲染器挂在子物体上，量到的都是「它看起来有多高」。
        /// </summary>
        private float MeasurePivotLocalY(Transform t)
        {
            if (_pivotMode == PivotMode.ObjectOrigin) return 0f;
            if (_pivotMode == PivotMode.ManualOffset) return _pivotOffsetY;

            var r = t.GetComponentInChildren<Renderer>();
            if (r == null) return 0f;

            float worldHalf = r.bounds.extents.y;
            float s = Mathf.Abs(t.lossyScale.y);
            return s > 0.0001f ? worldHalf / s : 0f;
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        private static Vector3 AxisVector(SwayAxis a)
            => a == SwayAxis.X ? Vector3.right : (a == SwayAxis.Y ? Vector3.up : Vector3.forward);

        /// <summary>
        /// 三个不成整数比的正弦叠加。
        /// ★ 刻意不用随机数：正弦是**确定性**的 —— 同一时刻永远同一姿态，
        ///   出问题可以复现，也不会因为帧率不同而手感变样。
        /// </summary>
        private void Apply()
        {
            float t = _time;
            float tau = Mathf.PI * 2f;

            for (int i = 0; i < _live.Count; i++)
            {
                var tr = _live[i];
                if (tr == null) continue;

                float ph = _phase[i];
                float sway = Mathf.Sin(t * tau * _swayHz + ph);
                float sec = Mathf.Sin(t * tau * _secondaryHz + ph * 1.7f + 0.9f);
                float drift = Mathf.Sin(t * tau * _driftHz + ph * 0.6f + 2.1f);

                float mainDeg = _swayDegrees * (sway * 0.7f + drift * 0.3f) * _weight;
                float twistDeg = _twistDegrees * sec * _weight;
                float bob = _bobMeters * (sec * 0.5f + drift * 0.5f) * _weight;

                var q = Quaternion.AngleAxis(mainDeg, AxisVector(_swayAxis))
                      * Quaternion.AngleAxis(twistDeg, AxisVector(_twistAxis));

                // 绕「上端点」转：pivot 为 0 时这一项正好是 0 ⇒ 退化成绕自己转
                Vector3 p = _pivot[i];
                Vector3 offset = _baseRot[i] * (p - q * p);

                tr.localRotation = _baseRot[i] * q;
                tr.localPosition = _basePos[i] + offset + new Vector3(0f, bob, 0f);
            }
        }

        // ---------------------------------------------------------------------
        //  诊断
        // ---------------------------------------------------------------------

        /// <summary>打印每件的世界高度与当前量到的旋转中心 —— 用来判断轴心对不对。</summary>
        [ContextMenu("量一下每件的高度与旋转中心（诊断）")]
        public void LogPivots()
        {
            var list = CollectTargets();
            if (list.Count == 0) list.Add(transform);

            foreach (var tr in list)
            {
                var r = tr.GetComponentInChildren<Renderer>();
                if (r == null)
                {
                    Debug.Log("[HangSwayDriver] " + tr.name +
                              "：没有 Renderer，量不到高度（旋转中心按 0 处理 = 绕原点转）。", tr);
                    continue;
                }

                float worldH = r.bounds.size.y;
                Debug.Log("[HangSwayDriver] " + tr.name + "：世界高度 ≈ " + worldH.ToString("0.###") + " m" +
                          " ⇒ 当前模式下旋转中心 = " + MeasurePivotLocalY(tr).ToString("0.###") +
                          " m（沿该件局部 +Y）", tr);
            }
        }
    }
}
