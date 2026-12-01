using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>手牌堆叠时提示玩家滚动或使用左右滑动区。</summary>
    public sealed class ExpeditionHandFanGuide : MonoBehaviour
    {
        private GameGuideDirector director;
        private HandCardHud hand;
        private HandPanelToggleView toggle;
        private GuideRuntime guide;
        private bool performed;

        private void Start()
        {
            director = GetComponent<GameGuideDirector>();
            if (director == null) director = FindObjectOfType<GameGuideDirector>(true);
            hand = FindObjectOfType<HandCardHud>(true);
            toggle = FindObjectOfType<HandPanelToggleView>(true);
            if (hand != null)
            {
                hand.StackingChanged += OnStackingChanged;
                hand.HandScrolled += OnHandScrolled;
                hand.ScrollZoneHovered += OnScrollZoneHovered;
            }
            if (toggle != null) toggle.ExpandedChanged += OnExpandedChanged;
            TryTrigger();
        }

        private void OnDestroy()
        {
            if (hand != null)
            {
                hand.StackingChanged -= OnStackingChanged;
                hand.HandScrolled -= OnHandScrolled;
                hand.ScrollZoneHovered -= OnScrollZoneHovered;
            }
            if (toggle != null) toggle.ExpandedChanged -= OnExpandedChanged;
        }

        private void OnStackingChanged(bool stacked)
        {
            if (stacked) TryTrigger();
            else if (guide != null && guide.IsOpen) Complete();
        }

        private void OnExpandedChanged(bool expanded)
        {
            if (expanded) TryTrigger();
        }

        private void OnHandScrolled()
        {
            if (hand == null || !hand.IsStacked) return;
            performed = true;
            TryTrigger();
            Complete();
        }

        private void OnScrollZoneHovered(HandScrollZone zone)
        {
            if (hand == null || !hand.IsStacked) return;
            performed = true;
            TryTrigger();
            Complete();
        }

        private void TryTrigger()
        {
            if (performed || director == null || hand == null) return;
            if (!hand.IsStacked) return;
            if (toggle != null && !toggle.IsExpanded) return;
            guide = director.Get("hand-fan");
            if (guide == null || guide.HasTriggered) return;
            guide.Trigger();
        }

        private void Complete()
        {
            if (guide == null) guide = director != null ? director.Get("hand-fan") : null;
            if (guide == null) return;
            guide.CompleteSilently();
            guide.Close();
        }
    }
}
