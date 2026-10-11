// =============================================================================
//  SceneManager.cs —— 场景切换服务：淡出 → 切场景 → 淡入
//  归属：Core（公共骨架）。
//
//  ★ 它**不判断"该去哪个场景"**：切到哪由调用方决定（按钮的 Inspector 字段、剧情、调试）。
//    它只做两件事：**播过场（淡出/淡入）** + **加载你指定的场景**。
//    场景名去哪查？`GameSceneCatalog`（在 GameEnums.cs 里，Core 唯一登记场景名的地方）。
//
//  ★ 它是一个 **MonoBehaviour**：由 `GameManager` 在 Awake 里 `AddComponent` 挂到自己身上
//    （那个物体是 DontDestroyOnLoad，所以它也跨场景），转场动画由**自己的 Update** 驱动。
//    拿到它：**不要自己 new/找**，走 `Services.Director`（它是 ICameraDirector）。
//      例：`Services.Director?.RequestSwitch(GameSceneId.IntroCabin);`
//
//  ★ 转场三步（RequestSwitch 内部就是调 PlayTransition 走完的）：
//      ① 淡出    —— 黑幕 alpha 0 → 1（FadeOutSeconds）
//      ② 切场景  —— LoadSceneAsync(Single)，加载完调 GameManager.SetScene 记账
//      ③ 淡入    —— 黑幕 alpha 1 → 0（FadeInSeconds）
//    黑幕是**运行时创建 + DontDestroyOnLoad** 的：它得跨过"旧场景销毁、新场景加载"那一下，
//    所以第 ③ 步才能盖在新场景上做完。
//
//  ★ 名字注意：本类和 UnityEngine.SceneManagement.SceneManager **同名**。
//     好处是访问入口写成 `Services.Director`，日常代码根本不出现这个类型名；
//     万一某文件同时 using 了 `Snowrail.Core` 与 `UnityEngine.SceneManagement`，
//     用引擎那个请写全限定：`UnityEngine.SceneManagement.SceneManager.xxx(...)`。
//
//  ★ 单一写者：**切场景只有本文件做**（加载场景 + SetScene 记账 + 广播 SceneChanged）。
//     别的地方不要自己 LoadScene，也不要自己改 State.CurrentScene。
//
//  ★ 本文件**依赖 UnityEngine**（要真的加载场景、要画黑幕），这是它和 Services / GameEvents
//    "刻意不依赖引擎"的区别。
// =============================================================================
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Snowrail.Core
{
    public sealed class SceneManager : MonoBehaviour, ICameraDirector
    {
        // ---------------------------------------------------------------------
        //  可调参数（在 Inspector 里改；GameManager 是运行时自动建的，所以默认值在代码里）
        // ---------------------------------------------------------------------

        [Header("转场时长（秒）")]
        [Tooltip("淡出时长。0 = 直接黑掉。")]
        public float FadeOutSeconds = 0.35f;

        [Tooltip("淡入时长。")]
        public float FadeInSeconds = 0.35f;

        [Tooltip("遮罩颜色（默认纯黑；想要白闪就改白）。")]
        public Color FadeColor = Color.black;

        // ---------------------------------------------------------------------
        //  IGameSystem
        // ---------------------------------------------------------------------

        public string SystemName => "SceneManager";

        /// <summary>注册时把自己挂到 Services 上 —— 这样 `Services.Director` 才拿得到。</summary>
        public void OnRegister(GameManager manager) => Services.Register<ICameraDirector>(this);

        /// <summary>
        /// 场景真的换完了（GameManager.SetScene 会回调所有系统）。
        /// ★ 转场在这里从"等加载"切到"淡入" —— 所以淡入一定发生在新场景上。
        /// </summary>
        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            if (_phase == Phase.Loading) _phase = Phase.FadeIn;
        }

        // ---------------------------------------------------------------------
        //  状态
        // ---------------------------------------------------------------------

        /// <summary>是否正在转场（淡出→加载→淡入全程为 true；期间外部应屏蔽输入）。</summary>
        public bool IsTransitioning { get; private set; }

        /// <summary>当前逻辑场景（= GameState.CurrentScene；没有 GameManager 时按 Boot 算）。</summary>
        public GameSceneId CurrentScene =>
            GameManager.Instance != null ? GameManager.Instance.State.CurrentScene : GameSceneId.Boot;

        private enum Phase { Idle, FadeOut, Loading, FadeIn }

        private Phase _phase = Phase.Idle;
        private float _fade;              // 0 = 全透明，1 = 全黑
        private Action _onFadeOutDone;    // 淡出结束时执行（= 开始加载场景）

        private GameObject _overlay;      // 黑幕（运行时创建、跨场景）
        private Image _overlayImage;

        // ---------------------------------------------------------------------
        //  对外 API
        // ---------------------------------------------------------------------

        /// <summary>★ 切到 target：淡出 → 加载 → 淡入。谁要切场景都调这一个。</summary>
        public void RequestSwitch(GameSceneId target)
        {
            var manager = GameManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning("[SceneManager] 没有 GameManager，切场景请求被忽略。");
                return;
            }

            if (_phase != Phase.Idle)
            {
                Debug.LogWarning($"[SceneManager] 正在转场（{_phase}），忽略这次请求（{target}）。");
                return;
            }

            if (!GameSceneCatalog.TryGetSceneName(target, out string sceneName))
            {
                Debug.LogWarning($"[SceneManager] {target} 还没在 GameSceneCatalog 里登记 Unity 场景名，切不过去。");
                return;
            }

            // 已经在那个场景了？只把逻辑场景对齐，不重载（直接开某场景 Play 时很常见）。
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == sceneName)
            {
                if (manager.State.CurrentScene != target) manager.SetScene(target);
                else Debug.Log($"[SceneManager] 已经在 {target} 了，不动。");
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[SceneManager] Unity 场景「{sceneName}」不在 Build Settings 里，加载会失败。" +
                               "请 File → Build Settings → 把该场景拖进 Scenes In Build（Build/Player 与 Play 模式都需要）。");
                return;
            }

            IsTransitioning = true;

            // ★ 真正干活的是 PlayTransition：淡出走完才加载，加载完由 OnSceneChanged 接淡入
            PlayTransition(manager.State.CurrentScene, target, () => BeginLoad(target, sceneName));
        }

        /// <summary>
        /// 播一次过场：淡出 → 调 onDone（调用方在这里切场景）→ 等场景真的换完 → 淡入。
        /// ⚠️ onDone 里**必须真的把场景换掉**（走 RequestSwitch 的加载路径或 GameManager.SetScene），
        ///    否则会一直黑着 —— 因为淡入是靠 `OnSceneChanged` 触发的。
        /// </summary>
        public void PlayTransition(GameSceneId from, GameSceneId to, Action onDone)
        {
            if (_phase != Phase.Idle)
            {
                Debug.LogWarning($"[SceneManager] 已经有转场在进行中（{_phase}），忽略 PlayTransition({from} → {to})。");
                return;
            }

            EnsureOverlay();
            _overlay.SetActive(true);
            _fade = 0f;
            ApplyFade();

            _onFadeOutDone = onDone;
            _phase = Phase.FadeOut;
            Debug.Log($"[SceneManager] 转场开始：{from} → {to}");
        }

        /// <summary>开场运镜：现在由 `intro-cabin` 场景里的 Timeline 自己演，不属于"切场景"这一环。</summary>
        public void PlayIntro() =>
            Debug.Log("[SceneManager] PlayIntro 还没实现（开场目前由 intro-cabin 场景内的 Timeline 演）。");

        // ---------------------------------------------------------------------
        //  每帧驱动（自己的 Update）
        // ---------------------------------------------------------------------

        private void Update() => Tick(Time.deltaTime);

        /// <summary>推进转场动画（Update 调它；留成 public 只是方便调试/手动快进）。</summary>
        public void Tick(float deltaTime)
        {
            if (_phase == Phase.Idle || deltaTime <= 0f) return;

            if (_phase == Phase.FadeOut)
            {
                _fade = Mathf.MoveTowards(_fade, 1f, deltaTime / Mathf.Max(0.01f, FadeOutSeconds));
                ApplyFade();

                if (_fade >= 1f)
                {
                    _phase = Phase.Loading;          // 画面已经全黑，可以加载了
                    var action = _onFadeOutDone;
                    _onFadeOutDone = null;
                    action?.Invoke();
                }
                return;
            }

            if (_phase == Phase.FadeIn)
            {
                _fade = Mathf.MoveTowards(_fade, 0f, deltaTime / Mathf.Max(0.01f, FadeInSeconds));
                ApplyFade();

                if (_fade <= 0f) FinishTransition();
            }
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------

        private void BeginLoad(GameSceneId target, string sceneName)
        {
            var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                Debug.LogError($"[SceneManager] 加载「{sceneName}」失败（返回 null）。");
                FinishTransition();     // 别把黑屏留着
                return;
            }

            op.completed += _ =>
            {
                var manager = GameManager.Instance;
                if (manager != null) manager.SetScene(target);

                // ★ 主动接淡入，不赌 OnSceneChanged 一定会来：
                //   SetScene 在 from == to 时会提前返回（逻辑场景恰好已经是 target 的情况），
                //   那时如果不自己接一下，就会一直黑着。
                _phase = Phase.FadeIn;
                Debug.Log($"[SceneManager] 已切到 {target}（Unity 场景「{sceneName}」）。");
            };
        }

        private void FinishTransition()
        {
            _phase = Phase.Idle;
            IsTransitioning = false;
            _onFadeOutDone = null;

            ApplyFade();
            if (_overlay != null) _overlay.SetActive(false);   // 转场结束就关掉，免得挡点击
        }

        private void ApplyFade()
        {
            if (_overlayImage == null) return;
            var c = FadeColor;
            c.a = Mathf.Clamp01(_fade);
            _overlayImage.color = c;
        }

        /// <summary>黑幕：运行时创建、跨场景存活、盖在一切之上（转场期间顺手挡掉点击）。</summary>
        private void EnsureOverlay()
        {
            if (_overlay != null) return;

            _overlay = new GameObject("[SceneFade]");
            UnityEngine.Object.DontDestroyOnLoad(_overlay);

            var canvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32767;                        // 盖住所有其它 Canvas
            _overlay.AddComponent<GraphicRaycaster>();          // 有它才能挡住点击

            var imageGo = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            imageGo.transform.SetParent(_overlay.transform, false);

            var rt = (RectTransform)imageGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _overlayImage = imageGo.GetComponent<Image>();
            _overlayImage.raycastTarget = true;                 // 转场期间挡住点击
            _overlay.SetActive(false);
        }
    }
}
