using System;
using System.Collections.Generic;
using System.Linq;
using Snowrail.Core;

namespace Snowrail.Events
{
    // Tracks successful receipts, not entering a search node or opening a reward table.
    internal sealed class EventRewardClaim
    {
        string id;
        ProgressState progress;
        List<CardInstance> hand;
        readonly List<CardInstance> selected = new List<CardInstance>();
        public static bool IsClaimed(string id) =>
            GameManager.Instance?.State?.Progress?.ClaimedEventRewards?.Contains(id) == true;

        public static bool TryPrepare(string id, IReadOnlyList<string> ids, EventSystem.TableCards table,
            string character, out EventRewardClaim claim, out string reason)
        {
            claim = null; reason = null;
            var progress = GameManager.Instance?.State?.Progress;
            if (progress == null || Services.Hand == null || string.IsNullOrEmpty(character))
            { reason = "奖励记录或手牌尚未准备好，请稍后再试。"; return false; }
            if (IsClaimed(id)) { reason = "这份奖励已经领取过了。"; return false; }
            var hand = Services.Hand.GetHandList(character);
            if (hand == null || table == null || ids == null || ids.Count == 0)
            { reason = "请选择这份奖励后再确认。"; return false; }
            var pending = new EventRewardClaim { id = id, progress = progress, hand = hand };
            foreach (var cardId in ids)
            {
                var card = table.Offers.FirstOrDefault(c => c != null && c.Id == cardId &&
                    c.Zone == CardZone.Pickable && !pending.selected.Contains(c) && !hand.Contains(c));
                if (card == null) { reason = "奖励候选已变化，请重新选择。"; return false; }
                pending.selected.Add(card);
            }
            claim = pending;
            return true;
        }

        public void Commit()
        {
            // Preflight checks the real instances and target list; never record merely on selection.
            if (selected.Any(c => c.Zone != CardZone.Hand || !hand.Contains(c)))
                throw new InvalidOperationException("一次性奖励未完整进入手牌，未写领取记录：" + id);
            if (progress.ClaimedEventRewards == null) progress.ClaimedEventRewards = new List<string>();
            if (!progress.ClaimedEventRewards.Contains(id)) progress.ClaimedEventRewards.Add(id);
        }
    }
}
