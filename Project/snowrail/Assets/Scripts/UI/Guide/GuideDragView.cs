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
        private WarehouseCardView warehouseCard;
        private WarehouseWindowView warehouseWindow;
        private HandCardHud hand;
        private EventTableView table;
        private StoveWindowView stove;
        private Rect startRect;
        private bool hasStart;
        private int lastSegments = -1;
        private bool cardStagedHooked, cardUsedHooked, handUseHooked, warehouseTakenHooked;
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
            if (guide.Entry.endKind == GuideDragEnd.HandArea)
                warehouseWindow = FindObjectOfType<WarehouseWindowView>(true);
            Refresh(true);
        }

        public void Unbind()
        {
            if (cardStagedHooked && table != null) table.CardStaged -= OnCardStaged;
            if (cardUsedHooked) GameEvents.CardUsed -= OnCardUsed;
            if (handUseHooked && hand != null) hand.HandUseSucceeded -= OnHandUseSucceeded;
            if (warehouseTakenHooked && warehouseWindow != null) warehouseWindow.CardTaken -= OnWarehouseTaken;
            cardStagedHooked = cardUsedHooked = handUseHooked = warehouseTakenHooked = false;
            table = null;
            hand = null;
            wrench = null;
            warehouseCard = null;
            warehouseWindow = null;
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
            if (stove == null) stove = FindObjectOfType<StoveWindowView>(true);
            if (guide.Entry.endKind == GuideDragEnd.HandArea && warehouseWindow == null)
                warehouseWindow = FindObjectOfType<WarehouseWindowView>(true);
            EnsureSubscriptions();

            if (guide.Entry.endKind == GuideDragEnd.DropZone &&
                HandContains(guide.Entry.card, out bool hasWater) && !hasWater)
            {
                guide.Close();
                return;
            }
            bool handEnd = guide.Entry.endCard != null || !string.IsNullOrEmpty(guide.Entry.endCardId);
            if (handEnd)
            {
                // UI views are the most reliable source while the hand HUD is
                // rebuilding after a combine. If the target view is gone while
                // the start view remains, the interaction is already done.
                if (hand != null && guide.Entry.card != null &&
                    hand.TryGetCardView(guide.Entry.card, out _))
                {
                    bool endViewExists = guide.Entry.endCard != null
                        ? hand.TryGetCardView(guide.Entry.endCard, out _)
                        : hand.TryGetCardView(guide.Entry.endCardId, out _);
                    if (!endViewExists)
                    {
                        guide.Close();
                        return;
                    }
                }

                bool startKnown = HandContains(guide.Entry.card, out bool hasStartCard);
                bool hasEndCard = false;
                bool endKnown = !string.IsNullOrEmpty(guide.Entry.endCardId)
                    ? HandContains(guide.Entry.endCardId, out hasEndCard)
                    : HandContains(guide.Entry.endCard, out hasEndCard);
                if (endKnown && !hasEndCard)
                {
                    guide.Close();
                    return;
                }
                if (startKnown && !hasStartCard)
                {
                    guide.Close();
                    return;
                }
            }

            bool warehouseStart = guide.Entry.endKind == GuideDragEnd.HandArea;
            if (warehouseStart)
            {
                if (warehouseWindow == null) warehouseWindow = FindObjectOfType<WarehouseWindowView>(true);
                if (warehouseCard == null && warehouseWindow != null && guide.Entry.card != null)
                    warehouseWindow.TryGetCardView(guide.Entry.card.Id, out warehouseCard);

                bool visibleWarehouse = warehouseCard != null &&
                    warehouseCard.gameObject.activeInHierarchy;
                if (visibleWarehouse)
                {
                    startRect = LocalRect((RectTransform)warehouseCard.transform);
                    hasStart = true;
                    SetFrame(startFrame, startRect);
                }
                else
                {
                    hasStart = false;
                    startFrame.gameObject.SetActive(false);
                }
            }
            else
            {
                if (wrench == null && hand != null && guide.Entry.card != null)
                    hand.TryGetCardView(guide.Entry.card, out wrench);

                bool visibleHand = wrench != null && wrench.gameObject.activeInHierarchy;
                if (visibleHand)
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
            }

            bool visible = hasStart;

            RectTransform slot = null;
            bool hasEnd = false;
            Rect endRect = default;
            if (handEnd)
            {
                HandCardView endView = null;
                hasEnd = hand != null &&
                    (guide.Entry.endCard != null
                        ? hand.TryGetCardView(guide.Entry.endCard, out endView)
                        : hand.TryGetCardView(guide.Entry.endCardId, out endView)) &&
                    endView != null;
                if (hasEnd) slot = endView.Rect;
            }
            else switch (guide.Entry.endKind)
            {
                case GuideDragEnd.EventSlot:
                    hasEnd = table != null && guide.Entry.slotIndex >= 0 &&
                        table.TryGetSlotRect(guide.Entry.slotIndex, out slot) && slot != null;
                    break;
                case GuideDragEnd.DropZone:
                    hasEnd = hand != null && hand.TryGetDropZone(guide.Entry.dropAction, out slot) && slot != null;
                    break;
                case GuideDragEnd.StoveSlot:
                    hasEnd = stove != null && stove.FuelSlotRect != null;
                    if (hasEnd) slot = stove.FuelSlotRect;
                    break;
                case GuideDragEnd.HandArea:
                    hasEnd = hand != null && hand.Panel != null;
                    if (hasEnd) slot = hand.Panel;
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
            bool handEnd = guide.Entry.endCard != null ||
                !string.IsNullOrEmpty(guide.Entry.endCardId) ||
                !string.IsNullOrEmpty(guide.Entry.endResultCardId);
            if (handEnd && !handUseHooked && hand != null)
            {
                hand.HandUseSucceeded += OnHandUseSucceeded;
                handUseHooked = true;
            }
            if (guide.Entry.endKind == GuideDragEnd.DropZone && !cardUsedHooked)
            {
                GameEvents.CardUsed += OnCardUsed;
                cardUsedHooked = true;
            }
            if (guide.Entry.endKind == GuideDragEnd.HandArea && !warehouseTakenHooked &&
                warehouseWindow != null)
            {
                warehouseWindow.CardTaken += OnWarehouseTaken;
                warehouseTakenHooked = true;
            }
        }

        private void OnWarehouseTaken(CardInstance card)
        {
            if (guide == null || card == null || card.Data == null) return;
            if (guide.Entry.card != null && card.Data != guide.Entry.card) return;
            guide.Close();
        }

        private void OnCardUsed(string owner, CardData card)
        {
            if (guide == null || card == null || card != guide.Entry.card) return;
            guide.Close();
        }

        private bool HandContains(CardData data, out bool known)
        {
            known = false;
            if (data == null) return false;
            var state = GameManager.Instance != null ? GameManager.Instance.State : null;
            var hand = Services.Hand;
            if (state == null || hand == null) return false;
            var cards = hand.GetHandList(state.ControlledCharacterId);
            if (cards == null) return false;
            known = true;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null && cards[i].Data == data) return true;
            return false;
        }

        private bool HandContains(string cardId, out bool known)
        {
            known = false;
            if (string.IsNullOrEmpty(cardId)) return false;
            var state = GameManager.Instance != null ? GameManager.Instance.State : null;
            var hand = Services.Hand;
            if (state == null || hand == null) return false;
            var cards = hand.GetHandList(state.ControlledCharacterId);
            if (cards == null) return false;
            known = true;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i] != null && cards[i].Data != null &&
                    cards[i].Data.Id == cardId) return true;
            return false;
        }

        private void OnHandUseSucceeded(CardInstance source, CardInstance target)
        {
            if (guide == null || source == null || target == null) return;
            bool handEnd = guide.Entry.endCard != null ||
                !string.IsNullOrEmpty(guide.Entry.endCardId) ||
                !string.IsNullOrEmpty(guide.Entry.endResultCardId);
            if (!handEnd || source.Data != guide.Entry.card) return;

            bool matchesTarget = target.Data == guide.Entry.endCard ||
                (!string.IsNullOrEmpty(guide.Entry.endCardId) &&
                 target.Data != null && target.Data.Id == guide.Entry.endCardId) ||
                (!string.IsNullOrEmpty(guide.Entry.endResultCardId) &&
                 target.Data != null && target.Data.Id == guide.Entry.endResultCardId);
            if (matchesTarget) guide.Close();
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
