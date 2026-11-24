using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Facilities
{
    /// <summary>
    /// 火炉燃料配置。主燃料是 <see cref="FuelCard"/>（木材），
    /// 烧 <see cref="GameMinutesPerCard"/> 分钟；<see cref="ExtraFuels"/> 列其它燃料
    /// 及各自的燃烧时长（如煤 240 分钟）。
    /// </summary>
    [CreateAssetMenu(fileName = "StoveFuelProfile", menuName = "Snowrail/Facilities/Stove Fuel Profile")]
    public sealed class StoveFuelProfile : ScriptableObject
    {
        public CardData FuelCard;
        public float GameMinutesPerCard = 120f;
        /// <summary>其它燃料：各自带燃烧时长（例如煤 240 分钟）。</summary>
        public FuelEntry[] ExtraFuels = new FuelEntry[0];
        public float CooldownGameMinutes = 30f;

        /// <summary>一种燃料 + 它烧多久（游戏分钟）。</summary>
        [System.Serializable]
        public sealed class FuelEntry
        {
            public CardData Card;
            public float GameMinutes = 120f;
        }

        /// <summary>这张卡烧多少游戏分钟；不在配置里就回落到 <see cref="GameMinutesPerCard"/>。</summary>
        public float GameMinutesFor(CardInstance card)
        {
            if (card == null) return GameMinutesPerCard;
            if (card.Data != null && ExtraFuels != null)
            {
                for (int i = 0; i < ExtraFuels.Length; i++)
                {
                    FuelEntry entry = ExtraFuels[i];
                    if (entry != null && entry.Card != null && card.Data == entry.Card)
                        return entry.GameMinutes > 0f ? entry.GameMinutes : GameMinutesPerCard;
                }
            }
            return GameMinutesPerCard;
        }
    }
}
