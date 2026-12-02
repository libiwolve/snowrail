using UnityEngine;
using UnityEngine.UI;

namespace Snowrail.UI
{
    /// <summary>单目标点击指引：高亮目标并等待指定的点击行为。</summary>
    public sealed class GuideClickView : MonoBehaviour
    {
        private RectTransform root, frame, bubble;
        private Text body;
        private HandPanelToggleView handToggle;
        private TaskListView taskView;
        private Button taskButton;
        private HandCardHud handHud;
        private WarehouseWindowView warehouseWindow;
        private ExpeditionBoardButtonView cabinButton;
        private TrainControlView trainControl;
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

            switch (guide.Entry.clickTarget)
            {
                case GuideClickTarget.TaskPanel:
                    taskView = FindObjectOfType<TaskListView>(true);
                    taskButton = taskView != null ? taskView.ToggleButton : null;
                    if (taskButton != null) taskButton.onClick.AddListener(OnTaskClicked);
                    break;
                case GuideClickTarget.HandPanel:
                    handToggle = FindObjectOfType<HandPanelToggleView>(true);
                    if (handToggle != null)
                    {
                        handToggle.Clicked += OnHandClicked;
                        handToggle.ExpandedChanged += OnHandExpandedChanged;
                    }
                    break;
                case GuideClickTarget.HandCard:
                    handHud = FindObjectOfType<HandCardHud>(true);
                    break;
                case GuideClickTarget.HandArea:
                    handHud = FindObjectOfType<HandCardHud>(true);
                    break;
                case GuideClickTarget.WarehouseCard:
                    warehouseWindow = FindObjectOfType<WarehouseWindowView>(true);
                    break;
                case GuideClickTarget.CabinButton:
                    cabinButton = FindObjectOfType<ExpeditionBoardButtonView>(true);
                    break;
                case GuideClickTarget.Throttle:
                case GuideClickTarget.TrainSwitchKnob:
                    trainControl = FindObjectOfType<TrainControlView>(true);
                    break;
            }
            Refresh();
        }

        public void Unbind()
        {
            if (handToggle != null)
            {
                handToggle.Clicked -= OnHandClicked;
                handToggle.ExpandedChanged -= OnHandExpandedChanged;
            }
            if (taskButton != null) taskButton.onClick.RemoveListener(OnTaskClicked);
            handToggle = null;
            taskView = null;
            taskButton = null;
            handHud = null;
            warehouseWindow = null;
            cabinButton = null;
            trainControl = null;
            guide = null;
            clicked = false;
            if (frame != null) frame.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
        }

        private void LateUpdate() => Refresh();

        private void OnHandClicked() => clicked = true;

        private void OnHandExpandedChanged(bool expanded)
        {
            if (clicked && !expanded) guide?.Close();
        }

        private void OnTaskClicked() => guide?.Close();

        private void Refresh()
        {
            if (guide == null) return;
            RectTransform target = null;
            switch (guide.Entry.clickTarget)
            {
                case GuideClickTarget.HandPanel:
                    target = handToggle != null ? handToggle.transform as RectTransform : null;
                    break;
                case GuideClickTarget.TaskPanel:
                    target = taskView != null ? taskView.ToggleRect : null;
                    break;
                case GuideClickTarget.EventCard:
                    target = guide.Target;
                    break;
                case GuideClickTarget.HandCard:
                    if (handHud != null && guide.Entry.card != null &&
                        handHud.TryGetCardView(guide.Entry.card, out var handView))
                        target = handView.Rect;
                    break;
                case GuideClickTarget.HandArea:
                    target = handHud != null ? handHud.Panel : null;
                    break;
                case GuideClickTarget.WarehouseCard:
                    if (warehouseWindow != null && guide.Entry.card != null &&
                        warehouseWindow.TryGetCardView(guide.Entry.card.Id, out var warehouseCard))
                        target = warehouseCard.transform as RectTransform;
                    break;
                case GuideClickTarget.SettlementCard:
                    target = guide.Target;
                    break;
                case GuideClickTarget.CabinButton:
                    target = cabinButton != null ? cabinButton.transform as RectTransform : null;
                    break;
                case GuideClickTarget.Throttle:
                    target = trainControl != null ? trainControl.ThrottleRect : null;
                    break;
                case GuideClickTarget.TrainSwitchKnob:
                    target = trainControl != null ? trainControl.SwitchKnobRect : null;
                    break;
            }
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
            if (guide.Entry.bubbleAboveTarget)
                bubblePos.y = rect.yMax + halfHeight + 16f;
            bubblePos.x = Mathf.Clamp(bubblePos.x,
                root.rect.xMin + halfWidth + 16f, root.rect.xMax - halfWidth - 16f);
            bubblePos.y = Mathf.Clamp(bubblePos.y,
                root.rect.yMin + halfHeight + 16f, root.rect.yMax - halfHeight - 16f);
            bubble.anchoredPosition = bubblePos;
        }
    }
}
