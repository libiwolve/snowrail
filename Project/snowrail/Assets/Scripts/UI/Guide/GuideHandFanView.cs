using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>手牌堆叠提示：同时框住手牌区和左右滑动区。</summary>
    public sealed class GuideHandFanView : MonoBehaviour
    {
        private RectTransform root, handFrame, leftFrame, rightFrame, bubble;
        private Text body;
        private HandCardHud hand;
        private GuideRuntime guide;

        public void Configure(RectTransform root, RectTransform handFrame,
            RectTransform leftFrame, RectTransform rightFrame,
            RectTransform bubble, Text body)
        {
            this.root = root;
            this.handFrame = handFrame;
            this.leftFrame = leftFrame;
            this.rightFrame = rightFrame;
            this.bubble = bubble;
            this.body = body;
        }

        public void Bind(GuideRuntime runtime)
        {
            Unbind();
            guide = runtime;
            if (guide == null || guide.Entry == null) return;
            if (body != null) body.text = guide.Entry.body;
            hand = FindObjectOfType<HandCardHud>(true);
            Refresh();
        }

        public void Unbind()
        {
            guide = null;
            hand = null;
            if (handFrame != null) handFrame.gameObject.SetActive(false);
            if (leftFrame != null) leftFrame.gameObject.SetActive(false);
            if (rightFrame != null) rightFrame.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (guide == null) return;
            if (hand == null) hand = FindObjectOfType<HandCardHud>(true);
            if (hand == null) return;

            SetTarget(handFrame, hand.Panel);
            SetTarget(leftFrame, hand.ScrollLeftZone != null
                ? hand.ScrollLeftZone.transform as RectTransform : null);
            SetTarget(rightFrame, hand.ScrollRightZone != null
                ? hand.ScrollRightZone.transform as RectTransform : null);

            if (bubble == null || handFrame == null) return;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, handFrame);
            Rect rect = Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
            bubble.gameObject.SetActive(true);
            Vector2 pos = rect.center + new Vector2(0, rect.height * .5f + 54f);
            float halfW = bubble.rect.width * .5f;
            float halfH = bubble.rect.height * .5f;
            pos.x = Mathf.Clamp(pos.x, root.rect.xMin + halfW + 16f, root.rect.xMax - halfW - 16f);
            pos.y = Mathf.Clamp(pos.y, root.rect.yMin + halfH + 16f, root.rect.yMax - halfH - 16f);
            bubble.anchoredPosition = pos;
        }

        private void SetTarget(RectTransform frame, RectTransform target)
        {
            if (frame == null) return;
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                frame.gameObject.SetActive(false);
                return;
            }
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, target);
            Rect rect = Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
            frame.gameObject.SetActive(true);
            frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
            frame.pivot = new Vector2(.5f, .5f);
            frame.anchoredPosition = rect.center;
            frame.sizeDelta = rect.size;
        }
    }
}
