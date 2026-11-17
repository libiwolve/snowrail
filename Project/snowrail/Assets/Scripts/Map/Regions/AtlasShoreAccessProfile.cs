using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/渔村下岸木阶")]
    public sealed class AtlasShoreAccessProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Min(10)] public float reach=34;
        [Range(.2f,1.5f)] public float maximumStep=1.4f;
        [Range(.25f,.45f)] public float halfWidth=.37f;
        [Range(.16f,.26f)] public float treadRise=.22f;
        public Material packedSnow;
        public void Validate(){if(enabledLayer&&(!packedSnow||reach<10||reach>60||maximumStep<.2f||maximumStep>1.5f||halfWidth<.25f||halfWidth>.45f||treadRise<.16f||treadRise>.26f))throw new InvalidOperationException("下岸木阶范围或材质无效。");}
    }
}
