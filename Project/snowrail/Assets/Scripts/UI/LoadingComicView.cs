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
        readonly bool[] visible;
        readonly float[] shownAt;
        readonly Text status;
        readonly float revealSeconds;
        readonly int total;
        int revealed = 1;

        public bool AllRevealed => revealed >= total;

        public LoadingComicView(Transform parent, Texture2D[] images, string[] captions,
            string fallbackText, float revealSeconds)
        {
            this.revealSeconds = Mathf.Max(0f, revealSeconds);
            total = images != null ? images.Length : 0;
            root = new GameObject("开场五格漫画", typeof(RectTransform), typeof(CanvasGroup));
            root.transform.SetParent(parent, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var pageAspect = root.AddComponent<AspectRatioFitter>();
            pageAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pageAspect.aspectRatio = 16f / 9f;
            page = root.GetComponent<CanvasGroup>(); page.blocksRaycasts = false;

            panels = new CanvasGroup[total];
            visible = new bool[total];
            shownAt = new float[total];

            for (int i = 0; i < total; i++)
            {
                int slot = i % 3;
                var cell = new GameObject("第" + (i + 1) + "格", typeof(RectTransform), typeof(CanvasGroup));
                cell.transform.SetParent(root.transform, false);
                var box = (RectTransform)cell.transform;
                box.anchorMin = new Vector2(.047f + slot * .307f, .17f);
                box.anchorMax = new Vector2(.339f + slot * .307f, .85f);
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
                label.text = CaptionAt(captions, i, fallbackText);
                label.lineSpacing = 1.3f;
            }

            visible[0] = true;
            shownAt[0] = Time.unscaledTime;
            status = Label(root.transform, "加载状态", new Vector2(.1f, .05f), new Vector2(.9f, .11f), 23, TextAnchor.MiddleCenter);
        }

        static string CaptionAt(string[] captions, int index, string fallback)
        {
            if (captions != null && index < captions.Length && !string.IsNullOrEmpty(captions[index]))
                return captions[index];
            return index == 0 ? fallback : "";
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

        public bool Advance()
        {
            if (revealed >= total) return false;
            int next = revealed++;
            if (next == 3)
            {
                for (int i = 0; i < 3 && i < total; i++) visible[i] = false;
            }
            visible[next] = true;
            shownAt[next] = Time.unscaledTime;
            return true;
        }

        public void Show(float elapsed, float opacity, bool ready)
        {
            page.alpha = opacity;
            for (int i = 0; i < total; i++)
            {
                float alpha = 0f;
                if (visible[i])
                {
                    alpha = revealSeconds <= 0f
                        ? 1f
                        : Mathf.SmoothStep(0f, 1f,
                            Mathf.Clamp01((Time.unscaledTime - shownAt[i]) / revealSeconds));
                }
                panels[i].alpha = alpha;
            }
            status.text = !ready ? "加载中…"
                : !AllRevealed ? "点击显示下一格"
                : "点击或按空格继续";
        }

        public void Release() { if (root) Object.Destroy(root); }
    }
}
