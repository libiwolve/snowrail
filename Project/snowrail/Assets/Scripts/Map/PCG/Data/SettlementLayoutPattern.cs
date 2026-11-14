using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [Serializable]
    public sealed class SettlementPlotRow
    {
        public string id;
        public string district;
        public SettlementFacility facility;
        [Tooltip("可选的指定美术模块 ID；留空时按种子从同设施模块中选择。")]
        public string moduleId;
        public Vector2 start;
        public Vector2 end;
        [Min(1)] public int capacity=1;
        [Tooltip("出门方向，0 为地图 +Z，90 为 +X。")]
        public float facing;
        [Tooltip("住房前方到公共小路的距离。")]
        [Min(.1f)] public float laneDistance=1.7f;
        [Tooltip("单个地块可指定弯曲道路上的接点；成排建筑使用前方距离。")]
        public bool explicitLaneJoin;
        public Vector2 laneJoin;
    }
    [CreateAssetMenu(menuName="Snowrail/聚落/布局规则")]
    public sealed class SettlementLayoutPattern : ScriptableObject
    {
        public SettlementScale supportedScale=SettlementScale.Town;
        public string displayName;
        [TextArea] public string notes;
        public SettlementPlotRow[] rows=new SettlementPlotRow[0];
        public SettlementLane[] lanes=new SettlementLane[0];
        public Bounds[] openCourts=new Bounds[0];
    }
}
