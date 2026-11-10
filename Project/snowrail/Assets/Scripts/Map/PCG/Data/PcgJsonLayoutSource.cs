using System;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/布局/离线据点与铁路")]
    public sealed class PcgJsonLayoutSource : PcgLayoutSource
    {
        [Tooltip("StreamingAssets 中的文件名；直接读取现役数据，不另存一份副本。")]
        public string settlementsFile = "settlement_winter304x216.json";
        public string railwayFile = "rail_winter304x216.json";
        [Min(1)] public int columns = 304;
        [Min(1)] public int rows = 216;

        public override PcgWorldLayout Read(MapData map)
        {
            if (string.IsNullOrWhiteSpace(settlementsFile) || string.IsNullOrWhiteSpace(railwayFile)) throw new InvalidOperationException(name + ": 必须指定据点和铁路文件名。");
            if (map.Cols != columns || map.Rows != rows) throw new InvalidOperationException(name + ": 布局与地图尺寸不一致。");
            return new PcgWorldLayout(map,
                JsonUtility.FromJson<SettlementLayer.SettlementDto>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, settlementsFile))),
                JsonUtility.FromJson<RailLayer.RailDto>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, railwayFile))));
        }
    }
}
