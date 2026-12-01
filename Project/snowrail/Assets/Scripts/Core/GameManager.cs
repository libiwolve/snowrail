// =============================================================================
//  GameManager.cs —— ★ 主 Manager（单例 / 生命周期 / 时间推进 / 系统注册）
//  归属：Core（公共骨架）。
//  职责边界（**刻意不做的事**）：
//    - 不写任何玩法方程（饱食度下降速率、体温流失、列车磨损…都不在这里算）
//    - 不碰表现层（不控制 UI、不移动物体）
//    - 只做四件事：持有 GameState、推进时钟、登记子系统、广播场景切换
//  这是唯一允许依赖 UnityEngine 的 Core 文件（因为它是 MonoBehaviour）。
//  ★ 2026-10-20：本类现在直接 AddComponent 三块 Core 自带系统（SceneFlowManager / UIManager / EventSystem），
//    因此 Core 额外依赖了 Snowrail.Events —— 这是**主动的选择**（T10 当初的「Core 对子系统零类型依赖」已放弃）。
// =============================================================================
using System.Collections.Generic;
using Snowrail.Events;      // 事件系统（2026-10-20 起由本类直接挂上）
using UnityEngine;
using UnityEngine.SceneManagement;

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

        [Tooltip("自动推进开关：沙盘/车厢 true，探险 false；由场景策略切换。")]
        [SerializeField] private bool _isAuto = true;

        [Header("子系统（把各子系统实现 IGameSystem 的组件拖到这里）")]
        [Tooltip("也可以让子系统自己在 Start() 里调 GameManager.Instance.RegisterSystem(this)")]
        [SerializeField] private MonoBehaviour[] _systems;

        // ---------------------------------------------------------------------
        //  对外只读
        // ---------------------------------------------------------------------
        /// <summary>★ 全局变量总表。谁都能读；写要走各自系统的方法。</summary>
        public GameState State { get; private set; }
        public Snowrail.UI.GuideRegistry Guides { get; private set; }

        /// <summary>自动推进开关：true = 沙盘/车厢，false = 探险。</summary>
        public bool IsAuto => _isAuto;

        /// <summary>暂停：有任一 reason，或无 reason 的全局暂停。</summary>
        public bool IsPaused => _pauseAll || _pauseReasons.Count > 0;

        /// <summary>综合状态：只有“自动 且 未暂停”才会自动走。</summary>
        public bool IsTimeFlowing => IsAuto && !IsPaused;

        /// <summary>旧接口：已废弃，等价于 <see cref="IsTimeFlowing"/>；不要写。</summary>
        [System.Obsolete("Use IsTimeFlowing / IsAuto / IsPaused")]
        public bool TimeFlowing => IsTimeFlowing;

        private readonly List<IGameSystem> _registered = new List<IGameSystem>();
        private float _minuteAccumulator;
        private bool _advancingMinutes;

        private bool _pauseAll;
        private readonly HashSet<string> _pauseReasons = new HashSet<string>();

        // Core 自带的两个系统：由本类在 Awake 里 AddComponent 挂到 [GameManager] 物体上
        // （它们是 MonoBehaviour，需要自己的 Update 驱动转场 / 建 UI 层）。
        // ★ 少了它们 ⇒ Services.Director / Services.UI 全为空 ⇒ 换场景、转场、到达音按住白幕全线失效。
        private SceneFlowManager _sceneFlowManager;
        private UIManager _uiManager;

        // 事件系统（Events/）：同样由本类 AddComponent 挂上，和上面两个同一套。
        // ★ 它的 Awake 会同步执行 ⇒ Services.Get<IEventRegistry>() 在 Awake 返回前就绪。
        private EventSystem _eventSystem;

        // ── 全局启动 / 关闭回调（通用能力，目前无调用者，见 D5） ─────────────────
        //   ★ 机制本身对子系统零类型依赖：这里只认 System.Action，不知道是谁注册的。
        //   ★ PendingXxx 必须是 static：注册方与 AutoBoot 都在
        //     RuntimeInitializeLoadType.BeforeSceneLoad 执行，Unity **不保证**两者的先后顺序；
        //     Instance 还没建时先排队。
        //   ★ 2026-10-20：事件系统改成本类直接 AddComponent 之后，这两组回调暂时没人用了。
        private static readonly List<System.Action> PendingBoot = new List<System.Action>();
        private static readonly List<System.Action> PendingShutdown = new List<System.Action>();
        private readonly List<System.Action> _onBoot = new List<System.Action>();
        private readonly List<System.Action> _onShutdown = new List<System.Action>();
        private bool _booted;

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
            RegisterSystem(new SurvivalSystem());
            Guides = new Snowrail.UI.GuideRegistry();
            RegisterSystemsFromInspector();

            // Core 自带的场景切换 / 转场：挂到本物体上（它是 MonoBehaviour，自己的 Update 驱动转场），
            // 外部通过 Services.Director 访问。
            _sceneFlowManager = gameObject.AddComponent<SceneFlowManager>();
            RegisterSystem(_sceneFlowManager);

            // Core 自带的 UI 系统（骨架）：同样挂在本物体上，外部通过 Services.UI 访问。
            _uiManager = gameObject.AddComponent<UIManager>();
            RegisterSystem(_uiManager);
            gameObject.AddComponent<Snowrail.UI.CharacterDeathOverlay>();

            // 事件系统：同样挂在本物体上（它的 Awake 里读 Resources 里的全局默认牌库）。
            // ★ 不删 Events/EventSystemGameBoot.cs 的话，会和这里各初始化一次 ⇒ 日志出现两遍。
            _eventSystem = gameObject.AddComponent<EventSystem>();
            RegisterSystem(_eventSystem);

            RunBootCallbacks();
        }

        private void Start()
        {
            // GameManager 在 BeforeSceneLoad 由 AutoBoot 创建，Start 时场景已经加载好。
            // 直接开场景 Play 时也要按场景切 IsAuto；正常切场景由 SetScene 负责。
            var active = SceneManager.GetActiveScene();
            if (GameSceneCatalog.TryGetSceneId(active.name, out var sceneId))
            {
                ApplyScenePolicy(sceneId);
            }
            else
            {
                SetAuto(true, "未知场景默认自动");
                Debug.LogWarning($"[GameManager] 场景「{active.name}」没有登记在 GameSceneCatalog 里，时间按 Auto 处理。");
            }
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            RunShutdownCallbacks();

            Services.Clear();
            GameEvents.ClearAll();
            Instance = null;
        }

        // ---------------------------------------------------------------------
        //  全局启动 / 关闭回调（通用能力，目前无调用者，见 D5）
        //  ★ 做成 static 是**必须的**：本类在 BeforeSceneLoad 由 AutoBoot 创建，
        //    而注册方也在同一时机执行，先后顺序未定义 —— 静态方法让"Instance 还没建"
        //    也能把回调排进队列，两种顺序都正确（见 Docs/EventSystemGlobalBoot.md §6）。
        // ---------------------------------------------------------------------

        /// <summary>
        /// 在 GameManager 完成 Awake 初始化之后执行。若已经 boot 过，则**立即执行**
        /// （免疫注册先后顺序）。单个回调抛异常只记日志，不打断其余回调。
        /// ★ D5（2026-10-20）：目前**无调用者** —— 事件系统已改成由本类直接 AddComponent，
        ///   原来唯一的使用方 Events/EventSystemGameBoot.cs 已删除。保留作为通用能力。
        /// </summary>
        public static void AddBootCallback(System.Action callback)
        {
            if (callback == null) return;

            var manager = Instance;
            if (manager == null) { PendingBoot.Add(callback); return; }   // AutoBoot 还没跑：先排队
            if (manager._booted) { SafeInvoke(callback, "boot"); return; }
            manager._onBoot.Add(callback);
        }

        /// <summary>
        /// 在 GameManager 销毁前执行（OnDestroy 开头，<see cref="Services.Clear"/> 之前）。
        /// 用来把全局静态状态（如事件系统单例）在退出 Play 时清干净。
        /// ★ D5（2026-10-20）：目前**无调用者** —— 事件系统已改成 MonoBehaviour，靠自己的 OnDestroy 收尾。
        /// </summary>
        public static void AddShutdownCallback(System.Action callback)
        {
            if (callback == null) return;

            var manager = Instance;
            if (manager == null) { PendingShutdown.Add(callback); return; }
            manager._onShutdown.Add(callback);
        }

        private void RunBootCallbacks()
        {
            _booted = true;

            // 消费 AutoBoot 之前排队的注册（顺带清掉关闭域重载时可能残留的静态队列）
            if (PendingBoot.Count > 0) { _onBoot.AddRange(PendingBoot); PendingBoot.Clear(); }
            if (PendingShutdown.Count > 0) { _onShutdown.AddRange(PendingShutdown); PendingShutdown.Clear(); }

            for (int i = 0; i < _onBoot.Count; i++) SafeInvoke(_onBoot[i], "boot");
        }

        private void RunShutdownCallbacks()
        {
            for (int i = 0; i < _onShutdown.Count; i++) SafeInvoke(_onShutdown[i], "shutdown");
        }

        private static void SafeInvoke(System.Action callback, string phase)
        {
            if (callback == null) return;
            try { callback(); }
            catch (System.Exception e) { Debug.LogError($"[GameManager] {phase} 回调执行失败：{e}"); }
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
            if (IsAuto && !IsPaused) TickTime(Time.deltaTime);
        }

        /// <summary>推进时钟。只允许 Update 走现实秒这条路；外部要加时间请用 AdvanceMinutes。</summary>
        private void TickTime(float realSeconds)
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

        /// <summary>
        /// 显式推进 N 个游戏分钟（事件节点/移动/调试都走这里）。
        /// ★ 不受 IsAuto / IsPaused 影响；不设上限；每分钟广播一次 TimeAdvanced。
        /// </summary>
        public int AdvanceMinutes(int minutes)
        {
            if (minutes <= 0) return 0;

            if (_advancingMinutes)
            {
                Debug.LogWarning("[GameManager] AdvanceMinutes 在 TimeAdvanced 回调里被重入，已拒绝。");
                return 0;
            }

            _advancingMinutes = true;
            try
            {
                for (int i = 0; i < minutes; i++) AdvanceOneMinute();
            }
            finally
            {
                _advancingMinutes = false;
            }

            var w = State.World;
            Debug.Log($"[GameManager] AdvanceMinutes({minutes}) → 第 {w.DayCount} 天 " +
                      $"{w.HourOfDay:0.00}h（IsAuto={IsAuto}, IsPaused={IsPaused}）");
            return minutes;
        }

        private void AdvanceOneMinute()
        {
            var w = State.World;
            w.TotalMinutes++;

            GameEvents.RaiseTimeAdvanced(w.DayCount, w.HourOfDay);

            // =================================================================
            //  TODO（数值负责人）：随时间生效的方程都挂在这里，或另建 TimeEffects 系统
            //   —— 探险行动消耗已由 Services.Survival.AdvanceAction 接入；不要在此重复扣除。
            //   —— 自动行车 / 车内随时间消耗尚未接入
            //   —— 清零后开始扣生命值                      （策划书 2.3）
            //   —— 体温按 耐寒度 vs 外部温度 的差值下降     （策划书 2.3）
            //   —— 天气切换、列车磨损随时间累积             （策划书 5.3 / 5.4）
            //  本轮**只留位置，不写方程**。
            // =================================================================
        }

        // ---------------------------------------------------------------------
        //  自动 / 暂停
        // ---------------------------------------------------------------------

        /// <summary>切自动/手动。幂等；变化时广播 AutoChanged。</summary>
        public void SetAuto(bool isAuto, string reason = null)
        {
            if (_isAuto == isAuto) return;

            _isAuto = isAuto;
            if (!isAuto) _minuteAccumulator = 0f;   // 回来时不要补半分钟

            Debug.Log($"[GameManager] 自动推进 = {isAuto}（{reason ?? "未说明"}）");
            GameEvents.RaiseAutoChanged(isAuto);
        }

        /// <summary>
        /// 暂停/恢复自动时钟（只影响自动 Tick，不影响 AdvanceMinutes）。
        /// reason 为空：true = 全局暂停；false = 清空全局 + 所有 reason（切场景/兜底）。
        /// reason 非空：按 reason 记录/移除，支持嵌套。
        /// </summary>
        public void SetTimePause(bool paused, string reason = null)
        {
            bool wasPaused = IsPaused;

            if (string.IsNullOrEmpty(reason))
            {
                if (paused)
                {
                    _pauseAll = true;
                }
                else
                {
                    _pauseAll = false;
                    _pauseReasons.Clear();
                }
            }
            else if (paused)
            {
                _pauseReasons.Add(reason);
            }
            else
            {
                _pauseReasons.Remove(reason);
            }

            bool nowPaused = IsPaused;
            if (nowPaused == wasPaused) return;

            Debug.Log($"[GameManager] 时间暂停 = {nowPaused}（{reason ?? "全局/清空"}）");
            GameEvents.RaiseTimePausedChanged(nowPaused);
        }

        private void ApplyScenePolicy(GameSceneId sceneId)
        {
            bool auto;
            switch (sceneId)
            {
                case GameSceneId.Exploration:
                case GameSceneId.BattleTable:
                case GameSceneId.Settlement:
                    auto = false;
                    break;

                default:
                    auto = true;
                    break;
            }

            SetAuto(auto, $"场景 {sceneId}");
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
            // 即使 from == target 也要应用一次：读档/直接开场景时可能保留旧的 IsAuto。
            ApplyScenePolicy(target);

            var from = State.CurrentScene;
            if (from == target) return;

            SetTimePause(false);   // 无 reason = 清空全局 + 所有 UI 的暂停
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

        /// <summary>重开一局：重建初始角色/世界/进度，并清除上一局的持久 Guide 状态。</summary>
        public void ResetRun()
        {
            GameSceneId scene = State != null ? State.CurrentScene : GameSceneId.Boot;
            State = new GameState();
            State.CurrentScene = scene;
            Guides = new Snowrail.UI.GuideRegistry();
            SetTimePause(false);
        }
    }
}
