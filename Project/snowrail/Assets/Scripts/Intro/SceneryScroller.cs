// =============================================================================
//  SceneryScroller.cs —— ★【开始界面】窗外风景滚动（无限循环）
//  归属：Scripts/Intro/（开机界面专属）
//
//  对应需求（Tasks.md）：「开场列车长室：……**窗外移动的雪景**」
//                    「从列车长室（……**窗外风景后退**……）」
//
//  ---------------------------------------------------------------------------
//  它做一件很窄的事：**把挂在自己底下的风景块，沿一个方向匀速推走，出界就绕回起点。**
//  风景长什么样、有几块、离车厢多远、多高 —— 全部由你在场景里摆，本组件一个像素都不造。
//
//  为什么只做这一件：
//    用户原话「不需要你用代码去完成所有的效果……束缚了我的主观能动性」。
//    滚动是**机制**（不写代码就只能手 K 动画，而且 K 不出无限循环），
//    风景是**美术**（你的事）。所以这里只给机制，参数全暴露在 Inspector 上。
//
//  ★ 三件事**故意不写代码**，因为它们是物理/Unity 自带的：
//    ① 树偶尔挡光  —— 窗外放真正带 Mesh 的树、`Cast Shadows = On`，
//                     阳光是 Directional（方向光），树影会**自己**扫进车厢。
//                     只要保证：墙 Cast Shadows = On、窗玻璃 Cast Shadows = **Off**（否则玻璃把光挡了）。
//    ② 进山洞      —— 已经做好了：把 `IntroLightingDriver` 的 `OutdoorMultiplier` 从 1 收到 0.2 再放回去。
//    ③ 雪花        —— 窗外放一个 ParticleSystem 就行，粒子不参与本组件。
//  ---------------------------------------------------------------------------
//
//  用法（三步）：
//    ① 场景里建一个空物体，命名比如「风景轨道_SceneryRail」，**位置与旋转都留在原点**（Scale 也留 1）。
//    ② 把所有风景块（雪原条 / 树 / 电线杆 / 远处山……）拖成它的**子物体**，摆好位置与大小。
//       注意：它们是「沿 Z 轴一字排开」的，且各自的 Z 应该落在循环带 [起始, 终点] 里面。
//    ③ 把本组件挂到「风景轨道」上，Play。块会往 +Z 退、走到终点就绕回起点，看起来就是无限雪原。
//
//  ★ `_direction` 默认是 +Z：车头在 −Z，所以风景从车头那边（画面远处）飘过来、往车尾去。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [AddComponentMenu("Snowrail/开场/窗外风景滚动 (SceneryScroller)")]
    public class SceneryScroller : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  滚动方向与速度
        // ---------------------------------------------------------------------
        [Header("滚动方向与速度")]
        [Tooltip("风景相对车厢往哪边走。默认 (0,0,1) = +Z：车头在 −Z，所以风景从远处飘过来、往车尾去。\n" +
                 "★ 这个方向是「风景走的方向」，不是「列车开的方向」（列车朝 −Z 开）。")]
        [SerializeField] private Vector3 _direction = new Vector3(0f, 0f, 1f);

        [Tooltip("速度（米/秒）——「列车速度感」的唯一旋钮。\n" +
                 "3 = 慢车溜达 / 6 = 正常行进 / 10 = 快车 / 18 = 飞驰。\n" +
                 "注意：这个值和每一块的**间距**一起决定观感 —— 块太小又太快会闪，块大又太慢会假。")]
        [SerializeField] private float _speed = 6f;

        // ---------------------------------------------------------------------
        //  循环带
        // ---------------------------------------------------------------------
        [Header("循环带（本物体本地空间，只算「沿方向」这一个坐标）")]
        [Tooltip("起点 = 风景**出现**的地方（最远处）。默认 −20：车头那边很远。\n" +
                 "垂直于方向的坐标（离车厢多远、多高）不受影响，全程不动。")]
        [SerializeField] private float _bandStart = -20f;

        [Tooltip("终点 = 风景走到这里就绕回起点。默认 +8：已经退到车厢后面去了。\n" +
                 "★ 终点 − 起点 = 一整条循环带有多长；它必须**大于你风景块沿方向的总跨度**，否则会看出空档。")]
        [SerializeField] private float _bandEnd = 8f;

        // ---------------------------------------------------------------------
        //  风景块
        // ---------------------------------------------------------------------
        [Header("风景块（留空 = 自动收集本物体的**直接子物体**）")]
        [Tooltip("留空最省事：直接把风景都拖成这个物体的子物体即可。\n" +
                 "要手动指定顺序就填这里（不填的那些子物体就不会被推动）。")]
        [SerializeField] private List<Transform> _chunks = new List<Transform>();

        // ---------------------------------------------------------------------
        //  回绕时换一下
        // ---------------------------------------------------------------------
        [Header("回绕时换一下（避免一眼看出在循环）")]
        [Tooltip("绕回起点时，沿方向随机挪一点（米）。0 = 不挪，块间距会永远是死的，看久了能看出周期。\n" +
                 "建议 0~2：够破掉规律，又不至于穿模。")]
        [SerializeField] private float _recycleJitter = 0f;

        [Tooltip("绕回起点时随机转个朝向（绕 Y 轴 ±180°）。给树用最好 —— 同一棵树转个身就不像同一棵了。")]
        [SerializeField] private bool _randomizeYawOnRecycle = false;

        // ---------------------------------------------------------------------
        //  运行控制
        // ---------------------------------------------------------------------
        [Header("运行控制")]
        [Tooltip("Play 模式下自己滚。")]
        [SerializeField] private bool _playing = true;

        [Tooltip("编辑模式下也自己滚（默认**关**）。\n" +
                 "开着会让场景每帧变脏、不好保存；只在调参数时临时打开，调完关掉。\n" +
                 "编辑模式下想看排布，用下面的「手动预览」。")]
        [SerializeField] private bool _animateInEditMode = false;

        [Tooltip("手动预览：0 = 一圈的起点，1 = 走完一整圈。拖它就能在 Scene 视图里看任意时刻的排布。\n" +
                 "（只在「编辑模式自动滚」关着的时候起作用。）")]
        [Range(0f, 1f)]
        [SerializeField] private float _previewPhase = 0f;

        // ---------------------------------------------------------------------
        //  ★ 贴地（可选）
        //
        //  为什么需要它：用户要「地面沿 Z 起伏」，而块是**沿 Z 滚动**的 ——
        //  写死在块上的 Y 走两下就会浮空 / 陷进地里。
        //  ⇒ 勾上之后每帧按**当前世界坐标**问一次 `GroundProfile.Height(x, z)` 再纠正回来。
        //
        //  不勾的话：高度完全由你在场景里摆（适合本来就该悬空的东西，比如雪粒子、飞鸟）。
        // ---------------------------------------------------------------------
        [Header("贴地（地面起伏时必须勾）")]
        [Tooltip("勾上 = 每帧把每块的高度设成 GroundProfile.Height(世界x, 世界z)，永远贴在地面上。\n" +
                 "关掉 = 高度完全由你在场景里摆。")]
        [SerializeField] private bool _snapToGround = false;

        // ---------------------------------------------------------------------
        //  运行态（不序列化：每次启用都从场景当前的样子重新抓基准）
        // ---------------------------------------------------------------------
        private readonly List<Transform> _active = new List<Transform>();
        private readonly List<Vector3> _basePos = new List<Vector3>();
        private readonly List<Quaternion> _baseRot = new List<Quaternion>();
        private readonly List<float> _baseAlong = new List<float>();
        private readonly List<float> _extraAlong = new List<float>();
        private readonly List<float> _extraYaw = new List<float>();
        private readonly List<float> _lastAlong = new List<float>();
        private readonly List<int> _recycleCount = new List<int>();

        private Vector3 _dirNorm = Vector3.forward;
        private float _travel;
        private bool _captured;

        // ---------------------------------------------------------------------
        //  对外只读 / 可写
        // ---------------------------------------------------------------------

        /// <summary>循环带长度（米）。</summary>
        public float Span => _bandEnd - _bandStart;

        /// <summary>已经推进了多少米（[0, 带长)）。</summary>
        public float Travel => _travel;

        /// <summary>当前被推动的风景块数量。</summary>
        public int ChunkCount => _active.Count;

        /// <summary>各块绕回过几次（排查「有块卡住不动」时看这个）。</summary>
        public int RecycleCountOf(int index)
            => index >= 0 && index < _recycleCount.Count ? _recycleCount[index] : -1;

        /// <summary>当前带子上是否有一块都没摆（= 看不出效果）。</summary>
        public bool HasNoChunks => _active.Count == 0;

        public float Speed { get => _speed; set => _speed = Mathf.Max(0f, value); }
        public bool IsPlaying { get => _playing; set => _playing = value; }

        // ---------------------------------------------------------------------
        //  ★ 演出倍率（2026-10-09 加）
        //
        //  用途：转场时要"开门后风景**平滑停住**"（用户原话：「我在做右边树的时候没有考虑到开门后怎么办，
        //  所以能不能就是开门后那个滚动代码就不动了」）。做法不是"啪一下停"，而是把速度乘一个 1 → 0 的倍率。
        //
        //  为什么做成**静态**：场景里有 7 个 SceneryScroller，做成静态之后导演只要写一个数就能同时管住全部，
        //  不用抓引用、不用你在 Inspector 上拖七个组件。全局只有一个写者（`IntroOutroDirector`），
        //  平时它是 1（= 完全按各自的 Speed 跑），所以你的场景行为一点没变。
        // ---------------------------------------------------------------------
        /// <summary>所有滚动器共用的速度倍率：1 = 正常，0 = 停。默认 1（不影响任何既有行为）。</summary>
        public static float GlobalSpeedFactor = 1f;

        /// <summary>每帧把每块贴到 `GroundProfile` 的地面上（见 `_snapToGround`）。</summary>
        public bool SnapToGround { get => _snapToGround; set => _snapToGround = value; }
        public bool AnimateInEditMode { get => _animateInEditMode; set => _animateInEditMode = value; }
        public float BandStart { get => _bandStart; set { _bandStart = value; Recapture(); } }
        public float BandEnd { get => _bandEnd; set { _bandEnd = value; Recapture(); } }

        /// <summary>把「已推进距离」直接设成多少米（面板/演出用）。</summary>
        public void SetTravel(float meters)
        {
            _travel = SceneryScrollMath.Wrap(meters, 0f, Span);
            ApplyPositions(false);
        }

        /// <summary>手动预览：0~1 走完一整圈。</summary>
        public void SetPreviewPhase(float phase01)
        {
            _previewPhase = Mathf.Clamp01(phase01);
            SetTravel(_previewPhase * Span);
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            Recapture();
        }

        /// <summary>
        /// 退出时把块放回原位。
        /// ★ 这条很重要：本组件在**编辑模式**下也会跑（ExecuteAlways）。
        ///   如果不管，一旦在编辑模式滚过，场景里存下来的就是「滚到一半」的位置，
        ///   下次打开再抓基准就变成二倍偏移，来回几次风景就飞了。
        /// </summary>
        private void OnDisable()
        {
            RestoreBases();
        }

        private void OnValidate()
        {
            RebuildDirection();

            if (Span <= SceneryScrollMath.MinSpan)
                return;     // 带子无效时什么都不做，Validate 会报出来

            // 编辑模式下「自动滚」关着的时候，位置完全由 _previewPhase 决定
            if (!Application.isPlaying && !_animateInEditMode)
                _travel = SceneryScrollMath.Wrap(_previewPhase * Span, 0f, Span);

            if (isActiveAndEnabled) ApplyPositions(false);
        }

        private void Update()
        {
            EnsureCaptured();
            RebuildDirection();

            bool live = Application.isPlaying ? _playing : _animateInEditMode;
            if (!live) return;

            float span = Span;
            if (span <= SceneryScrollMath.MinSpan) return;

            _travel = SceneryScrollMath.Accumulate(_travel,
                _speed * GlobalSpeedFactor * Time.deltaTime, _bandStart, _bandEnd);
            ApplyPositions(true);
        }

        // ---------------------------------------------------------------------
        //  抓基准 / 复位
        // ---------------------------------------------------------------------

        /// <summary>
        /// 清空并重新抓取风景块（把**当前**位置当作循环的基准）。
        /// 菜单/右键「重新抓取风景块」用的就是它。
        /// </summary>
        [ContextMenu("重新抓取风景块（把当前位置当基准）")]
        public void Recapture()
        {
            RebuildDirection();

            _active.Clear();
            _basePos.Clear();
            _baseRot.Clear();
            _baseAlong.Clear();
            _extraAlong.Clear();
            _extraYaw.Clear();
            _lastAlong.Clear();
            _recycleCount.Clear();

            // 显式指定了就用指定的；没指定就自动收直接子物体
            if (_chunks != null && _chunks.Count > 0)
            {
                for (int i = 0; i < _chunks.Count; i++)
                {
                    var t = _chunks[i];
                    if (t == null || t == transform) continue;
                    AddOne(t);
                }
            }
            else
            {
                var all = transform.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    var t = all[i];
                    if (t == null || t == transform) continue;
                    if (t.parent != transform) continue;     // 只要直接子物体
                    AddOne(t);
                }
            }

            _travel = 0f;
            _captured = true;
            ApplyPositions(false);
        }

        private void AddOne(Transform t)
        {
            Vector3 p = t.localPosition;
            float along = AlongOf(p, _dirNorm);

            _active.Add(t);
            _basePos.Add(p);
            _baseRot.Add(t.localRotation);
            _baseAlong.Add(along);
            _extraAlong.Add(0f);
            _extraYaw.Add(0f);
            _lastAlong.Add(float.NaN);
            _recycleCount.Add(0);
        }

        /// <summary>把每块放回它被抓取时的位置与朝向。</summary>
        public void RestoreBases()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var t = _active[i];
                if (t == null) continue;
                t.localPosition = _basePos[i];
                t.localRotation = _baseRot[i];
            }
        }

        private void EnsureCaptured()
        {
            if (!_captured) Recapture();
        }

        private void RebuildDirection()
        {
            _dirNorm = _direction.sqrMagnitude < 1e-8f ? Vector3.forward : _direction.normalized;
        }

        private static float AlongOf(Vector3 localPos, Vector3 dir)
            => localPos.x * dir.x + localPos.y * dir.y + localPos.z * dir.z;

        // ---------------------------------------------------------------------
        //  应用位置
        // ---------------------------------------------------------------------

        /// <summary>
        /// 按当前 _travel 把每块摆到位。
        /// `detectRecycle = true` 时才检查「是不是刚绕过一圈」（并触发抖动/转向）。
        /// </summary>
        private void ApplyPositions(bool detectRecycle)
        {
            float span = Span;
            if (span <= SceneryScrollMath.MinSpan) return;

            for (int i = 0; i < _active.Count; i++)
            {
                var t = _active[i];
                if (t == null) continue;

                float along = SceneryScrollMath.AlongAt(_baseAlong[i], _travel, _bandStart, _bandEnd);

                if (detectRecycle && !float.IsNaN(_lastAlong[i]) &&
                    SceneryScrollMath.DidWrap(_lastAlong[i], along))
                {
                    RollRecycle(i);
                }
                _lastAlong[i] = along;

                float disp = SceneryScrollMath.Displacement(_baseAlong[i], along) + _extraAlong[i];
                t.localPosition = _basePos[i] + _dirNorm * disp;

                // ★ 贴地：**必须每帧重算** —— 地面高度沿 Z 起伏，而块是沿 Z 走的，
                //   写死的 Y 走两下就浮空 / 陷地了。用**当前世界坐标**问一次高度，再纠正回来。
                if (_snapToGround)
                {
                    Vector3 w = t.position;                 // localPosition 刚设过，position 是同步的
                    float dy = GroundProfile.Height(w.x, w.z) - w.y;
                    t.position = new Vector3(w.x, w.y + dy, w.z);
                }

                if (_randomizeYawOnRecycle && Mathf.Abs(_extraYaw[i]) > 1e-4f)
                    t.localRotation = _baseRot[i] * Quaternion.Euler(0f, _extraYaw[i], 0f);
            }
        }

        /// <summary>某块刚绕回一圈：换一下抖动与朝向。用确定性随机 ⇒ 同配置每次跑出来一样。</summary>
        private void RollRecycle(int index)
        {
            _recycleCount[index] = _recycleCount[index] + 1;
            int stamp = _recycleCount[index];

            _extraAlong[index] = _recycleJitter > 0f
                ? SceneryScrollMath.HashSigned(index * 131 + 17, stamp) * _recycleJitter
                : 0f;

            _extraYaw[index] = _randomizeYawOnRecycle
                ? SceneryScrollMath.HashSigned(index * 197 + 41, stamp) * 180f
                : 0f;
        }

        // ---------------------------------------------------------------------
        //  自检（编辑器面板 + 外面的机械检查都会用）
        // ---------------------------------------------------------------------

        /// <summary>一条自检问题（与开机界面其它模块共用同一形状）。</summary>
        public struct Issue
        {
            public string Severity;
            public string Message;
            public Issue(string sev, string msg) { Severity = sev; Message = msg; }
            public override string ToString() => $"[{Severity}] {Message}";
        }

        /// <summary>
        /// 场景里**这一份配置**的体检（和纯逻辑的 Validate 不同：这里检查的是你实际摆的东西）。
        /// </summary>
        public List<Issue> ValidateSetup()
        {
            var issues = new List<Issue>();

            RebuildDirection();

            if (_direction.sqrMagnitude < 1e-8f)
                issues.Add(new Issue("ERROR", "滚动方向是零向量 —— 风景不会动（已按 +Z 兜底）。"));

            if (Span <= SceneryScrollMath.MinSpan)
                issues.Add(new Issue("ERROR",
                    $"循环带长度是 {Span:0.###} —— 终点必须大于起点（现在 {_bandStart} → {_bandEnd}）。"));

            if (_speed <= 0f)
                issues.Add(new Issue("WARN", "速度是 0 —— 风景不会动。慢速列车一般 3~8 m/s。"));

            // 子物体为 0 是最常见的「挂了但没效果」
            var probe = new List<Transform>();
            if (_chunks != null && _chunks.Count > 0) probe.AddRange(_chunks);
            else
            {
                var all = transform.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    var t = all[i];
                    if (t == null || t == transform) continue;
                    if (t.parent != transform) continue;
                    probe.Add(t);
                }
            }

            if (probe.Count == 0)
                issues.Add(new Issue("ERROR",
                    "底下一块风景都没有 —— 把风景块拖成这个物体的**子物体**（或填进「风景块」列表）。"));

            if (probe.Count == 1)
                issues.Add(new Issue("WARN",
                    "只有 1 块风景。1 块绕回时会有明显的「空档」，一般至少要 3~4 块搭出一条连续的带。"));

            // 每块都要落在带内 —— 落在带外的块第一帧就会被拽进来（看起来很突然）
            float minAlong = float.MaxValue, maxAlong = float.MinValue;

            for (int i = 0; i < probe.Count; i++)
            {
                var t = probe[i];
                if (t == null) continue;

                float along = AlongOf(t.localPosition, _dirNorm);
                minAlong = Mathf.Min(minAlong, along);
                maxAlong = Mathf.Max(maxAlong, along);

                if (along < _bandStart || along >= _bandEnd)
                    issues.Add(new Issue("WARN",
                        $"「{t.name}」在带外（along={along:0.##}，带是 {_bandStart:0.##}~{_bandEnd:0.##}）—— " +
                        "一开始就会被拽进带里，建议把它挪进带内。"));
            }

            // 带子必须比风景总跨度长，否则绕回时会出现空档（这是最容易出的「一眼假」）
            if (probe.Count > 1)
            {
                float spread = maxAlong - minAlong;
                if (spread > Span)
                    issues.Add(new Issue("ERROR",
                        $"风景沿方向总跨度 {spread:0.##}m 比循环带 {Span:0.##}m 还长 —— " +
                        "绕回时一定有块会「消失」。请缩短跨度，或把循环带拉长。"));
                else if (spread < Span * 0.5f)
                    issues.Add(new Issue("WARN",
                        $"风景沿方向总跨度只有 {spread:0.##}m，而循环带有 {Span:0.##}m —— " +
                        "带子的后半段是空的，会看出「一段时间什么都没有」。要么加块，要么缩短循环带。"));
            }

            return issues;
        }

        /// <summary>一行摘要（面板/日志用）。</summary>
        public string OneLine()
        {
            float span = Span;
            float lapSeconds = _speed > 0f && span > 0f ? span / _speed : 0f;
            return $"块 {_active.Count} / 带 [{_bandStart:0.##},{_bandEnd:0.##}) 长 {span:0.##}m / " +
                   $"速度 {_speed:0.##} m/s / 一圈 {lapSeconds:0.#}s / travel {_travel:0.##}m";
        }
    }
}
