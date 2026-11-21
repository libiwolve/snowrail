using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Facilities
{
    /// <summary>火炉燃料配置；第一版只有一种木材。</summary>
    [CreateAssetMenu(fileName = "StoveFuelProfile", menuName = "Snowrail/Facilities/Stove Fuel Profile")]
    public sealed class StoveFuelProfile : ScriptableObject
    {
        public CardData FuelCard;
        public float GameMinutesPerCard = 120f;
        public float CooldownGameMinutes = 30f;
    }
}
