// =============================================================================
//  FlameFlicker.cs —— ★【开始界面】灯火闪烁（煤油灯 / 壁橱里的灯 / 锅炉火口…）
//  归属：Scripts/Intro/
//
//  用户 2026-09-23 原话：「**让煤油灯和壁橱里的光源一闪一闪的**」
//
//  ---------------------------------------------------------------------------
//  ★ 它只改一件事：`Light.intensity` —— **绝不碰 transform、也不碰颜色**。
//    这是用户定的规矩（「时间变得时候光确实要变，但是**光源位置不能变**」）的自然延伸；
//    颜色留给 `IntroLightingDriver`（它按时刻算色温），这里碰了就会打架。
//
//  ★★ 和 `IntroLightingDriver` 共存的关键：**"除以上一帧的因子"**
//    `IntroLightingDriver` 每帧会把 intensity **整个写掉**（= 基准值）。
//    如果这里简单地 `intensity *= f`，两边就互相覆盖，谁后跑谁赢。
//    做法：
//      ① 先用 `上一帧乘上去的因子` **除回去** ⇒ 拿回"别人写的基准值"；
//      ② 再乘上这一帧的新因子。
//    ⇒ **和执行顺序无关**，而且"driver 某一帧没写"（比如手动模式下值没变）也不会累积漂移。
//    （`LateUpdate` 只是额外保险，让它在 driver 的 `Update` 之后再跑。）
//
//  ★ 波形用**三个不成整数比的快频正弦叠加**（不是 `Random`）：
//    · 频率高（≈1 / 2.2 / 4.3 Hz）——火焰比车厢摇晃快得多，这是"火"和"悬挂"的区别；
//    · 不成整数比 ⇒ 很久看不出周期；
//    · 确定性 ⇒ 同一时刻永远同一个亮度，出问题可复现、截图可对稿。
//    再叠一层**慢漂移**（约 0.17 Hz）让"平均亮度"也在动 —— 那是"燃料不稳"的感觉。
//
//  ★ 只在 Play 模式跑（`LateUpdate` 在编辑器里本来就不执行）：
//    编辑模式下自己闪会让场景每帧变脏，而静止画面上也看不出闪烁，没有预览价值。
//  ---------------------------------------------------------------------------
//  ★ 怎么挂（**别让我替你挂 —— 这是你自己动手的部分**）：
//     · 「**灯火闪烁面板**」：菜单 `Snowrail / 开场 / 灯火闪烁面板（编辑器窗口）`
//       → 里面列出场景里**所有的灯**，哪盏挂了/没挂一目了然，点一下就挂上/取下，
//         三个参数也在面板里直接拖，**不用去 Hierarchy 里找**。
//     · 或者：选中灯 → Add Component → 搜「灯火闪烁」/「FlameFlicker」。
//     · 菜单 `Snowrail / 开场 / 灯火闪烁：给选中的灯挂上`（可多选）。
//
//  ★ 只在 Play 模式跑（`LateUpdate` 在编辑器里本来就不执行）：
//    编辑模式下自己闪会让场景每帧变脏，而静止画面上也看不出闪烁，没有预览价值。
//    ⇒ 所以**编辑模式里它不会闪，也不会打扰你**；想看效果就点一次 Play。
//  ---------------------------------------------------------------------------
//  用法：把本脚本**挂到任意一盏 Light 上**（煤油灯 / 壁橱里的灯 / 锅炉火口…），Play。
// =============================================================================
using UnityEngine;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/开场/灯火闪烁 (FlameFlicker)")]
    public class FlameFlicker : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  幅度
        // ---------------------------------------------------------------------
        [Header("幅度")]
        [Tooltip("最暗能掉到基准亮度的多少。\n" +
                 "0 = 完全不闪（等于没挂）；0.1~0.2 = 很含蓄；**0.35 左右像煤油灯**；\n" +
                 "0.6 以上会开始像「要灭了」（那更适合做「燃料快耗尽」的演出）。")]
        [Range(0f, 1f)]
        [SerializeField] private float _depth = 0.35f;

        // ---------------------------------------------------------------------
        //  频率
        // ---------------------------------------------------------------------
        [Header("频率")]
        [Tooltip("主频倍率。1 = 约 1~4 Hz 的抖动（像煤油灯）。\n" +
                 "调到 2~3 会变「焦躁」，0.4 以下会变「将熄未熄」。")]
        [SerializeField] private float _baseHz = 1f;

        [Tooltip("慢漂移的频率（Hz）：让**平均亮度**也在慢慢起伏 —— 那是「燃料不稳」的感觉。\n" +
                 "0 = 关掉（亮度只在一个固定均值上下抖）。")]
        [SerializeField] private float _driftHz = 0.17f;

        // ---------------------------------------------------------------------
        //  运行控制
        // ---------------------------------------------------------------------
        [Header("运行")]
        [Tooltip("Play 模式下自己闪。")]
        [SerializeField] private bool _playing = true;

        [Tooltip("整体时间倍率。1 = 正常；0 = 停住（保留当前亮度）。")]
        [SerializeField] private float _timeScale = 1f;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private Light _light;
        private float _time;
        private float _lastFactor = 1f;

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------

        public bool IsPlaying { get => _playing; set => _playing = value; }
        public float TimeScale { get => _timeScale; set => _timeScale = Mathf.Max(0f, value); }

        // ★ 给「灯火闪烁面板」用的读写口（面板要在编辑模式下调这三个数）
        public float Depth { get => _depth; set => _depth = Mathf.Clamp01(value); }
        public float BaseHz { get => _baseHz; set => _baseHz = Mathf.Max(0.01f, value); }
        public float DriftHz { get => _driftHz; set => _driftHz = Mathf.Max(0f, value); }

        /// <summary>上一次乘上去的因子（面板用来显示"现在闪到多亮"）。</summary>
        public float CurrentFactor => _lastFactor;

        /// <summary>挂在哪盏灯上（面板显示用）。</summary>
        public Light TargetLight => _light;

        /// <summary>一行摘要（挂上之后想确认它在不在跑，看这个）。</summary>
        public string OneLine()
            => $"{(Application.isPlaying ? "" : "（非 Play 模式，不会闪）")}" +
               $"闪 {(_playing ? "开" : "关")} / 最暗到 {(1f - _depth) * 100f:0}% / 主频 {_baseHz:0.##} × / 漂移 {_driftHz:0.##}Hz";

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _light = GetComponent<Light>();
            _lastFactor = 1f;
            _time = 0f;

            if (_light == null)
                Debug.LogWarning($"「{name}」上挂了 FlameFlicker，但这个物体上没有 Light 组件。", this);
        }

        /// <summary>
        /// ★ 用 `LateUpdate`：让它一定在 `IntroLightingDriver.Update()` **之后**跑。
        ///   （即使顺序反了，"除以上一帧因子"的算法也能给出正确结果 —— 这只是额外保险。）
        /// </summary>
        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!_playing) return;
            if (_light == null) return;

            _time += Time.deltaTime * Mathf.Max(0f, _timeScale);
            Apply();
        }

        /// <summary>按当前时刻算一个因子并写进 intensity（乘在"别人写的基准值"上）。</summary>
        private void Apply()
        {
            // ① 除回上一帧的因子 ⇒ 拿回基准值（别人这一帧写的就是它）
            float baseIntensity = _lastFactor > 1e-4f ? _light.intensity / _lastFactor : _light.intensity;

            // ② 乘上这一帧的因子
            float f = Factor();
            _lastFactor = f;
            _light.intensity = baseIntensity * f;
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        /// <summary>
        /// 火焰的亮度因子（`1-depth` ~ `1`）。
        /// ★ 三个不成整数比的快频 + 一层慢漂移；**确定性**（同一时刻永远同一个值）。
        /// </summary>
        private float Factor()
        {
            float t = _time;
            float hz = Mathf.Max(0.01f, _baseHz);

            // [-1,1]：火焰的三层抖动
            float n = 0.55f * Mathf.Sin(t * 6.1f * hz)
                    + 0.27f * Mathf.Sin(t * 13.7f * hz + 1.3f)
                    + 0.18f * Mathf.Sin(t * 27.3f * hz + 2.7f);

            // [0,1]：慢漂移，让"平均亮度"也在起伏（燃料不稳）
            float slow = 0.5f + 0.5f * Mathf.Sin(t * _driftHz * 6.2831853f + 0.9f);

            float k = 0.5f + 0.5f * n;                        // → [0,1]
            k = k * (0.6f + 0.4f * slow);                     // 慢漂移只压不抬

            return Mathf.Clamp01(1f - _depth * (1f - k));
        }
    }
}
