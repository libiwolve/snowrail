// =============================================================================
//  EventUIHost.cs —— 场景级「事件 UI 开关」：放进哪个场景，哪个场景就有事件 UI
//  归属：UI（表现层）。
//
//  ★ 做法和 InteriorUI 完全一样：
//      · 事件 UI 是一个预制体（Assets/Prefabs/UI/EventUI.prefab）
//      · 本组件只负责把它交给 UIManager：`Services.UI.LoadUIPrefab(_prefab)`
//      （对照 IntroCabinSceneView 加载 InteriorUI 的那一行，一模一样）
//
//  ★ 它自己**不做任何 UI**：一个引用 + 一次加载。换预制体不用改代码。
//
//  ★ 为什么放在场景里（而不是全局自举）：这样"哪些场景有事件 UI"是**摆出来的**，
//    编辑模式在 Hierarchy 里一眼看见。没放这个组件的场景就是没有事件 UI。
//
//  ★ 逻辑那层（Snowrail.Events.EventSystem）仍然是全局常驻，和本组件无关 ——
//    没放本组件的场景，事件照样在跑，只是没有这层 UI。
// =============================================================================
using Snowrail.Core;      // Services
using UnityEngine;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Snowrail/UI/事件 UI 宿主 (EventUIHost)")]
    public sealed class EventUIHost : MonoBehaviour
    {
        [Header("接线")]
        [Tooltip("事件 UI 预制体（Assets/Prefabs/UI/EventUI.prefab）。" +
                 "用菜单 Tools/Snowrail/生成 EventUI 预制体 生成。")]
        [SerializeField] private GameObject _prefab;

        [Header("调试")]
        [SerializeField] private bool _log = true;

        private void Start()
        {
            // ★ 放在 Start 而不是 Awake：UIManager 确实在 GameManager.Awake 就建好了，
            //   但等场景里所有 Awake/OnEnable 跑完再加载，能少踩"加载得太早"的坑。
            var ui = Services.UI;
            if (ui == null)
            {
                Debug.LogWarning("[Events][UI] UIManager 没就绪 ⇒ 事件 UI 加载不了。", this);
                return;
            }

            if (_prefab == null)
            {
                Debug.LogWarning("[Events][UI] EventUIHost 没挂预制体 ⇒ 这个场景不会有事件 UI。" +
                                 "（菜单 Tools/Snowrail/给当前场景加「事件 UI」会自动连上）", this);
                return;
            }

            ui.LoadUIPrefab(_prefab);
            if (_log) Debug.Log($"[Events][UI] 已加载事件 UI 预制体「{_prefab.name}」。", this);
        }
    }
}
