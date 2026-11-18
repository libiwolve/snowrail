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
        [Tooltip("原扳道器上加旧方向牌，只表示线路编号与去向，不显示通断。")]
        public bool showWaymarkers;
        [Tooltip("货运支线用褪色木料/煤块图案表示相邻目的地的旧用途，不表示通行或库存。")]
        public bool showFreightSymbols;
        [Range(.4f,.65f)] public float markerLength=.64f;
        public Material markerBoard,markerPaint;
        public void Validate(){
            if(enabledLayer&&(!stand||searchRadius<3||searchRadius>8||maximumBankRise<.3f||maximumBankRise>2||
                maximumRailHeightDifference<.3f||maximumRailHeightDifference>2))
                throw new InvalidOperationException("道岔机械缺少模型或搜索范围无效。");
            if(enabledLayer&&showWaymarkers&&(!markerBoard||!markerPaint||markerLength<.4f||markerLength>.65f))throw new InvalidOperationException("岔路方向牌缺少材质或超出原扳道器范围。");
        }
    }
    [Serializable] public sealed class AtlasTurnout
    {
        public string id,nodeId;public int legIndex,regionIndex,centerCell;
        public Vector3 split,position;public float yaw,sharedApproach;
    }
}
