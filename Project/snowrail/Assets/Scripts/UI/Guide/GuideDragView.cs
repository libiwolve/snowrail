using Snowrail.Cards;
using Snowrail.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>拖动教学的表现跟踪。只读手牌/牌桌位置，不修改玩法状态。</summary>
    public sealed class GuideDragView : MonoBehaviour
    {
        private RectTransform root, startFrame, endFrame, bubble;
        private GuideArrowGraphic arrow;
        private GuideRuntime guide;
        private HandCardView wrench;
        private HandCardHud hand;
        private EventTableView table;
        private Rect startRect;
        private bool hasStart;
        private int lastSegments = -1;
        private bool cardStagedHooked, cardUsedHooked, handUseHooked;
        private Image maskTop, maskBottom, maskLeft, maskRight;

        public void Configure(RectTransform root, RectTransform startFrame,
            RectTransform endFrame, GuideArrowGraphic arrow, RectTransform bubble,
            Image maskTop, Image maskBottom, Image maskLeft, Image maskRight)
        {
            this.root = root;
            this.startFrame = startFrame;
            this.endFrame = endFrame;
            this.arrow = arrow;
            this.bubble = bubble;
            this.maskTop = maskTop;
            this.maskBottom = maskBottom;
            this.maskLeft = maskLeft;
            this.maskRight = maskRight;
        }

        public void Bind(GuideRuntime runtime)
        {
            Unbind();
            guide = runtime;
            if (guide == null || guide.Entry == null) return;

            hand = HandCardHud.Instance;
            table = FindObjectOfType<EventTableView>(true);
            Refresh(true);
        }

        public void Unbind()
        {
            if (cardStagedHooked && table != null) table.CardStaged -= OnCardStaged;
            if (cardUsedHooked) GameEvents.CardUsed -= OnCardUsed;
            if (handUseHooked && hand != null) hand.HandUseSucceeded -= OnHandUseSucceeded;
            cardStagedHooked = cardUsedHooked = handUseHooked = false;
            table = null;
            hand = null;
            wrench = null;
            guide = null;
            hasStart = false;
            HideVisuals();
        }

        private void LateUpdate()
        {
            if (guide == null) return;
            Refresh(false);
        }

        private void Refresh(bool force)
        {
            if (guide == null) return;
            if (hand == null) hand = HandCardHud.Instance;
            if (hand == null) hand = FindObjectOfType<HandCardHud>(true);
            if (table == null) table = FindObjectOfType<EventTableView>(true);
            EnsureSubscriptions();

            if (wrench == null && hand != null && guide.Entry.card != null)
                hand.TryGetCardView(guide.Entry.card, out wrench);

            bool visible = wrench != null && wrench.gameObject.activeInHierarchy;
            if (visible)
            {
                // 交互中保持交互开始前的框选位置。
                if (force || !wrench.IsInteracting)
                {
                    startRect = LocalRect(wrench.Rect);
                    hasStart = true;
                }
                if (!hasStart) startFrame.gameObject.SetActive(false);
                else SetFrame(startFrame, startRect);
            }
            else
            {
                hasStart = false;
                startFrame.gameObject.SetActive(false);
            }

            RectTransform slot = null;
            bool hasEnd = false;
            Rect endRect = default;
            switch (guide.Entry.endKind)
            {
                case GuideDragEnd.EventSlot:
                    hasEnd = table != null && guide.Entry.slotIndex >= 0 &&
                        table.TryGetSlotRect(guide.Entry.slotIndex, out slot) && slot != null;
                    break;
                case GuideDragEnd.HandCard:
                    HandCardView endView = null;
                    hasEnd = hand != null && guide.Entry.endCard != null &&
                        hand.TryGetCardView(guide.Entry.endCard, out endView) && endView != null;
                    if (hasEnd) slot = endView.Rect;
                    break;
                case GuideDragEnd.DropZone:
                    hasEnd = hand != null && hand.TryGetDropZone(guide.Entry.dropAction, out slot) && slot != null;
                    break;
            }
            if (hasEnd) endRect = LocalRect(slot);
            if (hasEnd) SetFrame(endFrame, endRect);
            else endFrame.gameObject.SetActive(false);

            bool showArrow = visible && hasStart && hasEnd;
            arrow.gameObject.SetActive(showArrow);
            if (showArrow)
            {
                Vector2 a = startRect.center;
                Vector2 b = endRect.center;
                Vector2 delta = b - a;
                arrow.rectTransform.anchoredPosition = (a + b) * .5f;
                arrow.rectTransform.sizeDelta = new Vector2(Mathf.Max(40f, delta.magnitude), 32f);
                arrow.rectTransform.localRotation =
                    Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                int segments = Mathf.Clamp(Mathf.RoundToInt(arrow.rectTransform.sizeDelta.x / 30f), 2, 14);
                if (segments != lastSegments)
                {
                    lastSegments = segments;
                    arrow.Segments = segments;
                    arrow.SetVerticesDirty();
                }
            }

            if (bubble != null)
            {
                bubble.gameObject.SetActive(visible || hasEnd);
                if (showArrow)
                {
                    Vector2 a = startRect.center;
                    Vector2 b = endRect.center;
                    bubble.anchoredPosition = (a + b) * .5f + new Vector2(0, 78);
                }
                else if (hasEnd)
                {
                    bubble.anchoredPosition = endRect.center + new Vector2(0, 78);
                }
            }

            UpdateMask(hasStart ? startRect : (Rect?)null, hasEnd ? endRect : (Rect?)null,
                bubble != null && bubble.gameObject.activeSelf);
        }

        private void EnsureSubscriptions()
        {
            if (guide == null || guide.Entry == null) return;
            if (guide.Entry.endKind == GuideDragEnd.EventSlot && !cardStagedHooked && table != null)
            {
                table.CardStaged += OnCardStaged;
                cardStagedHooked = true;
            }
            if (guide.Entry.endKind == GuideDragEnd.HandCard && !handUseHooked && hand != null)
            {
                hand.HandUseSucceeded += OnHandUseSucceeded;
                handUseHooked = true;
            }
            if (guide.Entry.endKind == GuideDragEnd.DropZone && !cardUsedHooked)
            {
                GameEvents.CardUsed += OnCardUsed;
                cardUsedHooked = true;
            }
        }

        private void OnCardUsed(string owner, CardData card)
        {
            if (guide == null || card == null || card != guide.Entry.card) return;
            guide.Close();
        }

        private void OnHandUseSucceeded(CardInstance source, CardInstance target)
        {
            if (guide == null || source == null || target == null) return;
            if (source.Data != guide.Entry.card || target.Data != guide.Entry.endCard) return;
            guide.Close();
        }

        private void OnCardStaged(int slotIndex, CardInstance card)
        {
            if (guide == null || card == null) return;
            if (guide.Entry.endKind != GuideDragEnd.EventSlot) return;
            if (slotIndex != guide.Entry.slotIndex) return;
            if (guide.Entry.card != null && card.Data != guide.Entry.card) return;
            guide.Close();
        }

        private void HideVisuals()
        {
            if (startFrame != null) startFrame.gameObject.SetActive(false);
            if (endFrame != null) endFrame.gameObject.SetActive(false);
            if (arrow != null) arrow.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
            HideMasks();
        }

        private void SetFrame(RectTransform frame, Rect rect)
        {
            frame.gameObject.SetActive(true);
            frame.anchorMin = frame.anchorMax = new Vector2(.5f, .5f);
            frame.pivot = new Vector2(.5f, .5f);
            frame.anchoredPosition = rect.center;
            frame.sizeDelta = rect.size;
        }

        private void HideMasks()
        {
            if (maskTop != null) maskTop.gameObject.SetActive(false);
            if (maskBottom != null) maskBottom.gameObject.SetActive(false);
            if (maskLeft != null) maskLeft.gameObject.SetActive(false);
            if (maskRight != null) maskRight.gameObject.SetActive(false);
        }

        private void UpdateMask(Rect? start, Rect? end, bool hasBubble)
        {
            if (maskTop == null || root == null) return;
            bool has = start.HasValue || end.HasValue;
            if (!has)
            {
                HideMasks();
                return;
            }

            Rect bounds = start ?? end.Value;
            if (start.HasValue && end.HasValue) bounds = Union(bounds, end.Value);
            if (hasBubble && bubble != null)
            {
                Rect bubbleRect = new Rect(
                    bubble.anchoredPosition - bubble.rect.size * .5f,
                    bubble.rect.size);
                bounds = Union(bounds, bubbleRect);
            }

            const float padding = 28f;
            bounds = Rect.MinMaxRect(bounds.xMin - padding, bounds.yMin - padding,
                bounds.xMax + padding, bounds.yMax + padding);

            Rect screen = root.rect;
            bounds = Rect.MinMaxRect(
                Mathf.Max(bounds.xMin, screen.xMin), Mathf.Max(bounds.yMin, screen.yMin),
                Mathf.Min(bounds.xMax, screen.xMax), Mathf.Min(bounds.yMax, screen.yMax));

            SetMask(maskTop, Rect.MinMaxRect(screen.xMin, bounds.yMax, screen.xMax, screen.yMax));
            SetMask(maskBottom, Rect.MinMaxRect(screen.xMin, screen.yMin, screen.xMax, bounds.yMin));
            SetMask(maskLeft, Rect.MinMaxRect(screen.xMin, bounds.yMin, bounds.xMin, bounds.yMax));
            SetMask(maskRight, Rect.MinMaxRect(bounds.xMax, bounds.yMin, screen.xMax, bounds.yMax));
        }

        private void SetMask(Image mask, Rect rect)
        {
            if (mask == null) return;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                mask.gameObject.SetActive(false);
                return;
            }
            mask.gameObject.SetActive(true);
            SetFrame(mask.rectTransform, rect);
        }

        private static Rect Union(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin),
                Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private Rect LocalRect(RectTransform target)
        {
            if (target == null || root == null) return new Rect();
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, target);
            return Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
        }
    }
}
