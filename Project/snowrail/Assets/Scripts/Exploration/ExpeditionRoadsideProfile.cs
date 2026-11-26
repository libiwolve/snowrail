using System;
using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/探险/沿途自由步行")]
    public sealed class ExpeditionRoadsideProfile : ExpeditionAreaProfile
    {
        [Range(1, 8), Tooltip("可选地点上限；地形不足时减少，不强行填满。")]
        public int maximumEncounters = 4;
        [Min(2), Tooltip("地点之间的最小棋盘距离。")]
        public float encounterSpacing = 4;
        public static ExpeditionRoadsideProfile Load()
        {
            var result = Resources.Load<ExpeditionRoadsideProfile>("Expedition/Roadside");
            if (!result || !result.worldArt || !result.walkEveryCell)
                throw new InvalidOperationException("沿途探险缺少有效的 Resources/Expedition/Roadside 配置与地形配方。");
            return result;
        }
    }
}
