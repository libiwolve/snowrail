// =============================================================================
//  GameManager.cs —— ★ 主 Manager（单例 / 生命周期 / 时间推进 / 系统注册）
//  归属：Core（公共骨架）。
//  职责边界（**刻意不做的事**）：
//    - 不写任何玩法方程（饱食度下降速率、体温流失、列车磨损…都不在这里算）
//    - 不碰表现层（不控制 UI、不移动物体）
//    - 只做四件事：持有 GameState、推进时钟、登记子系统、广播场景切换
//  这是唯一允许依赖 UnityEngine 的 Core 文件（因为它是 MonoBehaviour）。
// =============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Core
{
    [DefaultExecutionOrder(-10000)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        // ---------------------------------------------------------------------
        //  可调参数
        // ---------------------------------------------------------------------
        [Header("时间")]
        [Tooltip("现实 1 秒 = 游戏内多少分钟。列车行驶时时钟一直流动（比例待定，先给 1）。")]
        [SerializeField] private float _gameMinutesPerRealSecond = 1f;

        [Tooltip("时钟是否在走。外出探险时可能想暂停主时钟，由 Exploration 系统自行控制。")]
        [SerializeField] private bool _timeFlowing = true;

        [Header("子系统（把各子系统实现 IGameSystem 的组件拖到这里）")]
        [Tooltip("也可以让子系统自己在 Start() 里调 GameManager.Instance.RegisterSystem(this)")]
        [SerializeField] private MonoBehaviour[] _systems;

        // ---------------------------------------------------------------------
        //  对外只读
        // ---------------------------------------------------------------------
        /// <summary>★ 全局变量总表。谁都能读；写要走各自系统的方法。</summary>
        public GameState State { get; private set; }

        public bool TimeFlowing
        {
            get => _timeFlowing;
            set => _timeFlowing = value;
        }

        private readonly List<IGameSystem> _registered = new List<IGameSystem>();
        private float _minuteAccumulator;

        /// <summary>Core 自带的场景切换/转场系统；挂在同一个物体上（随之 DontDestroyOnLoad），外部走 `Services.Director`。</summary>
        private SceneFlowManager _sceneFlowManager;

        /// <summary>Core 自带的 UI 系统（骨架）；挂在同一个物体上，外部走 `Services.UI`。</summary>
        private UIManager _uiManager;

        // ---------------------------------------------------------------------
        //  生命周期
        // ---------------------------------------------------------------------

        /// <summary>
        /// 自动引导：任意场景点 Play 都会自动建一个 GameManager。
        /// 这样组员不用在每个场景里手动放 Prefab —— 6 个人各自开场景调试时最省事。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("[GameManager]");
            go.AddComponent<GameManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            State = new GameState();
            RegisterSystemsFromInspector();

            // Core 自带的场景切换/转场：挂到本物体上（它是 MonoBehaviour，自己的 Update 驱动转场），
            // 外部通过 Services.Director 访问。
            _sceneFlowManager = gameObject.AddComponent<SceneFlowManager>();
            RegisterSystem(_sceneFlowManager);

            // Core 自带的 UI 系统（骨架）：同样挂在本物体上，外部通过 Services.UI 访问。
            // ★ 目前只有 LoadUIPrefab / RequestSceneSwitch 是真能用的，其余等 UI 同学按 Figma 填。
            _uiManager = gameObject.AddComponent<UIManager>();
            RegisterSystem(_uiManager);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Services.Clear();
            GameEvents.ClearAll();
            Instance = null;
        }

        // ---------------------------------------------------------------------
        //  系统注册
        // ---------------------------------------------------------------------

        private void RegisterSystemsFromInspector()
        {
            if (_systems == null) return;
            foreach (var mb in _systems)
            {
                if (mb == null) continue;
                if (mb is IGameSystem sys) RegisterSystem(sys);
                else Debug.LogWarning($"[GameManager] {mb.name} 没有实现 IGameSystem，已跳过。");
            }
        }

        /// <summary>子系统也可以在自己的 Start() 里调用本方法自注册。</summary>
        public void RegisterSystem(IGameSystem system)
        {
            if (system == null || _registered.Contains(system)) return;
            _registered.Add(system);
            system.OnRegister(this);
        }

        public void UnregisterSystem(IGameSystem system)
        {
            if (system == null) return;
            _registered.Remove(system);
        }

        // ---------------------------------------------------------------------
        //  时钟
        // ---------------------------------------------------------------------

        private void Update()
        {
            if (_timeFlowing) TickTime(Time.deltaTime);
        }

        /// <summary>推进时钟。由 Update 调用；测试或特殊流程也可以手动调。</summary>
        public void TickTime(float realSeconds)
        {
            if (realSeconds <= 0f) return;

            float gameMinutes = realSeconds * _gameMinutesPerRealSecond;
            _minuteAccumulator += gameMinutes;

            // 每累计满 1 游戏分钟才推一次，避免每帧刷事件
            while (_minuteAccumulator >= 1f)
            {
                _minuteAccumulator -= 1f;
                AdvanceOneMinute();
            }
        }

        private void AdvanceOneMinute()
        {
            var w = State.World;
            w.HourOfDay += 1f / 60f;

            if (w.HourOfDay >= 24f)
            {
                w.HourOfDay -= 24f;
                w.DayCount++;
            }

            GameEvents.RaiseTimeAdvanced(w.DayCount, w.HourOfDay);

            // =================================================================
            //  TODO（数值负责人）：随时间生效的方程都挂在这里，或另建 TimeEffects 系统
            //   —— 饱食度 / 饥渴度 随时间下降
            //   —— 清零后开始扣生命值                      （策划书 2.3）
            //   —— 体温按 耐寒度 vs 外部温度 的差值下降     （策划书 2.3）
            //   —— 天气切换、列车磨损随时间累积             （策划书 5.3 / 5.4）
            //  本轮**只留位置，不写方程**。
            // =================================================================
        }

        // ---------------------------------------------------------------------
        //  场景切换
        // ---------------------------------------------------------------------

        /// <summary>
        /// 只负责"记账 + 通知"：把 State.CurrentScene 改掉，通知所有子系统、广播事件。
        /// **不负责**加载 Unity 场景、不负责播转场——那是 ICameraDirector / IUISystem 的事。
        /// </summary>
        public void SetScene(GameSceneId target)
        {
            var from = State.CurrentScene;
            if (from == target) return;

            State.CurrentScene = target;

            foreach (var s in _registered)
            {
                if (s != null) s.OnSceneChanged(from, target);
            }

            GameEvents.RaiseSceneChanged(from, target);
        }

        // ---------------------------------------------------------------------
        //  天气
        // ---------------------------------------------------------------------

        /// <summary>
        /// 把世界天气切到某一档，并广播 <see cref="GameEvents.RaiseWeatherChanged"/>。
        /// ★ 天气的**唯一写者**就是这里 —— 表现层（窗外雪粒子 / 雪的颜色 / 天气球）只订阅事件，
        ///   不自己去改 State，否则会出现「球上写着暴雪、温度计还按小雪算」这种各说各话。
        /// ★ 同一档重复调用**不广播**（免得表现层被无意义地刷一遍）。
        /// ▶ 调试用法：菜单 Snowrail / 开场 / 天气调试面板（Play 里切天气）→ 点那 8 个按钮。
        ///   将来的天气系统（策划书 5.3「天气切换」）也应该走这个方法，而不是各自去写 State.World.Weather。
        /// </summary>
        public void SetWeather(WeatherType weather)
        {
            if (State.World.Weather == weather) return;

            State.World.Weather = weather;
            GameEvents.RaiseWeatherChanged(weather);
        }

        // ---------------------------------------------------------------------
        //  调试
        // ---------------------------------------------------------------------

        /// <summary>清空所有订阅。切场景重载时如果发现事件被重复触发，先来这里。</summary>
        public void ResetEventSubscriptions() => GameEvents.ClearAll();
    }
}
