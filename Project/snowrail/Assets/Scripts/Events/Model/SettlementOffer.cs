// =============================================================================
// SettlementOffer.cs - 结算节点里的一栏（纯数据）
//
// 【是什么】「奖励 or 惩罚」+ 固定候选 + 数量的下限/上限。
//
// 【至多 / 至少 / 恰好 怎么填】
//   至多 N：MinPick = 0, MaxPick = N
//   至少 N：MinPick = N, MaxPick = Cards.Length
//   恰好 N：MinPick = MaxPick = N
//
// 【★ 奖励和惩罚现在都只是"给玩家牌"】
//   惩罚 = 给玩家坏牌（占手牌位 / 需要处理掉）。所以不需要 Effect 体系，
//   不碰 Core，也不涉及不可逆世界状态（设计文档 §4.4）。
//
// 【Cards 存的是卡牌 id（字符串）】载入时经 CardCatalog 解析成 CardData。
// =============================================================================
using System;

namespace Snowrail.Events
{
    /// <summary>这一栏给的是好处还是坏处。</summary>
    public enum SettlementKind
    {
        /// <summary>奖励：玩家想要的牌。</summary>
        Reward = 0,

        /// <summary>惩罚：玩家不想要的牌（占手牌位）。</summary>
        Penalty = 1,
    }

    /// <summary>结算节点里的一栏：给哪几张候选、玩家要选几张。</summary>
    public sealed class SettlementOffer
    {
        public SettlementKind Kind = SettlementKind.Reward;

        /// <summary>候选卡牌 id。玩家只能从这里挑。</summary>
        public string[] Cards = Array.Empty<string>();

        /// <summary>至少要选几张（0 = 可以不选）。</summary>
        public int MinPick;

        /// <summary>至多能选几张（= Cards.Length 表示全给）。</summary>
        public int MaxPick;

        public bool AllOrNone;

        public int CardCount => Cards != null ? Cards.Length : 0;

        /// <summary>这张牌是本栅的候选吗。</summary>
        public bool Contains(string cardId)
        {
            if (string.IsNullOrEmpty(cardId) || Cards == null) return false;
            for (int i = 0; i < Cards.Length; i++)
            {
                if (string.Equals(Cards[i], cardId, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>选 <paramref name="pickCount"/> 张合不合法。纯函数，UI 和引擎共用。</summary>
        public bool AcceptsPickCount(int pickCount)
        {
            if (AllOrNone && pickCount != 0 && pickCount != CardCount) return false;
            if (pickCount < 0) return false;
            if (pickCount > CardCount) return false;
            return pickCount >= MinPick && pickCount <= MaxPick;
        }
    }
}
