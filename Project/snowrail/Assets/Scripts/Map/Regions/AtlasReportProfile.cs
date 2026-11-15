using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/路况记录点")]
    public sealed class AtlasReportProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("每个枢纽只留一份有来源的线路记录；其他方向仍待核实。优先断轨，其次支线尽头。")]
        public bool preferBlockedRoute=true;
        [Range(6,22)] public float readDistance=16;
        [Range(1,4)] public float footprintRadius=2.1f;
        public GameObject shelter;
        [Tooltip("首站有真实断路时使用小型巡道交接牌，只给出该方向的记录。")] public bool departureBoardEnabled;
        [Range(.65f,1.4f)] public float boardRadius=.85f;
        public GameObject departureBoard;
        [Tooltip("真实军事断轨出现时，尝试在选路前放一只留存退行抄件的电话箱。")]
        public bool militaryDispatchEnabled;
        public GameObject dispatchCabinet;
        public void Validate(){if(enabledLayer&&(!shelter||readDistance<6||readDistance>22||footprintRadius<1||footprintRadius>4||
            (departureBoardEnabled||militaryDispatchEnabled)&&(boardRadius<.65f||boardRadius>1.4f)||
            departureBoardEnabled&&!departureBoard||militaryDispatchEnabled&&!dispatchCabinet))throw new InvalidOperationException("路况记录点缺少模型或有效读取/占地范围。");}
    }
    [Serializable] public sealed class AtlasReport
    {
        public string id,siteId,source="旧养路班记录";
        // Stable graph identities; old leg reports leave these empty.
        public string junctionNodeId,approachEdgeId,outgoingEdgeId,hazardEdgeId;
        public int legIndex,choice,regionIndex,centerCell;
        public Vector3 position,railPosition;
        public float yaw;
        public bool departureBoard;
        public bool dispatchCabinet;
        public string ObjectName=>dispatchCabinet?"旧铁路电话箱":departureBoard?"巡道交接牌":"旧养路记录亭";
        public int[] footprint;
    }
}
