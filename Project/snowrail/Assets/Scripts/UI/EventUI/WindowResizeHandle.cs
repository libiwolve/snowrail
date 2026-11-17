// =============================================================================
//  WindowResizeHandle.cs —— 拖动窗口右下角把手改窗口大小
//  归属：UI（表现层）。挂在 [Panel/Grip_Resize] 上，**不是**挂在窗口根上。
//
//  ★ 为什么单独一个文件：Unity 要求能被预制体/场景序列化的 MonoBehaviour，
//    类名必须和 .cs 文件名一致（否则预制体里会变成 Missing Script）。
//  ★ 和 WindowDragHandle 分工：那个拖标题栏**移动**，这个拖右下角**改尺寸**。
//  ★ 左/下边保持不动：窗口 pivot 是 (0.5, 0)，宽度变化会左右对称撑开，
//    所以按实际增量的一半补偿 x，让左边不被推走。
// =============================================================================
using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    public sealed class WindowResizeHandle : MonoBehaviour, IDragHandler
    {
        [Tooltip("被改大小的节点（窗口根）。留空 = 往上找 EventTableWindowView。")]
        [SerializeField] private RectTransform _target;

        [Tooltip("最小尺寸（UI 单位）。")]
        [SerializeField] private Vector2 _minSize = new Vector2(900f, 420f);

        [Tooltip("最大尺寸（UI 单位）。按 1920×1080 参考留边，分辨率变化时单位不变。")]
        [SerializeField] private Vector2 _maxSize = new Vector2(1860f, 1020f);

        private Canvas _canvas;

        /// <summary>Canvas 的缩放比。★ EventUI 现在是 ScaleWithScreenSize，屏幕像素 ≠ 本地单位。</summary>
        private float UiScale
        {
            get
            {
                if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
                return _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            }
        }

        public void Configure(RectTransform target, Vector2 min, Vector2 max)
        {
            _target = target;
            _minSize = min;
            _maxSize = max;
        }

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

            Vector2 before = target.sizeDelta;
            Vector2 delta = eventData.delta / UiScale;

            Vector2 size = new Vector2(
                Mathf.Clamp(before.x + delta.x, _minSize.x, _maxSize.x),
                Mathf.Clamp(before.y + delta.y, _minSize.y, _maxSize.y));

            target.sizeDelta = size;

            // 左边不动：宽度实际增加了多少，就把中心右移一半
            target.anchoredPosition += new Vector2((size.x - before.x) * 0.5f, 0f);
        }
    }
}
