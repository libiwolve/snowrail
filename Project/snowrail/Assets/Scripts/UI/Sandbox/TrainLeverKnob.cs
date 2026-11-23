using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.UI
{
    /// <summary>
    /// 火车操控的两根杆共用的拖拽把手：把指针位置换成一维归一化值（0..1）交给 <see cref="TrainControlView"/>。
    /// 竖杆（刹车）用 y 轴，横杆（道岔）用 x 轴。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainLeverKnob : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public TrainControlView Owner;
        /// <summary>拖拽所参照的轨道矩形（不是手柄自己）。</summary>
        public RectTransform Track;
        /// <summary>true = 横杆（x 轴），false = 竖杆（y 轴）。</summary>
        public bool Horizontal;

        private bool _dragged;

        public void OnPointerDown(PointerEventData eventData)
        {
            _dragged = false;
            if (Owner != null) Owner.OnKnobMoved(this, Normalized(eventData));
        }

        public void OnDrag(PointerEventData eventData)
        {
            _dragged = true;
            if (Owner != null) Owner.OnKnobMoved(this, Normalized(eventData));
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (Owner != null) Owner.OnKnobReleased(this, Normalized(eventData), _dragged);
            _dragged = false;
        }

        /// <summary>指针 → 轨道内的归一化位置。点不到轨道时退回手柄自身位置。</summary>
        private float Normalized(PointerEventData eventData)
        {
            if (Track == null) return 0f;

            Camera cam = eventData.pressEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Track, eventData.position, cam, out Vector2 local))
                return 0f;

            float size = Horizontal ? Track.rect.width : Track.rect.height;
            if (size <= 0.01f) return 0f;

            float v = (Horizontal ? local.x : local.y) / size + 0.5f;
            return Mathf.Clamp01(v);
        }
    }
}
