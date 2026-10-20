// =============================================================================
//  UIManager.cs —— UI 服务：把 UI 预制体带进当前场景 / 转交切场景请求
//  归属：Core（公共骨架）。**写法仿照 SceneFlowManager**。
//
//  ★ 它是一个 **MonoBehaviour**：由 `GameManager` 在 Awake 里 `AddComponent` 挂到自己身上
//    （那个物体是 DontDestroyOnLoad ⇒ 它也跨场景）。
//    拿到它：**不要自己 new / 不要 FindObjectOfType**，走 `Services.UI`。
//      例：`Services.UI?.LoadUIPrefab(myHudPrefab);`
//
//  ★ 本轮只做"骨架"，先把管线和访问入口立起来：
//      · `LoadUIPrefab`       —— **真能用**：把你传进来的预制体实例化到 [UILayer] 下
//      · `RequestSceneSwitch` —— **真能用**：转交 `Services.Director`（自己不 LoadScene）
//      · 其余方法（事件弹窗 / 结算画面 / 世界标刷新）**留成带警告的空实现** ——
//        等 UI 同学按 Figma 把他的实现填进来，或者整个替换掉本类。
//
//  ★ 预制体从哪来：**调用方直接把预制体引用传进来**（`LoadUIPrefab(prefab)`），
//    不按名字找、不碰 Resources / AssetDatabase。
//    ⇒ 这是"打包后也一定在"的那条路（拖引用写的是 GUID，构建时资产必然进包），
//      也没有 Resources 那套"全量进包、不能按平台剔除"的代价。
//  ★ 两种预制体形状要分开对待（`LoadUIPrefab` 里判）：
//      · 根节点**自带 Canvas** 的 → 当**独立画布**放（不重挂父节点）
//      · 普通 UI 预制体          → 挂到 [UILayer] 下
//    搞错了会"加载成功但完全看不到"（根 Canvas 的 RectTransform 存的是 0）。
//
//  ★ [UILayer] 画布**随场景走**（不 DontDestroyOnLoad）：UI 都是"这个场景的界面"，
//    切场景时 Unity 连内容一起销毁 ⇒ 不用记账、不会留悬空引用、也不会串场景。
//    转场那一下的遮罩由 SceneFlowManager 的黑幕负责（它是跨场景的，sortingOrder 32767 盖在一切之上）。
//
//  ★ 本文件**依赖 UnityEngine**（要建 Canvas、要加载预制体），
//    这是它和 Services / GameEvents "刻意不依赖引擎"的区别。
// =============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.Core
{
    public sealed class UIManager : MonoBehaviour, IUISystem
    {
        // ---------------------------------------------------------------------
        //  可调参数（GameManager 是运行时自动建的 ⇒ 默认值写在代码里）
        // ---------------------------------------------------------------------

        [Header("UI 层（[UILayer] 画布）")]
        [Tooltip("画布排序值。要低于转场黑幕（黑幕是 32767），否则黑幕盖不住 UI。")]
        public int LayerSortingOrder = 100;

        [Tooltip("参考分辨率：CanvasScaler 按它等比缩放所有 UI。")]
        public Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        [Header("调试")]
        [Tooltip("加载 / 切场景时在 Console 报一句。")]
        public bool Log = true;

        // ---------------------------------------------------------------------
        //  运行态
        // ---------------------------------------------------------------------

        private Canvas _layer;   // 运行时创建；切场景时被 Unity 一起销毁（见 OnSceneChanged）

        /// <summary>预制体 → 已经实例化出来的那一份。用来做"同一个预制体只留一份"；切场景时和 [UILayer] 一起清掉。</summary>
        private readonly Dictionary<GameObject, GameObject> _loaded = new Dictionary<GameObject, GameObject>();

        // ---------------------------------------------------------------------
        //  IGameSystem
        // ---------------------------------------------------------------------

        public string SystemName => "UIManager";

        /// <summary>注册时把自己挂到 Services 上 —— 这样 `Services.UI` 才拿得到。</summary>
        public void OnRegister(GameManager manager) => Services.Register<IUISystem>(this);

        /// <summary>
        /// 场景真的换完了（GameManager.SetScene 会回调所有系统）。
        /// [UILayer] 是场景里的普通物体 ⇒ 这时它**已经被 Unity 销毁了**，
        /// 只要把引用丢掉（Unity 的 `== null` 对已销毁对象成立），下次用会重新建一个。
        /// </summary>
        public void OnSceneChanged(GameSceneId from, GameSceneId to)
        {
            _layer = null;
            _loaded.Clear();
            if (Log) Debug.Log($"[UIManager] 场景 {from} → {to}：上一个场景的 UI 已随场景销毁。");
        }

        /// <summary>当前逻辑场景（= GameState.CurrentScene；没有 GameManager 时按 Boot 算）。</summary>
        public GameSceneId CurrentScene =>
            GameManager.Instance != null ? GameManager.Instance.State.CurrentScene : GameSceneId.Boot;

        // ---------------------------------------------------------------------
        //  IUISystem —— 这一轮真能用的两个
        // ---------------------------------------------------------------------

        /// <summary>
        /// 加载一个 UI 预制体到当前场景。
        /// ★ 参数是**预制体引用**（Inspector 里拖进来 / 代码里传），不按名字找。
        /// ★ 同一个预制体只留一份：已经加载过就直接返回，不重复实例化。
        /// ★ 两种形状分开处理（见下面注释）：**自带 Canvas** 的当独立画布放；普通 UI 预制体挂到 [UILayer] 下。
        /// </summary>
        public void LoadUIPrefab(GameObject prefab)
        {
            if (prefab == null)
            {
                Debug.LogWarning("[UIManager] LoadUIPrefab 收到空引用，忽略。");
                return;
            }

            // 这个预制体已经加载过了？（实例被销毁 ⇒ 字典里那条就是"过期"的，当作没加载）
            if (_loaded.TryGetValue(prefab, out var existing) && existing != null)
            {
                if (Log) Debug.Log($"[UIManager] UI「{prefab.name}」已经加载过了，不重复加载。");
                return;
            }

            // =============================================================
            //  ① 预制体根节点**自带 Canvas**（= 它自己就是一个画布根）⇒ **绝不能**再塞到 [UILayer] 下面
            //
            //  坑（2026-10-11 实测踩到："加载进来了但完全看不到"）：
            //    根 Canvas 的 RectTransform（scale / anchor / sizeDelta）是**由 Canvas 自己驱动**的，
            //    资产里存的全是 0。它当根物体时没人读这些数；一旦被塞成别人的子物体，
            //    它就退化成普通 RectTransform，真的用上 localScale = (0,0,0) ⇒ 整棵 UI 缩放到零。
            //  ⇒ 所以：就让它是**根物体**（照旧铺满屏幕，缩放/分辨率由它自己的 CanvasScaler 管）。
            // =============================================================
            var ownCanvas = prefab.GetComponent<Canvas>();
            if (ownCanvas != null)
            {
                var standalone = UnityEngine.Object.Instantiate(prefab);   // ★ 不给 parent
                standalone.name = prefab.name;

                var canvas = standalone.GetComponent<Canvas>();
                canvas.sortingOrder = LayerSortingOrder;   // 和 [UILayer] 用同一个排序值（仍低于转场黑幕）

                _loaded[prefab] = standalone;
                if (Log) Debug.Log($"[UIManager] 已加载 UI「{prefab.name}」" +
                                   $"（自带 Canvas ⇒ 作为独立画布，sortingOrder {canvas.sortingOrder}；当前场景 {CurrentScene}）。");
                return;
            }

            // =============================================================
            //  ② 普通 UI 预制体（根节点是普通 RectTransform）⇒ 挂到 [UILayer] 下，保持它自己的布局不动
            // =============================================================
            var layer = EnsureLayer();
            var instance = UnityEngine.Object.Instantiate(prefab, layer.transform, false);
            instance.name = prefab.name;    // 去掉 Unity 自己加的 "(Clone)"，日志和层级里好认

            // 兜底：万一这个预制体根节点的缩放也是 0（同样的坑），修回来 + 报一声
            var rt = instance.transform as RectTransform;
            if (rt != null && rt.localScale == Vector3.zero)
            {
                rt.localScale = Vector3.one;
                Debug.LogWarning($"[UIManager] UI「{prefab.name}」根节点的 localScale 是 (0,0,0)，已改成 (1,1,1)。" +
                                 "建议把预制体里这个值也修好，免得下次又踩。");
            }

            _loaded[prefab] = instance;
            if (Log) Debug.Log($"[UIManager] 已加载 UI「{prefab.name}」（挂在 [UILayer] 下；当前场景 {CurrentScene}）。");
        }

        /// <summary>
        /// 请求切换场景。
        /// ★ 本类**不自己 LoadScene**：转场（淡出 → 切 → 淡入）只有 SceneFlowManager 做，
        ///   这里原样转交 `Services.Director`，保证"切场景只有一个入口"。
        /// </summary>
        public void RequestSceneSwitch(GameSceneId target)
        {
            var director = Services.Director;
            if (director == null)
            {
                Debug.LogWarning("[UIManager] 没有 ICameraDirector（SceneFlowManager 没起来？），切场景请求被忽略。");
                return;
            }

            // ★ 常规切换 → 黑幕（白幕只有 intro 下车转场才用）
            director.RequestSwitch(target, Color.black);
        }

        // ---------------------------------------------------------------------
        //  IUISystem —— 本轮只是占位（等 UI 同学按 Figma 填）
        // ---------------------------------------------------------------------

        /// <summary>
        /// 事件牌提醒（策划书 11）。
        /// ★ 2026-10-20：**不再弹窗**，故意空实现 ——
        ///   事件牌的展示已经归 `UI/EventPile` 的 <c>EventPileView</c>（右上角牌堆，自己订阅
        ///   `IEventRegistry.Changed` 重画）。这里保留方法只是为了不改 `IEventSystem` 的调用点，
        ///   所以**不要再往这里加日志** —— 每次焦点变化都会走到这儿，会刷屏。
        /// </summary>
        public void ShowEventCard(CardData card) { }

        /// <summary>TODO（UI 同学）：结算画面。</summary>
        public void ShowSettlement(string summaryId) =>
            Debug.LogWarning($"[UIManager] ShowSettlement 还没实现（结算「{summaryId}」）。等 UI 同学按 Figma 填。");

        /// <summary>TODO（UI 同学）：刷新 UI 层上的时间 / 天气 / 温度标（策划书 11）。</summary>
        public void RefreshWorldHud() =>
            Debug.LogWarning("[UIManager] RefreshWorldHud 还没实现。等 UI 同学按 Figma 填。");

        /// <summary>停车/出发按钮被点击（策划书 11）。UI 同学做按钮时调 <see cref="RaiseStopOrDepartClicked"/> 抛出来。</summary>
        public event Action StopOrDepartClicked;

        /// <summary>
        /// 抛一次 <see cref="StopOrDepartClicked"/>。
        /// ★ 为什么要这个方法：C# 的 event 只能**在声明它的类内部**触发，
        ///   而 UnityEvent（按钮的 OnClick）是从 Inspector 挂的 ⇒ 中间必须有这么一个公开方法当桥。
        /// </summary>
        public void RaiseStopOrDepartClicked()
        {
            StopOrDepartClicked?.Invoke();
            if (Log) Debug.Log("[UIManager] StopOrDepartClicked 已抛出。");
        }

        // ---------------------------------------------------------------------
        //  内部
        // ---------------------------------------------------------------------

        /// <summary>[UILayer]：运行时创建，随当前场景（不 DontDestroyOnLoad）。</summary>
        private Canvas EnsureLayer()
        {
            if (_layer != null) return _layer;

            var go = new GameObject("[UILayer]");
            _layer = go.AddComponent<Canvas>();
            _layer.renderMode = RenderMode.ScreenSpaceOverlay;
            _layer.sortingOrder = LayerSortingOrder;

            go.AddComponent<GraphicRaycaster>();      // 有它 UI 才收得到点击

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;

            return _layer;
        }
    }
}
