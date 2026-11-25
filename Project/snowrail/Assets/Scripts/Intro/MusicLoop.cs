// =============================================================================
//  MusicLoop.cs —— 【开始界面】背景音乐：淡入 → 放完 → 淡出 → 歇一会儿 → 再来
//  归属：Scripts/Intro/（开场界面专属）
//
//  用户需求（2026-10-06）：「我希望音乐是个淡入淡出，然后这之间也许需要间隔 3-5 分钟
//  才会循环」，随后追加：「这个脚本咱们就是开局 n 秒后开始播吧，此处的 n 可以调」
//  2026-10-09 追加：「我想给我们的开头再加一个音乐，所以能不能给我们的 musicloop
//  source 设置成一个 list，然后这两个音乐轮播」⇒ 见下面「★ 轮播」一节。
//
//  ---------------------------------------------------------------------------
//  ★ 轮播（2026-10-09 新增）
//
//    曲目从"1 首"变成**一张列表**，一轮一轮地轮流播：放完这首 → 淡出 → 歇 3~5 分钟
//    → 换下一首淡入。两种轮播方式：
//      · 顺序（默认）：1 → 2 → 1 → 2 ……
//      · 随机：每轮把整张表洗一遍（同一首不会连着播两遍）
//    两种都用**固定种子**的随机数 ⇒ 和本项目的摇晃/火苗一样，序列可复现、好对稿。
//
//    ★ 为什么是"一个 AudioSource 换 clip"，不是"两个 AudioSource 各挂一首"：
//      这里从来不需要两首同时响（每次只有一首在淡入淡出），所以换 clip 就够了 ——
//      少一个源、少一份"现在到底谁在响"的账。真要两首叠着做交叉淡化，才需要两个源。
//    ★ 列表**留空** = 退回老行为：播 AudioSource 上挂的那一首（你现在场景里的用法一点不变）。
//      想把现在那首收进列表：Inspector 里组件右上角 ⋮ →「把 AudioSource 上的曲子收进列表」。
//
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
//    （曲子多长是脚本从**当前这首**的 clip.length 现读的 ⇒ 两首长短不一样也不用管。）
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
//    本脚本只动 AudioSource 的 clip / volume / Play / Stop，不碰别的系统。
//  ---------------------------------------------------------------------------
//  用法（三步）：
//    ① 场景里选中 `[音乐]`，Add Component → Audio
//       ⚠️ AudioSource 上**不要**勾 `Play On Awake`，**不要**勾 `Loop` —— 时间由本脚本管。
//       （AudioClip 那一格：填列表时用不到；列表空着才靠它兜底。）
//    ② 同一个物体上 Add Component → 搜「音乐循环」/`MusicLoop`
//    ③ 在「轮播曲目」那张表里 **+** 加格子，把曲子从 `Assets/Audio/` 拖进去 ——
//       一格一首，顺序就是你想要的轮流顺序。想调某首的响度就拨它自己的「音量倍率」。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Intro
{
    /// <summary>轮播方式。</summary>
    public enum MusicRotation
    {
        /// <summary>1 → 2 → 3 → 1 …… 按列表顺序一轮轮来。</summary>
        Sequential = 0,
        /// <summary>每轮把列表洗一遍（同一首不会连着播两遍）。</summary>
        Shuffle = 1,
    }

    /// <summary>列表里的一首曲子。</summary>
    [System.Serializable]
    public class MusicTrack
    {
        [Tooltip("这首曲子。把 mp3 从 Assets/Audio/ 拖进来。")]
        public AudioClip clip;

        [Tooltip("只对这首生效的音量倍率：1 = 用下面的全局音量。\n" +
                 "两首曲子录得响度不一样时，用它把两首拉齐（0.5 = 这首减半）。")]
        [Range(0f, 2f)]
        public float volumeScale = 1f;
    }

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
        [Tooltip("播曲子的 AudioSource（同一个物体上的会自动抓，通常不用填）。")]
        [SerializeField] private AudioSource _source;

        // ---------------------------------------------------------------------
        //  轮播曲目
        // ---------------------------------------------------------------------
        [Header("轮播曲目（一张表，一轮一轮轮流播）")]
        [Tooltip("★ 这里列出的曲子会被依次轮流播放。\n" +
                 "· 留空 = 退回老行为：播 AudioSource 上挂的那一首（老场景不用改）。\n" +
                 "· 加格子：点右下角 + ，把 mp3 从 Assets/Audio/ 拖进来；顺序 = 轮流顺序。\n" +
                 "· 想把这台 AudioSource 上现在挂的那首收进第 1 格：组件右上角 ⋮ →" +
                 "「把 AudioSource 上的曲子收进列表」。")]
        [SerializeField] private List<MusicTrack> _tracks = new List<MusicTrack>();

        [Tooltip("顺序 = 1→2→3→1…；随机 = 每轮把整张表洗一遍（同一首不会连着播两遍）。\n" +
                 "两种都用固定种子的随机数 ⇒ 序列可复现。")]
        [SerializeField] private MusicRotation _rotation = MusicRotation.Sequential;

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
        [Tooltip("全局目标音量（0~1），再乘上每首自己的「音量倍率」。\n" +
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
        private bool _stopAfterFade;
        private float _fadeOutStartVolume, _stopFadeSeconds;

        private int _currentIndex = -1;      // 正在播的那首在"有效曲目表"里的下标（-1 = 单曲兜底模式）
        private float _currentScale = 1f;    // 当前这首的音量倍率
        private int _nextPick;               // 顺序模式：下一次该挑第几格
        private int _lastPlayed = -1;        // 随机模式：刚播过的那首（防止新的一轮又从头播它）
        private readonly List<int> _bag = new List<int>();   // 随机模式的牌堆（抽一张少一张）

        /// <summary>固定种子 ⇒ 间隔/洗牌序列可复现（本项目里所有"随机"都这样）。</summary>
        private System.Random _random = new System.Random(20261006);

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------
        public bool IsPlaying { get => _playing; set => _playing = value; }
        public AudioSource Source { get => _source; set { _source = value; _warned = false; } }
        public float Volume { get => _volume; set => _volume = Mathf.Clamp01(value); }

        /// <summary>有效曲目数量（列表里挂上 clip 的格数；列表空着时按 1 = 那首兜底的）。</summary>
        public int TrackCount
        {
            get
            {
                int n = 0;
                if (_tracks != null)
                    for (int i = 0; i < _tracks.Count; i++)
                        if (_tracks[i] != null && _tracks[i].clip != null) n++;
                return n > 0 ? n : ((_source != null && _source.clip != null) ? 1 : 0);
            }
        }

        /// <summary>正在播的那首的名字（没在播就是空串）。</summary>
        public string CurrentTrackName =>
            (_source != null && _source.clip != null) ? _source.clip.name : string.Empty;

        /// <summary>轮播方式（改完立刻生效，不用重开 Play）。</summary>
        public void RandomizeRotation() { _random = new System.Random(System.Guid.NewGuid().GetHashCode()); _bag.Clear(); }

        public MusicRotation Rotation { get => _rotation; set => _rotation = value; }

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

            int n = TrackCount;
            string track = n <= 0
                ? "没有曲子"
                : (n == 1 && (_tracks == null || _tracks.Count == 0))
                    ? "单曲模式（列表没填，播 AudioSource 上那首）"
                    : $"第 {Mathf.Clamp(_currentIndex + 1, 1, n)}/{n} 首" +
                      (_rotation == MusicRotation.Shuffle ? "（随机轮播）" : "（顺序轮播）");

            string clip = (_source != null && _source.clip != null)
                ? $"{_source.clip.name}（{_source.clip.length:0.0}s）"
                : "没挂音频";

            string scale = Mathf.Abs(_currentScale - 1f) > 0.001f ? $"（×{_currentScale:0.00}）" : "";

            return $"{track} · {clip} · {ph} · 音量 {(Application.isPlaying && _source != null ? _source.volume : TargetVolume):0.00}{scale}" +
                   $" · 间隔 {_gapMinSeconds:0}~{_gapMaxSeconds:0}s" +
                   (Application.isPlaying ? "" : "（非 Play 模式，不会响）");
        }

        /// <summary>把 AudioSource 上现在挂的那首曲子收进列表（Inspector 里组件右上角 ⋮ → 调用）。</summary>
        [ContextMenu("把 AudioSource 上的曲子收进列表")]
        public void AdoptSourceClipIntoList()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null || _source.clip == null)
            {
                Debug.LogWarning($"「{name}」的 AudioSource 上没有曲子，没东西可收进列表。", this);
                return;
            }

            if (_tracks == null) _tracks = new List<MusicTrack>();
            for (int i = 0; i < _tracks.Count; i++)
            {
                if (_tracks[i] != null && _tracks[i].clip == _source.clip)
                {
                    Debug.Log($"「{name}」的列表里已经有「{_source.clip.name}」了（第 {i + 1} 格）。", this);
                    return;
                }
            }

            _tracks.Add(new MusicTrack { clip = _source.clip, volumeScale = 1f });
#if UNITY_EDITOR
            // ★ 必须显式标脏：从脚本改字段 Unity 不会自动把场景标记为"有改动"，
            //   不写这一句就是"面板上看着加进去了、Ctrl+S 也存不下来"。
            UnityEditor.EditorUtility.SetDirty(this);
#endif
            Debug.Log($"已把「{_source.clip.name}」收进「{name}」的列表第 {_tracks.Count} 格 —— " +
                      "接着把另外的曲子拖到下一格，它们就会轮流播。", this);
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            _phase = Phase.WaitingToStart;
            _timer = Mathf.Max(0f, _startDelaySeconds);
            // 每进一次 Play 都从列表第 1 格开始轮（不然反复 Play 会记住上次播到哪）
            _nextPick = 0;
            _bag.Clear();
            _lastPlayed = -1;
            _currentIndex = -1;
            _currentScale = 1f;
            _stopAfterFade = false;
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
            if (_source == null || !HasAnyClip())
            {
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning($"「{name}」上的 MusicLoop 没有可播的音频 —— 给同一个物体加一个 AudioSource、" +
                                     "然后要么把曲子拖进「轮播曲目」那张表，要么把一首拖进 AudioSource 的 AudioClip，" +
                                     "它就会开始放。", this);
                }
                return;
            }

            float dt = _stopAfterFade ? Time.unscaledDeltaTime : Time.deltaTime;

            switch (_phase)
            {
                case Phase.WaitingToStart:
                    _timer -= dt;
                    if (_timer <= 0f) BeginFadeIn();
                    break;

                case Phase.FadingIn:
                    _timer += dt;
                    _source.volume = TargetVolume * Mathf.Clamp01(_timer / FadeInSafe);
                    if (_timer >= FadeInSafe)
                    {
                        _source.volume = TargetVolume;
                        _phase = Phase.Playing;
                    }
                    break;

                case Phase.Playing:
                {
                    _source.volume = TargetVolume;
                    // 剩 `淡出秒数` 的时候就开始往下压 ⇒ 压到 0 正好是曲子结束
                    float len = Mathf.Max(0.01f, _source.clip.length);
                    float tail = Mathf.Min(_fadeOutSeconds, len * 0.5f);
                    if (!_source.isPlaying || _source.time >= len - tail)
                    {
                        _phase = Phase.FadingOut;
                        _timer = 0f;
                        _fadeOutStartVolume = _source.volume;
                    }
                    break;
                }

                case Phase.FadingOut:
                {
                    _timer += dt;
                    float duration = _stopAfterFade ? _stopFadeSeconds : FadeOutSafe;
                    _source.volume = _fadeOutStartVolume * (1f - Mathf.SmoothStep(0f, 1f, _timer / duration));
                    if (_timer >= duration)
                    {
                        _source.Stop();
                        if (_stopAfterFade)
                        {
                            _phase = Phase.Stopped;     // 收工：不再挑下一首
                            break;
                        }
                        _source.volume = TargetVolume;
                        _timer = NextGap();
                        _phase = Phase.Gap;
                    }
                    break;
                }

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

        /// <summary>立刻淡入开始下一轮（跳过后面的静默间隔；列表里有多首时会换到下一首）。</summary>
        public void Restart()
        {
            BeginFadeIn();
        }

        /// <summary>淡出然后彻底收工（开场结束、要进沙盘时叫它）。</summary>
        public void FadeOutAndStop() => FadeOutAndStop(FadeOutSafe);

        public void FadeOutAndStop(float seconds)
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null || !_source.isPlaying)
            {
                _phase = Phase.Stopped;
                return;
            }
            _phase = Phase.FadingOut;
            _timer = 0f;
            _fadeOutStartVolume = _source.volume;
            _stopFadeSeconds = Mathf.Max(.05f, seconds);
            _stopAfterFade = true;
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------

        /// <summary>当前这首的目标音量 = 全局音量 × 这首的音量倍率。</summary>
        private float TargetVolume => _volume * _currentScale;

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

        /// <summary>有没有任何可播的东西：列表里的，或者 AudioSource 上兜底那首。</summary>
        private bool HasAnyClip()
        {
            if (_source != null && _source.clip != null) return true;
            if (_tracks != null)
                for (int i = 0; i < _tracks.Count; i++)
                    if (_tracks[i] != null && _tracks[i].clip != null) return true;
            return false;
        }

        /// <summary>列表里真正挂上 clip 的那些格子（保持列表顺序）。</summary>
        private List<MusicTrack> ValidTracks()
        {
            var list = new List<MusicTrack>();
            if (_tracks != null)
                for (int i = 0; i < _tracks.Count; i++)
                    if (_tracks[i] != null && _tracks[i].clip != null) list.Add(_tracks[i]);
            return list;
        }

        /// <summary>把整张表洗一遍当牌堆（固定种子 ⇒ 可复现；末尾那首不等于刚播过的）。</summary>
        private void RefillBag(int n)
        {
            _bag.Clear();
            for (int i = 0; i < n; i++) _bag.Add(i);
            for (int i = n - 1; i > 0; i--)          // Fisher–Yates
            {
                int j = _random.Next(i + 1);
                int tmp = _bag[i]; _bag[i] = _bag[j]; _bag[j] = tmp;
            }
            // ★ 抽牌是从末尾拿的 ⇒ 末尾那首不能正好是"刚播过的那首"，否则会出现连着两遍同一曲
            if (n > 1 && _lastPlayed >= 0 && _lastPlayed < n && _bag[n - 1] == _lastPlayed)
            {
                int tmp = _bag[n - 1]; _bag[n - 1] = _bag[0]; _bag[0] = tmp;
            }
        }

        /// <summary>挑下一首（按轮播方式），并把它设成 AudioSource 的当前 clip。</summary>
        private bool PickNextTrack(out AudioClip clip, out float scale)
        {
            clip = null;
            scale = 1f;

            List<MusicTrack> valid = ValidTracks();
            int n = valid.Count;

            if (n == 0)
            {
                // 兼容老场景：列表还没填 ⇒ 播 AudioSource 上挂的那一首（行为和以前一模一样）
                if (_source == null || _source.clip == null) return false;
                _currentIndex = -1;
                _currentScale = 1f;
                clip = _source.clip;
                return true;
            }

            int pick;
            if (_rotation == MusicRotation.Sequential)
            {
                if (_nextPick < 0 || _nextPick >= n) _nextPick = 0;
                pick = _nextPick;
                _nextPick = (pick + 1) % n;
            }
            else
            {
                if (_bag.Count == 0) RefillBag(n);
                pick = _bag[_bag.Count - 1];
                _bag.RemoveAt(_bag.Count - 1);
            }

            _currentIndex = pick;
            _currentScale = Mathf.Clamp(valid[pick].volumeScale, 0f, 2f);
            clip = valid[pick].clip;
            scale = _currentScale;
            return true;
        }

        private void BeginFadeIn()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
            if (_source == null) return;

            AudioClip clip;
            float scale;
            if (!PickNextTrack(out clip, out scale)) return;

            _lastPlayed = _currentIndex;
            _stopAfterFade = false;
            _source.loop = false;          // ★ 循环由本脚本管，不用 AudioSource 的无缝硬循环
            _source.clip = clip;           // ★ 换首就换 clip：一个源够了，不需要两首同时响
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
