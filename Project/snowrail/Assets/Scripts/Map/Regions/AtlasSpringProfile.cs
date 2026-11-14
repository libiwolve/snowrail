using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/大温泉")]
    public sealed class AtlasSpringProfile : ScriptableObject
    {
        [Tooltip("在已有冰湖上指定一处局部地热；不改变水源、流量或铁路。")]
        public bool enabledLayer=true;
        [Min(3)] public float thawRadius=8;
        [Min(12)] public float windowRange=48;
        [Range(0.03f,.8f)] public float steamOpacity=.32f;
        public Material current,vapour;
        public void Validate(){
            if(enabledLayer&&(!current||!vapour||thawRadius<3||windowRange<12))throw new InvalidOperationException("大温泉缺少水面、蒸汽材质或有效范围。");
        }
    }
    [Serializable] public sealed class AtlasSpring
    {
        public string id;public int sourceCell,regionIndex,centerCell;
        public Vector3 position,railPoint,railForward;
        public int[] waterCells;
    }
}
