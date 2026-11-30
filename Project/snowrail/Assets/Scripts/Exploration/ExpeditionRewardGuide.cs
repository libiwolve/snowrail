using Snowrail.Core;
using Snowrail.UI;
using UnityEngine;

namespace Snowrail.Exploration
{
    /// <summary>第一次出现结算节点时，引导玩家点击奖励候选牌。</summary>
    public sealed class ExpeditionRewardGuide : MonoBehaviour
    {
        private GameGuideDirector director;
        private EventTableView table;
        private GuideRuntime guide;

        private void Start()
        {
            director = GetComponent<GameGuideDirector>();
            TryBind();
        }

        private void Update()
        {
            if (table == null) TryBind();
            if (guide != null && guide.IsOpen && table != null &&
                !table.isActiveAndEnabled)
            {
                guide.CompleteSilently();
                guide.Close();
            }
        }

        private void TryBind()
        {
            table = FindObjectOfType<EventTableView>(true);
            if (table == null) return;
            table.SettlementShown += OnSettlementShown;
            table.OfferPicked += OnOfferPicked;
        }

        private void OnSettlementShown(RectTransform offer)
        {
            if (director == null || offer == null) return;
            guide = director.Get("reward-pick");
            if (guide == null) return;
            guide.Target = offer;
            if (guide.HasTriggered) return;
            guide.Trigger();
        }

        private void OnOfferPicked(CardInstance card)
        {
            if (guide == null) return;
            guide.CompleteSilently();
            guide.Close();
        }

        private void OnDestroy()
        {
            if (table == null) return;
            table.SettlementShown -= OnSettlementShown;
            table.OfferPicked -= OnOfferPicked;
        }
    }
}
