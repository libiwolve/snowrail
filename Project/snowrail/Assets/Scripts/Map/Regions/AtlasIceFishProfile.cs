using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/冰岸捕鱼作业点")]
    public sealed class AtlasIceFishProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Min(0)] public int maximumPlaces=3;
        [Min(1)] public float settlementReach=38,placeSpacing=85,resourceReach=16;
        [Range(.2f,.6f)] public float openingRadius=.45f;
        public Material darkWater,iceWall;
        public GameObject gear;
        public void Validate(){
            if(enabledLayer&&(!darkWater||!iceWall||!gear||maximumPlaces<0||settlementReach<1||placeSpacing<1||resourceReach<1||openingRadius<.2f||openingRadius>.6f))
                throw new InvalidOperationException("冰岸捕鱼点缺少工具、冰壁、水面或有效范围。");
        }
    }
    [Serializable] public sealed class AtlasIceFish
    {
        public string id,siteId;public int regionIndex,centerCell,bankCell,sourceCell,fishSource;
        public Vector3 position,bank;public float radius,yaw;
    }
}
