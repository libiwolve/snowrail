using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>单目标点击指引：高亮目标并等待一次点击后的目标状态。</summary>
    public sealed class GuideClickView : MonoBehaviour
    {
        private RectTransform root, frame, bubble;
        private Text body;
        private HandPanelToggleView toggle;
        private GuideRuntime guide;
        private bool clicked;

        public void Configure(RectTransform root, RectTransform frame, RectTransform bubble, Text body)
        {
            this.root = root;
            this.frame = frame;
            this.bubble = bubble;
            this.body = body;
        }

        public void Bind(GuideRuntime runtime)
        {
            Unbind();
            guide = runtime;
            if (guide == null || guide.Entry == null) return;
            if (body != null) body.text = guide.Entry.body;
            toggle = FindObjectOfType<HandPanelToggleView>(true);
            if (toggle != null)
            {
                toggle.Clicked += OnClicked;
                toggle.ExpandedChanged += OnExpandedChanged;
            }
            Refresh();
        }

        public void Unbind()
        {
            if (toggle != null)
            {
                toggle.Clicked -= OnClicked;
                toggle.ExpandedChanged -= OnExpandedChanged;
            }
            toggle = null;
            guide = null;
            clicked = false;
            if (frame != null) frame.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        private void LateUpdate() => Refresh();

        private void OnClicked() => clicked = true;

        private void OnExpandedChanged(bool expanded)
        {
            if (clicked && !expanded) guide?.Close();
        }

        private void Refresh()
        {
            if (guide == null || toggle == null) return;
            var target = toggle.transform as RectTransform;
            if (target == null) return;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, target);
            Rect rect = Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
            frame.gameObject.SetActive(true);
            frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
            frame.pivot = new Vector2(.5f, .5f);
            frame.anchoredPosition = rect.center;
            frame.sizeDelta = rect.size;
            bubble.gameObject.SetActive(true);
            Vector2 bubblePos = rect.center + new Vector2(0, 86);
            float halfWidth = bubble.rect.width * .5f;
            float halfHeight = bubble.rect.height * .5f;
            bubblePos.x = Mathf.Clamp(bubblePos.x,
                root.rect.xMin + halfWidth + 16f, root.rect.xMax - halfWidth - 16f);
            bubblePos.y = Mathf.Clamp(bubblePos.y,
                root.rect.yMin + halfHeight + 16f, root.rect.yMax - halfHeight - 16f);
            bubble.anchoredPosition = bubblePos;
        }
    }
}
