// =============================================================================
//  ExplorationDebugPanel.cs —— 探险调试面板（事件链"出口" + 进入探险的调试入口）
//  归属：Exploration（本子系统自己的调试工具，不碰 Core / Cards 的公共契约）。
//
//  ★ 为什么需要它（事件链出口）：
//    棋子补间到达探险节点后 ExplorationSystem 才调 Services.Events.StartChain(nodeId)；
//    事件链一开（InChain = true），ExplorationSystem 就把一切移动屏蔽掉。而按设计，
//    关链的唯一出口 FinishChain() 只能由 UI 调 —— 偏偏 UIManager.ShowEventCard /
//    ShowSettlement 现在还是空实现 ⇒ 一旦开链，就走不动了，测试直接卡死。
//    本面板给一条**手动出口**：链进行中自动浮出，点一下（或按 Esc）就能关链。
//
//  ★ 为什么需要它（探险入口）：
//    EnterExpedition 目前只有探险场景自己的 Bootstrap 在调，列车/剖面那边还没有
//    "下车"按钮，所以从别的场景没法进探险地图。这里给一个调试入口，
//    直接走 Services.Director.RequestSwitch —— 和将来正式下车流程**同一条路**，
//    顺带能验证 GameSceneCatalog 与 Build Settings 是否配对。
//
//  ★ 临时性说明：
//    UI 同学把 ShowEventCard / ShowSettlement 落地之后，这里的"出口"就不再是必需品
//    （届时可以只留探险入口，或整个删掉）。转交文档 §8 要求：新行为要同步进 Docs。
//
//  ★ 自动引导：RuntimeInitializeOnLoadMethod(AfterSceneLoad) 建一个跨场景单例，
//    这样**任意场景点 Play 都能用**，不需要往场景里拖组件。
//    和 EventSystem / HandCardSystem 的自举写法保持一致。
// =============================================================================
using Snowrail.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Snowrail.Exploration
{
    [DisallowMultipleComponent]
    public sealed class ExplorationDebugPanel : MonoBehaviour
    {
        [Header("调试条")]
        [Tooltip("调试条是否默认展开。★ 默认关：本组件是全局自举的，会出现在**每一个场景**（包括开场 intro-cabin），" +
                 "常显会污染开场镜头。需要时按 F1 展开；事件链进行中会自动强制显示，不受此项影响。")]
        [SerializeField] private bool _showDebugBar = false;

        [Tooltip("展开 / 收起调试条。")]
        [SerializeField] private KeyCode _toggleKey = KeyCode.F1;

        [Tooltip("强制结束当前事件链（仅在事件链进行中生效）。这是防死锁的快捷出口。")]
        [SerializeField] private KeyCode _finishChainKey = KeyCode.Escape;

        [Tooltip("开：每次在 3D 视图里左键点击都打一条射线诊断，报告打到了哪个碰撞体。排查\"点节点没反应\"时用。")]
        [SerializeField] private bool _probeClicks = true;

        private static ExplorationDebugPanel _instance;

        // 调试条占的屏幕区域（OnGUI 坐标系：原点在左上）。用来把"点在面板上"排除在探针之外。
        private static readonly Rect PanelRect = new Rect(12f, 12f, 360f, 420f);

        // OnGUI 每帧会被调用多次，样式缓存起来别反复 new。
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _buttonStyle;

        // ---------------------------------------------------------------------
        //  自动引导
        // ---------------------------------------------------------------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            if (_instance != null) return;
            var go = new GameObject("[ExplorationDebugPanel]");
            go.AddComponent<ExplorationDebugPanel>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);

            // 调试条默认收起（免得污染 intro-cabin 这类过场），所以在这里喊一声怎么打开。
            Debug.Log($"[探险调试] 按 {_toggleKey} 展开/收起调试面板（进探险、结束事件链都在里面）；{_finishChainKey} 直接结束当前事件链。");
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (Input.GetKeyDown(_toggleKey)) _showDebugBar = !_showDebugBar;
            if (Input.GetKeyDown(_finishChainKey)) ForceFinishChain();

            // 点击探针只在调试条可见时才跑 —— 否则每个场景每次左键都会刷一条日志，
            // 等于把"面板藏起来"的省心又赔回去了。
            if (_probeClicks && ShouldDraw() && Input.GetMouseButtonDown(0)) ProbeClick();
        }

        /// <summary>该不该画调试条：用户按开了，或者事件链正在进行（出口必须随时可达）。</summary>
        private bool ShouldDraw()
        {
            var events = Services.Events;
            return _showDebugBar || (events != null && events.InChain);
        }

        /// <summary>
        /// ★ 点击探针：报告左键射线到底打到了什么。
        /// 存在的理由：节点点击链上有好几处静默失败（没碰撞体 / Camera.main 为空 / 被别的碰撞体挡住），
        /// 表现都是"点了没反应、Console 干净"，这一条日志能直接把范围缩到一格。
        /// </summary>
        private static void ProbeClick()
        {
            // 点在调试条自己身上时不算，免得按钮点击混进来。
            Vector2 guiPoint = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (PanelRect.Contains(guiPoint)) return;

            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[探险调试] 左键点击：Camera.main 为空（场景里没有启用且 tag=MainCamera 的相机）" +
                                 "—— OnMouseDown 永远不会触发。");
                return;
            }

            var ray = cam.ScreenPointToRay(Input.mousePosition);
            if (!Physics.Raycast(ray, out var hit, 500f))
            {
                Debug.Log("[探险调试] 左键点击：射线没打到任何碰撞体 → 这个位置没有可点的节点（节点碰撞体偏小/偏位，或点在空处）。", cam);
                return;
            }

            var view = hit.collider.GetComponentInParent<ExplorationNodeView>();
            Debug.Log($"[探险调试] 左键点击：射线命中碰撞体 '{hit.collider.name}'" +
                      $"（世界坐标 {hit.point:F2}），挂着的节点视图 = {(view != null ? $"'{view.NodeId}'" : "无（这个物体不可点）")}。", cam);
        }

        // ---------------------------------------------------------------------
        //  画界面
        // ---------------------------------------------------------------------

        private void OnGUI()
        {
            // 链进行中一律强制显示 —— 这就是"出口"，不能被收起藏掉。
            if (!ShouldDraw()) return;

            var events = Services.Events;
            bool inChain = events != null && events.InChain;

            EnsureStyles();

            string sceneName = SceneManager.GetActiveScene().name;
            var exploration = Services.Exploration as ExplorationSystem;
            // 探险场景（当前 ExpeditionDiorama，旧版 ExpeditionMap3D / ExplorationP0 也认）都算"已经在探险地图"，
            // 免得在 P0 场景里还劝你"进入外出探险"。
            bool alreadyInExpedition = Services.Exploration != null && Services.Exploration.IsExploring;
            alreadyInExpedition |= GameSceneCatalog.TryGetSceneName(GameSceneId.Exploration, out var expeditionScene)
                                   && sceneName == expeditionScene;

            GUILayout.BeginArea(PanelRect, GUI.skin.box);

            GUILayout.Label("探险调试", _titleStyle);
            GUILayout.Label($"场景：{sceneName}", _labelStyle);
            GUILayout.Label(
                exploration != null && exploration.IsExploring
                    ? $"探险中：是　当前节点：{exploration.CurrentNodeId}"
                    : "探险中：否",
                _labelStyle);

            DrawEnterExpeditionButton(alreadyInExpedition);

            if (inChain) DrawChainExitSection(events);

            GUILayout.FlexibleSpace();
            GUILayout.Label($"按 {_toggleKey} 收起 / 展开", _labelStyle);

            GUILayout.EndArea();
        }

        private void DrawEnterExpeditionButton(bool alreadyInExpedition)
        {
            var director = Services.Director;
            bool canSwitch = director != null && !director.IsTransitioning && !alreadyInExpedition;

            GUI.enabled = canSwitch;
            if (GUILayout.Button(alreadyInExpedition ? "已在探险地图" : "进入外出探险", _buttonStyle))
                EnterExpeditionScene();
            GUI.enabled = true;

            if (director == null)
                GUILayout.Label("Services.Director 为空，切不了场景。", _labelStyle);
        }

        private void DrawChainExitSection(IEventSystem events)
        {
            GUILayout.Space(8f);
            GUILayout.Label("── 事件链进行中（移动已被屏蔽）──", _titleStyle);

            var current = events.CurrentEvent;
            GUILayout.Label($"当前事件牌：{(current != null ? current.Id : "（无）")}", _labelStyle);

            // 结算栅现在只能从 GetView 读（奖励只来自 Settlement，不再有三选一 Ofference）
            var registry = Services.Get<Snowrail.Events.IEventRegistry>();
            var focused = registry != null ? registry.Focused : null;
            var view = focused != null ? registry.GetView(focused.InstanceId) : null;
            int offerCount = view != null && view.Offers != null ? view.Offers.Count : 0;
            GUILayout.Label($"结算栅：{offerCount} 栏", _labelStyle);

            // 没有 UI 就点不到 Respond / Settle，这里补两个“测试推进”的手动入口，
            // 好让整条链（事件 → 回应 → 结算）在 UI 落地前也能走完。
            if (GUILayout.Button("回应并推进（用空牌组）", _buttonStyle)) RespondAndAdvance();

            GUI.enabled = offerCount > 0;
            if (GUILayout.Button("领结算栏第一张", _buttonStyle)) ClaimFirstReward();
            GUI.enabled = true;

            GUILayout.Space(4f);
            if (GUILayout.Button($"★ 结束事件链（{_finishChainKey}）", _buttonStyle)) ForceFinishChain();
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 13 };
        }

        // ---------------------------------------------------------------------
        //  动作
        // ---------------------------------------------------------------------

        /// <summary>切到登记在 GameSceneCatalog 里的探险场景（和正式下车流程同一条路）。</summary>
        private static void EnterExpeditionScene()
        {
            var director = Services.Director;
            if (director == null)
            {
                Debug.LogWarning("[探险调试] Services.Director 为空（SceneFlowManager 没注册），无法切场景。");
                return;
            }

            if (!GameSceneCatalog.TryGetSceneName(GameSceneId.Exploration, out var sceneName))
            {
                Debug.LogWarning("[探险调试] GameSceneId.Exploration 还没在 GameSceneCatalog 里登记场景名。");
                return;
            }

            Debug.Log($"[探险调试] 切到探险场景「{sceneName}」。到达后由该场景的 Bootstrap 自行 EnterExpedition。");
            director.RequestSwitch(GameSceneId.Exploration, Color.black);
        }

        private static void RespondAndAdvance()
        {
            var events = Services.Events;
            if (events == null || !events.InChain) return;

            // 2026-10-17 修：Respond 的形参是 IReadOnlyList<CardInstance>（EventSystem.cs:683），
            //   原来写 string[] 会 CS1503，整个工程编译失败进安全模式。空数组 = 「不出牌，直接回应」。
            events.Respond(System.Array.Empty<CardInstance>());
            Debug.Log("[探险调试] 已用空牌组回应（Respond），事件链向前推进。");
        }

        private static void ClaimFirstReward()
        {
            var events = Services.Events;
            if (events == null || !events.InChain) return;

            var registry = Services.Get<Snowrail.Events.IEventRegistry>();
            var focused = registry != null ? registry.Focused : null;
            if (focused == null) return;

            var view = registry.GetView(focused.InstanceId);
            if (view == null || view.Offers == null || view.Offers.Count == 0) return;

            string rewardId = null;
            for (int o = 0; o < view.Offers.Count && rewardId == null; o++)
            {
                var ids = view.Offers[o].CardIds;
                if (ids != null && ids.Length > 0) rewardId = ids[0];
            }
            if (string.IsNullOrEmpty(rewardId)) return;

            if (!registry.Settle(focused.InstanceId, new[] { rewardId }, out string reason))
            {
                Debug.LogWarning($"[探险调试] 结算被拒绝：{reason}");
                return;
            }

            Debug.Log($"[探险调试] 已结算并领取「{rewardId}」。");
        }

        /// <summary>★ 事件链出口：无条件结束当前链，把移动解锁回来。</summary>
        private static void ForceFinishChain()
        {
            var events = Services.Events;
            if (events == null) return;

            events.FinishChain();
            Debug.Log("[探险调试] 已强制结束事件链（出口），节点移动应已恢复。");
        }
    }
}
