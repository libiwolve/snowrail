// =============================================================================
//  FlameFlicker.cs —— ★【开始界面】灯火闪烁（煤油灯 / 壁橱里的灯 / 锅炉火口…）
//  归属：Scripts/Intro/
//
//  用户 2026-09-23 原话：「**让煤油灯和壁橱里的光源一闪一闪的**」
//
//  ---------------------------------------------------------------------------
//  ★ 它只改两件事：① `Light.intensity`  ② 火苗物体的**自发光色**（可选）。
//    **绝不碰 transform、也不碰灯的颜色**。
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
//  ★★ 火苗同步（2026-10-05 加，煤油灯「方块 → 真灯」这一步要用）：
//     煤油灯现在有了一颗**独立的火苗小网格**（`LampFlame`，材质 `Lamp_Flame.mat`，
//     它自带 HDR 自发光）。火苗的自发光必须和灯的光**用同一个因子**跳 ——
//     否则"光在跳、火不跳"，一眼就看出是拼的（单一数据源）。
//     用法：选中挂了本脚本的灯（`LampLight(煤油灯)`）→ Inspector 的「火苗」字段
//           → 把 **`LampFlame` 物体的 Mesh Renderer** 拖进去。Play。
//     · **留空 = 只闪灯，完全等于老行为**，不影响锅炉那盏。
//     · 脚本改的是**运行时材质实例**（`renderer.material`），
//       **工程里的 `Lamp_Flame.mat` 资产一个字节都不会动**。
//  ---------------------------------------------------------------------------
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
        //  火苗（可选）
        // ---------------------------------------------------------------------
        [Header("火苗（可选）")]
        [Tooltip("把**火苗物体的 Mesh Renderer** 拖到这里（通常是 `LampFlame`）。\n" +
                 "留空 = 只闪灯，不闪火苗（完全等于老行为）。\n" +
                 "★ 填了之后：火苗的自发光用**同一个因子**跟着跳 —— 光和火永远同步。")]
        [SerializeField] private Renderer _flameRenderer;

        [Tooltip("火苗自发光跟着抖多少。\n" +
                 "1 = 和灯光**完全同步**（推荐，单一数据源）；\n" +
                 "1.3~1.8 = 火比光跳得更夸张（远看更明显）；0 = 火不抖。")]
        [Range(0f, 2f)]
        [SerializeField] private float _flameGain = 1f;

        // ---------------------------------------------------------------------
        //  火苗形状帧（可选）
        // ---------------------------------------------------------------------
        [Header("火苗形状帧（可选）")]
        [Tooltip("火苗网格所在的 Mesh Filter。\n" +
                 "留空时会自动从上面那个「火苗」Renderer 的同一个物体上取 —— 通常不用填。")]
        [SerializeField] private MeshFilter _flameMeshFilter;

        [Tooltip("火苗的形状，**按「由暗到亮」的顺序**拖进来。\n" +
                 "`LampFlame.fbx` 里一共 6 个：`lamp_flame`、`lamp_flame_b` … `lamp_flame_f`。\n" +
                 "留空 / 只填 1 个 = 形状不动（老行为，只有亮度在闪）。\n" +
                 "★ 填 2 个以上：**同一个抖动因子**决定现在用哪一帧 ——「火最亮」的那一刻必然配\n" +
                 "「最大的那一帧」，所以光和火永远对得上（不会出现火在跳、光不跳）。\n" +
                 "想改某个形状出现得更久：把它在数组里重复填一次即可（不用改代码）。")]
        [SerializeField] private Mesh[] _flameShapes;

        [Tooltip("形状摆动幅度。\n" +
                 "1 = 用满整个数组（有几帧就摆几档，推荐）；\n" +
                 "0.5 左右 = 只在中间几帧之间晃（更含蓄）；\n" +
                 "0 = 永远停在最中间那一帧（等于不用形状帧）。")]
        [Range(0f, 1f)]
        [SerializeField] private float _shapeSpread = 1f;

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

        /// <summary>当前用的是第几帧形状（-1 = 没有形状帧 / 还没选过）。</summary>
        private int _shapeIndex = -1;

        /// <summary>运行时材质实例（★ 只动它，绝不动工程里的材质资产）。</summary>
        private Material _flameMat;

        /// <summary>你在材质里填的那颗 `_EmissionColor`（HDR 强度都含在里面）。</summary>
        private Color _flameBase = Color.black;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // ---------------------------------------------------------------------
        //  对外
        // ---------------------------------------------------------------------

        public bool IsPlaying { get => _playing; set => _playing = value; }
        public float TimeScale { get => _timeScale; set => _timeScale = Mathf.Max(0f, value); }

        // ★ 给「灯火闪烁面板」用的读写口（面板要在编辑模式下调这三个数）
        public float Depth { get => _depth; set => _depth = Mathf.Clamp01(value); }
        public float BaseHz { get => _baseHz; set => _baseHz = Mathf.Max(0.01f, value); }
        public float DriftHz { get => _driftHz; set => _driftHz = Mathf.Max(0f, value); }

        // ★ 火苗（面板显示 / 联调用）
        public Renderer FlameRenderer { get => _flameRenderer; set { _flameRenderer = value; CacheFlame(); } }
        public float FlameGain { get => _flameGain; set => _flameGain = Mathf.Max(0f, value); }

        // ★ 火苗形状帧（面板显示 / 联调用）
        public MeshFilter FlameMeshFilter { get => _flameMeshFilter; set { _flameMeshFilter = value; CacheShapes(); } }
        public int ShapeCount => (_flameShapes != null) ? _flameShapes.Length : 0;
        public int ShapeIndex => _shapeIndex;
        public float ShapeSpread { get => _shapeSpread; set => _shapeSpread = Mathf.Clamp01(value); }

        /// <summary>给「灯火闪烁面板」的自动填充用：一次性把 6 帧塞进来。</summary>
        public void SetFlameShapes(Mesh[] shapes)
        {
            _flameShapes = shapes;
            _shapeIndex = -1;
        }

        /// <summary>真的有形状帧可换吗（少于 2 帧等于没有）。</summary>
        public bool HasShapes => _flameMeshFilter != null && _flameShapes != null && _flameShapes.Length > 1;

        /// <summary>上一次乘上去的因子（面板用来显示"现在闪到多亮"）。</summary>
        public float CurrentFactor => _lastFactor;

        /// <summary>挂在哪盏灯上（面板显示用）。</summary>
        public Light TargetLight => _light;

        /// <summary>一行摘要（挂上之后想确认它在不在跑，看这个）。</summary>
        public string OneLine()
            => $"{(Application.isPlaying ? "" : "（非 Play 模式，不会闪）")}" +
               $"闪 {(_playing ? "开" : "关")} / 最暗到 {(1f - _depth) * 100f:0}% / 主频 {_baseHz:0.##} × / 漂移 {_driftHz:0.##}Hz" +
               (_flameRenderer != null ? $" / 火苗 {_flameRenderer.name} ×{_flameGain:0.##}" : " / 火苗：未指定") +
               (ShapeCount > 1
                    ? $" / 形状 {ShapeCount} 帧 · 现在第 {Mathf.Max(_shapeIndex, 0) + 1} 帧"
                    : " / 形状：未用");

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _light = GetComponent<Light>();
            _lastFactor = 1f;
            _time = 0f;
            CacheFlame();
            CacheShapes();

            if (_light == null && _flameRenderer == null)
                Debug.LogWarning($"「{name}」上挂了 FlameFlicker，但这个物体上没有 Light 组件，也没指定火苗。", this);
        }

        /// <summary>
        /// ★ 用 `LateUpdate`：让它一定在 `IntroLightingDriver.Update()` **之后**跑。
        ///   （即使顺序反了，"除以上一帧因子"的算法也能给出正确结果 —— 这只是额外保险。）
        /// </summary>
        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!_playing) return;
            if (_light == null && _flameMat == null && !HasShapes) return;

            _time += Time.deltaTime * Mathf.Max(0f, _timeScale);
            Apply();
        }

        /// <summary>按当前时刻算一个因子，写进 intensity 与火苗自发光。</summary>
        private void Apply()
        {
            float f = Factor();

            // ① 灯：先除回上一帧的因子 ⇒ 拿回基准值（别人这一帧写的就是它），再乘这一帧的因子
            if (_light != null)
            {
                float baseIntensity = _lastFactor > 1e-4f ? _light.intensity / _lastFactor : _light.intensity;
                _light.intensity = baseIntensity * f;
            }

            // ② 火苗：**同一个因子**（单一数据源 —— 光和火必须同步）
            //    `_flameBase` 是材质里那颗 HDR 自发光色，这里只乘一个系数，不改色相。
            if (_flameMat != null)
            {
                float g = 1f + (f - 1f) * Mathf.Max(0f, _flameGain);   // gain 0 = 不抖；1 = 与灯同步
                _flameMat.SetColor(EmissionColorId, _flameBase * g);
            }

            // ③ 火苗形状帧：**还是同一个因子**（单一数据源）
            //    ★ 用 `sharedMesh` 换网格：不实例化材质、不产生 GC，也不动工程里的资产。
            //    ★ 只在"帧变了"的时候赋值 —— 每帧无脑赋值会让运行时白白 work。
            if (HasShapes)
            {
                int idx = ShapeIndexFor(f);
                if (idx != _shapeIndex)
                {
                    _shapeIndex = idx;
                    _flameMeshFilter.sharedMesh = _flameShapes[idx];
                }
            }

            _lastFactor = f;
        }

        // ---------------------------------------------------------------------
        //  火苗
        // ---------------------------------------------------------------------

        /// <summary>
        /// 抓住火苗的**运行时材质实例**和它的基准自发光色（只在需要时做一次）。
        /// ⚠️ 用 `renderer.material` 而不是 `.sharedMaterial` —— 后者会改到工程里的材质资产。
        /// </summary>
        private void CacheFlame()
        {
            _flameMat = null;
            _flameBase = Color.black;

            if (_flameRenderer == null) return;

            _flameMat = _flameRenderer.material;
            if (_flameMat == null) return;

            if (!_flameMat.HasProperty(EmissionColorId))
            {
                Debug.LogWarning($"「{_flameRenderer.name}」的材质（{_flameMat.shader.name}）没有 `_EmissionColor`，" +
                                 "火苗不会跟着闪。换成 URP/Lit 并勾上 Emission 的材质（`Lamp_Flame.mat` 就是）。", this);
                _flameMat = null;
                return;
            }

            // 材质资产里已经勾了 Emission 的话这句是空操作；万一没勾，这里补上，免得"设了颜色却不发光"
            _flameMat.EnableKeyword("_EMISSION");

            _flameBase = _flameMat.GetColor(EmissionColorId);
            if (_flameBase.maxColorComponent <= 0.001f)
                Debug.LogWarning($"「{_flameRenderer.name}」的 `_EmissionColor` 是黑的 ⇒ 火苗不会亮。" +
                                 "请在材质里把 Emission 勾上并给个暖光色（`Lamp_Flame.mat` 已经是）。", this);
        }

        /// <summary>
        /// 抓住火苗网格（只在需要时做一次）。
        /// ★ 通常 Mesh Filter 就在「火苗 Renderer」的同一个物体上，所以留空能自动找到。
        /// </summary>
        private void CacheShapes()
        {
            if (_flameMeshFilter == null && _flameRenderer != null)
                _flameMeshFilter = _flameRenderer.GetComponent<MeshFilter>();

            _shapeIndex = -1;      // 下次 Apply 时重新选帧（换了数组/换了物体都要重选）
        }

        // ---------------------------------------------------------------------
        //  求值
        // ---------------------------------------------------------------------

        /// <summary>
        /// 把亮度因子映射成「用第几帧形状」。
        ///   ① 因子范围是 [`1-depth`, 1]，先归一化成 [0,1]（0 = 最暗、1 = 最亮）；
        ///   ② 再按 `_shapeSpread` 往中间收（1 = 用满整个数组、0 = 永远中间那一帧）；
        ///   ③ 切档取整。
        /// ★ **确定性**：同一时刻永远同一帧 ⇒ 可复现、截图可对稿（和亮度用的是同一条规矩）。
        /// </summary>
        private int ShapeIndexFor(float f)
        {
            int n = _flameShapes.Length;
            float span = Mathf.Max(1e-4f, _depth);
            float t = Mathf.Clamp01((f - (1f - span)) / span);
            t = 0.5f + (t - 0.5f) * Mathf.Clamp01(_shapeSpread);
            return Mathf.Clamp(Mathf.FloorToInt(t * n), 0, n - 1);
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
