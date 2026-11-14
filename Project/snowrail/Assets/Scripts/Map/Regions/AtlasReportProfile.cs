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
        public void Validate(){if(enabledLayer&&(!shelter||readDistance<6||readDistance>22||footprintRadius<1||footprintRadius>4||
            departureBoardEnabled&&(!departureBoard||boardRadius<.65f||boardRadius>1.4f)))throw new InvalidOperationException("路况记录点缺少模型或有效读取/占地范围。");}
    }
    [Serializable] public sealed class AtlasReport
    {
        public string id,siteId,source="旧养路班记录";
        public int legIndex,choice,regionIndex,centerCell;
        public Vector3 position,railPosition;
        public float yaw;
        public bool departureBoard;
        public string ObjectName=>departureBoard?"巡道交接牌":"旧养路记录亭";
        public int[] footprint;
    }
}
