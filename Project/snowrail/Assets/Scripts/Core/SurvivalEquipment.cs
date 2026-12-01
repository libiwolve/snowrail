using System;
using System.Collections.Generic;

namespace Snowrail.Core
{
    /// <summary>只读真实携带分区；取走/放回/交易后下一次预览立即变化，不复制永久 buff。</summary>
    public static class SurvivalEquipment
    {
        public static IEnumerable<SurvivalModifier> CarriedModifiers(CharacterState character)
        {
            if (character?.Cards == null) yield break;
            var seenCards = new HashSet<CardInstance>();
            var seenSources = new HashSet<string>();
            var pending = new Stack<CardInstance>();
            void Add(IEnumerable<CardInstance> list)
            { if (list != null) foreach (var card in list) if (card != null) pending.Push(card); }
            Add(character.Cards.Hand); Add(character.Cards.Backpack);
            while (pending.Count > 0)
            {
                var card = pending.Pop();
                if (!seenCards.Add(card) || !card.Data || card.StackCount <= 0) continue;
                var modifier = card.Data.CarriedSurvivalModifier;
                if (modifier != null && !string.IsNullOrEmpty(modifier.sourceId))
                {
                    if (!modifier.IsValid || modifier.remainingActions != -1)
                        throw new InvalidOperationException("随身效果配置无效：" + card.Id);
                    if (seenSources.Add(modifier.sourceId)) yield return modifier;
                }
                if (card.Contents != null && card.Data.Container && !card.Data.Container.IsStationary)
                    Add(card.Contents.Cards);
            }
        }
    }
}
