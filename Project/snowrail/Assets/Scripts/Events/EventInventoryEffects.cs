using System;
using System.Collections.Generic;
using System.Linq;
using Snowrail.Core;
using Snowrail.Cards;
using UnityEngine;

namespace Snowrail.Events
{
    // State adapter: story data can mark persistent moments and consume actual hand items.
    internal static class EventInventoryEffects
    {
        public static bool IsKey(string key) => key != null &&
            (key.StartsWith("reward.return.", StringComparison.Ordinal) || key.StartsWith("progress.", StringComparison.Ordinal) || key.StartsWith("hand.consume.", StringComparison.Ordinal));
        public static bool HasMilestone(string id) => GameManager.Instance?.State?.Progress?.StoryMilestones?.Contains(id) == true;
        public static bool Validate(EventEffect effect, out string error)
        {
            error = null;
            if (!IsKey(effect?.Key)) { error = "未知物品/进度效果。"; return false; }
            bool progress = effect.Key.StartsWith("progress.", StringComparison.Ordinal);
            bool returned = effect.Key.StartsWith("reward.return.", StringComparison.Ordinal);
            int prefix = returned ? 14 : progress ? 9 : 13;
            if (effect.Key.Length <= prefix || (!string.IsNullOrEmpty(effect.Op) && effect.Op != "set") ||
                !int.TryParse(effect.Value, out int count) || count <= 0 || ((progress || returned) && count != 1))
                error = "progress.<标记> 和 reward.return.<领取ID> 只支持 set 1；hand.consume.<卡ID> 需要正整数数量。";
            return error == null;
        }
        public static bool Apply(EventEffect effect, string owner)
        {
            if (!IsKey(effect?.Key)) return false;
            if (!Validate(effect, out string error)) throw new InvalidOperationException(error);
            if (effect.Key.StartsWith("reward.return.", StringComparison.Ordinal))
            {
                // The demand consumes the submitted physical item before its exit effects run.
                var progress = GameManager.Instance?.State?.Progress;
                if (progress == null) throw new InvalidOperationException("剧情进度尚未初始化。");
                progress.ClaimedEventRewards?.Remove(effect.Key.Substring(14));
            }
            else if (effect.Key.StartsWith("progress.", StringComparison.Ordinal))
            {
                var progress = GameManager.Instance?.State?.Progress;
                if (progress == null) throw new InvalidOperationException("剧情进度尚未初始化。");
                var list = progress.StoryMilestones ?? (progress.StoryMilestones = new List<string>());
                string id = effect.Key.Substring(9);
                if (!list.Contains(id)) list.Add(id);
            }
            else if (!HandCardSystem.Instance || !HandCardSystem.Instance.TryConsumeFromHand(owner,
                effect.Key.Substring(13), int.Parse(effect.Value)))
                throw new InvalidOperationException("剧情物品消耗失败；请为该动作配置 responseCondition 库存条件。");
            return true;
        }
    }
}
