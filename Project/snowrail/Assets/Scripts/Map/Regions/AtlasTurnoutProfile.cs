using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/道岔扳道器")]
    public sealed class AtlasTurnoutProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Tooltip("只放在真实分轨点附近的干燥空地，找不到就留空。")]
        [Range(3,8)] public float searchRadius=6;
        [Tooltip("邻格雪壁过高时换到开阔一侧。")]
        [Range(.3f,2)] public float maximumBankRise=1.2f;
        [Range(.3f,2)] public float maximumRailHeightDifference=1.15f;
        public GameObject stand;
        public void Validate(){
            if(enabledLayer&&(!stand||searchRadius<3||searchRadius>8||maximumBankRise<.3f||maximumBankRise>2||
                maximumRailHeightDifference<.3f||maximumRailHeightDifference>2))
                throw new InvalidOperationException("道岔机械缺少模型或搜索范围无效。");
        }
    }
    [Serializable] public sealed class AtlasTurnout
    {
        public string id;public int legIndex,regionIndex,centerCell;
        public Vector3 split,position;public float yaw,sharedApproach;
    }
}
