// =============================================================================
//  TablePanZoom.cs —— 小牌桌的平移 + 缩放
//  归属：UI（表现层）。挂在窗口的 [Viewport] 上（不是 [Table] 上）：
//  落在空白处的拖拽会冒泡到它 ⇒ 平移；落在卡牌/槽位上的会被子物体先吃掉。
//
//  ★ 被变换的是 [Table]（它的子物体全是内容），所以平移缩放**不会**丢内容状态。
//  ★ 2026-11-17：Canvas 改成 ScaleWithScreenSize(1920×1080, match 0.5)（和 InteriorUI 统一），
//    屏幕像素 ≠ 本地单位 ⇒ 平移要除以 scaleFactor（1080p 下仍是 1，行为不变）。
//    缩放（Scroll）那套用的是局部坐标差值，本来就是换算好的，不用改。
// =============================================================================
using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    internal sealed class TablePanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        [Header("缩放")]
        [Tooltip("最小缩放。0.4 足够把整张牌桌收进窗口。")]
        public float MinScale = 0.4f;
        [Tooltip("最大缩放。★ 2026-11-17 从 2 提到 4：原来放到最大也读不清卡牌描述。")]
        public float MaxScale = 4.0f;
        public float ZoomStep = 0.1f;

        private RectTransform _table;
        private Canvas _canvas;
        private Vector2 _dragStartAnchored;
        private Vector2 _dragStartPointer;

        public bool HasUserView { get; private set; }
        public void ResetUserView() => HasUserView = false;

        public void Configure(RectTransform table) => _table = table;

        // Fit a new readable result inside the existing viewport; subsequent input stays manual.
        public void Frame(Rect bounds, float margin, bool explicitRequest = false)
        {
            var viewport = transform as RectTransform;
            if ((!explicitRequest && HasUserView) || !_table || !viewport || bounds.width <= 0 || bounds.height <= 0) return;
            var visible = viewport.rect;
            margin = Mathf.Clamp(margin, 0, Mathf.Min(visible.width, visible.height) * .2f);
            float scale = Mathf.Min(MaxScale, (visible.width - margin * 2) / bounds.width,
                (visible.height - margin * 2) / bounds.height);
            if (scale <= 0) return;
            _table.localScale = new Vector3(scale, scale, 1);
            Vector2 centre = viewport.InverseTransformPoint(_table.TransformPoint(bounds.center));
            _table.anchoredPosition += visible.center - centre;
        }

        // bounds is in table-local coordinates. Move content, never its layout or zoom.
        public void Reveal(Rect bounds, float margin)
        {
            var viewport = transform as RectTransform;
            if (HasUserView || !_table || !viewport) return;
            var a = viewport.InverseTransformPoint(_table.TransformPoint(bounds.min));
            var b = viewport.InverseTransformPoint(_table.TransformPoint(bounds.max));
            var visible = viewport.rect;
            margin = Mathf.Clamp(margin, 0, Mathf.Min(visible.width, visible.height) * .2f);
            float dx = Offset(a.x, b.x, visible.xMin + margin, visible.xMax - margin);
            float dy = Offset(a.y, b.y, visible.yMin + margin, visible.yMax - margin);
            _table.anchoredPosition += new Vector2(dx, dy);
        }

        private static float Offset(float min, float max, float viewMin, float viewMax)
        {
            // Deliberate close-up zoom may exceed the viewport; centre rather than undo it.
            if (max - min > viewMax - viewMin) return (viewMin + viewMax - min - max) * .5f;
            if (min < viewMin) return viewMin - min;
            if (max > viewMax) return viewMax - max;
            return 0;
        }

        /// <summary>Canvas 缩放比（屏幕像素 → 本地单位）。</summary>
        private float UiScale
        {
            get
            {
                if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
                return _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_table == null) return;
            _dragStartAnchored = _table.anchoredPosition;
            _dragStartPointer = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_table == null) return;
            HasUserView = true;
            _table.anchoredPosition = _dragStartAnchored + (eventData.position - _dragStartPointer) / UiScale;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_table == null) return;

            float oldScale = _table.localScale.x;
            float newScale = Mathf.Clamp(oldScale * (1f + eventData.scrollDelta.y * ZoomStep), MinScale, MaxScale);
            if (Mathf.Approximately(newScale, oldScale)) return;
            HasUserView = true;

            var parent = _table.parent as RectTransform;
            if (parent == null)
            {
                _table.localScale = new Vector3(newScale, newScale, 1f);
                return;
            }

            // ① 鼠标在「父节点」里的局部点。它只跟父节点有关，和牌桌缩放无关，
            //    所以整轮缩放里它是个常量 —— 后面要保住的就是「鼠标下面那个内容点」。
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    parent, eventData.position, EventCamera, out Vector2 pointerInParent))
            {
                _table.localScale = new Vector3(newScale, newScale, 1f);
                return;
            }

            // ② 缩放前，鼠标底下那个内容点相对牌桌轴心的偏移（本地单位 / 旧缩放 = 内容坐标）
            //    牌桌轴心是 (0.5, 0.5)，anchoredPosition 就是它的中心位置。
            Vector2 contentOffset = (pointerInParent - _table.anchoredPosition) / oldScale;

            // ③ 换缩放，再把这块内容拉回鼠标底下 ⇒ 以光标为焦点放大 / 缩小
            _table.localScale = new Vector3(newScale, newScale, 1f);
            _table.anchoredPosition = pointerInParent - contentOffset * newScale;
        }

        /// <summary>
        /// 屏幕点转局部点用的相机：Overlay 传 null，其余模式要传 Canvas 的相机，
        /// 否则换算会把 UI 相机当成正交相机算错（改过 CanvasScaler 之后尤其要注意）。
        /// </summary>
        private Camera EventCamera
        {
            get
            {
                if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
                if (_canvas == null) return null;
                return _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            }
        }
    }
}
