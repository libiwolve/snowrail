// =============================================================================
//  WindowDragHandle.cs —— 只让标题栏能拖动窗口
//  归属：UI（表现层）。挂在 [TitleBar] 上，**不是**挂在窗口根上。
//
//  ★ 为什么单独一个文件而不是塞进 EventTableWindowView.cs：
//    Unity 的硬规则 —— **要能序列化进预制体 / 场景的 MonoBehaviour，
//    类名必须和 .cs 文件名一致**（否则生成不出 MonoScript 引用，
//    预制体里会存成"缺失脚本：The referenced script on this Behaviour is missing"）。
//    2026-10-21 踩过：塞在 EventTableWindowView.cs 里 → 重新生成 EventUI.prefab 后
//    TitleBar 上就挂了个 Missing Script，窗口拖不动。
//
//  ★ 为什么必须是"被按住的那一层"上的 handler：
//    拖拽由被命中的物体接管。挂在窗口根上就变成"整个面板都能拖"，
//    牌桌上的卡牌 / 槽位就没法点了。
// =============================================================================
using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class WindowDragHandle : MonoBehaviour, IDragHandler
    {
        private RectTransform _target;
        private Canvas _canvas;

        /// <summary>要移动的节点（窗口根）。代码新建结构时调一次。</summary>
        public void Configure(RectTransform target) => _target = target;

        /// <summary>
        /// 要移动的那个节点。
        /// ★ <c>_target</c> 是**非序列化**字段，预制体里存不下来。窗口结构一旦来自预制体
        ///   （<see cref="EventTableWindowView.Build"/> 不再跑），运行时就没人调
        ///   <see cref="Configure"/> ⇒ 这里自愈：找不到就往上找窗口根。
        /// </summary>
        private RectTransform Target
        {
            get
            {
                if (_target != null) return _target;

                var view = GetComponentInParent<EventTableWindowView>();
                if (view != null) _target = (RectTransform)view.transform;
                return _target;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            RectTransform target = Target;
            if (target == null) return;

            // ★ 2026-11-17：EventUI 的 Canvas 已从 ConstantPixelSize 改成
            //   ScaleWithScreenSize(1920×1080, match 0.5)（和 InteriorUI 统一口径）。
            //   所以屏幕像素 ≠ 本地单位，必须除以 scaleFactor，否则分辨率越高窗口跑得越快。
            //   1080p 下 scaleFactor = 1，行为和以前完全一致。
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;

            target.anchoredPosition += eventData.delta / scale;
        }
    }
}
