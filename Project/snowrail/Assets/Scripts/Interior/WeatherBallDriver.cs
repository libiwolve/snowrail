// =============================================================================
//  WeatherBallDriver.cs —— ★【桌面三件套 · ③ 天气球】
//  归属：Scripts/Interior/
//
//  它只管三件事，各自读一条数据源（★ 一句话口径：**形状读时间、颜色读天气**）：
//
//      GameManager
//        ├─ State.World.HourOfDay ──► ① 晶体：白天太阳 / 夜里月亮 + 球内升落
//        ├─ State.World.Weather  ──► ② 发光：晶体的自发光色（+ 可选的球内点光源）
//        └─ State.World.Weather  ──► ③ 粒子：球里那套粒子的发射速率与起始色
//
//  ⚠️ 不写任何游戏状态、不碰材质**资产**：只换 sharedMesh、只写渲染器/灯的**运行时**颜色。
//  ★ 玻璃球**绝不加发光** —— 用户原话：「如果玻璃发光的话，那就看不到里面了对吧，
//    所以玻璃不应该发光，要发光要不然就是交给里面的crystal或者就是0.1的point light」。
//    给球罩上一层亮膜，里面就什么都看不见了。
//
//  ---------------------------------------------------------------------------
//  ★ 2026-10-06 第三版（用户：「简化一下 weatherball driver 呗，太多功能留在一起我都晕了」）
//    **砍掉的**（都记在这，别再长回来）：
//      · 「按天气换帧」那条老路（8 格数组 + 取帧来源开关 + 空槽隐藏）—— 他选了按时间换，
//        于是那 8 格 + 模式开关全是死重量。
//        ★ 而且它害过人：他的手动天气停在 6（极光）、那一格是空的 ⇒ 「空槽隐藏」在编辑模式里
//          把 `weather_ball_crystal` 的 MeshFilter 清成了 None（他看着像"晶体不见了"）。
//      · 「玻璃也发光」那两栏（见上面那条红线）。
//      · 换帧的 0.35 秒沉降脉冲 —— 换班发生在**弧线最低点**：太阳从右边落下、月亮从左边升起，
//        本来就不在同一处，不会"原地跳"，那个脉冲是多余的。
//    **留下的**：① 晶体 7 栏 / ② 发光 7 栏 / ③ 粒子 2 栏，外加 6 栏手动预览。
//  ---------------------------------------------------------------------------
//
//  ★ 挂法（**不用新建任何物体** —— 用球里已有的子物体就行）
//    0) 本脚本挂在**天气球根物体**上；球里已经有 `weather_ball_crystal`（放太阳 / 月亮的那颗）。
//       ★ 只留这一个：它的 MeshFilter 里"装"的那张网格会被本脚本按时间换成太阳或月亮，
//         所以**别**再摆第二个水晶物体。如果之前拖进来 `weather_ball_crystal_b`…`_h` 那 7 个，
//         删掉它们（网格本体留在 Assets 里就够 —— 本脚本引用的是**网格**，不是物体）。
//    1) 【晶体】`MeshFilter` ← `weather_ball_crystal` 的 MeshFilter
//    2) 【晶体】太阳网格 / 月亮网格 ← 在 Project 里**展开** `WeatherBall.fbx`，
//       把 `weather_ball_crystal`（太阳）和 `weather_ball_crystal_h`（月亮）两张网格分别拖进来
//    3) 【晶体】太阳从几点起 / 月亮从几点起 ← 默认 6.5 / 18.5
//    4) 【发光】← `weather_ball_crystal` 的 **Mesh Renderer**（自发光打在晶体上）
//       ★ `weather_ball_glass` 的 Mesh Renderer **不要**拖进来（见上面那条红线）
//    5) 【粒子】← 球里那个 ParticleSystem
//    6) 验证：勾着「手动预览」，拖「手动时刻」滑杆 0 → 24 —— **编辑模式**就能看见
//       太阳从左边升起 → 正午到顶 → 18:30 从右边落下、月亮从左边升起。
//       发光颜色要进 Play 才看得见变化（自发光只在运行时写）。
// =============================================================================
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Interior
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public class WeatherBallDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  ① 晶体（按**时间**换）
        // ---------------------------------------------------------------------

        [Header("① 晶体：按时间换（白天太阳 / 夜里月亮）")]
        [Tooltip("球里那颗晶体（weather_ball_crystal）的 MeshFilter —— 本脚本换的就是它的 sharedMesh。")]
        [SerializeField] private MeshFilter _crystalFilter;

        [Tooltip("白天的太阳网格：**WeatherBallCrystal.fbx** 里的 weather_ball_sun（圆形晶体）。")]
        [SerializeField] private Mesh _sunMesh;

        [Tooltip("夜里的月亮网格：**WeatherBallCrystal.fbx** 里的 weather_ball_moon（新月形晶体）。\n" +
                 "★ 这两张都在**新**的 WeatherBallCrystal.fbx 里，不在老的 WeatherBall.fbx 里 —— 别拖错。")]
        [SerializeField] private Mesh _moonMesh;

        [Tooltip("太阳从几点开始当班（24 小时制，默认 6.5 = 6:30）。")]
        [SerializeField] private float _sunRiseHour = 6.5f;

        [Tooltip("月亮从几点开始当班（默认 18.5 = 18:30）。\n" +
                 "★ 想和车厢灯光的口径一致（8 点亮 / 18 点落）就把上面两个都改掉：8 和 18。")]
        [SerializeField] private float _moonRiseHour = 18.5f;

        [Tooltip("弧线的圆心 = **球心**（局部坐标，默认就是球心 0/0/0.005）。\n" +
                 "★ 故意做成手填的常量，而不是「读物体现在的位置」：那样驱动器一动，下次读到的圆心就跟着跑了\n" +
                 "（之前真栽过 —— 晶体被留在 (−0.0086, 0.0095, 0.005)，弧心就偏出去了）。")]
        [SerializeField] private Vector3 _arcCenterLocal = new Vector3(0f, 0f, 0.005f);

        [Tooltip("升落弧线的半径（米，局部坐标）。0 = 只在球心换形状、不动位置。\n" +
                 "★ 是**绕球心画一段圆弧**，不是上下平移：半径 + 晶体自身半径 ≲ 60 mm 就不会蹭玻璃\n" +
                 "（太阳 17 mm、新月 24 mm ⇒ 半径 30 mm 时最紧的月亮是 54 mm，留 9 mm 富余）。")]
        [SerializeField] private float _orbitRadius = 0.030f;

        [Tooltip("这段圆弧一共跨多少度（默认 160）。**填负数就反向**（太阳改成从右升、左边落）。\n" +
                 "★ 用 160 而不是 180：两端各留 10°，日出/日落时晶体正好停在玻璃球边缘里头一点。")]
        [SerializeField] private float _arcSpanDegrees = 160f;

        [Tooltip("绕过**哪根局部轴**画弧 —— 这是最容易搞错的一格，直接决定「升落」还是「横着绕」。\n" +
                 "★ 这颗晶体的父物体带 −90° 绕 X（01_家具 又叠了 +90° 绕 Y），合出来的映射是：\n" +
                 "  局部 Z = 世界上下、局部 Y = 世界左右、局部 X = 世界前后（画面法线）。\n" +
                 "  ⇒ 绕 **LocalX** 转才是在画面竖直平面里升落（★ 默认，就是对的这根）。\n" +
                 "★ 以后父物体的摆法要是变了，换一格重试即可，不用改代码。")]
        [SerializeField] private ArcAxis _arcAxis = ArcAxis.LocalX;

        /// <summary>晶体升落弧线绕的那根局部轴。</summary>
        public enum ArcAxis
        {
            LocalX = 0,
            LocalY = 1,
            LocalZ = 2,
        }

        // ---------------------------------------------------------------------
        //  ② 发光（按**天气**换色）
        //  ★ 这条路走过四轮：① 材质自发光 → ② 用户要 pointlight
        //    → ③ 用户：「还是自发光好，pointlight 太闪眼睛了，再次采用自发光试试呢」
        //    → ④ 用户否掉了「玻璃也发光」。
        //    结论 = 两个通道并存、各自可选（留空 = 那条不管）：晶体自发光 +（可选）球内点光源。
        // ---------------------------------------------------------------------

        [Header("② 发光：按天气换色（两栏都可以留空）")]
        [Tooltip("**晶体**的 Mesh Renderer —— 拖进来就按天气改它的自发光色。\n" +
                 "★ 只改运行时材质实例，工程里的 .mat 一个字节都不动；★ 只在 Play 里生效。")]
        [SerializeField] private Renderer _glowRenderer;

        [Tooltip("自发光倍率。URP 那个 Bloom 阈值是 0.9 —— 想泛光，峰值必须过 1；" +
                 "太刺眼往下拖（1.2 左右），觉得看不出往上加。")]
        [SerializeField] private float _glowGain = 2f;

        [Tooltip("球里那盏 Point Light（**可选**）。拖进来就按天气改它的颜色 —— 只写 color，" +
                 "强度 / 范围 / 阴影归你在灯上调。\n" +
                 "★ 强度建议 0.1 左右（用户试过更大的值，反馈「太闪眼睛」）；不用就留空。")]
        [SerializeField] private Light _glowLight;

        [Tooltip("8 种天气各自的发光色，按天气枚举顺序：0 晴朗 / 1 小雪 / 2 暴雪 / 3 暴风雪 / " +
                 "4 冰雹 / 5 冰雾 / 6 极光 / 7 月光夜。（极光那一格会被下面的三色循环接管。）")]
        [SerializeField] private Color[] _glowByWeather = new Color[8]
        {
            new Color(0.53f, 0.77f, 1.00f),
            new Color(0.30f, 0.55f, 0.90f),
            new Color(0.25f, 0.38f, 0.55f),
            new Color(0.24f, 0.35f, 0.50f),
            new Color(0.72f, 0.85f, 0.92f),
            new Color(0.45f, 0.52f, 0.58f),
            new Color(0.30f, 0.90f, 0.55f),
            new Color(0.75f, 0.83f, 1.00f),
        };

        [Tooltip("极光那一格：色相在下面三个颜色之间**来回走**（别的天气是固定的一个颜色）。")]
        [SerializeField] private bool _auroraCycle = true;

        [Tooltip("极光循环用的三个颜色（绿 → 青 → 紫）。")]
        [SerializeField] private Color[] _auroraColors = new Color[3]
        {
            new Color(0.30f, 0.90f, 0.55f),
            new Color(0.30f, 0.85f, 0.90f),
            new Color(0.60f, 0.40f, 0.95f),
        };

        [Tooltip("极光走完一个来回要几秒（默认 7）。")]
        [SerializeField] private float _auroraPeriodSeconds = 7f;

        // ---------------------------------------------------------------------
        //  ③ 球内粒子（按天气给速率）
        // ---------------------------------------------------------------------

        [Header("③ 球内粒子：按天气给发射速率 + 下落速度")]
        [Tooltip("球里那个 ParticleSystem（**可选**）。拖进来就按天气改它的**发射速率**、**下落速度（Velocity 的 Z）**和**起始色**；" +
                 "其余手感（寿命 / 大小 / x·y 方向的速度 / 形状 / 贴图）全归你在粒子面板上调。")]
        [SerializeField] private ParticleSystem _motes;

        [Tooltip("8 种天气各自的发射速率（个/秒，按天气枚举顺序）。0 = 那种天气球里不飘东西。")]
        [SerializeField] private float[] _moteRateByWeather = new float[8] { 0f, 8f, 28f, 45f, 18f, 5f, 4f, 3f };

        [Tooltip("8 种天气各自的下落速度 = 球内雪 **Velocity over Lifetime 的 Z**（米/秒，按天气枚举顺序）。\n" +
                 "★ 负数才是「往下落」：这个球整体绕 X 转了 −90°，所以**局部 Z = 世界上下**。\n" +
                 "★ 填的是**绝对值**（不是倍率）：小雪那格的 −0.004 就是你手调的原值 ⇒ 换上本脚本画面不变。\n" +
                 "★ 参考手感：寿命 2.5~3.5 秒 ⇒ 乘一下就是这个粒子一生能沉多少毫米（0.004 × 3 ≈ 12 mm）。\n" +
                 "★ 数组清空或填不满 8 格 = **完全不碰 Z**（保持你在粒子面板里填的值）。")]
        [SerializeField] private float[] _moteVelocityZByWeather = new float[8]
        {
            0.000f,    // 0 晴朗    （球里本来就不飘东西）
            -0.004f,   // 1 小雪    ★ 原值 = 基准档
            -0.010f,   // 2 暴雪
            -0.018f,   // 3 暴风雪
            -0.028f,   // 4 冰雹    （砸得最快）
            -0.002f,   // 5 冰雾    （几乎悬着）
            -0.003f,   // 6 极光夜
            -0.004f,   // 7 月光夜
        };

        /// <summary>天气是不是正被「手动预览」接管（勾了手动 = 不跟全局天气走）。面板拿它当读数。</summary>
        public bool IsWeatherManual => _manualWeather;

        /// <summary>当前天气写进球内粒子的下落速度（Velocity 的 Z，米/秒）。面板拿它当读数。</summary>
        public float CurrentMoteFallSpeed
        {
            get
            {
                int i = (int)CurrentWeather;
                if (_moteVelocityZByWeather == null || i < 0 || i >= _moteVelocityZByWeather.Length) return float.NaN;
                return _moteVelocityZByWeather[i];
            }
        }

        // ---------------------------------------------------------------------
        //  手动预览（不进 Play 也能试）
        // ---------------------------------------------------------------------

        [Header("手动预览（不看游戏状态，拖一拖就能试）")]
        [Tooltip("勾上 = 用下面的手动天气，不读 GameState。★ 正式接进游戏时记得取消勾选。")]
        [SerializeField] private bool _manualWeather = true;

        [SerializeField] private WeatherType _manualWeatherValue = WeatherType.LightSnow;

        [Tooltip("不勾手动、游戏状态又还没起来时的兜底天气。")]
        [SerializeField] private WeatherType _fallbackWeather = WeatherType.LightSnow;

        [Tooltip("勾上 = 用下面的手动时刻（编辑模式就能看太阳升落）。★ 同上，接游戏时取消勾选。")]
        [SerializeField] private bool _manualHour = true;

        [Range(0f, 24f)]
        [Tooltip("拖这个滑杆：0 → 24 走一整天。看 6.5 附近（日出）和 18.5 附近（换月亮）。")]
        [SerializeField] private float _manualHourValue = 8f;

        [Tooltip("不勾手动、游戏状态又还没起来时的兜底时刻（默认 8 点）。")]
        [SerializeField] private float _fallbackHour = 8f;

        // ---------------------------------------------------------------------
        //  运行时状态
        // ---------------------------------------------------------------------

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private WeatherType _weather;
        private float _hour;
        private bool _auroraActive;

        // ---------------------------------------------------------------------
        //  只读读数（面板 / 别的脚本用）
        // ---------------------------------------------------------------------

        /// <summary>当前生效的天气（手动值或游戏状态）。</summary>
        public WeatherType CurrentWeather => _manualWeather ? _manualWeatherValue : _weather;

        /// <summary>当前生效的时刻（0~24）。</summary>
        public float CurrentHour => _manualHour ? _manualHourValue : _hour;

        /// <summary>现在当班的是不是太阳。</summary>
        public bool IsSunUp => DeskInstrumentMath.IsSunUp(CurrentHour, _sunRiseHour, _moonRiseHour);

        /// <summary>现在该装哪张网格（没配就返回 null）。</summary>
        public Mesh CurrentMesh => IsSunUp ? _sunMesh : _moonMesh;

        /// <summary>当前写进材质（或灯）的自发光色。</summary>
        public Color CurrentGlow => _auroraActive ? AuroraColor() : GlowFor((int)CurrentWeather);

        // ---------------------------------------------------------------------
        //  事件接线：只在 Play 里订阅（编辑模式没有 GameManager），不轮询
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _weather = ReadGameWeather();
            _hour = ReadGameHour();
            Apply();

            if (Application.isPlaying)
            {
                GameEvents.TimeAdvanced += OnTimeAdvanced;
                GameEvents.WeatherChanged += OnWeatherChanged;
                GameEvents.WorldChanged += OnWorldChanged;
            }
        }

        private void OnDisable()
        {
            GameEvents.TimeAdvanced -= OnTimeAdvanced;
            GameEvents.WeatherChanged -= OnWeatherChanged;
            GameEvents.WorldChanged -= OnWorldChanged;
        }

        private void OnTimeAdvanced(int day, float hour)
        {
            _hour = hour;
            if (!_manualHour) Apply();
        }

        private void OnWeatherChanged(WeatherType weather)
        {
            _weather = weather;
            if (!_manualWeather) Apply();
        }

        private void OnWorldChanged(WorldState world)
        {
            if (world == null) return;
            _weather = world.Weather;
            if (!_manualWeather) Apply();
        }

#if UNITY_EDITOR
        private bool _deferredApplyQueued;

        private void OnValidate()
        {
            if (!isActiveAndEnabled || Application.isPlaying) return;

            // ★ 这里**绝不能**直接 Apply()：换网格（`_crystalFilter.sharedMesh = …`）内部会发
            //   SendMessage 通知，而 Unity 明令「OnValidate 期间不许 SendMessage」⇒ 每当面板重画
            //   就刷一屏 "SendMessage cannot be called during Awake, CheckConsistency, or OnValidate"，
            //   并且**那次赋值会被丢掉**（晶体的 Mesh 于是一直退回 None）——2026-10-06 用户在
            //   Console 里贴给我的就是这个。
            //   做法 = 把这次刷新推到编辑器下一次 tick 再执行：拖滑杆照样当场看得见，只晚一帧。
            if (!_deferredApplyQueued)
            {
                _deferredApplyQueued = true;
                UnityEditor.EditorApplication.delayCall += DeferredApply;
            }
        }

        /// <summary>延迟到编辑器下一次 tick 才真正 Apply（绕过 OnValidate 的 SendMessage 禁令）。</summary>
        private void DeferredApply()
        {
            _deferredApplyQueued = false;
            if (this == null || !isActiveAndEnabled) return;   // 延迟期间可能被删掉 / 被禁用
            Apply();
        }
#endif

        private void Update()
        {
            // 极光那一格的颜色一直在走（三角波）；别的天气只在换天气时写一次，不用每帧写。
            if (_auroraActive && Application.isPlaying) ApplyGlowColor(AuroraColor());
        }

        // ---------------------------------------------------------------------
        //  手动预览 / 交还游戏状态
        // ---------------------------------------------------------------------

        public void SetManualWeather(WeatherType weather)
        {
            _manualWeather = true;
            _manualWeatherValue = weather;
            Apply();
        }

        public void UseGameWeather()
        {
            _manualWeather = false;
            _weather = ReadGameWeather();
            Apply();
        }

        public void SetManualHour(float hour)
        {
            _manualHour = true;
            _manualHourValue = DeskInstrumentMath.Wrap24(hour);
            Apply();
        }

        public void UseGameHour()
        {
            _manualHour = false;
            _hour = ReadGameHour();
            Apply();
        }

        // ---------------------------------------------------------------------
        //  实现
        // ---------------------------------------------------------------------

        private void Apply()
        {
            ApplyCrystal();
            ApplyVisuals((int)CurrentWeather);
        }

        /// <summary>① 晶体：换网格 + 球内升落。**只读时间**。</summary>
        private void ApplyCrystal()
        {
            if (_crystalFilter == null) return;

            Mesh want = CurrentMesh;
            if (want == null)
            {
                // 两张网格都没配 ⇒ 当成"还没配"：不碰网格、位置也回球心。
                // ★ 这条很要紧：否则第一次挂上脚本时会把已经摆好的晶体清成 None（之前就栽在这）。
                _crystalFilter.transform.localPosition = _arcCenterLocal;
                return;
            }

            // 换网格：直接跟"现在装的是哪张"比，不额外记状态量。
            if (_crystalFilter.sharedMesh != want) _crystalFilter.sharedMesh = want;

            // 位置：晶体**沿一段圆弧绕球心转**（不是上下平移）。
            // ★ 轴必须是**局部 X**：这颗晶体的父物体带 −90° 绕 X（01_家具 又叠了 +90° 绕 Y），
            //   合出来的映射是 —— 局部 Z = 世界上下、局部 Y = 世界左右、局部 X = 世界前后（画面法线）。
            //   ⇒ 绕局部 X 转 = 在**画面竖直平面**里画弧（左升 → 到顶 → 右落）。
            //   ★ 之前写成「局部 Y 抬高 + 局部 X 横移」，结果变成在水平面里横着绕（用户当场看出来）。
            bool sunUp = IsSunUp;
            float rise = sunUp ? _sunRiseHour : _moonRiseHour;
            float set = sunUp ? _moonRiseHour : _sunRiseHour;
            float f = DeskInstrumentMath.ArcFraction(CurrentHour, rise, set);

            float half = _arcSpanDegrees * 0.5f * Mathf.Deg2Rad;   // 弧的一半（度 → 弧度）
            float ang = -half + (2f * half) * f;                   // f=0 起点，f=0.5 正上方，f=1 终点
            float c = Mathf.Cos(ang);
            float s = Mathf.Sin(ang);

            Vector3 offset;
            switch (_arcAxis)
            {
                case ArcAxis.LocalY:                               // 局部 Y = 世界左右 ⇒ 会变成绕竖轴
                    offset = new Vector3(c * _orbitRadius, -s * _orbitRadius, 0f);
                    break;
                case ArcAxis.LocalZ:                               // 局部 Z = 世界上下 ⇒ 水平面里绕圈
                    offset = new Vector3(c * _orbitRadius, 0f, -s * _orbitRadius);
                    break;
                default:                                           // ★ LocalX：画面竖直平面里升落
                    offset = new Vector3(0f, -s * _orbitRadius, c * _orbitRadius);
                    break;
            }
            _crystalFilter.transform.localPosition = _arcCenterLocal + offset;
        }

        /// <summary>② ③ 发光色 + 粒子。**只读天气**。</summary>
        private void ApplyVisuals(int weatherIndex)
        {
            _auroraActive = _auroraCycle && weatherIndex == (int)WeatherType.Aurora;
            Color glow = _auroraActive ? AuroraColor() : GlowFor(weatherIndex);

            ApplyGlowColor(glow);
            ApplyMotes(weatherIndex, glow);
        }

        private Color GlowFor(int weatherIndex)
        {
            if (_glowByWeather == null || weatherIndex < 0 || weatherIndex >= _glowByWeather.Length)
                return Color.white;
            return _glowByWeather[weatherIndex];
        }

        /// <summary>极光色：在 _auroraColors 之间来回插值（三角波 ⇒ 匀速飘，不是"呼吸"）。</summary>
        private Color AuroraColor()
        {
            var cs = _auroraColors;
            if (cs == null || cs.Length == 0) return GlowFor((int)WeatherType.Aurora);
            if (cs.Length == 1) return cs[0];

            float w = DeskInstrumentMath.TriangleWave(Time.time, _auroraPeriodSeconds);   // 0 → 1 → 0
            float f = w * (cs.Length - 1);
            int i = (int)f;
            if (i < 0) i = 0;
            if (i > cs.Length - 2) i = cs.Length - 2;
            float t = f - i;

            return new Color(
                DeskInstrumentMath.Lerp(cs[i].r, cs[i + 1].r, t),
                DeskInstrumentMath.Lerp(cs[i].g, cs[i + 1].g, t),
                DeskInstrumentMath.Lerp(cs[i].b, cs[i + 1].b, t),
                1f);
        }

        private void ApplyGlowColor(Color glow)
        {
            // ① 自发光：**只在 Play 里写运行时材质实例**（和火苗同一套纪律）——
            //    编辑模式写 renderer.material 会在场景里存下一份材质实例、把场景弄脏。
            //    ★ 只写给**晶体**那一栏；玻璃那一栏已经删了（见文件头那条红线）。
            if (Application.isPlaying) ApplyEmission(_glowRenderer, glow, _glowGain);

            // ② 点光源（可选）：灯是场景里的实体，写它不产生任何资产垃圾 ⇒ 编辑模式也写
            //    （好处：拖「手动天气」当场就能看见颜色。代价：场景会一直"未保存"，那是预期的）。
            if (_glowLight != null) _glowLight.color = glow;
        }

        private static void ApplyEmission(Renderer r, Color glow, float gain)
        {
            if (r == null) return;
            Material m = r.material;          // 运行时实例：工程里的 .mat 资产不会被改
            if (m == null || !m.HasProperty(EmissionId)) return;

            m.EnableKeyword("_EMISSION");
            m.SetColor(EmissionId, glow * gain);
        }

        private void ApplyMotes(int weatherIndex, Color glow)
        {
            if (_motes == null || !Application.isPlaying) return;

            float rate = 0f;
            if (_moteRateByWeather != null && weatherIndex >= 0 && weatherIndex < _moteRateByWeather.Length)
                rate = Mathf.Max(0f, _moteRateByWeather[weatherIndex]);

            var emission = _motes.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);   // ★ 用构造器：桩里没有隐式转换
            emission.enabled = rate > 0.0001f;

            // ★ 下落速度：只写 Velocity over Lifetime 的 **Z**（x / y 归你，一个字都不动）。
            //   球整体绕 X 转了 −90° ⇒ **局部 Z = 世界上下** ⇒ 负值 = 往下沉（正数会把雪往天上吹）。
            //   这块模块在场景里是 enabled、而且是**单个常量 −0.004**（不是随机区间）
            //   ⇒ 这里直接写绝对值，风格和上面 rate 一致（随机区间才需要走倍率）。
            //   两个守卫：数组填不满 8 格 / 模块没启用 ⇒ **什么都不写**（不替你打开模块）。
            if (_moteVelocityZByWeather != null
                && weatherIndex >= 0 && weatherIndex < _moteVelocityZByWeather.Length
                && _motes.velocityOverLifetime.enabled)
            {
                var velocity = _motes.velocityOverLifetime;
                velocity.z = new ParticleSystem.MinMaxCurve(_moteVelocityZByWeather[weatherIndex]);
            }

            var main = _motes.main;
            main.startColor = new ParticleSystem.MinMaxGradient(glow);

            if (rate > 0.0001f && !_motes.isPlaying) _motes.Play();
        }

        private WeatherType ReadGameWeather()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.World == null) return _fallbackWeather;
            return gm.State.World.Weather;
        }

        private float ReadGameHour()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.World == null) return _fallbackHour;
            return gm.State.World.HourOfDay;
        }
    }
}
