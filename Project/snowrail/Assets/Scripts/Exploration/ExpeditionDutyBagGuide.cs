using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>执勤包第一次进入手牌时，引导玩家点击打开。</summary>
    public sealed class ExpeditionDutyBagGuide : MonoBehaviour
    {
        private const string DutyBagId = "ITM-duty-bag";
        private GameGuideDirector director;
        private HandCardHud hand;
        private GuideRuntime guide;

        private void Start()
        {
            director = GetComponent<GameGuideDirector>();
            TryBind();
        }

        private void Update()
        {
            if (hand == null) TryBind();
            if (guide != null && guide.IsOpen && guide.Target == null)
            {
                guide.CompleteSilently();
                guide.Close();
            }
        }

        private void TryBind()
        {
            hand = FindObjectOfType<HandCardHud>(true);
            if (hand == null) return;
            hand.CardShown += OnCardShown;
            hand.ContainerOpened += OnContainerOpened;

            guide = director != null ? director.Get("duty-bag") : null;
            if (guide != null && guide.Entry != null && guide.Entry.card != null &&
                hand.TryGetCardView(guide.Entry.card, out var existing))
                OnCardShown(existing);
        }

        private void OnCardShown(HandCardView view)
        {
            if (director == null || view == null || view.Card == null) return;
            if (view.Card.Data == null || view.Card.Data.Id != DutyBagId) return;
            guide = director.Get("duty-bag");
            if (guide == null || guide.HasTriggered) return;
            guide.Target = view.Rect;
            guide.Trigger();
        }

        private void OnContainerOpened(CardInstance card)
        {
            if (card == null || card.Data == null || card.Data.Id != DutyBagId) return;
            if (guide == null && director != null) guide = director.Get("duty-bag");
            if (guide == null) return;
            guide.CompleteSilently();
            guide.Close();
        }

        private void OnDestroy()
        {
            if (hand == null) return;
            hand.CardShown -= OnCardShown;
            hand.ContainerOpened -= OnContainerOpened;
        }
    }
}
