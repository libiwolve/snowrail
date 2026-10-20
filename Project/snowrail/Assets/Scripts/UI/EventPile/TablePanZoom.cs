// =============================================================================
//  TablePanZoom.cs —— 小牌桌的平移 + 缩放
//  归属：UI（表现层）。挂在窗口的 [Viewport] 上（不是 [Table] 上）：
//  落在空白处的拖拽会冒泡到它 ⇒ 平移；落在卡牌/槽位上的会被子物体先吃掉。
//
//  ★ 被变换的是 [Table]（它的子物体全是内容），所以平移缩放**不会**丢内容状态。
//  ★ Canvas 是 Constant Pixel Size（scaleFactor = 1）⇒ 屏幕像素 == 本地单位。
// =============================================================================
using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.UI
{
    [DisallowMultipleComponent]
    internal sealed class TablePanZoom : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        [Header("缩放")]
        public float MinScale = 0.5f;
        public float MaxScale = 2.0f;
        public float ZoomStep = 0.1f;

        private RectTransform _table;
        private Vector2 _dragStartAnchored;
        private Vector2 _dragStartPointer;

        public void Configure(RectTransform table) => _table = table;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_table == null) return;
            _dragStartAnchored = _table.anchoredPosition;
            _dragStartPointer = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_table == null) return;
            _table.anchoredPosition = _dragStartAnchored + (eventData.position - _dragStartPointer);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_table == null) return;

            float oldScale = _table.localScale.x;
            float newScale = Mathf.Clamp(oldScale * (1f + eventData.scrollDelta.y * ZoomStep), MinScale, MaxScale);
            if (Mathf.Approximately(newScale, oldScale)) return;

            // 以鼠标位置为锚点：缩放前/后各取一次光标在父节点下的局部点，把差值补回去
            var parent = _table.parent as RectTransform;
            if (parent == null)
            {
                _table.localScale = new Vector3(newScale, newScale, 1f);
                return;
            }

            bool okBefore = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent, eventData.position, null, out Vector2 before);
            _table.localScale = new Vector3(newScale, newScale, 1f);
            bool okAfter = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parent, eventData.position, null, out Vector2 after);

            if (okBefore && okAfter) _table.anchoredPosition += before - after;
        }
    }
}
