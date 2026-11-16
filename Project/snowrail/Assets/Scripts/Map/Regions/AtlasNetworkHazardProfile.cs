using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/网络灾后阻断")]
    public sealed class AtlasNetworkHazardProfile : ScriptableObject
    {
        [Range(0,3)] public int collapsedBridges=1,landslides=1;
        [Min(20)] public float junctionClearance=32;
        [Min(4)] public float bridgeGap=6,slideLength=10;
        [Min(20)] public float spacing=110;
        [Min(1)] public float uphillReach=18,minimumUphillRise=2.5f;
        [Range(.1f,2)] public float minimumSlope=.25f;
        public bool enableCliffFreight;
        [Min(4)] public float cliffGap=12,cliffMinimumDrop=4,cliffRouteReach=320;
        [Range(1,16)] public int cliffSourceCandidates=6;
        public void Validate(){
            foreach(float x in new[]{cliffGap,cliffMinimumDrop,cliffRouteReach,junctionClearance,bridgeGap,slideLength,spacing,uphillReach,minimumUphillRise,minimumSlope})
                if(float.IsNaN(x)||float.IsInfinity(x))throw new InvalidOperationException("灾后阻断参数必须是有限值。");
            if(enableCliffFreight&&(cliffGap<4||cliffGap>junctionClearance||cliffMinimumDrop<4||cliffRouteReach<junctionClearance||cliffSourceCandidates<1||cliffSourceCandidates>16))throw new InvalidOperationException("悬崖运材线配置无效。");
            if(collapsedBridges<0||collapsedBridges>3||landslides<0||landslides>3||junctionClearance<20||bridgeGap<4||slideLength<4||spacing<20||uphillReach<1||minimumUphillRise<1||minimumSlope<.1f||minimumSlope>2)
                throw new InvalidOperationException("灾后阻断配置越界。");
        }
    }
}
