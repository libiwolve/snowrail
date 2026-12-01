using Snowrail.Train;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>Non-blocking map-local notice; positioned in the existing HUD canvas.</summary>
    public sealed class CabinMapNotice : MonoBehaviour
    {
        CanvasGroup group;
        RectTransform rect;
        CabinMapProfile profile;
        public static CabinMapNotice Create(Canvas canvas, CabinMapProfile settings)
        {
            var go = new GameObject("地图更新轻提示", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(canvas.rootCanvas.transform, false);
            var view = go.AddComponent<CabinMapNotice>();
            view.profile = settings; view.rect = (RectTransform)go.transform;
            view.rect.anchorMin = view.rect.anchorMax = new Vector2(.5f, .5f);
            view.rect.pivot = new Vector2(.5f, 0);
            view.rect.sizeDelta = settings.noticeSize;
            go.GetComponent<Image>().color = settings.noticeBackground;
            go.GetComponent<Image>().raycastTarget = false;
            view.group = go.GetComponent<CanvasGroup>(); view.group.blocksRaycasts = false;
            view.Label(settings.noticeText, 25, new Vector2(0, 15), settings.noticeColor);
            view.Label(settings.readingHint, 18, new Vector2(0, -17), new Color(.80f, .82f, .76f));
            view.SetVisible(false); return view;
        }
        void Label(string text, int size, Vector2 offset, Color color)
        {
            var go = new GameObject("提示文字", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(profile.noticeSize.x - 16, 36); rt.anchoredPosition = offset;
            var label = go.GetComponent<Text>(); label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size; label.text = text; label.color = color; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
        }
        public void Place(Camera camera, Vector3 point, float elapsed)
        {
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            var parent = (RectTransform)rect.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, camera.WorldToScreenPoint(point),
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
            local.x = Mathf.Clamp(local.x, parent.rect.xMin + rect.rect.width * .5f + 12, parent.rect.xMax - rect.rect.width * .5f - 12);
            local.y = Mathf.Clamp(local.y, parent.rect.yMin + 12, parent.rect.yMax - rect.rect.height - 12);
            rect.anchoredPosition = local;
            group.alpha = profile.fadeSeconds <= 0 ? 1 : Mathf.Clamp01((profile.noticeSeconds - elapsed) / profile.fadeSeconds);
        }
        public void SetVisible(bool visible) => gameObject.SetActive(visible);
    }
}
