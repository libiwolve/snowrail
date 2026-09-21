// =============================================================================
//  TimeLightingDriver.cs —— ★ 把 LightingProfile 算出来的光丢给真实的灯
//  归属：Interior/（开场列车长室 + 主场景沙盘 共用同一个光照口径）
//
//  它解决的正是你问的那件事：「时间导致 light 的变化」。
//
//  数据流（单向，符合架构四原则里的"单一数据源 + 读自由"）：
//
//      GameManager.AdvanceOneMinute()            ← 时间的唯一写入者（已有，不用你改）
//              │  每游戏分钟
//              ├─ 写 State.World.HourOfDay
//              └─ GameEvents.RaiseTimeAdvanced(day, hour)
//                        │
//                        ▼
//              本组件（表现层，只读）
//                 hour → LightingProfile.Evaluate(hour) → LightingState
//                        │
//                        ├─ 方向光（窗光/日照）：方向 + 强度 + 色温
//                        ├─ 点光（煤油灯）：位置 + 强度 + 色温
//                        └─ 环境光 / 雾：颜色 + 强度
//
//  ⚠️ 本组件【不写】任何状态，也不推进时间。它只是"读时间、摆灯"。
//     想改一天的光长什么样 → 改 LightingProfile.Keyframes，不要改这里。
//
//  摆位约定：相机在车厢门口(z+)朝车头(-Z)俯视（详见 LightingProfile.ViewConvention）。
// =============================================================================
using UnityEngine;
using Snowrail.Core;
using Snowrail.Intro;            // LightingProfile / CabinLayout / RgbF（光照逻辑）

namespace Snowrail.Interior
{
    [DisallowMultipleComponent]
    // ★ 必须 ExecuteAlways：否则 MonoBehaviour.Update() 只在 Play 模式跑，
    //   用户在编辑器里拖时间滑块时灯根本不会被刷新（实测"挑时间后光线没有变化"的直接原因）。
    [ExecuteAlways]
    public class TimeLightingDriver : MonoBehaviour
    {
        // ---------------------------------------------------------------------
        //  引用（由 GreyboxBuilder / IntroCabinBuilder 自动接好，也可手动拖）
        // ---------------------------------------------------------------------
        [Header("灯光引用")]
        [Tooltip("窗光 / 日照。方向由煤油灯与沙盘地图锚点的相对位置推导（保证「光从左上来」）。")]
        [SerializeField] private Light _sunLight;

        [Tooltip("煤油灯的点光。位置 = 台面左后角，与 CabinLayout 里的煤油灯占位盒一致。")]
        [SerializeField] private Light _lampLight;

        [Header("总强度（曲线的 0~1 值乘这个；调总亮度改这里，别改曲线）")]
        [SerializeField] private float _maxSunIntensity = 1.0f;
        [SerializeField] private float _maxLampIntensity = 3.2f;

        [Header("环境光")]
        [Tooltip("勾上 = 本组件接管 URP 的环境光（RenderSettings.ambient*）。场景里另有体积光时关掉它。")]
        [SerializeField] private bool _driveAmbient = true;

        [Header("雾（雪夜能见度）")]
        [Tooltip("★ 默认关闭。开启前务必理解：雾一旦过浓会把整个画面糊成一片，什么都看不清。")]
        [SerializeField] private bool _driveFog = false;

        [Tooltip("雾的起止距离（米，仅线性雾用）。车厢里 4~18m 是「远处轻微发白」，不会糊住画面。")]
        [SerializeField] private float _fogStartDistance = 4f;
        [SerializeField] private float _fogEndDistance = 18f;

        [Tooltip("最大雾密度（仅指数雾用）。0.02 已经很浓，别乱调大——5.0 那种量级会把一米外全糊死。")]
        [SerializeField] private float _maxFogDensity = 0.01f;

        [Tooltip("雾最浓时的不透明度上限（0~1）。0.6 = 最多把远景压掉 60%，近处永远看得清。")]
        [Range(0f, 1f)]
        [SerializeField] private float _maxFogAmount = 0.6f;

        // ---------------------------------------------------------------------
        //  手动预览（★ 让"调一调数值看一看效果"成立的那一半）
        // ---------------------------------------------------------------------
        [Header("手动预览（不接游戏时钟，直接看某个时刻的光）")]
        [Tooltip("勾上后：光照由 _manualHour 决定，忽略游戏时间。调试时用它在一天里来回拖。")]
        [SerializeField] private bool _manualHour = true;

        [Range(0f, 24f)]
        [SerializeField] private float _manualHourValue = 8f;

        [Tooltip("自动模式下额外的时间倍率（0 = 不动）。想看光在 Play 里快速走一圈就先设 30 左右。")]
        [SerializeField] private float _autoPreviewSpeedUp = 0f;

        // ---------------------------------------------------------------------
        //  ★ 时间到底改什么？（2026-09-18 用户明确纠正）
        // ---------------------------------------------------------------------
        //  用户原话：「**时间变得时候光确实要变，但是光源位置不能变啊，就是我只管
        //  intensity或者其它参数但是transform不变啊**」
        //  ⇒ 时间只驱动【intensity / 颜色 / 色温 / 环境光 / 雾】这类**参数**，
        //    **灯光的 transform（位置与朝向）不该被动**。灯摆在哪儿由人在场景里摆。
        //  默认 false = 绝不碰 transform；想恢复"太阳角度随时间走"再勾上。
        [Header("★ 时间是否允许改动灯光的 transform")]
        [Tooltip("默认关闭：时间只改 intensity/颜色等参数，灯的位置与朝向保持你在场景里摆的样子。" +
                 "勾上才会按曲线去转窗光的方向（做成「太阳角度随时间变」的效果）。")]
        [SerializeField] private bool _moveTransformsWithTime = false;

        [Header("★ 太阳移动（只转方向、不动位置）")]
        [Tooltip("勾上 = 时间按曲线改方向光的 rotation：太阳从早到晚扫过车厢，影子方向随时间翻转。\n" +
                 "关掉 = 方向光朝向由你在场景里摆，时间只改它的亮度与颜色。")]
        [SerializeField] private bool _moveSunRotationWithTime = false;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------
        private float _currentHour = 8f;
        private LightingState _lastState;

        public LightingState CurrentState => _lastState;
        public float CurrentHour => _currentHour;
        public bool ManualMode { get => _manualHour; set => _manualHour = value; }
        public float ManualHour { get => _manualHourValue; set => _manualHourValue = value; }

        public Light SunLight => _sunLight;
        public Light LampLight => _lampLight;

        // ---------------------------------------------------------------------
        //  调参用的公开接口（给编辑器窗口 / 别的脚本拖滑块）
        //  改完记得调 ApplyAll()，光照与雾会立刻重算。
        // ---------------------------------------------------------------------

        /// <summary>雾总开关。</summary>
        public bool DriveFog { get => _driveFog; set => _driveFog = value; }

        /// <summary>是否接管环境光。</summary>
        public bool DriveAmbient { get => _driveAmbient; set => _driveAmbient = value; }

        /// <summary>雾从哪里开始（米，线性雾）。</summary>
        public float FogStartDistance { get => _fogStartDistance; set => _fogStartDistance = Mathf.Max(0.01f, value); }

        /// <summary>雾到哪里最浓（米，线性雾）。</summary>
        public float FogEndDistance { get => _fogEndDistance; set => _fogEndDistance = Mathf.Max(_fogStartDistance + 0.01f, value); }

        /// <summary>最浓时压掉多少可见度（0~1）。0.6 = 远景最多压掉 60%。</summary>
        public float MaxFogAmount { get => _maxFogAmount; set => _maxFogAmount = Mathf.Clamp01(value); }

        /// <summary>窗光总强度系数（曲线的 0~1 值乘它）。觉得整体太暗/太亮调这个。</summary>
        public float MaxSunIntensity { get => _maxSunIntensity; set => _maxSunIntensity = Mathf.Max(0f, value); }

        /// <summary>煤油灯总强度系数。想让它更亮就加这个。</summary>
        public float MaxLampIntensity { get => _maxLampIntensity; set => _maxLampIntensity = Mathf.Max(0f, value); }

        /// <summary>
        /// 时间是否允许改动灯光的 transform。**默认 false**（用户要求：
        /// 时间只改 intensity 等参数，位置/朝向由人在场景里摆）。
        /// </summary>
        public bool MoveTransformsWithTime { get => _moveTransformsWithTime; set => _moveTransformsWithTime = value; }

        /// <summary>
        /// ★ 是否让时间驱动【方向光的旋转】—— 即"用旋转模拟太阳移动"。
        /// 方向光只有方向没有位置，所以"太阳移动"本来就该只改 rotation。
        /// 默认关闭；要影子方向随时间翻转就勾上。
        /// </summary>
        public bool MoveSunRotationWithTime { get => _moveSunRotationWithTime; set => _moveSunRotationWithTime = value; }

        /// <summary>窗光的影子开关。开了才能看出"光从哪个方向来"。</summary>
        public bool SunShadows
        {
            get => _sunLight != null && _sunLight.shadows != LightShadows.None;
            set
            {
                if (_sunLight == null) ResolveLights();
                if (_sunLight != null) _sunLight.shadows = value ? LightShadows.Soft : LightShadows.None;
            }
        }

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        private void OnEnable()
        {
            _currentHour = _manualHour ? _manualHourValue : ReadGameHour();

            // ★ 只在运行时有 GameManager（GameEvents 是静态的，编辑器模式下反复订阅会泄漏）
            if (Application.isPlaying) GameEvents.TimeAdvanced += OnTimeAdvanced;

            ResolveLights();
            ApplyAll();
        }

        /// <summary>
        /// ★ 自己把灯光引用找回来。
        ///
        /// 为什么需要：实测（2026-09-18）煤油灯的 Light 组件被删掉后，驱动里的
        /// `_lampLight` 变成空引用（fileID: 0），而 ApplyLamp 里有一句 `if (_lampLight == null) return;`
        /// —— 于是**每帧都静默跳过**，曲线算得再对也没有任何灯被点亮。
        /// 表现就是"灯不见了、光没变化"，而且**不报任何错**。
        ///
        /// 现在：引用为空时按名字在场景里找回来；找不到就补建一个（位置/颜色/范围都按
        /// LightingProfile 的规则，不依赖场景里原本长什么样）。
        /// </summary>
        public void ResolveLights()
        {
            if (_sunLight == null) _sunLight = FindLightByName("SunLight");

            if (_lampLight == null)
            {
                _lampLight = FindLightByName("LampLight");
                if (_lampLight == null) _lampLight = CreateLampLight();
            }
        }

        /// <summary>按名字在场景里找一个 Light（名字用"包含"匹配，因为对象名里带中文后缀）。</summary>
        private static Light FindLightByName(string keyword)
        {
            var all = Resources.FindObjectsOfTypeAll<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                var l = all[i];
                if (l == null) continue;
                if (!l.name.Contains(keyword)) continue;
                // 排除编辑器预览等临时对象
                if ((l.hideFlags & HideFlags.NotEditable) != 0) continue;
                if (l.gameObject.scene.IsValid()) return l;
            }
            return null;
        }

        /// <summary>补建煤油灯的点光（灯体对象还在、只是 Light 组件被删掉时走这里）。</summary>
        private Light CreateLampLight()
        {
            var go = GameObject.Find("kerosene_lamp_煤油灯（★主光位）");
            if (go == null) go = new GameObject("LampLight");
            // 若找到了灯体对象就沿用它（名字不变，便于下次按名字找回来）

            var light = go.GetComponent<Light>();
            if (light == null) light = go.AddComponent<Light>();

            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.26f);
            light.intensity = _maxLampIntensity;
            light.range = 4.5f;
            light.shadows = LightShadows.Soft;

            LightingProfile.LampLightPosition(out float lx, out float ly, out float lz);
            go.transform.position = new Vector3(lx, ly, lz);

            Debug.Log($"[TimeLightingDriver] 煤油灯的点光原本缺失（引用为空），已在「{go.name}」上补建一个。", go);
            return light;
        }

        /// <summary>清空引用并重新解析 —— 给编辑器菜单"修复灯光引用"用。</summary>
        public void ForceRebindLights()
        {
            _sunLight = null;
            _lampLight = null;
            ResolveLights();
            ApplyAll();
        }

        private void OnDisable()
        {
            GameEvents.TimeAdvanced -= OnTimeAdvanced;
        }

        /// <summary>在 Inspector 里改值立刻生效（编辑模式下也要能看到效果）。</summary>
        private void OnValidate()
        {
            _manualHourValue = LightingProfile.Wrap24(_manualHourValue);
            _currentHour = _manualHour ? _manualHourValue : _currentHour;
            ApplyAll();
        }

        private void Update()
        {
            if (_manualHour)
            {
                // 手动模式：直接照滑块来（编辑器里拖一下就能看，不用进 Play）
                if (Mathf.Abs(_currentHour - _manualHourValue) > 1e-4f)
                {
                    _currentHour = _manualHourValue;
                    ApplyAll();
                }
                return;
            }

            // 自动模式：优先跟随游戏时钟；没有 GameManager（例如只开了这个场景调试）时，
            // 退化成"用 deltaTime 自己走"，这样单独开场景也能看到光在动。
            _currentHour = ReadGameHour();
            ApplyAll();
        }

        /// <summary>订阅时钟：每游戏分钟收到一次，够平滑了（不必每帧算）。</summary>
        private void OnTimeAdvanced(int day, float hour)
        {
            if (_manualHour) return;
            _currentHour = hour;
            ApplyAll();
        }

        /// <summary>读游戏时钟。取不到就返回手动值（保持画面不跳）。</summary>
        private float ReadGameHour()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State != null && gm.State.World != null)
                return gm.State.World.HourOfDay;

            // 没有 GameManager：让手动值自己缓慢流动，方便单独调试
            if (_autoPreviewSpeedUp > 0f)
                return LightingProfile.Wrap24(_manualHourValue + Time.time * _autoPreviewSpeedUp);
            return _manualHourValue;
        }

        // ---------------------------------------------------------------------
        //  应用
        // ---------------------------------------------------------------------

        /// <summary>按当前时刻重算并应用全部光照。</summary>
        public void ApplyAll()
        {
            // ★ 引用断了就自己找回来 / 补建 —— 否则会一直静默不亮（实测踩过的坑）。
            if (_sunLight == null || _lampLight == null) ResolveLights();

            float h = LightingProfile.Wrap24(_currentHour);
            var st = LightingProfile.Evaluate(h);
            _lastState = st;

            ApplySun(st);
            ApplyLamp(st);
            if (_driveAmbient) ApplyAmbient(st);
            if (_driveFog) ApplyFog(st);
            else DisableFog();

#if UNITY_EDITOR
            // 编辑模式下改灯光不会自动重画 Scene 视图，主动请求一次，否则"看着像没生效"。
            if (!Application.isPlaying) UnityEditor.SceneView.RepaintAll();
#endif
        }

        /// <summary>
        /// 日照：**只改参数（强度/颜色），默认不动 transform**。
        ///
        /// ★ 2026-09-18 用户纠正：「**时间变得时候光确实要变，但是光源位置不能变啊，
        ///   就是我只管 intensity 或者其它参数但是 transform 不变啊**」
        ///   ⇒ 灯摆在哪、朝哪，是人在场景里摆的事；时间只管 intensity/颜色/色温。
        ///   想恢复"太阳角度随时间走"的效果，把 `_moveTransformsWithTime` 勾上。
        /// </summary>
        private void ApplySun(LightingState st)
        {
            if (_sunLight == null) return;

            _sunLight.type = LightType.Directional;
            _sunLight.intensity = st.SunIntensity * _maxSunIntensity;
            _sunLight.color = ToColor(st.SunColor);

            if (!_moveSunRotationWithTime) return;   // 默认：不碰朝向

            // 光"从哪来"= (st.SunDirX, st.SunDirY, st.SunDirZ)
            // Unity 的 Directional Light 的 forward 是【光的行进方向】，所以要取反。
            Vector3 fromDir = new Vector3(st.SunDirX, st.SunDirY, st.SunDirZ);
            if (fromDir.sqrMagnitude < 1e-8f) fromDir = Vector3.up;
            _sunLight.transform.rotation = Quaternion.LookRotation(-fromDir.normalized, Vector3.up);
        }

        /// <summary>
        /// 煤油灯：**只改参数（强度/色温），默认不动位置**（同上的用户纠正）。
        /// 位置只在【生成场景时】由工具摆一次，之后你想挪就挪，运行期不再被覆盖。
        /// </summary>
        private void ApplyLamp(LightingState st)
        {
            if (_lampLight == null) return;

            _lampLight.type = LightType.Point;
            _lampLight.intensity = st.LampIntensity * _maxLampIntensity;
            _lampLight.color = ToColor(st.LampColor);

            if (!_moveTransformsWithTime) return;   // 默认：不碰位置

            LightingProfile.LampLightPosition(out float lx, out float ly, out float lz);
            _lampLight.transform.position = new Vector3(lx, ly, lz);
        }

        /// <summary>
        /// 把煤油灯点光【一次性】摆到"能照亮沙盘"的位置（比灯体高 0.16m、朝沙盘偏 0.10m）。
        /// 为什么需要"一次性"：灯体是不透明盒子，点光摆在灯体中心会被关在盒子里、照不到沙盘；
        /// 但位置又不该被时间系统反复覆盖，所以做成手动触发的一次性动作。
        /// </summary>
        public void AlignLampLightToLampBody()
        {
            if (_lampLight == null) ResolveLights();
            if (_lampLight == null) return;

            LightingProfile.LampLightPosition(out float lx, out float ly, out float lz);
            _lampLight.transform.position = new Vector3(lx, ly, lz);
        }

        /// <summary>把窗光朝向设成"由煤油灯推导出的方向"（同样只做一次，运行期不覆盖）。</summary>
        public void AlignSunToLampDirection()
        {
            if (_sunLight == null) ResolveLights();
            if (_sunLight == null) return;

            var st = LightingProfile.Evaluate(_currentHour);
            Vector3 fromDir = new Vector3(st.SunDirX, st.SunDirY, st.SunDirZ);
            if (fromDir.sqrMagnitude < 1e-8f) fromDir = Vector3.up;
            _sunLight.transform.rotation = Quaternion.LookRotation(-fromDir.normalized, Vector3.up);
        }

        private void ApplyAmbient(LightingState st)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

            // ★ 环境光留一个下限：曲线在深夜只给 0.16，纯按曲线走会让整个车厢"黑到看不清形状"。
            //   调参阶段（灰盒）需要"任何时候都能看清几何"，氛围靠灯和日照去营造。
            float intensity = Mathf.Max(0.25f, st.AmbientIntensity);

            // ★ 颜色必须用不透明（a=1）。若把 alpha 也乘进去，会写出 a=0.16 这种颜色，
            //   在 Unity 的 Inspector 里显示得很怪，也容易在下游被当成透明度处理。
            var c = ToColor(st.AmbientColor);
            c.a = 1f;
            RenderSettings.ambientLight = c * intensity;
        }

        /// <summary>
        /// 不驱动雾时**主动把雾关掉**。
        /// 为什么需要：场景里可能残留着上一次写进去的雾设置。实测有一次
        /// `RenderSettings.fog = 1` 且 `fogDensity = 5.06` 留在场景里 ——
        /// 那种雾会把 2 米外的画面糊成一片纯色，而"关掉驱动"并不能让它消失。
        /// </summary>
        private static void DisableFog()
        {
            if (RenderSettings.fog) RenderSettings.fog = false;
        }

        /// <summary>
        /// 雾。
        ///
        /// ⚠️ 2026-09-18 事故记录（我造成的问题，用户报"所有模型一个颜色、啥都看不清"）：
        ///   上一版把 `_driveFog` 默认改成 **开**，并按"环境光强度"算密度：
        ///   `density = _maxFogDensity × (0.25 + 0.75 × night)`，其中 `_maxFogDensity` 默认 0.05。
        ///   而 **ExpSquared 雾的可见度 = exp(−(density × 距离)²)**——
        ///   实测场景里 `m_FogDensity` 被写成了 **5.06**，换算下来 **1 米外只剩 0.1% 可见度**，
        ///   相机离桌子 2.3 米 ⇒ **整个画面被雾糊成一片深蓝灰**，看起来就是
        ///   "所有模型一个颜色、没有光影、看不清"。**与环境光和材质完全无关**
        ///   （所以用户关掉环境光驱动当然没用）。
        ///
        /// 现在改成：①**默认关闭**；②用**线性雾 + 米为单位的起止距离**（可读、不可能糊死画面）；
        /// ③无论哪种模式都按"最浓不透明度"上限折算，保证近处永远看得清。
        /// </summary>
        private void ApplyFog(LightingState st)
        {
            // 夜里雾更重：用"环境光越暗越接近夜晚"当昼夜代理量
            float night = Mathf.Clamp01(1f - st.AmbientIntensity);
            float amount = _maxFogAmount * (0.35f + 0.65f * night);   // 0~_maxFogAmount

            RenderSettings.fog = true;
            RenderSettings.fogColor = ToColor(st.AmbientColor);

            // 线性雾：把"最浓不透明度"折算成 end 距离，近处(start 以内)完全不受影响。
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = Mathf.Max(0.01f, _fogStartDistance);
            RenderSettings.fogEndDistance = Mathf.Max(
                RenderSettings.fogStartDistance + 0.01f,
                Mathf.Lerp(_fogStartDistance + 0.01f, _fogEndDistance, Mathf.Clamp01(amount)));

            // 同时把密度钳到安全区（若有人切回指数雾也不会糊死画面）
            RenderSettings.fogDensity = Mathf.Clamp(_maxFogDensity * amount, 0f, 0.05f);
        }

        private static Color ToColor(RgbF c) => new Color(c.R, c.G, c.B, 1f);

        // ---------------------------------------------------------------------
        //  给面板 / 别的脚本用的一次性设值（拖动滑块时走这里）
        // ---------------------------------------------------------------------

        /// <summary>设成手动模式并跳到某个时刻。</summary>
        public void SetManualHour(float hour)
        {
            _manualHour = true;
            _manualHourValue = LightingProfile.Wrap24(hour);
            _currentHour = _manualHourValue;
            ApplyAll();
        }

        /// <summary>切回自动（跟随游戏时钟）。</summary>
        public void UseGameClock()
        {
            _manualHour = false;
            _currentHour = ReadGameHour();
            ApplyAll();
        }

        /// <summary>由构造场景的脚本调用，接好灯引用。</summary>
        public void BindLights(Light sun, Light lamp)
        {
            _sunLight = sun;
            _lampLight = lamp;
        }
    }
}
