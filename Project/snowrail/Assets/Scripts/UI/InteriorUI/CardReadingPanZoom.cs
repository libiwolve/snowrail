using UnityEngine;
using UnityEngine.EventSystems;

namespace Snowrail.UI
{
    /// <summary>Fit a page to the available viewport, then zoom and pan without losing the page.</summary>
    public sealed class CardReadingPanZoom : MonoBehaviour, IScrollHandler, IBeginDragHandler, IDragHandler
    {
        RectTransform page, viewport;
        float aspect, maxZoom, zoom = 1;
        Vector2 lastSize, lastPointer;
        bool fitWidth, userAdjusted;
        public float Zoom => zoom;
        public void Configure(RectTransform target, float ratio, float maximum, bool openAtWidth = false)
        { page = target; viewport = (RectTransform)transform; aspect = ratio; maxZoom = Mathf.Max(1, maximum); fitWidth = openAtWidth; Layout(); }
        void LateUpdate() { if (viewport && viewport.rect.size != lastSize) Layout(); }
        void Layout()
        {
            if (!page || !viewport || aspect <= 0) return;
            lastSize = viewport.rect.size;
            if (lastSize.x <= 0 || lastSize.y <= 0) return;
            float h = Mathf.Min(lastSize.y, lastSize.x / aspect);
            if (fitWidth && !userAdjusted) zoom = Mathf.Clamp(lastSize.x / (h * aspect), 1, maxZoom);
            page.sizeDelta = new Vector2(h * aspect, h) * zoom;
            if (fitWidth && !userAdjusted) page.anchoredPosition = new Vector2(0, (lastSize.y - page.sizeDelta.y) * .5f);
            Clamp();
        }
        public void OnScroll(PointerEventData e)
        {
            userAdjusted = true;
            zoom = Mathf.Clamp(zoom * Mathf.Pow(1.15f, e.scrollDelta.y), 1, maxZoom); Layout();
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left)
            {
                userAdjusted = true;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out lastPointer);
            }
        }
        public void OnDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !page) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, e.position, e.pressEventCamera, out var point);
            page.anchoredPosition += point - lastPointer; lastPointer = point; Clamp();
        }
        void Clamp()
        {
            var limit = Vector2.Max(Vector2.zero, (page.sizeDelta - viewport.rect.size) * .5f);
            var pos = page.anchoredPosition;
            page.anchoredPosition = new Vector2(Mathf.Clamp(pos.x, -limit.x, limit.x), Mathf.Clamp(pos.y, -limit.y, limit.y));
        }
    }
}
