using System;
using UnityEngine;

namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/大温泉")]
    public sealed class AtlasSpringProfile : ScriptableObject
    {
        [Tooltip("在已有冰湖上指定一处局部地热；不改变水源、流量或铁路。")]
        public bool enabledLayer=true;
        [Tooltip("开启时要求正向车窗连续看见水面；关闭时按沿途湖岸选址，允许作为离轨发现地标。")]
        public bool requireWindowView=true;
        [Min(3)] public float thawRadius=8;
        [Min(12)] public float windowRange=48;
        [Range(0.03f,.8f)] public float steamOpacity=.32f;
        [Header("泉气沿已保存的活水面分布，不扩展融冰范围")]
        [Range(1,8)] public int maximumPlumes=6;
        [Min(1)] public float plumeSpacing=2.5f;
        public Vector2 steamSize=new Vector2(1.1f,2f);
        public Vector2 steamLifetime=new Vector2(3.5f,5.3f);
        public Vector3 steamDrift=new Vector3(.32f,.73f,.11f);
        [Min(.1f)] public float steamRate=3.2f;
        public Material current,vapour;
        public void Validate(){
            if(enabledLayer&&(!current||!vapour||thawRadius<3||windowRange<12))throw new InvalidOperationException("大温泉缺少水面、蒸汽材质或有效范围。");
            if(enabledLayer&&(maximumPlumes<1||maximumPlumes>8||plumeSpacing<1||steamSize.x<=0||steamSize.y<steamSize.x||steamLifetime.x<=0||steamLifetime.y<steamLifetime.x||steamRate<=0||steamDrift.y<=0))
                throw new InvalidOperationException("泉气大小、寿命、上升速度或分布参数无效");
        }
    }
    [Serializable] public sealed class AtlasSpring
    {
        public string id;public int sourceCell,regionIndex,centerCell;
        public Vector3 position,railPoint,railForward;
        public int[] waterCells;
    }
}
