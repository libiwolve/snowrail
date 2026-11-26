using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    // Presentation only. SceneFlowManager owns loading, timing and input.
    public sealed class LoadingComicView
    {
        readonly GameObject root;
        readonly CanvasGroup page;
        readonly CanvasGroup[] panels;
        readonly Text status;
        readonly float interval;
        const float RevealSeconds = .8f;
        public float FullyVisibleAt => (panels.Length - 1) * interval + RevealSeconds;

        public LoadingComicView(Transform parent, Texture2D[] images, string text, float panelInterval)
        {
            interval = Mathf.Max(.1f, panelInterval);
            root = new GameObject("开场三格漫画", typeof(RectTransform), typeof(CanvasGroup));
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var pageAspect = root.AddComponent<AspectRatioFitter>();
            pageAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pageAspect.aspectRatio = 16f / 9f;
            page = root.GetComponent<CanvasGroup>(); page.blocksRaycasts = false;
            var lines = (text ?? "").Split('\n');
            panels = new CanvasGroup[images.Length];
            for (int i = 0; i < images.Length; i++)
            {
                var cell = new GameObject("第" + (i + 1) + "格", typeof(RectTransform), typeof(CanvasGroup));
                cell.transform.SetParent(root.transform, false);
                var box = (RectTransform)cell.transform;
                box.anchorMin = new Vector2(.047f + i * .307f, .17f);
                box.anchorMax = new Vector2(.339f + i * .307f, .85f);
                box.offsetMin = box.offsetMax = Vector2.zero;
                panels[i] = cell.GetComponent<CanvasGroup>(); panels[i].alpha = 0;
                var frame = new GameObject("画面区域", typeof(RectTransform));
                frame.transform.SetParent(box, false);
                var frameRect = (RectTransform)frame.transform;
                frameRect.anchorMin = new Vector2(0, .23f); frameRect.anchorMax = Vector2.one;
                frameRect.offsetMin = frameRect.offsetMax = Vector2.zero;
                var picture = new GameObject("画面", typeof(RectTransform), typeof(RawImage));
                picture.transform.SetParent(frameRect, false);
                var image = picture.GetComponent<RawImage>();
                image.texture = images[i]; image.raycastTarget = false;
                var aspect = picture.AddComponent<AspectRatioFitter>();
                aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                aspect.aspectRatio = (float)images[i].width / images[i].height;
                var label = Label(box, "旁白", new Vector2(0, 0), new Vector2(1, .20f), 30, TextAnchor.UpperLeft);
                label.text = i < lines.Length ? lines[i].Trim() : "";
                label.lineSpacing = 1.3f;
            }
            status = Label(root.transform, "加载状态", new Vector2(.1f, .05f), new Vector2(.9f, .11f), 23, TextAnchor.MiddleCenter);
        }

        static Text Label(Transform parent, string name, Vector2 min, Vector2 max, int size, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size; text.color = new Color(.87f, .88f, .83f);
            text.alignment = alignment; text.raycastTarget = false;
            return text;
        }

        public void Show(float elapsed, float opacity, bool ready)
        {
            page.alpha = opacity;
            for (int i = 0; i < panels.Length; i++)
                panels[i].alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp01((elapsed - i * interval) / RevealSeconds));
            status.text = !ready ? "加载中…" : elapsed < FullyVisibleAt
                ? "点击或按空格展开漫画" : "点击或按空格继续";
        }

        public void Release() { if (root) Object.Destroy(root); }
    }
}
