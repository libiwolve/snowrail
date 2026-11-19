// =============================================================================
//  SceneSwitchButtonView.cs —— 行为层：切换场景（剖面 ⇄ 主场景沙盘）
//  归属：UI/Interior（表现层）。
//
//  ★ 这一层只管"点了以后干什么"。点击从哪里来？订阅同节点 HudInteractView 的 Clicked。
//  和状态图标节点结构完全一样：Image + Button + HudInteractView + 本脚本。
//
// ★ 切场景走 `Services.Director`（就是 Core 的 `SceneFlowManager`，由 GameManager 创建持有）：
//      点击 → Services.Director.RequestSwitch(target, Color.black)
//            → 加载 Unity 场景 → GameManager.SetScene + 广播 SceneChanged
//  过场表现以后加在 SceneFlowManager 的 `PlayTransition` 里，本脚本不用改。
//
//  ★ 文案：同一份 prefab 被**两个场景**复用 ⇒ 按钮文字按“当前在哪个场景”**自动切**
//    （`_labelWhenInA` / `_labelWhenInB`），悬停 hint 跟文字**同源**。不用每个场景各配一份文案。
// =============================================================================
using Snowrail.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public class SceneSwitchButtonView : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("同节点的交互组件。留空 = 自动找（推荐留空）。")]
        [SerializeField] private HudInteractView _interact;

        [Header("切到哪（这一对场景互切）")]
        [Tooltip("按钮所在的场景。")]
        [SerializeField] private GameSceneId _sceneA = GameSceneId.InteriorCutaway;
        [Tooltip("与上面互为“另一个”的场景（点一下去它）。")]
        [SerializeField] private GameSceneId _sceneB = GameSceneId.IntroCabin;

        [Header("可选限制（玩法待定，先留开关、默认关）")]
        [Tooltip("是否只在列车停稳时才可点（策划书 11 的『停稳才能切剖面』可能用得上）。")]
        [SerializeField] private bool _requireTrainStopped = false;

        [Header("文案（按当前所在场景自动切）")]
        [Tooltip("按钮上的文字。留空 = 自动取自己下面的 TMP_Text（推荐留空）。")]
        [SerializeField] private TMP_Text _label;
        [Tooltip("当前在 A（`_sceneA`，剖面）时显示 —— 也就是“点一下会去 B”。")]
        [SerializeField] private string _labelWhenInA = "To Cabin";
        [Tooltip("当前在 B（`_sceneB`，开场/沙盘）时显示 —— 也就是“点一下会去 A”。")]
        [SerializeField] private string _labelWhenInB = "To Cutaway";

        [Header("图标（跟文字同源，按当前所在场景自动切）")]
        [Tooltip("按钮上的图标。留空 = 自动找本节点下名为 Icon 的子节点（推荐留空）。")]
        [SerializeField] private Image _icon;
        [Tooltip("当前在 A（剖面/车厢）时显示 —— 画的是“点一下会去”的那个场景。")]
        [SerializeField] private Sprite _iconWhenInA;
        [Tooltip("当前在 B（沙盘）时显示 —— 同上，画的是“点一下会去”的那个场景。")]
        [SerializeField] private Sprite _iconWhenInB;

        private void Awake()
        {
            if (_interact == null) _interact = GetComponent<HudInteractView>();
            if (_interact == null)
                Debug.LogWarning($"[UI] {name} 上没有 HudInteractView，这个按钮点了不会有反应。");

            if (_label == null) _label = GetComponentInChildren<TMP_Text>(true);
            if (_icon == null)
            {
                var child = transform.Find("Icon");
                if (child != null) _icon = child.GetComponent<Image>();
            }
        }

        private void OnEnable()
        {
            if (_interact != null) _interact.Clicked += OnInteractClicked;
            RefreshInteractable();
        }

        private void OnDisable()
        {
            if (_interact != null) _interact.Clicked -= OnInteractClicked;
        }

        private void OnInteractClicked(HudInteractView _) => RequestSwitch();

        /// <summary>按钮点击（也可以挂到 HudInteractView 的 _onClicked 上）。</summary>
        public void RequestSwitch()
        {
            if (!CanSwitch())
            {
                Debug.Log($"[UI] {name}：条件不满足（列车没停稳），暂时不能切场景。框架占位，先不拦死玩法。");
                return;
            }

            // ★ 走 Services.Director（= Core 的 SceneFlowManager）：加载场景 + 记账 + 广播都在它里面（唯一写者）
            var director = Services.Director;
            if (director == null)
            {
                Debug.LogWarning($"[UI] {name}：Services.Director 是空的（SceneFlowManager 没注册），切场景请求被丢弃。");
                return;
            }

            // ★ 按钮触发的都是常规切换 → 黑幕
            director.RequestSwitch(ResolveTarget(), Color.black);
        }

        /// <summary>
        /// 这次点下去要去哪：**先看当前在什么场景，再去“另一个”**。
        ///   当前在 A → 去 B；当前在 B → 去 A。
        /// 所以同一个按钮摆在哪边都能用，不需要每个场景各配一个目标。
        /// </summary>
        public GameSceneId ResolveTarget()
        {
            var current = CurrentSceneId();

            if (current == _sceneA) return _sceneB;
            if (current == _sceneB) return _sceneA;

            Debug.LogWarning($"[UI] {name}：当前场景 {current} 不在这对（{_sceneA} ⇄ {_sceneB}）里，先按 {_sceneB} 处理。");
            return _sceneB;
        }

        /// <summary>
        /// 当前在哪个逻辑场景。
        /// ★ 先问引擎“你现在加载的是哪个场景文件”—— 因为直接开某个场景 Play 时，
        ///   `GameState.CurrentScene` 可能还是 Boot（没任何人设过）。引擎也认不出来时再退回 State。
        /// </summary>
        public static GameSceneId CurrentSceneId()
        {
            string loaded = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (GameSceneCatalog.TryGetSceneId(loaded, out var id)) return id;

            return GameManager.Instance != null ? GameManager.Instance.State.CurrentScene : GameSceneId.Boot;
        }

        /// <summary>当前能不能切。</summary>
        public bool CanSwitch()
        {
            if (!_requireTrainStopped) return true;

            var train = Services.Train;
            return train == null || train.IsStopped;   // 列车系统还没落地时不拦路，方便单独调 UI
        }

        private void RefreshInteractable()
        {
            // ★ 不要在这里写 _button.interactable —— "能不能交互"的唯一真相是 HudInteractView.Interactable，
            //   它会自动同步同节点 Button 的置灰。
            if (_interact != null) _interact.Interactable = CanSwitch();

            RefreshLabel();
        }

        /// <summary>
        /// 按“当前在 A 还是 B”把按钮文字刷成对应那条，悬停 hint 跟文字**同源**。
        /// ★ `OnEnable` 里也会跑一次 ⇒ 同一份 prefab 在哪个场景被启用，文案就自动是哪边该有的。
        /// </summary>
        private void RefreshLabel()
        {
            bool inA = CurrentSceneId() == _sceneA;
            string text = inA ? _labelWhenInA : _labelWhenInB;

            if (_label != null) _label.text = text;
            if (_interact != null) _interact.Hint = text;   // 别在两处各写一遍文案

            RefreshIcon(inA);
        }

        /// <summary>
        /// 按“当前在 A 还是 B”换图标，和文案同一个判据。
        /// ★ 图标画的是“点一下会去”的那个场景，所以 inA 时显示 B 的图。
        /// </summary>
        private void RefreshIcon(bool inA)
        {
            if (_icon == null) return;

            var sprite = inA ? _iconWhenInA : _iconWhenInB;
            if (sprite != null) _icon.sprite = sprite;   // 没配就保留原图，不报错
        }
    }
}
