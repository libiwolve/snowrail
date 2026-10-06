// =============================================================================
//  MusicLoop.cs —— 【开始界面】背景音乐：淡入 → 放完 → 淡出 → 歇一会儿 → 再来
//  归属：Scripts/Intro/（开场界面专属）
//
//  用户需求（2026-10-06）：「我希望音乐是个淡入淡出，然后这之间也许需要间隔 3-5 分钟
//  才会循环」，随后追加：「这个脚本咱们就是开局 n 秒后开始播吧，此处的 n 可以调」
//
//  ---------------------------------------------------------------------------
//  ★ 为什么不能直接勾 AudioSource 上的 Loop
//
//    Loop 是**无缝硬循环** —— 一遍刚唱完，下一遍的第二个音就顶上来了，而且是全音量硬起。
//    你要的是「放完，歇 3~5 分钟，再从很小的声音慢慢起来」
//    ⇒ 中间那段**静默**必须有人管时间 ⇒ 所以自己写一个状态机。
//
//  ★ 为什么淡出是在曲子**结束前**就开始的（而不是等它播完再压）
//
//    等播完再压音量，那一下就已经硬切了 —— 你能听见「尾巴被剪掉」。
//    所以：还剩 `淡出秒数` 的时候就进入淡出，把它压到 0 的那一刻，正好是曲子结束。
//
//  ★ 为什么间隔要**随机**
//
//    固定 3 分钟的话，听三遍你就会发现「哦，三分钟一次」—— 有规律就假了。
//    这里在「最短间隔 ~ 最长间隔」之间取随机数。
//    ⚠️ 用的是**固定种子**的随机数 ⇒ 每次运行的间隔序列一模一样，可复现、好对稿
//       （和摇晃、火苗一样：本项目里所有"随机"都带固定种子）。
//
//  ★ 为什么开局要等 n 秒才播
//
//    场景一加载就起音乐，会盖过开场那几秒的环境音（风雪/铁轨）。
//    等运镜起来、画面稳住了再让音乐进来，层次才清楚。n 就是下面那个「开始延迟」。
//
//  ★ 为什么用 Update 里推时间，而不是协程
//
//    状态机一眼能读完「现在在哪个阶段、还剩多久」，而且**随时可以打断**
//    （比如开场结束要淡出收尾：调 `FadeOutAndStop()` 就行，不用去杀协程）。
//
//  ★ 只在 Play 模式跑；退出时会把 AudioSource 停掉。
//    本脚本只动 AudioSource 的 volume / Play / Stop，不碰别的系统。
//  ---------------------------------------------------------------------------
//  用法（三步）：
//    ① 场景里选中一个空物体（建议叫 `[音乐]`），Add Component → Audio
//       → 把 `HOYO-MiX - 坠欢莫拾`.mp3 拖进 `AudioClip`
//       ⚠️ AudioSource 上**不要**勾 `Play On Awake`，**不要**勾 `Loop` —— 时间由本脚本管。
//    ② 同一个物体上 Add Component → 搜「音乐循环」/`MusicLoop`
//       （`音频源` 留空会自动抓同一个物体上的 AudioSource）
//    ③ Play。调「开始延迟」那个 n 决定开局几秒后进音乐。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/音乐循环 (MusicLoop)")]
    public class MusicLoop : MonoBehaviour
    {
        /// <summary>现在处在哪一段（看 OneLine 用）。</summary>
        private enum Phase
        {
            WaitingToStart = 0,   // 开局等待（那个 n 秒）
            FadingIn = 1,         // 淡入
            Playing = 2,          // 正常播（末尾会自动进淡出）
            FadingOut = 3,        // 淡出
            Gap = 4,              // 静默间隔
            Stopped = 5,          // 已收工（被 FadeOutAndStop 叫停的）
        }

        // ---------------------------------------------------------------------
        //  数据源
        // ---------------------------------------------------------------------
        [Header("数据源")]
        [Tooltip("播这首曲子的 AudioSource（同一个物体上的会自动抓，通常不用填）。")]
        [SerializeField] private AudioSource _source;

        // ---------------------------------------------------------------------
        //  开始
        // ---------------------------------------------------------------------
        [Header("开始（开局 n 秒后）")]
        [Tooltip("开场之后等多少秒才开始播。★ 你说的那个 n 就是它。\n" +
                 "0 = 场景一加载就播；想让音乐跟在运镜后面进来，3~6 秒比较自然。")]
        [SerializeField] private float _startDelaySeconds = 3f;

        // ---------------------------------------------------------------------
        //  淡入淡出
        // ---------------------------------------------------------------------
        [Header("淡入淡出（秒）")]
        [Tooltip("淡入用多少秒。太短会像被人「啪」地拧开 —— 2~4 秒比较像收音机慢慢热起来。")]
        [SerializeField] private float _fadeInSeconds = 3f;

        [Tooltip("淡出用多少秒。★ 它是在**曲子结束前**就开始往下压的（提前这么长时间），\n" +
                 "所以结尾不会被硬切一刀。")]
        [SerializeField] private float _fadeOutSeconds = 4f;

        // ---------------------------------------------------------------------
        //  间隔
        // ---------------------------------------------------------------------
        [Header("间隔（秒）—— 一遍放完之后歇多久")]
        [Tooltip("最短间隔。默认 180 = 3 分钟。")]
        [SerializeField] private float _gapMinSeconds = 180f;

        [Tooltip("最长间隔。默认 300 = 5 分钟。\n" +
                 "★ 每次在最短~最长之间**随机**取一个 ⇒ 不会形成「每三分钟一次」的规律。\n" +
                 "★ 随机数带固定种子 ⇒ 每次运行的间隔序列都一样，可复现。")]
        [SerializeField] private float _gapMaxSeconds = 300f;

        // ---------------------------------------------------------------------
        //  音量
        // ---------------------------------------------------------------------
        [Header("音量")]
        [Tooltip("这首曲子的目标音量（0~1）。淡入淡出都是在这个值上乘出来的。\n" +
                 "参考：背景音乐 0.25~0.45；想让它更靠后就再小一点。")]
        [Range(0f, 1f)]
        [SerializeField] private float _volume = 0.35f;

        // ---------------------------------------------------------------------
        //  运行
        // ---------------------------------------------------------------------
        [Header("运行")]
        [Tooltip("Play 模式下自己跑。")]
        [SerializeField] private bool _playing = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private Phase _phase = Phase.WaitingToStart;
        private float _timer;
        private bool _warned;

        /// <summary>固定种子 ⇒ 间隔序列可复现（本项目里所有"随机"都这样）。</summary>
        private System.Random _random = new System.Random(20261006);

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------
        public bool IsPlaying { get => _playing; set => _playing = value; }
        public AudioSource Source { get => _source; set { _source = value; _warned = false; } }
        public float Volume { get => _volume; set => _volume = Mathf.Clamp01(value); }

        /// <summary>开局等多少秒才开始播（那个 n）。</summary>
        public float StartDelaySeconds
        {
            get => _startDelaySeconds;
            set => _startDelaySeconds = Mathf.Max(0f, value);
        }

        public float GapMinSeconds { get => _gapMinSeconds; set => _gapMinSeconds = Mathf.Max(0f, value); }
        public float GapMaxSeconds { get => _gapMaxSeconds; set => _gapMaxSeconds = Mathf.Max(0f, value); }

        /// <summary>是不是已经收工了（流程想判断"音乐停了没"时用）。</summary>
        public bool IsStopped => _phase == Phase.Stopped;

        /// <summary>现在离下一次出声还有多久（秒）。已收工时返回 0。</summary>
        public float SecondsUntilNextSound
        {
            get
            {
                switch (_phase)
                {
                    case Phase.WaitingToStart: return Mathf.Max(0f, _timer);
                    case Phase.Gap: return Mathf.Max(0f, _timer);
                    case Phase.FadingOut: return Mathf.Max(0f, _timer + NextGapPreview());
                    default: return 0f;
                }
            }
        }

        /// <summary>一行摘要（挂上去之后想确认有没有在跑，看这个）。</summary>
        public string OneLine()
        {
            string ph;
            switch (_phase)
            {
                case Phase.WaitingToStart: ph = $"等开局 {Mathf.Max(0f, _timer):0.0}s"; break;
                case Phase.FadingIn: ph = $"淡入中 {Mathf.Clamp01(_timer / FadeInSafe):0.00}"; break;
                case Phase.Playing: ph = "播放中"; break;
                case Phase.FadingOut: ph = "淡出中"; break;
                case Phase.Gap: ph = $"间隔中 还剩 {Mathf.Max(0f, _timer):0}s"; break;
                default: ph = "已停"; break;
            }

            string clip = (_source != null && _source.clip != null)
                ? $"{_source.clip.name}（{_source.clip.length:0.0}s）"
                : "没挂音频";

            return $"{clip} · {ph} · 音量 {(Application.isPlaying && _source != null ? _source.volume : _volume):0.00}" +
                   $" · 间隔 {_gapMinSeconds:0}~{_gapMaxSeconds:0}s" +
                   (Application.isPlaying ? "" : "（非 Play 模式，不会响）");
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            _phase = Phase.WaitingToStart;
            _timer = Mathf.Max(0f, _startDelaySeconds);
        }

        private void OnDisable()
        {
            if (_source != null) _source.Stop();
        }

        private void OnValidate()
        {
            _startDelaySeconds = Mathf.Max(0f, _startDelaySeconds);
            _fadeInSeconds = Mathf.Max(0.05f, _fadeInSeconds);
            _fadeOutSeconds = Mathf.Max(0.05f, _fadeOutSeconds);
            _gapMinSeconds = Mathf.Max(0f, _gapMinSeconds);
            if (_gapMaxSeconds < _gapMinSeconds) _gapMaxSeconds = _gapMinSeconds;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (!_playing) return;

            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null || _source.clip == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning($"「{name}」上的 MusicLoop 没有可播的音频 —— 给同一个物体加一个 AudioSource、" +
                                     "把曲子拖进 AudioClip，它就会开始放。", this);
                }
                return;
            }

            float dt = Time.deltaTime;

            switch (_phase)
            {
                case Phase.WaitingToStart:
                    _timer -= dt;
                    if (_timer <= 0f) BeginFadeIn();
                    break;

                case Phase.FadingIn:
                    _timer += dt;
                    _source.volume = _volume * Mathf.Clamp01(_timer / FadeInSafe);
                    if (_timer >= FadeInSafe)
                    {
                        _source.volume = _volume;
                        _phase = Phase.Playing;
                    }
                    break;

                case Phase.Playing:
                {
                    // 剩 `淡出秒数` 的时候就开始往下压 ⇒ 压到 0 正好是曲子结束
                    float len = Mathf.Max(0.01f, _source.clip.length);
                    float tail = Mathf.Min(_fadeOutSeconds, len * 0.5f);
                    if (!_source.isPlaying || _source.time >= len - tail)
                    {
                        _phase = Phase.FadingOut;
                        _timer = 0f;
                    }
                    break;
                }

                case Phase.FadingOut:
                    _timer += dt;
                    _source.volume = _volume * (1f - Mathf.Clamp01(_timer / FadeOutSafe));
                    if (_timer >= FadeOutSafe)
                    {
                        _source.Stop();
                        _source.volume = _volume;
                        _timer = NextGap();
                        _phase = Phase.Gap;
                    }
                    break;

                case Phase.Gap:
                    _timer -= dt;
                    if (_timer <= 0f) BeginFadeIn();
                    break;

                default:
                    break;
            }
        }

        // ---------------------------------------------------------------------
        //  动作（给流程/联调叫）
        // ---------------------------------------------------------------------

        /// <summary>立刻从 0 音量淡入重放（跳过后面的间隔）。</summary>
        public void Restart()
        {
            BeginFadeIn();
        }

        /// <summary>淡出然后彻底收工（开场结束、要进沙盘时叫它）。</summary>
        public void FadeOutAndStop()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null || !_source.isPlaying)
            {
                _phase = Phase.Stopped;
                return;
            }
            _phase = Phase.FadingOut;
            _timer = 0f;
            _stopAfterFade = true;
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------
        private bool _stopAfterFade;

        private float FadeInSafe
        {
            get
            {
                float len = (_source != null && _source.clip != null) ? _source.clip.length : 1f;
                return Mathf.Max(0.05f, Mathf.Min(_fadeInSeconds, len * 0.5f));
            }
        }

        private float FadeOutSafe
        {
            get
            {
                float len = (_source != null && _source.clip != null) ? _source.clip.length : 1f;
                return Mathf.Max(0.05f, Mathf.Min(_fadeOutSeconds, len * 0.5f));
            }
        }

        private void BeginFadeIn()
        {
            if (_source == null) return;
            _stopAfterFade = false;
            _source.loop = false;          // ★ 循环由本脚本管，不用 AudioSource 的无缝硬循环
            _source.volume = 0f;
            _source.Play();
            _phase = Phase.FadingIn;
            _timer = 0f;
        }

        /// <summary>下一次静默多久（随机，带固定种子 ⇒ 可复现）。</summary>
        private float NextGap()
        {
            float a = Mathf.Max(0f, _gapMinSeconds);
            float b = Mathf.Max(a, _gapMaxSeconds);
            return a + (float)_random.NextDouble() * (b - a);
        }

        /// <summary>不消耗随机序列的"大概还有多久"（只给 OneLine/查询用）。</summary>
        private float NextGapPreview()
        {
            return (Mathf.Max(0f, _gapMinSeconds) + Mathf.Max(_gapMinSeconds, _gapMaxSeconds)) * 0.5f;
        }
    }
}
