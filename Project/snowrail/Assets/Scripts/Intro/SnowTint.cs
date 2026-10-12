// =============================================================================
//  SnowTint.cs —— ★【开场】窗外的雪随时间变色
//  归属：Scripts/Intro/
//
//  用户 2026-09-23 原话：「**还有一件事就是晚上的时候外面的粒子应该也要变色**」
//
//  ---------------------------------------------------------------------------
//  ★ 它只改一件事：粒子系统的 `Start Color`（`main.startColor`）。
//    · **不碰 transform**、不碰发射率、不碰大小、不碰材质资产。
//    · 用 `startColor` 而不是去改 `Snow_Particle.mat`：材质是**共享资产**，
//      改它会把所有用到这个材质的粒子一起改掉、还会把 .mat 文件本身改脏；
//      `startColor` 是**每个粒子系统自己的**，各管各的。
//
//  ★★ 为什么"夜里变暗"不能简单地乘一个暗色（这是本组件存在的理由）：
//    雪片是**被天光照亮的白色小东西**。白天太阳一照就白得发亮；
//    夜里没有太阳，它只剩天光 ⇒ 变成**冷灰蓝**。
//    但它**不能跟着天空一起黑下去** —— 天空可以黑，**雪黑了就等于没下雪** ✗
//    ⇒ 夜里雪必须**比天空亮**（自检里有断言守着这一条）。
//    所以：雪色 = **天空色往白里拉，但"往白里拉多少"随太阳走**
//      · 白天（太阳全出）→ 拉满 ⇒ 近白；
//      · 夜里（没太阳）  → 几乎不拉 ⇒ 天空色再抬一点，冷灰蓝的暗雪。
//    算式（含断言）在纯逻辑 `IntroLightingProfile.SnowColor`，本组件只负责"贴上去"。
//
//  ★ 它**在编辑器里也生效**（和 `FlameFlicker` 相反）：
//    因为雪的颜色是你**在编辑模式下判断画面**时要看的东西。
//    代价：时间一变，粒子系统的 Start Color 会被写一次（场景会变脏，属正常）。
//    ⇒ 所以"写"之前会**比较颜色有没有真的变**，没变就不写、不会每帧刷。
//    ▶ **最直观的验证方式**：选中雪粒子 → 看 Inspector 里 ParticleSystem 的
//      `Start Color` 那个色块，拖时间滑块时它会跟着变。
//
//  ---------------------------------------------------------------------------
//  ★ 两个典型用法（同一个组件，参数不同）：
//    · **雪花**：默认参数（不透明度 1）—— 小而实、慢慢飘。
//    · **风吹雪 / 雪雾片**：不透明度 **0.05~0.15**、粒子**大**、速度**快** ——
//      就是《原神》那种冷地方里"混在雪花中间的白色雾片"，是"风"的观感来源。
//      做法：**另建一套 ParticleSystem**（别和雪花挤在同一套里），再挂一个本组件。
//
//  怎么挂（**别让我替你挂**）：
//    · 菜单 `Snowrail / 开场 / 雪：给选中的粒子挂上随时间变色`（可多选）
//    · 或 菜单 `Snowrail / 开场 / 窗外雪面板（编辑器窗口）` → 列出场景里所有粒子系统，
//      哪套挂了/没挂一眼扫完，点一下挂上/取下，参数也在面板里拖。
//    · 或 选中粒子 → Add Component → 搜「窗外雪随时间变色」/「SnowTint」。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ParticleSystem))]
    [AddComponentMenu("Snowrail/开场/窗外雪随时间变色 (SnowTint)")]
    public class SnowTint : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  引用
        // ---------------------------------------------------------------------
        [Header("引用")]
        [Tooltip("要染色的粒子系统。**留空 = 就用自己身上这个**（一般留空就行）。")]
        [SerializeField] private ParticleSystem _particles;

        // ---------------------------------------------------------------------
        //  开关与旋钮
        // ---------------------------------------------------------------------
        [Header("开关")]
        [Tooltip("勾上 = 雪色跟着时间变。关掉 = 保持你手摆的那个 Start Color，本组件什么都不写。")]
        [SerializeField] private bool _drive = true;

        [Header("旋钮")]
        [Tooltip("**白天**往白里拉多少。1 = 正午纯白；0.8（默认）留一点冷色。")]
        [Range(0f, 1f)]
        [SerializeField] private float _whiteness = IntroLightingProfile.SnowWhiteness;

        [Tooltip("**夜里**往白里拉多少。\n" +
                 "0 = 纯天光色（**最蓝最暗**）；0.2（默认）是冷灰；\n" +
                 "0.5 以上会发灰白 —— 那就像「夜里下白糖」，一般不要。\n" +
                 "★ 想夜里更蓝就调小它，**不用**去动白天白度。")]
        [Range(0f, 1f)]
        [SerializeField] private float _nightWhiteness = IntroLightingProfile.SnowNightWhiteness;

        [Tooltip("整体亮度倍率。1 = 默认。\n" +
                 "觉得**夜里雪太亮**就往下调（0.6 左右会很含蓄）；\n" +
                 "觉得夜里雪看不见就往上调（但别超过 2，会像发光）。")]
        [SerializeField] private float _brightness = IntroLightingProfile.SnowBrightness;

        [Tooltip("★ 染上去的**不透明度**。1 = 实心（默认，适合雪花本身）。\n" +
                 "**0.05~0.15 是「风吹雪 / 雪雾片」那一层该用的值** —— 大片、很淡、飘得快，\n" +
                 "就是《原神》那种冷地方里混在雪花中间的白色雾片。\n" +
                 "⚠️ 这个值会**覆盖**粒子系统自己 Start Color 的 alpha，所以别两边各调一半。")]
        [Range(0f, 1f)]
        [SerializeField] private float _alpha = 1f;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private IntroLightingDriver _driver;
        private bool _warnedNoDriver;
        private Color _lastApplied = new Color(-1f, -1f, -1f, -1f);

        // ---------------------------------------------------------------------
        //  对外（面板用）
        // ---------------------------------------------------------------------
        public bool Drive { get => _drive; set => _drive = value; }
        public float Whiteness { get => _whiteness; set => _whiteness = Mathf.Clamp01(value); }
        public float NightWhiteness { get => _nightWhiteness; set => _nightWhiteness = Mathf.Clamp01(value); }
        public float Brightness { get => _brightness; set => _brightness = Mathf.Max(0f, value); }
        public float Alpha { get => _alpha; set => _alpha = Mathf.Clamp01(value); }

        /// <summary>实际要染色的那套粒子系统（字段留空就用自己身上的）。</summary>
        public ParticleSystem Particles => _particles != null ? _particles : GetComponent<ParticleSystem>();

        /// <summary>上一次真正写进去的颜色（还没写过则是"无效色"，面板据此提示）。</summary>
        public Color CurrentColor => _lastApplied;

        /// <summary>一行摘要（面板显示用）。</summary>
        public string OneLine()
        {
            if (!_drive) return "关着：保持你手摆的颜色";
            if (_driver == null) return "没找到 IntroLightingDriver（场景里得有它才能算时间）";
            var c = IntroLightingProfile.SnowColor(_driver.CurrentState,
                                                   _whiteness, _nightWhiteness, _brightness);
            return $"白 {_whiteness:0.##} / 夜白 {_nightWhiteness:0.##} / 亮 {_brightness:0.##} / 透明 {_alpha:0.##}" +
                   $" → 当前雪色 {c.ToHex()}";
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _driver = FindObjectOfType<IntroLightingDriver>();
            Apply(force: true);
        }

        /// <summary>
        /// ★ 用 `Update`（不用 LateUpdate）：雪色和"光照驱动"之间**没有先后之争** ——
        ///   它俩写的是完全不同的东西（一个写灯的 intensity，一个写粒子的颜色）。
        /// </summary>
        private void Update()
        {
            if (!_drive) return;
            Apply(force: false);
        }

        private void Apply(bool force)
        {
            if (!_drive && !force) return;

            var ps = Particles;
            if (ps == null) return;      // RequireComponent 保证一般不会发生

            if (_driver == null) _driver = FindObjectOfType<IntroLightingDriver>();
            if (_driver == null)
            {
                if (!_warnedNoDriver)
                {
                    _warnedNoDriver = true;
                    Debug.LogWarning(
                        $"「{name}」挂了 SnowTint，但场景里找不到 IntroLightingDriver —— " +
                        "雪色没法跟时间走（保持原来的颜色）。", this);
                }
                return;
            }

            var c = IntroLightingProfile.SnowColor(_driver.CurrentState,
                                                   _whiteness, _nightWhiteness, _brightness);
            var col = new Color(c.R, c.G, c.B, _alpha);

            // 没变就不写 —— 否则编辑模式下每帧都把场景标脏
            if (!force)
            {
                float d = Mathf.Abs(col.r - _lastApplied.r)
                        + Mathf.Abs(col.g - _lastApplied.g)
                        + Mathf.Abs(col.b - _lastApplied.b);
                if (d < 1f / 255f) return;
            }

            // ★ 必须先取到本地变量再写：`ps.main` 返回的是 struct，
            //   直接写 `ps.main.startColor = ...` 会报 CS1612（不能修改返回值）。
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(col);

            _lastApplied = col;
        }
    }
}
