// =============================================================================
//  SceneSwitchButtonView.cs —— 行为层：切换场景（剖面 ⇄ 主场景沙盘）
//  归属：UI/Interior（表现层）。
//
//  ★ 这一层只管"点了以后干什么"。点击从哪里来？订阅同节点 HudInteractView 的 Clicked。
//  和状态图标节点结构完全一样：Image + Button + HudInteractView + 本脚本。
//
//  ★ 正确做法（架构文档「流程 B」）：不要自己调 GameManager.SetScene、也不要自己加载场景。
//      点击 → IUISystem.RequestSceneSwitch(target)
//            → ICameraDirector 播转场 → GameManager.SetScene + 各子系统按事件显示/隐藏
//  现状：IUISystem 还没人实现，所以这里会打一条 Warning 然后什么都不做 —— 这是对的，
//        等 UI 同学落地后本脚本**一行都不用改**。
// =============================================================================
using Snowrail.Core;
using UnityEngine;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public class SceneSwitchButtonView : MonoBehaviour
    {
        [Header("引用")]
        [Tooltip("同节点的交互组件。留空 = 自动找（推荐留空）。")]
        [SerializeField] private HudInteractView _interact;

        [Header("切到哪")]
        [Tooltip("目标场景。剖面场景里一般是 MainMap（回沙盘）；反过来主场景里填 InteriorCutaway。")]
        [SerializeField] private GameSceneId _targetScene = GameSceneId.MainMap;

        [Header("可选限制（玩法待定，先留开关、默认关）")]
        [Tooltip("是否只在列车停稳时才可点（策划书 11 的『停稳才能切剖面』可能用得上）。")]
        [SerializeField] private bool _requireTrainStopped = false;

        private void Awake()
        {
            if (_interact == null) _interact = GetComponent<HudInteractView>();
            if (_interact == null)
                Debug.LogWarning($"[UI] {name} 上没有 HudInteractView，这个按钮点了不会有反应。");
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

            var ui = Services.UI;
            if (ui == null)
            {
                Debug.LogWarning($"[UI] {name}：还没有人实现 IUISystem，切换请求被丢弃。" +
                                 "按架构流程 B 应走 Services.UI.RequestSceneSwitch(target)。");
                return;
            }

            ui.RequestSceneSwitch(_targetScene);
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

            // TODO（UI 同学）：想按场景决定按钮显隐/文案（比如"回沙盘" vs "进车厢"），
            //                 订阅 GameEvents.SceneChanged 后在这里改显隐即可。
        }
    }
}
