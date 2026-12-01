using System.Collections.Generic;
using Snowrail.Core;

namespace Snowrail.Cards
{
    public sealed partial class HandCardSystem
    {
        public CardInstance FindRewardReplacement(CardData reward, string owner)
        {
            var previous = reward ? reward.RewardReplaces : null;
            if (!previous || previous == reward || previous.Container || reward.Container) return null;
            var hand = GetHandList(owner);
            if (hand == null) return null;
            return hand.Find(c => c != null && c.Data == previous && c.Zone == CardZone.Hand &&
                c.Contents == null && c.StackCount == 1 && !reservedReturns.Contains(c));
        }

        // Reserve each old card at most once when calculating a multi-card reward's net capacity.
        public bool CanReceiveRewards(string owner, IReadOnlyList<CardData> rewards, out string reason)
        {
            var replacements = new HashSet<CardInstance>();
            int required = 0;
            if (rewards != null)
                foreach (var data in rewards)
                {
                    var previous = FindRewardReplacement(data, owner);
                    if (previous == null || !replacements.Add(previous)) required++;
                }
            return CanReceive(owner, required, out reason);
        }

        // The actual reward-table instance enters the hand; the static blueprints never change.
        public bool ReceiveReward(CardInstance reward, string owner)
        {
            ClearFailure();
            var hand = GetHandList(owner);
            if (reward == null || reward.Zone != CardZone.Pickable || hand == null || hand.Contains(reward))
                return Fail("领取失败：奖励已不在牌桌上。");
            var previous = FindRewardReplacement(reward.Data, owner);
            if (previous == null) return Move(reward, null, hand, CardZone.Hand);
            hand[hand.IndexOf(previous)] = reward;
            previous.Zone = CardZone.DiscardPile; previous.OwnerCharacterId = null;
            reward.Zone = CardZone.Hand; reward.OwnerCharacterId = owner;
            reservedReturns.Remove(reward);
            NotifyListChanged(hand);
            NotifyChanged(CardZone.Hand, CardZone.Pickable);
            CardSfx.PlayCollect(reward.Data);
            return true;
        }
    }
}
