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
        /// <summary>拖拽所参照的轨道/表盘矩形（不是手柄自己）。</summary>
        public RectTransform Track;
        /// <summary>true = 横杆（x 轴），false = 竖杆（y 轴）。<see cref="Angular"/> 为真时忽略此项。</summary>
        public bool Horizontal;
        /// <summary>
        /// true = 扇形角度模式：指针位置换算成 [minAngle, maxAngle] 的归一化值。
        /// 角度以「指向左」为 0，向上为正（左上 = +60）。
        /// </summary>
        public bool Angular;
        /// <summary>角度模式的下限（停车端），默认指向左下。</summary>
        public float MinAngle = -60f;
        /// <summary>角度模式的上限（开车端），默认指向左上。</summary>
        public float MaxAngle = 60f;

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

        /// <summary>指针 → 轨道内 / 扇形里的归一化位置。点不到轨道时退回 0。</summary>
        private float Normalized(PointerEventData eventData)
        {
            if (Track == null) return 0f;

            Camera cam = eventData.pressEventCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Track, eventData.position, cam, out Vector2 local))
                return 0f;

            if (Angular)
            {
                // 局部坐标 → 以轴心为原点求角度（0 = 指向左，向上为正）
                Vector2 axle = AngularAxle();
                Vector2 dir = local - axle;
                if (dir.sqrMagnitude < 0.0001f) return 0f;

                float angle = Mathf.Atan2(dir.y, -dir.x) * Mathf.Rad2Deg;
                float span = Mathf.Max(0.01f, MaxAngle - MinAngle);
                return Mathf.Clamp01((angle - MinAngle) / span);
            }

            float size = Horizontal ? Track.rect.width : Track.rect.height;
            if (size <= 0.01f) return 0f;

            float v = (Horizontal ? local.x : local.y) / size + 0.5f;
            return Mathf.Clamp01(v);
        }

        /// <summary>扇形模式下轴心在 Track 局部坐标里的位置（贴图 512² 的 (448,256) → 局部 (0.875w − 0.5w, 0)）。</summary>
        private Vector2 AngularAxle()
        {
            Rect r = Track.rect;
            return new Vector2(r.xMin + r.width * 0.875f, r.center.y);
        }
    }
}
