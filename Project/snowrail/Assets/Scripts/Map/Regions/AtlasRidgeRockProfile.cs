using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/坡地露岩外观")]
    public sealed class AtlasRidgeRockProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Range(0,1),Tooltip("原露岩中使用双片裂面造型的比例，不增加落点。")]
        public float splitChance=.45f;
        [Range(.3f,.9f),Tooltip("岩顶残雪的平面覆盖比例。")]
        public float snowCover=.67f;
        public void Validate(){
            if(splitChance<0||splitChance>1||snowCover<.3f||snowCover>.9f)
                throw new InvalidOperationException("坡地露岩外观参数无效。");
        }
    }
}
