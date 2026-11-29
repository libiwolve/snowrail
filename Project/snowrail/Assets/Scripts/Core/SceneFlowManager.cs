// =============================================================================
//  SceneFlowManager.cs —— 场景切换服务：淡出 → 切场景 → 淡入
//  归属：Core（公共骨架）。
//
//  ★ 它**不判断"该去哪个场景"**：切到哪由调用方决定（按钮的 Inspector 字段、剧情、调试）。
//    它只做两件事：**播过场（淡出/淡入）** + **加载你指定的场景**。
//    场景名去哪查？`GameSceneCatalog`（在 GameEnums.cs 里，Core 唯一登记场景名的地方）。
//
//  ★ 它是一个 **MonoBehaviour**：由 `GameManager` 在 Awake 里 `AddComponent` 挂到自己身上
//    （那个物体是 DontDestroyOnLoad，所以它也跨场景），转场动画由**自己的 Update** 驱动。
//    拿到它：**不要自己 new/找**，走 `Services.Director`（它是 ICameraDirector）。
//      例：`Services.Director?.RequestSwitch(GameSceneId.IntroCabin, Color.black);`
//
//  ★ 转场三步（RequestSwitch 内部就是调 PlayTransition 走完的）：
//      ① 淡出    —— 遮罩 alpha 0 → 1（颜色由调用方给，见 RequestSwitch 的 maskColor）
//      ② 切场景  —— LoadSceneAsync(Single)，加载完调 GameManager.SetScene 记账
//      ③ 淡入    —— 遮罩 alpha 1 → 0（FadeInSeconds）
//    遮罩是**运行时创建 + DontDestroyOnLoad** 的：它得跨过"旧场景销毁、新场景加载"那一下，
//    所以第 ③ 步才能盖在新场景上做完。
//
//  ★ 名字：本类**曾经**和 UnityEngine.SceneManagement.SceneManager 同名，2026-10-12 改名成
//    `SceneFlowManager` 就是为了消灭那个歧义 —— 同时 `using Snowrail.Core` 和
//    `using UnityEngine.SceneManagement` 的文件里，光写 `SceneManager` 会报 CS0104。
//    对外零影响：访问入口一直是 `Services.Director`（日常代码不出现这个类型名）。
//
//  ★ 画面接管：**"我现在在演过场，别来叠遮罩"** 这个事实由本类保管 ——
//    演出方（例：`IntroOutroDirector` 的下车转场）在演出开始 / 结束时调
//    `BeginTakeover()` / `EndTakeover()`；期间 `RequestSwitch` 会被驳回。
//    不拦的话会：**两层遮罩叠一起 + 两个 LoadSceneAsync 打架 + 白屏没人收尾**。
//    ⚠️ 交棒时**先 `EndTakeover()` 再 `RequestSwitch()`**，否则会被自己驳回。
//
//  ★ 到达侧可以把白幕「按住」：`HoldArrivalFade()` / `ReleaseArrivalFade()`（2026-10-14 新增）。
//    为什么需要：淡入走的是本文件自己的 FadeInSeconds 计时，跟"到达侧那一声鼓有多长"毫无约定
//    ⇒ 白幕 0.35 秒就散完了，鼓还在后面响（用户 2026-10-14 原话：「应该是在鼓响完之后白色才开始
//    消退（云开始散），而不是云散完之后鼓才响」）。
//    怎么用：到达侧那个对象（`MapArrivalSound`）在场景激活那一帧 `HoldArrivalFade()`，
//    等鼓真的响完再 `ReleaseArrivalFade()` ⇒ 白幕一直保持全遮罩，放行之后才开始退。
//    ⚠️ 有保险：按住超过 `MaxArrivalHoldSeconds` 还没人放行就自动放行 —— 绝不留下永久白屏。
//    想退回旧行为（白幕一进场景就开始退）：把 `MaxArrivalHoldSeconds` 填 0。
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
    public sealed class SceneFlowManager : MonoBehaviour, ICameraDirector
    {
        // ---------------------------------------------------------------------
        //  可调参数（在 Inspector 里改；GameManager 是运行时自动建的，所以默认值在代码里）
        // ---------------------------------------------------------------------

        [Header("转场时长（秒）")]
        [Tooltip("淡出时长。0 = 直接黑掉。")]
        public float FadeOutSeconds = 0.35f;

        [Tooltip("淡入时长。")]
        public float FadeInSeconds = 0.35f;

        [Header("到达侧按住白幕（等音效响完再散）")]
        [Tooltip("到达侧最多能把白幕按住多少秒 —— 防止「该放行的人没放行」时白屏永远不散。\n" +
                 "按住的人（MapArrivalSound）会在鼓响完后自己放行，这一格只是保险。\n" +
                 "填 0 = 不允许按住（退回旧行为：白幕一进场景就开始退）。")]
        public float MaxArrivalHoldSeconds = 10f;

        // ---------------------------------------------------------------------
        //  IGameSystem
        // ---------------------------------------------------------------------

        public string SystemName => "SceneFlowManager";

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
        private float _fade;              // 0 = 全透明，1 = 全遮罩
        private Color _maskColor = Color.black;   // 本次转场盖什么颜色（由调用方传入）
        private Action _onFadeOutDone;    // 淡出结束时执行（= 开始加载场景）

        private bool _takeover;           // 有别人正在接管画面（见 BeginTakeover / EndTakeover）

        private bool _arrivalHold;        // 到达侧把白幕按住（见 HoldArrivalFade）
        private float _holdDeadline;      // 按住的安全上限（unscaledTime）

        /// <summary>
        /// ★ 画面正被占用：本类自己在转场 ∪ 别人在演过场。
        /// **只给本类判断用**（`RequestSwitch` 拿它做驳回）⇒ private，没有外部读者。
        /// </summary>
        private bool IsBusy => _phase != Phase.Idle || _takeover;

        private GameObject _overlay;      // 遮罩（运行时创建、跨场景）
        private Image _overlayImage;
        private Text _loadingLabel;
        private string _loadingBackground;
        private float _loadingReadingSeconds, _loadingBegan;
        private Texture2D[] _loadingComicImages;
        private string[] _loadingComicCaptions;
        private float _loadingComicRevealSeconds = .25f;
        private float _comicReadStartedAt;
        private float _loadingPanelInterval, _comicElapsed;
        private Snowrail.UI.LoadingComicView _comicView;
        private Snowrail.UI.TrainTravelTransitionView _travelView;

        // Optional, one-transition context supplied by the caller, not by the shared scene service.
        public void SetLoadingBackground(string text, float readingSeconds, Texture2D[] comic = null,
            float panelInterval = 2.8f, string[] comicCaptions = null, float comicRevealSeconds = .25f)
        {
            _loadingBackground = text;
            _loadingReadingSeconds = Mathf.Max(0, readingSeconds);
            _loadingComicImages = comic;
            _loadingComicCaptions = comicCaptions;
            _loadingComicRevealSeconds = Mathf.Max(0f, comicRevealSeconds);
            _loadingPanelInterval = panelInterval;
        }

        // ---------------------------------------------------------------------
        //  画面接管（给"自己演过场"的人用）
        // ---------------------------------------------------------------------

        /// <summary>
        /// ★ 演出开始：告诉本类"画面现在归我管"。期间 `RequestSwitch` 会被驳回 ——
        /// 防的是"两层遮罩叠一起 + 两个 LoadSceneAsync 打架 + 白屏没人收尾"。
        /// 谁用：`IntroOutroDirector` 的下车转场（它自己盖白闪、自己演 Timeline）。
        /// ⚠️ 交棒时**必须先 `EndTakeover()` 再 `RequestSwitch()`**，否则会被自己驳回。
        /// </summary>
        public void BeginTakeover() => _takeover = true;

        /// <summary>★ 演出结束 / 交棒之前：把画面还给本类。和 <see cref="BeginTakeover"/> 成对使用。</summary>
        public void EndTakeover() => _takeover = false;

        // ---------------------------------------------------------------------
        //  到达侧按住白幕（给"到达音"用）
        // ---------------------------------------------------------------------

        /// <summary>
        /// ★ 到达侧按住白幕：**淡入先别开始**，等那一声鼓响完再 `ReleaseArrivalFade()`。
        /// 用的人：`MapArrivalSound`（在目标场景激活那一帧调）。
        /// ⚠️ 和 `BeginTakeover` 一样**刻意没放进接口**：没有别的读者，调用方用 `is SceneFlowManager` 转型。
        /// 保险：按住超过 `MaxArrivalHoldSeconds` 自动放行 —— 不会留下永久白屏。
        /// </summary>
        public void HoldArrivalFade()
        {
            if (MaxArrivalHoldSeconds <= 0f) return;   // 0 = 不允许按住

            _arrivalHold = true;
            _holdDeadline = Time.unscaledTime + MaxArrivalHoldSeconds;
            Debug.Log($"[SceneFlowManager] 到达侧按住白幕：最多按 {MaxArrivalHoldSeconds:0.#} 秒，" +
                      "等它放行后再开始退白。");
        }

        /// <summary>★ 放行：白幕从这一刻起才开始退。和 <see cref="HoldArrivalFade"/> 成对使用。</summary>
        public void ReleaseArrivalFade() => _arrivalHold = false;

        /// <summary>白幕现在是不是被到达侧按住了（只读，给调试用）。</summary>
        public bool IsArrivalFadeHeld => _arrivalHold;

        // ---------------------------------------------------------------------
        //  对外 API
        // ---------------------------------------------------------------------

        /// <summary>
        /// ★ 切到 target：淡出 → 加载 → 淡入。谁要切场景都调这一个。
        /// ★ `maskColor` = 这次盖什么颜色：常规切换传黑；intro 下车转场传白（它自己的白闪会接上）。
        /// </summary>
        public void RequestSwitch(GameSceneId target, Color maskColor)
        {
            var manager = GameManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning("[SceneFlowManager] 没有 GameManager，切场景请求被忽略。");
                return;
            }

            if (IsBusy)
            {
                Debug.LogWarning($"[SceneFlowManager] 正在接管画面（转场中或有人在演过场），忽略这次请求（{target}）。");
                return;
            }

            if (!GameSceneCatalog.TryGetSceneName(target, out string sceneName))
            {
                Debug.LogWarning($"[SceneFlowManager] {target} 还没在 GameSceneCatalog 里登记 Unity 场景名，切不过去。");
                return;
            }

            // 已经在那个场景了？只把逻辑场景对齐，不重载（直接开某场景 Play 时很常见）。
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == sceneName)
            {
                if (manager.State.CurrentScene != target) manager.SetScene(target);
                else Debug.Log($"[SceneFlowManager] 已经在 {target} 了，不动。");
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[SceneFlowManager] Unity 场景「{sceneName}」不在 Build Settings 里，加载会失败。" +
                               "请 File → Build Settings → 把该场景拖进 Scenes In Build（Build/Player 与 Play 模式都需要）。");
                return;
            }

            IsTransitioning = true;

            // ★ 真正干活的是 PlayTransition：淡出走完才加载，加载完由 OnSceneChanged 接淡入
            PlayTransition(manager.State.CurrentScene, target, maskColor, () => BeginLoad(target, sceneName));
        }

        /// <summary>
        /// 播一次过场：淡出 → 调 onDone（调用方在这里切场景）→ 等场景真的换完 → 淡入。
        /// ★ `maskColor` = 这次盖什么颜色（常规传黑，intro 下车转场传白）。
        /// ⚠️ onDone 里**必须真的把场景换掉**（走 RequestSwitch 的加载路径或 GameManager.SetScene），
        ///    否则会一直黑着 —— 因为淡入是靠 `OnSceneChanged` 触发的。
        /// </summary>
        public void PlayTransition(GameSceneId from, GameSceneId to, Color maskColor, Action onDone)
        {
            if (_phase != Phase.Idle)
            {
                Debug.LogWarning($"[SceneFlowManager] 已经有转场在进行中（{_phase}），忽略 PlayTransition({from} → {to})。");
                return;
            }

            Snowrail.Audio.JourneyMusic.Ensure()?.BeginDeparture();
            _maskColor = maskColor;
            _arrivalHold = false;      // 新一次转场：上一次的"按住"作废（到达侧会自己重新按住）
            EnsureOverlay();
            bool boarding = from == GameSceneId.Exploration && to == GameSceneId.MainMap;
            bool disembarking = from == GameSceneId.MainMap && to == GameSceneId.Exploration;
            if (boarding || disembarking)
            {
                var travel = Resources.Load<TrainTravelTransitionSettings>(TrainTravelTransitionSettings.ResourcePath);
                if (!travel) Debug.LogError("[SceneFlowManager] 缺少 Resources/TrainTravelTransition 上下车转场配置。");
                else if ((boarding && travel.boardingDoors) || (disembarking && travel.disembarkSnow))
                {
                    if (disembarking && !travel.snowTexture)
                        Debug.LogError("[SceneFlowManager] 下车转场未绑定 Intro 雪片贴图。");
                    else _travelView = new Snowrail.UI.TrainTravelTransitionView(_overlay.transform, travel, boarding);
                    if (_travelView != null && !boarding) _maskColor = _travelView.MaskColor;
                    _loadingLabel.transform.SetAsLastSibling();
                }
            }
            _overlay.SetActive(true);
            _fade = 0f;
            ApplyFade();

            _onFadeOutDone = onDone;
            _phase = Phase.FadeOut;
            Debug.Log($"[SceneFlowManager] 转场开始：{from} → {to}");
        }

        /// <summary>开场运镜：现在由 `intro-cabin` 场景里的 Timeline 自己演，不属于"切场景"这一环。</summary>
        public void PlayIntro() =>
            Debug.Log("[SceneFlowManager] PlayIntro 还没实现（开场目前由 intro-cabin 场景内的 Timeline 演）。");

        // ---------------------------------------------------------------------
        //  每帧驱动（自己的 Update）
        // ---------------------------------------------------------------------

        private void Update() => Tick(Time.unscaledDeltaTime);

        /// <summary>推进转场动画（Update 调它；留成 public 只是方便调试/手动快进）。</summary>
        public void Tick(float deltaTime)
        {
            if (_phase == Phase.Idle || deltaTime <= 0f) return;
            if (_comicView != null)
            {
                // A stalled load frame must not skip past unseen panels.
                _comicElapsed += Mathf.Min(deltaTime, .1f);
                _comicView.Show(_comicElapsed, _fade, _phase == Phase.FadeIn);

                bool comicClick = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space);
                if (comicClick)
                {
                    if (!_comicView.AllRevealed)
                    {
                        _comicView.Advance();
                        return;
                    }
                    if (_phase == Phase.FadeIn && _comicReadStartedAt > 0f)
                        _comicReadStartedAt = Time.unscaledTime - _loadingReadingSeconds;
                }
            }

            if (_phase == Phase.FadeOut)
            {
                _fade = Mathf.MoveTowards(_fade, 1f, deltaTime / Mathf.Max(0.01f, _travelView?.CoverSeconds ?? FadeOutSeconds));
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
                if (_comicView != null)
                {
                    if (!_comicView.AllRevealed)
                    {
                        if (_fade < 1f) { _fade = 1f; ApplyFade(); }
                        _comicView.Show(_comicElapsed, _fade, true);
                        return;
                    }

                    if (_comicReadStartedAt <= 0f) _comicReadStartedAt = Time.unscaledTime;
                    if (Time.unscaledTime - _comicReadStartedAt < _loadingReadingSeconds)
                    {
                        if (_fade < 1f) { _fade = 1f; ApplyFade(); }
                        _comicView.Show(_comicElapsed, _fade, true);
                        return;
                    }

                    _loadingBackground = null;
                    if (_loadingLabel) _loadingLabel.gameObject.SetActive(false);
                }
                else if (!string.IsNullOrWhiteSpace(_loadingBackground))
                {
                    bool skip = Time.unscaledTime - _loadingBegan > .5f &&
                        (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space));
                    float elapsed = Time.unscaledTime - _loadingBegan;
                    if (!skip && elapsed < _loadingReadingSeconds) return;
                    _loadingBackground = null;
                    if (_loadingLabel) _loadingLabel.gameObject.SetActive(false);
                }
                // ★ 到达侧按住白幕中：**这一帧一步都不退**，白幕保持全遮罩（鼓响完会来放行）。
                if (_arrivalHold)
                {
                    if (Time.unscaledTime < _holdDeadline)
                    {
                        if (_fade < 1f) { _fade = 1f; ApplyFade(); }
                        return;
                    }

                    Debug.LogWarning($"[SceneFlowManager] 到达侧按住白幕超过 {MaxArrivalHoldSeconds:0.#} 秒" +
                                     "还没放行，自动放行（免得白屏永远不散）。");
                    _arrivalHold = false;
                }

                _fade = Mathf.MoveTowards(_fade, 0f, deltaTime / Mathf.Max(0.01f, _travelView?.ClearSeconds ?? FadeInSeconds));
                ApplyFade();
                _comicView?.Show(_comicElapsed, _fade, true);

                if (_fade <= 0f) FinishTransition();
            }
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------

        private void BeginLoad(GameSceneId target, string sceneName)
        {
            _loadingBegan = Time.unscaledTime;
            _comicElapsed = 0;
            _comicReadStartedAt = 0f;
            bool hasComic = _loadingComicImages != null && _loadingComicImages.Length > 0 &&
                Array.TrueForAll(_loadingComicImages, image => image != null);
            if (hasComic)
                _comicView = new Snowrail.UI.LoadingComicView(_overlay.transform, _loadingComicImages,
                    _loadingComicCaptions, _loadingBackground, _loadingComicRevealSeconds);
            if (_loadingLabel) _loadingLabel.text = string.IsNullOrWhiteSpace(_loadingBackground)
                ? "加载中…" : _loadingBackground + "\n\n<size=20>加载中…</size>";
            if (_loadingLabel) _loadingLabel.gameObject.SetActive(!hasComic);
            var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                Debug.LogError($"[SceneFlowManager] 加载「{sceneName}」失败（返回 null）。");
                FinishTransition();     // 别把黑屏留着
                return;
            }

            op.completed += _ =>
            {
                if (_loadingLabel)
                {
                    if (_comicView != null || string.IsNullOrWhiteSpace(_loadingBackground)) _loadingLabel.gameObject.SetActive(false);
                    else _loadingLabel.text = _loadingBackground + "\n\n<size=20>点击或按空格继续</size>";
                }
                var manager = GameManager.Instance;
                if (manager != null) manager.SetScene(target);

                // ★ 主动接淡入，不赌 OnSceneChanged 一定会来：
                //   SetScene 在 from == to 时会提前返回（逻辑场景恰好已经是 target 的情况），
                //   那时如果不自己接一下，就会一直黑着。
                _phase = Phase.FadeIn;
                Debug.Log($"[SceneFlowManager] 已切到 {target}（Unity 场景「{sceneName}」）。");
            };
        }

        private void FinishTransition()
        {
            _phase = Phase.Idle;
            IsTransitioning = false;
            _onFadeOutDone = null;

            _loadingBackground = null;
            _loadingComicImages = null;
            _loadingComicCaptions = null;
            _comicReadStartedAt = 0f;
            _comicView?.Release();
            _comicView = null;
            _travelView?.Release();
            _travelView = null;
            if (_loadingLabel) _loadingLabel.gameObject.SetActive(false);

            ApplyFade();
            if (_overlay != null) _overlay.SetActive(false);   // 转场结束就关掉，免得挡点击
        }

        private void ApplyFade()
        {
            if (_overlayImage == null) return;
            var c = _maskColor;
            c.a = _travelView?.MaskAlpha(_fade) ?? Mathf.Clamp01(_fade);
            _overlayImage.color = c;
            _travelView?.Show(_fade);
        }

        /// <summary>黑幕：运行时创建、跨场景存活、盖在一切之上（转场期间顺手挡掉点击）。</summary>
        private void EnsureOverlay()
        {
            if (_overlay != null) return;

            _overlay = new GameObject("[SceneFade]");
            UnityEngine.Object.DontDestroyOnLoad(_overlay);

            var canvas = _overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UISortingOrder.FadeOverlay;    // 盖住所有其它 Canvas
            var scaler = _overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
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
            var label = new GameObject("加载提示", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(_overlay.transform, false);
            var labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            _loadingLabel = label.GetComponent<Text>();
            _loadingLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _loadingLabel.fontSize = 26; _loadingLabel.alignment = TextAnchor.MiddleCenter;
            _loadingLabel.lineSpacing = 1.6f;
            _loadingLabel.text = "加载中…"; _loadingLabel.color = Color.white; _loadingLabel.raycastTarget = false;
            label.SetActive(false);
            _overlay.SetActive(false);
        }
    }
}
