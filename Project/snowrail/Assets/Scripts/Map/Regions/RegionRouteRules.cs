using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/线路阻断与支线规则")]
    public sealed class RegionRouteRules : ScriptableObject
    {
        [Header("远征总体方向")]
        [Tooltip("按西侧到东侧的地区列推进，保留局部南北绕行；旧配方关闭时沿用原逐行折返顺序。")]
        public bool westToEastExpedition=false;
        [Tooltip("东西向远征的地区连接线穿过潜在煤矿作业区时的附加寻路代价，避免抢占矿镇装车空间。")]
        [Min(0)] public float industrialAvoidanceCost=20;
        [Header("备选铁路走廊")]
        [Tooltip("备选线避让已有北线的自然粗格圈数；0沿用原规则。仅改变通过备选线，不改变资源支线。")]
        [Range(0,12)] public int alternateCorridorRings=0;
        [Tooltip("穿过既有走廊的附加代价，仍允许地形限制下共用狭窄地段。")]
        [Range(0,30)] public float alternateCorridorCost=4;
        [Tooltip("岔口、汇合口与目标车站附近放宽走廊避让，保留自然接线。")]
        [Min(0)] public float corridorJunctionRadius=24;
        [Tooltip("通过站：当出站线长距离重用进站地格时，重新寻找绕开进站走廊的出口；0关闭。")]
        [Range(0,8)] public int stationExitRings=0;
        [Tooltip("改进出站方向时保持在本站所属的四区组内，避免绕入邻区截断其资源或军事支线。")]
        public bool stationExitStayInDistrict=true;
        [Tooltip("连续重叠达到此长度才改线，短站口和横向交叉维持原状。")]
        [Min(1)] public float stationRetraceLimit=45;
        [Tooltip("需要断轨的宏区编号，从0开始；两条远征线不能同时阻断。")]
        public int[] blockedNorthBlocks={2},blockedSouthBlocks={0};
        [Range(.65f,.95f)] public float breakFraction=.85f;
        [Min(6)] public float gapLength=14;
        [Min(4)] public float stopBeforeGap=8;
        [Min(16)] public float retreatClearance=24;
        [Header("铁路进出站方向")]
        [Tooltip("站口与枢纽保留的切向引线长度，避免独立寻路在通过站口原路掉头。")]
        [Range(2,8)] public float stationLeadLength=4;
        [Tooltip("寻路接近引线时的最小方向点积；越大越要求顺向进出。")]
        [Range(0,.8f)] public float minimumHeadingDot=.25f;
        [Tooltip("通过站口或连接线接头的平面折角超过此阈值时，局部重新进站。")]
        [Range(100,175)] public float reversalAngle=145;
        [Tooltip("沿原线路行进约此距离后接回原走廊。")]
        [Range(16,60)] public float localRejoinDistance=28;
        [Tooltip("局部掉头接头改线时的最小平面弯曲半径，保留三节车的转向空间。")]
        [Range(3,12)] public float minimumStationRadius=5.5f;
        public void Validate(){if(stationExitRings<0||stationExitRings>8||!(stationRetraceLimit>=1)||float.IsInfinity(stationRetraceLimit)||alternateCorridorRings<0||alternateCorridorRings>12||alternateCorridorCost<0||alternateCorridorCost>30||float.IsNaN(alternateCorridorCost)||corridorJunctionRadius<0||float.IsNaN(corridorJunctionRadius)||float.IsInfinity(corridorJunctionRadius)||industrialAvoidanceCost<0||float.IsNaN(industrialAvoidanceCost)||float.IsInfinity(industrialAvoidanceCost)||blockedNorthBlocks==null||blockedSouthBlocks==null||breakFraction<.65f||breakFraction>.95f||gapLength<6||stopBeforeGap<4||retreatClearance<16||stationLeadLength<2||stationLeadLength>8||minimumHeadingDot<0||minimumHeadingDot>.8f||reversalAngle<100||reversalAngle>175||localRejoinDistance<16||localRejoinDistance>60||minimumStationRadius<3||minimumStationRadius>12)
            throw new InvalidOperationException("线路阻断配置缺失或越界。");
            foreach(int i in blockedNorthBlocks)if(Array.IndexOf(blockedSouthBlocks,i)>=0)throw new InvalidOperationException("同一宏区必须至少保留一条远征通路。");}
    }
    public enum AtlasRouteEnd { Through, BrokenTrack, Terminus }
}
