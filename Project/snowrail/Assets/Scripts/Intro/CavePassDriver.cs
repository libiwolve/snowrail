// =============================================================================
//  CavePassDriver.cs —— ★【开始界面】山洞掠过：压暗光 + 窗外雪停发 + 风声变小
//  归属：Scripts/Intro/（开场表现层）
//
//  对应需求（用户原话 2026-10-10）：
//    「洞穴在经过的时候应该要压暗光，然后经过洞的时候咱们的雪粒子要停，
//      或者说要被洞穴挡住，就有就是经过的时候咱们的风雪的声音也要变小，
//      所以可以说这个是一个事件了」
//
//  ---------------------------------------------------------------------------
//  它做一件很窄的事：**盯着山洞走到了哪儿，再按同一个进度 k（0~1）去写三件事**。
//      k = 0 → 山洞还远（白天、雪在飘、风声正常）
//      k = 1 → 山洞正罩着参考点（室外光压暗、窗外雪停发、风声变闷变小）
//
//  ★ 三件事**都不造新东西**，只是去改场景里**本来就有**的对象的参数：
//    ① 压暗光 = 写 `IntroLightingDriver.OutdoorMultiplier`
//       ——「进山洞」这条通道在设计 `SceneryLightingBlend` 时就留好了（那里写着
//       「OutdoorMultiplier = 0.2 倍 = 进山洞」），而且**全工程只有本组件写它**
//       （导演写的是 `SceneryScroller.GlobalSpeedFactor`，不碰这个）。
//       ★ 它乘在【太阳 + 环境光 + 相机背景天空 + 雾色】上。**只乘太阳是不够的**：
//         开场把时刻钉在 21.6 点，时刻表里 19h~次日 8h 的 `SunIntensity` 恒为 0
//         ⇒ 太阳那条线压了也看不见（2026-10-10 用户报「完全没有压暗」的真身之一）。
//    ② 雪停发 = 只关 `ParticleSystem.Emission.enabled`，**一个数字都不写**。
//       ★ 这是故意的：⑥ 转场那套「发射率写绝对值」的机制会往同一个
//       `rateOverTime` 上写数，两边同时写必然打架；而「关掉发射」这件事**谁后写都不影响**
//       ——关着就是不发。已经在空中的雪会自己飘完寿命（2~3 s），这正是想要的「雪停了」。
//    ③ 风声 = 写每条 AudioSource 的 volume（+ 可选的低通截止频率）。
//       底样在进 Play 第一帧抄一次 ⇒ 你以后手改风速音量也跟得上，不用回来配平。
//
//  ★ 进度怎么算（**不用你填「洞有多长」，它自己量自己**）：
//    每帧量两件事（都用**世界包围盒**，所以山洞挂在哪个父物体下、被缩放过都无所谓）：
//      · 洞口石壁的中心沿滚动轴的位置   → 和参考点（车/窗/相机）比出差值 p
//      · 整个山洞从石壁到最远那一端的长度 → 就是「洞身有多长」
//    p 的正负由**石壁自己的移动方向**决定（不是由你填的轴方向决定）
//    ⇒ 所以轨道方向设成 +Z 还是 −Z 都对，两条轨道都能用。
//        山洞还在来路上   k = 0
//        石壁到达参考点    k 从 0 爬到 1（爬坡长度 = 斜坡米数）
//        洞身罩着参考点     k = 1
//        洞尾也过去了       k 从 1 落回 0
//
//  ★ 和 ⑥ 转场的关系：转场一开始就把 `SceneryScroller.GlobalSpeedFactor` 写成 0
//    （所有风景停住）⇒ 那时「经过」这件事已经不存在了。本组件会把 k 收回 0 并把手放开
//    （见 `_releaseWhenScrollStops`），免得和 ⑨ 环境音退场抢同一条 AudioSource。
//  ---------------------------------------------------------------------------
//
//  用法（三步）：
//    ① 本组件挂在**山洞自己的根物体**上（`CavePortal`）。不接线它也能自己找到山洞与石壁。
//    ② 「参考点」留空 = 用主相机。想严格按「山洞经过车窗」对齐，就把车窗（或车厢）拖进去。
//    ③ 右键 →「自动认领场景里的对象」：灯光驱动 / 四套窗外雪 / 风雪音源 会自己填上。
//       Play 里约 15 秒后（92.8 m ÷ 6 m/s ≈ 15.5 s）第一座山洞就会掠过一次。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

using Snowrail.Utils;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [AddComponentMenu("Snowrail/开场/山洞掠过 (CavePassDriver)")]
    public class CavePassDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  ① 山洞走到哪儿了
        // ---------------------------------------------------------------------
        [Header("① 山洞走到哪儿了（它自己量自己有多大）")]
        [Tooltip("山洞的根物体。留空 = 本组件所在的物体。")]
        [SerializeField] private Transform _cave;

        [Tooltip("参考点 = 你要「山洞从它身上经过」的那个东西（车厢 / 车窗 / 主相机）。\n" +
                 "留空 = 主相机。比的是**世界坐标**，所以它挂在哪、被缩放过都不影响。")]
        [SerializeField] private Transform _reference;

        [Tooltip("滚动轴（只用来把两边对齐到同一根数轴上，正负都行）。\n" +
                 "你的风景轨道是 (0,0,-1)，这里填 (0,0,1) 或 (0,0,-1) 都对。")]
        [SerializeField] private Vector3 _axis = new Vector3(0f, 0f, 1f);

        [Tooltip("洞口石壁。留空 = 自动在子物体里找一个名字含 portal_wall 的。\n" +
                 "进度是以「石壁到达参考点」为起点的 —— 石壁到了才该黑。")]
        [SerializeField] private Transform _wall;

        [Tooltip("两端斜坡的长度（米）。3 m ÷ 6 m/s = 0.5 s 的渐暗渐亮。\n" +
                 "想更突然就调小（1 = 0.17 s 几乎硬切），想更缓就调大。")]
        [SerializeField] private float _rampMeters = 3f;

        [Tooltip("面板读数：从子物体包围盒量出来的「洞长」（石壁中心 → 最远那一端），米。不用手填。")]
        [SerializeField] private float _measuredCaveLength;

        // ---------------------------------------------------------------------
        //  ② 压暗光
        // ---------------------------------------------------------------------
        [Header("② 压暗光（写的是 IntroLightingDriver 的「室外光额外倍率」）")]
        [SerializeField] private bool _dimLight = true;

        [Tooltip("「室外那一整套」的倍率：k=1 时用这个值。\n" +
                 "0.06 ≈ 洞里（只剩煤油灯与室内灯）、0.25 = 只是压暗、1 = 不压。\n" +
                 "★ 它乘在【太阳 + 环境光 + 相机背景天空 + 雾色】上 —— 所以调到 0 是真的会黑。\n" +
                 "★ 开场钉在 21.6 点，太阳本来就是 0 ⇒ 只压太阳是看不出变化的，必须连环境光/天空/雾一起压。")]
        [Range(0f, 1f)]
        [SerializeField] private float _darkMultiplier = 0.06f;

        [Tooltip("灯光驱动。留空 = 场景里自动找一个。")]
        [SerializeField] private IntroLightingDriver _lighting;

        // ---------------------------------------------------------------------
        //  ③ 窗外雪停发
        // ---------------------------------------------------------------------
        [Header("③ 窗外雪停发（只关 Emission，不写任何数字）")]
        [SerializeField] private bool _stopSnow = true;

        [Tooltip("要停的粒子系统。留空 = 自动认领名字含 Windows_Snow / WindMist 的那几套（窗外雪与雾片）。\n" +
                 "★ 天气球里的雪、锅炉蒸汽、糊脸雪都**不该**停 —— 别整组拖进来。")]
        [SerializeField] private List<ParticleSystem> _snowSystems = new List<ParticleSystem>();

        [Tooltip("雪比光**提前**这么多米停发、再晚这么多米恢复（给已经在空中的雪留出飘完寿命的时间）。\n" +
                 "8 m ÷ 6 m/s ≈ 1.3 s 的提前量；调 0 = 和光的节拍完全一致。")]
        [SerializeField] private float _snowMarginMeters = 8f;

        // ---------------------------------------------------------------------
        //  ④ 风声变小 / 变闷
        // ---------------------------------------------------------------------
        [Header("④ 风声变小 / 变闷")]
        [SerializeField] private bool _duckAudio = true;

        [Tooltip("每条 = 一条音源 + 之后保留多少音量 + 之后闷到什么程度。\n" +
                 "★ 要用「很远」这个感觉，就得给那条音源挂 Audio Low Pass Filter（和 ⑨ 环境音退场同一个做法）。")]
        [SerializeField] private List<AudioEntry> _audioEntries = new List<AudioEntry>();

        [Tooltip("声音比光**提前**这么多米开始压、再晚这么多米恢复。")]
        [SerializeField] private float _audioMarginMeters = 6f;

        // ---------------------------------------------------------------------
        //  ⑤ 运行控制 / 手工预览
        // ---------------------------------------------------------------------
        [Header("⑤ 运行控制 / 手工预览")]
        [Tooltip("转场把风景全停住（GlobalSpeedFactor ≈ 0）时，本组件把手放开、k 收回 0。\n" +
                 "★ 留着它：免得山洞恰好停在窗前时，和 ⑨ 环境音退场抢同一条 AudioSource。")]
        [SerializeField] private bool _releaseWhenScrollStops = true;

        [Tooltip("勾上 = 编辑模式里也按下面的 k 写值（方便你看效果）。\n" +
                 "不勾时编辑模式一个数都不写（不会把场景弄脏）。")]
        [SerializeField] private bool _applyInEditMode = false;

        [Tooltip("手工预览进度：0 = 山洞还远，1 = 正罩着参考点。\n" +
                 "★ 要勾上「编辑模式也写值」它才生效；Play 里没用。")]
        [Range(0f, 1f)]
        [SerializeField] private float _previewK = 0f;

        [Tooltip("当前进度 k（只读）：0 = 山洞还远，1 = 正罩着。")]
        [SerializeField] private float _currentK;

        /// <summary>一条「要压的音源」。</summary>
        [System.Serializable]
        public class AudioEntry
        {
            [Tooltip("要压的音源（例：[风雪]）。")]
            public AudioSource Source;

            [Tooltip("k=1 时保留的音量比例。0.15 = 只剩 15%。")]
            [Range(0f, 1f)]
            public float KeepVolume = 0.15f;

            [Tooltip("k=1 时的低通截止频率（Hz）。0 = 不改闷度。\n" +
                     "800 ≈ 被岩石闷住的雪声（那条音源上要有 Audio Low Pass Filter 才有效）。")]
            public float KeepCutoff = 800f;
        }

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private readonly List<Renderer> _caveRenderers = new List<Renderer>();
        private readonly List<Renderer> _wallRenderers = new List<Renderer>();
        private readonly List<float> _baseVolume = new List<float>();
        private readonly List<float> _baseCutoff = new List<float>();
        private readonly List<bool> _snowStopped = new List<bool>();

        private bool _resolved;
        private bool _audioCaptured;
        private float _prevWallAlong = float.NaN;
        private float _lastP = float.NaN;
        private float _dirSign = 1f;
        private float _writtenMultiplier = 1f;
        private float _lastAudioK = float.NaN;
        private bool _snowForceWrite = true;
        private bool _wroteAnything;
        private bool _warnedNoReference;

        // ---------------------------------------------------------------------
        //  对外只读 / 可写（面板按钮与外部演出用）
        // ---------------------------------------------------------------------
        public float CurrentK => _currentK;
        public float MeasuredCaveLength => _measuredCaveLength;
        public bool IsPassing => _currentK > 0.5f;

        /// <summary>手工预览（编辑器按钮 / 演出脚本都能用）。</summary>
        public void SetPreviewK(float k)
        {
            _previewK = Mathf.Clamp01(k);
            if (!Application.isPlaying) Apply(_previewK);
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            Resolve();
            CaptureAudioBases();
        }

        /// <summary>
        /// 退出（含退出 Play）时把手放开：室外光倍率、音量、闷度、发射开关全部还原。
        /// ★ 必须有这一步：本组件是 `[ExecuteAlways]`，不然编辑模式下试一次 k=1
        ///   就会把场景里那几条音源的音量**永久改小**（存进场景的那种改）。
        /// </summary>
        private void OnDisable()
        {
            ReleaseAll();
        }

        private void Update()
        {
            if (!Resolve()) return;
            CaptureAudioBases();

            if (!Application.isPlaying && !_applyInEditMode)
                return;

            Tick();
        }

        /// <summary>
        /// 面板上改了参数 ⇒ 下一帧强制重写一遍（不然改了斜坡/开关要等下一次山洞经过才生效）。
        /// ★ 这里**只重置「要不要重写」这个标记**，绝不抄底样、绝不写场景 ——
        ///   OnValidate 会在拖滑块的每一帧都触发，在这里写值会把场景改花。
        /// </summary>
        private void OnValidate()
        {
            _lastAudioK = float.NaN;
            _snowForceWrite = true;
        }

        // ---------------------------------------------------------------------
        //  主流程：量几何 → 算 k → 写出去
        // ---------------------------------------------------------------------

        private void Tick()
        {
            Vector3 ax = _axis.sqrMagnitude < 1e-8f ? Vector3.forward : _axis.normalized;

            float wallAlong = CenterAlong(_wallRenderers, ax);
            float caveMin, caveMax;
            if (!BoundsAlong(_caveRenderers, ax, out caveMin, out caveMax))
                return;

            // 斜坡长度至少留一点，免得填 0 除零
            float ramp = Mathf.Max(0.05f, _rampMeters);
            _measuredCaveLength = Mathf.Max(Mathf.Abs(caveMax - wallAlong), Mathf.Abs(caveMin - wallAlong));

            // ★ 方向自适应：石壁在动，往哪边动由它自己说了算（轨道方向 +Z / −Z 都不用改配置）
            if (!float.IsNaN(_prevWallAlong))
            {
                float d = wallAlong - _prevWallAlong;

                if (Mathf.Abs(d) > 50f)
                {
                    // 绕回循环带：山洞瞬移到另一头。此刻它必然离参考点很远 ⇒ 直接归零，不会被看见。
                    _prevWallAlong = wallAlong;
                    _lastP = float.PositiveInfinity;   // 装作「早就离洞很远了」⇒ 雪与风的窗口一起放开
                    Apply(0f);
                    return;
                }

                if (Mathf.Abs(d) > 1e-5f)
                    _dirSign = d > 0f ? 1f : -1f;
            }
            _prevWallAlong = wallAlong;

            // 转场把所有风景停住了 ⇒ 没有「经过」这回事了，把手放开
            if (_releaseWhenScrollStops && Application.isPlaying &&
                SceneryScroller.GlobalSpeedFactor < 0.05f)
            {
                _lastP = float.PositiveInfinity;    // 同上：风景停了就不算"在洞里"，雪要下回来
                Apply(0f);
                return;
            }

            if (!Application.isPlaying)
            {
                // 编辑模式：位置由轨道的 _previewPhase 决定，进度由下面的滑块决定
                Apply(Mathf.Clamp01(_previewK));
                return;
            }

            float refAlong;
            Vector3 refPos;
            if (!TryReferencePosition(out refPos))
                return;                                     // 找不到参考点 ⇒ 什么都不写（宁可不动，也不能误判成"一直在洞里"）

            refAlong = Vector3.Dot(refPos, ax);
            float p = (refAlong - wallAlong) * _dirSign;   // 0 = 石壁正到参考点；越大 = 越往里走
            _lastP = p;

            float k = Window(p, 0f, _measuredCaveLength, ramp);
            Apply(k);
        }

        /// <summary>
        /// 0 → 1 → 0 的平滑台形。
        ///   `enter` = 开始爬坡的位置（= 石壁到达参考点那一刻；提前量就是把 enter 往负方向推）
        ///   `exit`  = 开始落坡的位置（= 洞尾过去那一刻）
        ///   `ramp`  = 两端斜坡的长度（米）
        /// ★ 爬坡发生在 `enter` **之前**的 ramp 米内 —— 也就是"石壁压到车窗上之前就开始渐暗"，
        ///   到石壁真正罩住时正好全暗。这正是眼睛期待的顺序。
        /// </summary>
        private static float Window(float p, float enter, float exit, float ramp)
        {
            if (p <= enter - ramp || p >= exit + ramp) return 0f;
            if (p < enter) return Smooth01((p - (enter - ramp)) / ramp);
            if (p <= exit) return 1f;
            return Smooth01(1f - (p - exit) / ramp);
        }

        private static float Smooth01(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// 参考点在哪。找不到就返回 false，**调用方直接不写任何东西**。
        /// ★ 绝不拿"山洞自己"兜底：那样 p 恒为 0 ⇒ k 恒为 1 ⇒ 整个场景一直暗着，
        ///   而且看起来像"进入了永夜"，非常难查。宁可不动。
        /// </summary>
        private bool TryReferencePosition(out Vector3 pos)
        {
            if (_reference != null)
            {
                pos = _reference.position;
                return true;
            }

            var cam = Camera.main;
            if (cam != null)
            {
                pos = cam.transform.position;
                return true;
            }

            pos = Vector3.zero;

            if (!_warnedNoReference)
            {
                _warnedNoReference = true;
                Debug.LogWarning("[山洞掠过] 参考点没填、场景里也没有 Main Camera ⇒ 本组件**什么都不做**。" +
                                 "请把车厢 / 车窗 / 相机拖到「参考点」上。", this);
            }
            return false;
        }

        // ---------------------------------------------------------------------
        //  把 k 写进三件事
        // ---------------------------------------------------------------------

        private void Apply(float k)
        {
            k = Mathf.Clamp01(k);
            _currentK = k;

            // ★★ 这里**绝不能**用「k 变化太小就整个 return」来省事 ——
            //   2026-10-10 用户实测「经过后忘记恢复粒子的发射了」，根因就是这个：
            //   雪与风的窗口比光**宽**（提前 8 m 停、晚 8 m 恢复），光那一层早已归零、
            //   k 不再变化 ⇒ 整个 Apply 提前返回 ⇒ 雪（和风）**永远**回不来。
            //   ⇒ 判「要不要写」必须**一层一个守卫**：光看 `_writtenMultiplier`、
            //     雪看每个系统的开关、风看 `_lastAudioK`。每帧都走一遍，代价只是几个比较。
            if (_dimLight) ApplyLight(k);
            if (_stopSnow) ApplySnow(k);
            if (_duckAudio) ApplyAudio(k);
        }

        private void ApplyLight(float k)
        {
            if (_lighting == null) return;

            float want = Mathf.Lerp(1f, Mathf.Clamp01(_darkMultiplier), k);
            if (Mathf.Abs(want - _writtenMultiplier) < 1e-4f) return;

            _lighting.OutdoorMultiplier = want;
            _writtenMultiplier = want;
            _wroteAnything = true;
        }

        private void ApplySnow(float k)
        {
            // ★ 雪比光提前停、比光晚恢复：把窗口两端各往外推 _snowMarginMeters
            //   （入口提前 = 空中的雪有时间飘完；出口延后 = 出了洞别立刻又下起来）
            float margin = Mathf.Max(0f, _snowMarginMeters);
            float ramp = Mathf.Max(0.05f, _rampMeters);

            // 这里只要一个开关，所以用"参考点还在不在放宽后的窗口里"来判
            float kSnow = float.IsNaN(_lastP)
                        ? k
                        : Window(_lastP, -margin, _measuredCaveLength + margin, ramp);
            bool stop = kSnow > 0.5f;

            for (int i = 0; i < _snowSystems.Count; i++)
            {
                var ps = _snowSystems[i];
                if (ps == null) continue;

                if (_snowStopped.Count <= i) _snowStopped.Add(false);
                if (!_snowForceWrite && _snowStopped[i] == stop) continue;

                var em = ps.emission;
                em.enabled = !stop;
                _snowStopped[i] = stop;
                _wroteAnything = true;
            }

            _snowForceWrite = false;
        }

        private void ApplyAudio(float k)
        {
            if (_audioEntries == null || _audioEntries.Count == 0) return;
            CaptureAudioBases();

            // ★ 和雪同样的口径：声音比光提前开始压、再比光晚恢复
            float margin = Mathf.Max(0f, _audioMarginMeters);
            float kk = float.IsNaN(_lastP)
                     ? k
                     : Window(_lastP, -margin, _measuredCaveLength + margin, Mathf.Max(0.05f, _rampMeters));

            // 和雪同样的道理：这一层自己判「值变没变」，不靠调用方一刀切
            if (!float.IsNaN(_lastAudioK) && Mathf.Abs(kk - _lastAudioK) < 1e-4f) return;
            _lastAudioK = kk;

            for (int i = 0; i < _audioEntries.Count; i++)
            {
                var e = _audioEntries[i];
                if (e == null || e.Source == null) continue;
                if (i >= _baseVolume.Count) break;

                e.Source.volume = _baseVolume[i] * Mathf.Lerp(1f, Mathf.Clamp01(e.KeepVolume), kk);
                _wroteAnything = true;

                if (e.KeepCutoff > 0f && i < _baseCutoff.Count)
                {
                    var lp = e.Source.GetComponent<AudioLowPassFilter>();
                    if (lp != null)
                        lp.cutoffFrequency = Mathf.Lerp(_baseCutoff[i], e.KeepCutoff, kk);
                }
            }
        }

        // ---------------------------------------------------------------------
        //  抓引用 / 抓底样 / 还原
        // ---------------------------------------------------------------------

        private void CaptureAudioBases()
        {
            if (_audioCaptured || _audioEntries == null) return;

            bool any = false;
            _baseVolume.Clear();
            _baseCutoff.Clear();

            for (int i = 0; i < _audioEntries.Count; i++)
            {
                var e = _audioEntries[i];
                if (e == null || e.Source == null) { _baseVolume.Add(1f); _baseCutoff.Add(22000f); continue; }

                any = true;
                _baseVolume.Add(e.Source.volume);

                var lp = e.Source.GetComponent<AudioLowPassFilter>();
                _baseCutoff.Add(lp != null ? lp.cutoffFrequency : 22000f);
            }

            if (any) _audioCaptured = true;
        }

        /// <summary>把手放开：所有被本组件写过的值还原回底样。</summary>
        public void ReleaseAll()
        {
            // ★ 判「要不要还」用的是**真的写过没有**，不是 k 大不大：
            //   风和雪的窗口比光宽，会出现「光的 k 已经是 0、但风还被压着」的瞬间（2026-10-10 修的）
            bool touched = _wroteAnything;

            _currentK = 0f;
            _lastAudioK = float.NaN;
            _lastP = float.NaN;
            _wroteAnything = false;
            _snowForceWrite = true;

            // ★ 一次都没写过（k 一直是 0）⇒ 一个数都不动，别把场景弄脏
            if (!touched)
            {
                _snowStopped.Clear();
                return;
            }

            if (_lighting != null && _dimLight)
            {
                _lighting.OutdoorMultiplier = 1f;
                _writtenMultiplier = 1f;
            }

            for (int i = 0; i < _snowSystems.Count; i++)
            {
                var ps = _snowSystems[i];
                if (ps == null) continue;
                var em = ps.emission;
                em.enabled = true;
            }
            _snowStopped.Clear();

            if (_audioEntries != null)
            {
                for (int i = 0; i < _audioEntries.Count; i++)
                {
                    var e = _audioEntries[i];
                    if (e == null || e.Source == null || i >= _baseVolume.Count) continue;

                    e.Source.volume = _baseVolume[i];

                    if (i < _baseCutoff.Count)
                    {
                        var lp = e.Source.GetComponent<AudioLowPassFilter>();
                        if (lp != null) lp.cutoffFrequency = _baseCutoff[i];
                    }
                }
            }

        }

        private bool Resolve()
        {
            if (_cave == null) _cave = transform;
            if (_cave == null) return false;

            if (_wall == null)
            {
                var all = _cave.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name.Contains("portal_wall")) { _wall = all[i]; break; }
                }
            }

            if (!_resolved || _caveRenderers.Count == 0)
            {
                _caveRenderers.Clear();
                _wallRenderers.Clear();

                CollectRenderers(_cave, _caveRenderers);
                CollectRenderers(_wall != null ? _wall : _cave, _wallRenderers);

                if (_lighting == null) _lighting = FindObjectOfType<IntroLightingDriver>();

                _resolved = _caveRenderers.Count > 0;
            }

            return _resolved;
        }

        private static void CollectRenderers(Transform root, List<Renderer> into)
        {
            if (root == null) return;
            var rs = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                if (rs[i] is ParticleSystemRenderer) continue;   // 粒子不算大小
                into.Add(rs[i]);
            }
        }

        // ---------------------------------------------------------------------
        //  包围盒 → 沿轴的一根数轴
        // ---------------------------------------------------------------------

        private static bool BoundsAlong(List<Renderer> rs, Vector3 ax, out float min, out float max)
        {
            min = float.MaxValue;
            max = float.MinValue;
            bool any = false;

            for (int i = 0; i < rs.Count; i++)
            {
                var r = rs[i];
                if (r == null) continue;

                Bounds b = r.bounds;
                float half = Mathf.Abs(ax.x) * b.extents.x
                           + Mathf.Abs(ax.y) * b.extents.y
                           + Mathf.Abs(ax.z) * b.extents.z;
                float mid = Vector3.Dot(b.center, ax);

                if (mid - half < min) min = mid - half;
                if (mid + half > max) max = mid + half;
                any = true;
            }

            return any;
        }

        private static float CenterAlong(List<Renderer> rs, Vector3 ax)
        {
            float min, max;
            if (!BoundsAlong(rs, ax, out min, out max)) return 0f;
            return (min + max) * 0.5f;
        }

        // ---------------------------------------------------------------------
        //  右键菜单（面板上能直接试）
        // ---------------------------------------------------------------------

        [ContextMenu("自动认领场景里的对象（灯光驱动 / 窗外雪 / 风雪音源）")]
        public void AutoWireFromScene()
        {
            Resolve();

            if (_lighting == null)
            {
#if UNITY_2022_2_OR_NEWER
                _lighting = FindFirstObjectByType<IntroLightingDriver>();
#else
                _lighting = FindObjectOfType<IntroLightingDriver>();
#endif
            }

            // 窗外雪：名字里带 Windows_Snow / WindMist 的（天气球、锅炉蒸汽、糊脸雪都不碰）
            if (_snowSystems == null) _snowSystems = new List<ParticleSystem>();
            _snowSystems.Clear();

            var all = FindObjectsOfType<ParticleSystem>();
            for (int i = 0; i < all.Length; i++)
            {
                var ps = all[i];
                if (ps == null) continue;
                string n = ps.gameObject.name;
                if (n.Contains("Windows_Snow") || n.Contains("WindMist")) _snowSystems.Add(ps);
            }

            // 风雪音源：名字里带「风雪」的
            if (_audioEntries == null) _audioEntries = new List<AudioEntry>();
            _audioEntries.Clear();

            var srcs = FindObjectsOfType<AudioSource>();
            for (int i = 0; i < srcs.Length; i++)
            {
                var s = srcs[i];
                if (s == null) continue;
                if (!s.gameObject.name.Contains("风雪")) continue;

                _audioEntries.Add(new AudioEntry
                {
                    Source = s,
                    KeepVolume = 0.15f,
                    KeepCutoff = 800f
                });
            }

            _audioCaptured = false;
            CaptureAudioBases();

            // 认领清单换了 ⇒ 三个守卫全部作废，下一次 Apply 会按新清单重写一遍
            _snowStopped.Clear();
            _snowForceWrite = true;
            _lastAudioK = float.NaN;

            Debug.Log($"[山洞掠过] 自动认领：灯光驱动 {(_lighting != null ? "✓" : "✗")}、" +
                      $"窗外雪 {_snowSystems.Count} 套、风雪音源 {_audioEntries.Count} 条。" +
                      (_audioEntries.Count > 0 && _audioEntries[0].Source != null &&
                       _audioEntries[0].Source.GetComponent<AudioLowPassFilter>() == null
                          ? " ★那条音源上没有 Audio Low Pass Filter ⇒ 只会变小、不会变闷（想要「很远」就加一个）。"
                          : ""), this);
        }

        [ContextMenu("重新抄底样（把现在的音量/闷度当基准）")]
        public void RecaptureAudioBases()
        {
            _audioCaptured = false;
            _baseVolume.Clear();
            _baseCutoff.Clear();
            CaptureAudioBases();
            _lastAudioK = float.NaN;    // 底样换了 ⇒ 强制按新底样重写一次

            string s = "";
            for (int i = 0; i < _baseVolume.Count; i++)
                s += $"{_baseVolume[i]:0.###} ";

            Debug.Log($"[山洞掠过] 底样已重抄：音量 {(_baseVolume.Count > 0 ? s : "(没有音源)")}", this);
        }

        [ContextMenu("试听 k = 1（山洞正罩着）")]
        public void PreviewInside() => SetPreviewK(1f);
        [ContextMenu("试听 k = 0（山洞还远）")]
        public void PreviewOutside() => SetPreviewK(0f);

#if UNITY_EDITOR
        [ContextMenu("打印状态")]
        public void LogStatus() => Debug.Log(OneLine(), this);
#endif

        public string OneLine()
        {
            string refName = _reference != null ? _reference.name
                           : (Camera.main != null ? "主相机" : "(没有参考点!)");
            return $"[山洞掠过] k {_currentK:0.00} / 洞长 {_measuredCaveLength:0.##} m / " +
                   $"斜坡 {_rampMeters:0.##} m / 参考点 {refName} / " +
                   $"雪 {(_snowSystems != null ? _snowSystems.Count : 0)} 套 / " +
                   $"音源 {(_audioEntries != null ? _audioEntries.Count : 0)} 条 / " +
                   $"方向 {(_dirSign > 0f ? "+" : "−")}轴";
        }


#if UNITY_EDITOR
        public List<Issue> ValidateSetup()
        {
            var issues = new List<Issue>();

            if (_axis.sqrMagnitude < 1e-8f)
                issues.Add(new Issue("ERROR", "滚动轴是零向量 —— 已按 +Z 兜底，但请填 (0,0,1) 或 (0,0,1) 的负向。"));

            if (_rampMeters < 0.5f)
                issues.Add(new Issue("WARN",
                    $"斜坡只有 {_rampMeters:0.##} m —— 6 m/s 下不到 0.1 s，看起来就是硬切。"));

            if (_dimLight && _lighting == null)
                issues.Add(new Issue("WARN", "没找到 IntroLightingDriver ⇒ 压暗光这一层不起作用（右键「自动认领」试试）。"));

            if (_dimLight && _darkMultiplier > 0.5f)
                issues.Add(new Issue("WARN",
                    $"压暗之后室外光还有 {_darkMultiplier:0.##} 倍 —— 基本看不出进了洞。"));

            if (_stopSnow && (_snowSystems == null || _snowSystems.Count == 0))
                issues.Add(new Issue("WARN", "雪停发这一层一条粒子都没填（右键「自动认领」会找 Windows_Snow / WindMist）。"));

            if (_duckAudio)
            {
                if (_audioEntries == null || _audioEntries.Count == 0)
                    issues.Add(new Issue("WARN", "风声这一层一条音源都没填（右键「自动认领」会找名字含「风雪」的）。"));

                if (_audioEntries != null)
                {
                    for (int i = 0; i < _audioEntries.Count; i++)
                    {
                        var e = _audioEntries[i];
                        if (e == null || e.Source == null) continue;
                        if (e.KeepCutoff > 0f && e.Source.GetComponent<AudioLowPassFilter>() == null)
                            issues.Add(new Issue("WARN",
                                $"「{e.Source.gameObject.name}」上没有 Audio Low Pass Filter ⇒ 只会变小、不会变闷。"));
                    }
                }
            }

            if (_reference == null && Camera.main == null)
                issues.Add(new Issue("ERROR", "参考点留空、场景里也没有 Main Camera ⇒ 不知道山洞在往谁身上经过。"));

            if (!_applyInEditMode && !Application.isPlaying)
                issues.Add(new Issue("INFO",
                    "编辑模式下不写值（不会弄脏场景）。想在编辑器里看效果，勾上「编辑模式也写值」再拖 k 滑块。"));

            return issues;
        }
#endif
    }
}
