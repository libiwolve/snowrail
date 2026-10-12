// =============================================================================
//  IntroLightingDriver.cs —— 【开始界面】把光照曲线接到真实的灯上
//  归属：Scripts/Intro/（开机界面专属；与主沙盘的 TimeLightingDriver 互不影响）
//
//  它做三件事：
//    ① 读时刻（GameState 或面板手动值）→ IntroLightingProfile 算出"这一刻该什么样"
//    ② 乘上【场景权重】（室外光 ↔ 煤油灯，由相机离沙盘的距离推出）
//    ③ 把结果写进：窗光(Directional 的 intensity/颜色)、煤油灯(Point 的 intensity/颜色)、
//       RenderSettings 的环境光、以及雾
//
//  ★ 严格守住用户定的规矩（原话）：
//    「时间变得时候光确实要变，但是光源位置不能变啊，就是我只管intensity或者其它参数但是transform不变啊」
//    ⇒ 本组件**绝不修改任何灯的 transform**。位置与朝向由人在场景里摆。
//
//  ★ 为什么要"权重"：用户要的效果是
//    「正式进入游戏的时候我们还是会考虑室外光，只不过是权重比较小，
//      给人一种即在车厢里，但又感觉在沙盘上的错觉」
//    ⇒ 镜头飞向沙盘时，室外光**降权但不归零**（见 SceneryLightingBlend）。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Intro
{
    [DisallowMultipleComponent]
    [ExecuteAlways]     // 编辑模式下也要能看到效果（否则 Update 只在 Play 跑）
    public class IntroLightingDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  引用
        // ---------------------------------------------------------------------
        [Header("灯光引用")]
        [Tooltip("窗外阳光（Directional）。只改 intensity/颜色，不动 transform。")]
        [SerializeField] private Light _sunLight;

        [Tooltip("煤油灯（Point）。只改 intensity/颜色，不动 transform。")]
        [SerializeField] private Light _lampLight;

        [Header("室内光源（锅炉等，每条一个，阈值形态）")]
        [Tooltip("煤油灯之外的室内灯（锅炉火口等）。每条 = 灯引用 + 阈值(几点亮/灭) + 色温 + 比重。\n" +
                 "只在夜里/特定时段亮起；太阳/煤油灯仍走 IntroLightingProfile 的完整曲线，不受这里影响。")]
        [SerializeField] private List<IndoorLightSlot> _indoorLights = new List<IndoorLightSlot>();

        [Header("总强度（曲线的 0~1 值乘这个；调总亮度改这里，别改曲线）")]
        [SerializeField] private float _sunIntensityScale = 1.6f;
        [SerializeField] private float _lampIntensityScale = 3.2f;

        [Header("环境补光")]
        [Tooltip("勾上 = 本组件接管 URP 的环境光（RenderSettings）。")]
        [SerializeField] private bool _driveAmbient = true;

        [Tooltip("环境光权重的下限（灰盒可读性）：即使权重算得很低，也至少留这么多。")]
        [Range(0f, 1f)]
        [SerializeField] private float _ambientWeightFloor = 0.35f;

        // ---------------------------------------------------------------------
        //  ★ 天空（= 相机的背景色）
        //
        //  为什么要有这一条：相机的 `Clear Flags` 是 **Solid Color**（不是 Skybox），
        //  所以"地平线以上"看到的就是这个背景色。
        //  而它原来是**写死的深蓝黑** ⇒ **白天窗外也是黑的** ✗ —— 这是画面里最容易露怯的一处。
        //
        //  做法：**天空色 = 环境光色 × 亮度**，亮度随太阳起来而变。
        //  算式本身写在纯逻辑里（`IntroLightingProfile.SkyColor`）——
        //  这样"正午的天必须比深夜亮"能被机器守住，而不是只能靠肉眼看。
        //  本组件只负责把那个颜色**贴到相机上**。
        // ---------------------------------------------------------------------
        [Header("天空（相机背景色）")]
        [Tooltip("勾上 = 本组件接管相机的背景色，让它**跟着时间变**（白天亮、入夜沉下去）。\n" +
                 "关掉 = 背景色完全由你在相机上摆。\n" +
                 "⚠️ 只有相机 `Clear Flags = Solid Color` 时这个背景色才看得见。")]
        [SerializeField] private bool _driveCameraBackground = true;

        [Tooltip("用哪个相机。留空 = Camera.main。")]
        [SerializeField] private Camera _backgroundCamera;

        [Tooltip("天空比环境光色亮多少。\n" +
                 "1 = 大致等于环境光色本身；**1.6 大致是雪原上方那片灰白的天**。\n" +
                 "看着太暗就往上调，太亮就往下调 —— 这是最需要凭眼睛定的一个数。\n" +
                 "（正午的蓝通道会算到 1 以上、被夹住，属正常。）")]
        [SerializeField] private float _skyBrightness = IntroLightingProfile.SkyBrightness;

        [Tooltip("夜里天光还剩多少（0 = 纯黑，0.25 = 月色微光）。\n" +
                 "⚠️ 别照抄「环境光强度」：那个值是灰盒可读性下限、刻意不归零的，\n" +
                 "拿它当天光亮度会得到一个**深夜也不黑**的天。")]
        [Range(0f, 1f)]
        [SerializeField] private float _skyNightLevel = IntroLightingProfile.SkyNightLevel;

        // ---------------------------------------------------------------------
        //  时间来源（手动预览 / 跟随游戏时钟）
        // ---------------------------------------------------------------------
        [Header("时间")]
        [Tooltip("勾上 = 用下面的手动时刻（编辑模式里拖一拖就能看效果）。")]
        [SerializeField] private bool _manualHour = true;

        [Range(0f, 24f)]
        [SerializeField] private float _manualHourValue = 9f;

        [Tooltip("自动模式下额外的时间倍率（0 = 不动）。想看光在 Play 里快速走一圈就设 30 左右。")]
        [SerializeField] private float _autoPreviewSpeedUp = 0f;

        // ---------------------------------------------------------------------
        //  ★ 时间要不要驱动方向光的"旋转"（= 用旋转模拟太阳移动）
        //
        //  方向光（Directional Light）**只有方向、没有位置** —— 所以"太阳在天上移动"
        //  这件事本来就该只改它的 rotation，改 position 没有任何视觉效果。
        //  打开后：太阳会从一侧扫到另一侧，**地面/墙上的影子方向会跟着转**，
        //  还能看到影子变长变短（仰角在变）—— 这是最省事的"时间在走"的视觉线索。
        //  默认关闭，与"时间只改参数、不动 transform"保持一致；要太阳走路就勾上。
        // ---------------------------------------------------------------------
        [Header("★ 太阳移动（只转方向、不动位置）")]
        [Tooltip("勾上 = 时间按曲线改方向光的 rotation：太阳从早到晚扫过车厢，影子方向随时间翻转。\n" +
                 "关掉 = 方向光朝向完全由你在场景里摆，时间只改它的亮度与颜色。")]
        [SerializeField] private bool _moveSunRotationWithTime = false;

        // ---------------------------------------------------------------------
        //  场景权重（室外光 ↔ 煤油灯）
        // ---------------------------------------------------------------------
        [Header("场景权重（室外光 ↔ 煤油灯）")]
        [Tooltip("勾上 = 每帧按「相机到沙盘的距离」自动算权重；关掉 = 用手填的固定权重。")]
        [SerializeField] private bool _weightFromCamera = true;

        [Tooltip("沙盘台面中心（世界坐标）。相机到这里的距离决定权重。")]
        [SerializeField] private Vector3 _tableCenter = new Vector3(-0.48f, 0.78f, -0.25f);

        [Tooltip("用哪个相机的距离。留空则用 Camera.main。")]
        [SerializeField] private Camera _camera;

        [Tooltip("关掉自动权重时用这个固定值（0=全煤油灯，1=全室外光）。")]
        [Range(0f, 1f)]
        [SerializeField] private float _manualOutdoorWeight = 1f;

        [Tooltip("★「室外那一整套」的额外倍率（默认 1）。临时演出用：进山洞时压到 0.06，出洞回 1。\n" +
                 "乘在：太阳强度 × 环境光 × 相机背景天空 × 雾色 上 —— 这四样合起来才是画面里的「室外光」。\n" +
                 "★ 运行时只有 CavePassDriver 会写它（全工程唯一写者）。")]
        [SerializeField] private float _outdoorMultiplier = 1f;

        /// <summary>上一次真正写进灯光/环境的那一版倍率 —— 用来判「倍率变了没」（见 Update）。</summary>
        private float _appliedMultiplier = float.NaN;

        // ---------------------------------------------------------------------
        //  雾（默认关；要用就见下方参数）
        // ---------------------------------------------------------------------
        [Header("雾（默认关）")]
        [SerializeField] private bool _driveFog = false;

        [Tooltip("雾的「起点」（米）：比这更近的东西完全不受雾影响。\n" +
                 "★ 它决定「室内清不清楚」—— 车厢最长 7m，所以起点只要 ≥8，室内就一点雾都没有。")]
        [SerializeField] private float _fogStartDistance = 10f;

        [Tooltip("雾的「终点」（米）：到这里就完全变成雾色。★ **这个值越小 = 雾越浓。**\n" +
                 "★ 它是**量程上限**（浓度 0 时能看这么远）—— 窗外要摆 25~250m 的雪原风景，\n" +
                 "所以得给到 200 以上，否则浓度 0 的时候风景也被糊掉。\n" +
                 "真正「此刻能看多远」由**雾时刻表**决定，面板上有一行「当前可见距离」直接告诉你。")]
        [SerializeField] private float _fogEndDistance = 200f;

        [Range(0f, 1f)]
        [Tooltip("浓度上限（**乘在雾时刻表上**，压住整条曲线）。\n" +
                 "★ 想要「夜里能见度很低」，这个值**必须是 1.0** —— 否则夜里的浓度会被它压小。\n" +
                 "例：夜里浓度 0.92 × 这里 0.8 = 0.74 → 可见距离从 25m 变成 63m（就又不明显了）。")]
        [SerializeField] private float _maxFogAmount = 1f;

        [Tooltip("★ **雾色**额外倍率（1 = 默认）。\n" +
                 "雾色本身已经会**跟着天黑下去**（= 环境光色 × 天光亮度）；\n" +
                 "觉得夜里窗外还是发灰蓝就往 0.5~0.7 调 —— 这是让夜更黑的**总闸门**。\n" +
                 "⚠️ 它**同时影响白天**（白天雾色本来 = 环境光色），所以调低会连白天的远处一起压暗。")]
        [Range(0f, 1.5f)]
        [SerializeField] private float _fogColorScale = 1f;

        // ---------------------------------------------------------------------
        //  运行态 / 只读输出
        // ---------------------------------------------------------------------
        private float _currentHour = 9f;
        private IntroLightingState _lastState;
        private SceneryLightingWeights _lastWeights;

        public IntroLightingState CurrentState => _lastState;
        public SceneryLightingWeights CurrentWeights => _lastWeights;
        public float CurrentHour => _currentHour;

        public Light SunLight => _sunLight;
        public Light LampLight => _lampLight;

        // ---- 给编辑器面板 / 别的脚本用的公开接口 ----
        public bool ManualMode { get => _manualHour; set => _manualHour = value; }
        public float ManualHour { get => _manualHourValue; set => _manualHourValue = IntroLightingProfile.Wrap24(value); }
        public float SunIntensityScale { get => _sunIntensityScale; set => _sunIntensityScale = Mathf.Max(0f, value); }
        public float LampIntensityScale { get => _lampIntensityScale; set => _lampIntensityScale = Mathf.Max(0f, value); }

        /// <summary>
        /// ★ 是否让时间驱动【方向光的旋转】—— 即"用旋转模拟太阳移动"，影子方向会随时间转。
        /// 方向光只有方向没有位置，所以"太阳移动"本来就该只改 rotation、不该改 position。
        /// 默认关闭（与"时间只改参数、不动 transform"保持一致）；要太阳走路就把它勾上。
        /// </summary>
        public bool MoveSunRotationWithTime { get => _moveSunRotationWithTime; set => _moveSunRotationWithTime = value; }
        public bool DriveAmbient { get => _driveAmbient; set => _driveAmbient = value; }
        public bool DriveFog { get => _driveFog; set => _driveFog = value; }

        /// <summary>是否让时间驱动相机的背景色（"天空"）。见 `_driveCameraBackground` 上面的注释。</summary>
        public bool DriveCameraBackground { get => _driveCameraBackground; set => _driveCameraBackground = value; }

        /// <summary>天空相对环境光的亮度倍率（唯一需要凭眼睛定的数）。</summary>
        public float SkyBrightness { get => _skyBrightness; set => _skyBrightness = Mathf.Max(0f, value); }

        /// <summary>夜里剩余天光（0 = 纯黑）。</summary>
        public float SkyNightLevel { get => _skyNightLevel; set => _skyNightLevel = Mathf.Clamp01(value); }

        /// <summary>当前该用哪个相机当"天"（没指定就 Camera.main，可能为 null）。</summary>
        public Camera BackgroundCamera => _backgroundCamera != null ? _backgroundCamera : Camera.main;

        /// <summary>当前这一帧应该涂上去的天空色（面板用来显示色块/十六进制）。</summary>
        public RgbF CurrentSkyColor
        {
            get
            {
                RgbF s = IntroLightingProfile.SkyColor(_lastState, _skyBrightness, _skyNightLevel);
                float m = OutdoorMul;   // 面板显示的 = 真正写进相机背景的那个颜色
                return new RgbF(s.R * m, s.G * m, s.B * m);
            }
        }

        public bool WeightFromCamera { get => _weightFromCamera; set => _weightFromCamera = value; }
        public float ManualOutdoorWeight { get => _manualOutdoorWeight; set => _manualOutdoorWeight = Mathf.Clamp01(value); }
        public float OutdoorMultiplier { get => _outdoorMultiplier; set => _outdoorMultiplier = Mathf.Max(0f, value); }

        /// <summary>
        /// 环境光 / 相机背景天空 / 雾色 共用的那个倍率。
        /// ★ 太阳**不要**再用它 —— 太阳走的是 `w.Outdoor`，那个权重里已经含过它一次（再乘就平方了）。
        /// </summary>
        private float OutdoorMul => Mathf.Max(0f, _outdoorMultiplier);
        public float FogStartDistance { get => _fogStartDistance; set => _fogStartDistance = Mathf.Max(0.01f, value); }
        public float FogEndDistance { get => _fogEndDistance; set => _fogEndDistance = Mathf.Max(_fogStartDistance + 0.01f, value); }
        public float MaxFogAmount { get => _maxFogAmount; set => _maxFogAmount = Mathf.Clamp01(value); }
        public float FogColorScale { get => _fogColorScale; set => _fogColorScale = Mathf.Clamp(value, 0f, 1.5f); }

        /// <summary>此刻实际写进 `RenderSettings.fogColor` 的雾色（面板读数用，已含进山洞的倍率）。</summary>
        public RgbF CurrentFogColor
        {
            get
            {
                RgbF f = IntroLightingProfile.FogColor(_lastState, _skyBrightness, _skyNightLevel, _fogColorScale);
                float m = OutdoorMul;
                return new RgbF(f.R * m, f.G * m, f.B * m);
            }
        }

        /// <summary>
        /// ★ 此刻的**可见距离（米）** —— 就是实际写进 `RenderSettings.fogEndDistance` 的那个数。
        ///   面板拿它当读数：拖时间滑块时看它从「25 米（深夜）」变到「177 米（正午）」，
        ///   就知道"夜里能见度低"这件事到底有没有生效（用户 2026-09-23 提的正是这个）。
        /// </summary>
        public float CurrentVisibilityMeters =>
            IntroLightingProfile.FogEndDistanceAt(_currentHour, _fogStartDistance, _fogEndDistance, _maxFogAmount);

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _currentHour = _manualHour ? _manualHourValue : ReadGameHour();
            if (Application.isPlaying) GameEvents.TimeAdvanced += OnTimeAdvanced;
            ResolveLights();
            ApplyAll();
        }

        private void OnDisable()
        {
            GameEvents.TimeAdvanced -= OnTimeAdvanced;
        }

        private void OnValidate()
        {
            _manualHourValue = IntroLightingProfile.Wrap24(_manualHourValue);
            ApplyAll();
        }

        private void Update()
        {
            if (_manualHour)
            {
                bool hourChanged = Mathf.Abs(_currentHour - _manualHourValue) > 1e-4f;
                if (hourChanged) _currentHour = _manualHourValue;

                // ★★ 2026-10-10 修的真 bug（他报「山洞经过时完全没有压暗，甚至还能看到方向光」）：
                //   手动钉住时刻时小时**永远不变** ⇒ 以前这里直接 return，
                //   于是 OnEnable 之后再没有任何人调过 ApplyAll ⇒ `CavePassDriver` 写的
                //   `OutdoorMultiplier` 进了字段、却永远变不成灯光/环境 ⇒ 画面一个像素都不变。
                //   现在「那个倍率变了」也算一次变化，照样重算（每帧只是两次浮点比较的代价）。
                if (hourChanged || MultiplierDirty) ApplyAll();
                return;
            }

            _currentHour = ReadGameHour();
            ApplyAll();
        }

        /// <summary>进山洞那个倍率被外部改过了吗（第一次 `_appliedMultiplier` 是 NaN ⇒ 算改过）。</summary>
        private bool MultiplierDirty =>
            float.IsNaN(_appliedMultiplier) ||
            Mathf.Abs(_outdoorMultiplier - _appliedMultiplier) > 1e-4f;

        private void OnTimeAdvanced(int day, float hour)
        {
            if (_manualHour) return;
            _currentHour = hour;
            ApplyAll();
        }

        /// <summary>读游戏时钟；没有 GameManager 时退化为手动值（+可选的加速预览）。</summary>
        private float ReadGameHour()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.World != null)
                return gm.State.World.HourOfDay;

            if (_autoPreviewSpeedUp > 0f)
                return IntroLightingProfile.Wrap24(_manualHourValue + Time.time * _autoPreviewSpeedUp);
            return _manualHourValue;
        }

        // ---------------------------------------------------------------------
        //  引用自愈（灯被删掉时不至于静默失效）
        // ---------------------------------------------------------------------

        /// <summary>引用为空时按名字找回；找不到就补建一个（位置由场景决定，这里只给一个合理默认）。</summary>
        public void ResolveLights()
        {
            if (_sunLight == null) _sunLight = FindLightByName("SunLight");
            if (_lampLight == null) _lampLight = FindLightByName("LampLight");
        }

        private static Light FindLightByName(string keyword)
        {
            var all = Resources.FindObjectsOfTypeAll<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                var l = all[i];
                if (l == null) continue;
                if (!l.name.Contains(keyword)) continue;
                if ((l.hideFlags & HideFlags.NotEditable) != 0) continue;
                if (l.gameObject.scene.IsValid()) return l;
            }
            return null;
        }

        /// <summary>由装配脚本调用，接好两盏灯。</summary>
        public void BindLights(Light sun, Light lamp)
        {
            _sunLight = sun;
            _lampLight = lamp;
        }

        /// <summary>由装配脚本调用，记住沙盘台面中心。</summary>
        public void SetTableCenter(Vector3 center) => _tableCenter = center;

        // ---------------------------------------------------------------------
        //  求值 + 应用
        // ---------------------------------------------------------------------

        /// <summary>按当前时刻与权重重算并应用全部光照。</summary>
        public void ApplyAll()
        {
            if (_sunLight == null || _lampLight == null) ResolveLights();

            float h = IntroLightingProfile.Wrap24(_currentHour);
            var st = IntroLightingProfile.Evaluate(h);
            var w = EvaluateWeights();

            _lastState = st;
            _lastWeights = w;

            ApplySun(st, w);
            ApplyLamp(st, w);
            ApplyIndoorLights(w);
            if (_driveAmbient) ApplyAmbient(st, w);
            if (_driveFog) ApplyFog(st);
            else DisableFog();
            if (_driveCameraBackground) ApplySky(st);

            _appliedMultiplier = _outdoorMultiplier;

#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.SceneView.RepaintAll();
#endif
        }

        /// <summary>算当前权重。</summary>
        public SceneryLightingWeights EvaluateWeights()
        {
            if (!_weightFromCamera)
            {
                var fixedW = SceneryLightingBlend.Evaluate(
                    new SceneryViewInput { DistanceToTable = 0f, OutdoorMultiplier = 1f });
                // 固定模式：直接按手填的室外权重反推一个等效距离
                float d = Mathf.Lerp(SceneryLightingBlend.OutdoorNearDistance,
                                     SceneryLightingBlend.OutdoorFarDistance,
                                     Mathf.Clamp01(1f - _manualOutdoorWeight));
                return SceneryLightingBlend.Evaluate(
                    new SceneryViewInput { DistanceToTable = d, OutdoorMultiplier = _outdoorMultiplier });
            }

            var cam = _camera != null ? _camera : Camera.main;
            float dist = cam != null ? Vector3.Distance(cam.transform.position, _tableCenter) : 0f;
            return SceneryLightingBlend.Evaluate(
                new SceneryViewInput { DistanceToTable = dist, OutdoorMultiplier = _outdoorMultiplier });
        }

        /// <summary>
        /// 窗外阳光。
        /// ★ 方向光只有方向没有位置 ⇒ "太阳移动"就是改它的 **rotation**（position 改了也没视觉效果）。
        ///   `_moveSunRotationWithTime` 打开时按曲线转朝向（影子方向随时间翻转）；
        ///   关闭时朝向完全由你在场景里摆，这里只改亮度与颜色。
        /// </summary>
        private void ApplySun(IntroLightingState st, SceneryLightingWeights w)
        {
            if (_sunLight == null) return;

            _sunLight.type = LightType.Directional;
            _sunLight.intensity = st.SunIntensity * _sunIntensityScale * w.Outdoor;
            _sunLight.color = ToColor(st.SunColor);

            if (!_moveSunRotationWithTime) return;

            // 光"从哪来" = (SunDirX, SunDirY, SunDirZ)；Unity 方向光的 forward 是【光的行进方向】，故取反
            var fromDir = new Vector3(st.SunDirX, st.SunDirY, st.SunDirZ);
            if (fromDir.sqrMagnitude < 1e-8f) fromDir = Vector3.up;
            _sunLight.transform.rotation = Quaternion.LookRotation(-fromDir.normalized, Vector3.up);
        }

        /// <summary>煤油灯：只改 intensity 与颜色。**不动位置**。</summary>
        private void ApplyLamp(IntroLightingState st, SceneryLightingWeights w)
        {
            if (_lampLight == null) return;

            _lampLight.type = LightType.Point;
            _lampLight.intensity = st.LampIntensity * _lampIntensityScale * w.Lamp;
            _lampLight.color = ToColor(st.LampColor);
        }

        /// <summary>
        /// 额外的室内光源（锅炉等，见 IndoorLightSlot）。
        /// 每条强度 = 阈值(此刻亮不亮) × 总亮度 × 室内总权重(w.Lamp，随相机距离) × 比重。
        /// 只写 intensity/颜色，不碰 transform、不改灯的 type（类型由你在场景里定）。
        /// </summary>
        private void ApplyIndoorLights(SceneryLightingWeights w)
        {
            for (int i = 0; i < _indoorLights.Count; i++)
            {
                var slot = _indoorLights[i];
                if (slot == null || slot.light == null) continue;

                slot.light.intensity = slot.EvaluateIntensity(_currentHour) * slot.intensityScale * w.Lamp * slot.weight;
                slot.light.color = ToColor(LightingPalette.KelvinToRgb(slot.colorKelvin));
            }
        }

        private void ApplyAmbient(IntroLightingState st, SceneryLightingWeights w)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

            float weight = Mathf.Max(_ambientWeightFloor, w.Ambient);
            // ★ 2026-10-10：环境光也吃「进山洞」那个倍率。为什么必须加这一刀：
            //   开场把时刻钉在 21.6 点 ⇒ 那张时刻表里 19h~次日 8h 的 `SunIntensity` 恒为 0
            //   ⇒ 只压太阳等于什么都没压（这就是「完全没有压暗」的第二半原因）。
            float intensity = Mathf.Max(0.20f, st.AmbientIntensity) * weight * OutdoorMul;

            var c = ToColor(st.AmbientColor);
            c.a = 1f;   // 颜色必须不透明，否则会在 Inspector 里显示得很怪
            RenderSettings.ambientLight = c * intensity;
        }

        /// <summary>
        /// 雾：用「米」为单位的线性雾。
        ///
        /// ⚠️ 不要用密度 —— 指数雾的密度是悬崖（实测被写成过 5.06，
        ///    1 米外只剩 0.1% 可见度，整个画面糊成一片深蓝灰）。
        ///
        /// ★★ 2026-09-23 修了一个**两个错叠在一起**的 bug（用户报「为什么中午的雾最浓」）：
        ///   ① **符号反了**：线性雾里「看得见的距离」就是 `fogEndDistance`，
        ///      **end 越小 = 雾越浓**。原来写成 `Lerp(start, _fogEndDistance, amount)`，
        ///      amount 越大 → end 离 start 越远 → 雾**越薄**。正好反。
        ///   ② **形状错了**：amount 原来是 `1 − 环境光强度`（= "黑不黑"的代理量），
        ///      跟"雾该多浓"没关系；真正该表达的是"清晨辐射雾、中午晒散"。
        ///   ⇒ 两个错一叠，**正午反而雾最浓** —— 正是用户看到的现象。
        ///   现在：浓度由 `IntroLightingProfile.FogAmountAt(hour)` 单独给一张时刻表，
        ///         并且 end 的计算方向反过来。
        /// </summary>
        private void ApplyFog(IntroLightingState st)
        {
            RenderSettings.fog = true;
            // ★ 雾色 = 环境光色 × 天光亮度衰减（算式在纯逻辑 `IntroLightingProfile.FogColor`）。
            //   **别再写成 `ToColor(st.AmbientColor)`** —— 那样少了"强度/权重"这一层衰减，
            //   夜里雾色会比实际环境光亮 5.5 倍，窗外整片发灰蓝 = 用户报的"晚上不够黑"。
            // 雾色吃的是那张「时刻表」（不跟环境光一起变）⇒ 不在这里乘一刀，洞里会「亮蒙蒙」。
            RgbF fog = IntroLightingProfile.FogColor(st, _skyBrightness, _skyNightLevel, _fogColorScale);
            float fogMul = OutdoorMul;
            RenderSettings.fogColor = new Color(fog.R * fogMul, fog.G * fogMul, fog.B * fogMul, 1f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = Mathf.Max(0.01f, _fogStartDistance);

            // ★ 算式在纯逻辑里（`IntroLightingProfile.FogEndDistanceAt`）——
            //   "夜里能见度必须明显低于白天"这条不变量因此可以被自检守住了。
            RenderSettings.fogEndDistance = IntroLightingProfile.FogEndDistanceAt(
                st.Hour, _fogStartDistance, _fogEndDistance, _maxFogAmount);
        }

        /// <summary>不驱动雾时主动清掉场景里的残留雾设置。</summary>
        private static void DisableFog()
        {
            if (RenderSettings.fog) RenderSettings.fog = false;
        }

        /// <summary>
        /// 天空 = 相机的背景色，跟着时间走。
        ///
        /// 【为什么是「背景色」而不是「天空球」】
        ///   相机的 `Clear Flags` 现在是 **Solid Color**（不是 Skybox），
        ///   所以「地平线以上」看到的就是这个背景色。原来它是**写死的深蓝黑**，
        ///   ⇒ **大白天窗外也是黑的** —— 这是画面里最容易露怯的一处。
        ///
        ///   好处：零性能、立刻能看到时间在走；代价：天是**平的**，没有云也没有渐变。
        ///   要云/渐变/地平线光晕就得上天空球或天空盒，那是**另一件事**，别在这里混着做。
        ///
        /// 【配色逻辑】见 `IntroLightingProfile.SkyColor` 的注释（算式在那边，纯逻辑可断言）。
        ///   一句话：天空色 = 环境光色 × 亮度，亮度随 `SunIntensity`（太阳露头没有）走。
        ///   用环境光色的好处是**同源** —— 它同时也是雾色，
        ///   所以亮度接近 1 时天空会自然接上远处的雾，地平线不突兀。
        /// </summary>
        private void ApplySky(IntroLightingState st)
        {
            Camera cam = _backgroundCamera != null ? _backgroundCamera : Camera.main;
            if (cam == null) return;   // 场景里没相机就算了，别在这儿报错刷日志

            RgbF sky = IntroLightingProfile.SkyColor(st, _skyBrightness, _skyNightLevel);

            // 进山洞时「天」要跟着黑 —— 不然洞里往外看还是亮的（天空是 Solid Color，一黑就是整片黑）
            float m = OutdoorMul;
            var c = new Color(sky.R * m, sky.G * m, sky.B * m, 1f);
            cam.backgroundColor = c;

            // ⚠️ 故意**不动** `cam.clearFlags`：它本来就是 Solid Color。
            //    改成 Skybox 是另一条路（要给场景配天空盒材质），不是这里顺手能带的。
        }

        private static Color ToColor(RgbF c) => new Color(c.R, c.G, c.B, 1f);

        /// <summary>设成手动模式并跳到某个时刻（面板滑块用）。</summary>
        public void SetManualHour(float hour)
        {
            _manualHour = true;
            _manualHourValue = IntroLightingProfile.Wrap24(hour);
            _currentHour = _manualHourValue;
            ApplyAll();
        }

        /// <summary>切回跟随游戏时钟。</summary>
        public void UseGameClock()
        {
            _manualHour = false;
            _currentHour = ReadGameHour();
            ApplyAll();
        }
    }
}
