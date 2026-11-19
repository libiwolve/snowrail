using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName="Snowrail/沙盘表现/隐蔽盆地外观")]
    public sealed class PcgBasinProfile : ScriptableObject
    {
        public Vector2 centre=new Vector2(242.49f,525);
        [Min(1)] public float rimRadius=205;
        [Min(1)] public float rimHalfWidth=74;
        [Min(0)] public float crestAboveFloor=22;
        [Min(0)] public float crestVariation=3;
        [Min(0)] public float radiusVariation=10;
        [Range(0,360)] public float freightPassHeading=160;
        [Min(1)] public float freightPassHalfWidth=22;
        [Tooltip("可选：已提供的粮运曲线文档。按其实际走向留山口，代替径向货运缺口；不发布或修改线路。")]
        public TextAsset freightCorridor;
        [Min(1)] public float corridorHalfWidth=10;
        [Min(1)] public float corridorShoulderWidth=28;
        [Range(0,360)] public float footPassHeading=95;
        [Min(1)] public float footPassHalfWidth=18;
        [Range(0,1)] public float footPassRidgeFraction=.45f;
        [Min(0)] public float protectedFadeWidth=25;
        public int settlementSearchCell=420140;
        [Min(1)] public float settlementSearchRadius=115;
        [Tooltip("独立美术候选。环脊不代表新的气候、肥力或热源；铁路通行由线路包确定。")]
        public bool proposed=true;
        public void Validate()
        {
            foreach(float value in new[]{centre.x,centre.y,rimRadius,rimHalfWidth,crestAboveFloor,crestVariation,radiusVariation,freightPassHeading,
                freightPassHalfWidth,corridorHalfWidth,corridorShoulderWidth,footPassHeading,footPassHalfWidth,footPassRidgeFraction,protectedFadeWidth,settlementSearchRadius})
                if(float.IsNaN(value)||float.IsInfinity(value))throw new InvalidOperationException("盆地参数不是有限数。");
            if(rimRadius<=rimHalfWidth+radiusVariation || rimHalfWidth<=0 || crestAboveFloor<0 || crestVariation<0 || radiusVariation<0 ||
                freightPassHalfWidth<=0 || corridorHalfWidth<=0 || corridorShoulderWidth<=0 || footPassHalfWidth<=0 || protectedFadeWidth<=0 || footPassRidgeFraction<0 || footPassRidgeFraction>1 || settlementSearchRadius<=0)
                throw new InvalidOperationException("盆地围合/山口/保护范围无效。");
        }
    }
}
