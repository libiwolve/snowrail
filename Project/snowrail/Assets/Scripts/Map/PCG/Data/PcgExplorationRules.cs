using System;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/荒野下车查询规则")]
    public sealed class PcgExplorationRules : ScriptableObject
    {
        [Tooltip("同一权威铁路发布文件的完整副本，包含连续桥梁区间。")]
        public TextAsset crossings;
        public string crossingsSha256;
        [Min(.1f)] public float footprintRadius = .6f;
        [Range(1,60)] public float maximumSlope = 32;
        [Min(.01f)] public float maximumGroundStep = .45f;
        [Min(.1f)] public float maximumGroundDistance = 3;
        [Min(1)] public float nearbyRadius = 24;
        [Range(1,8)] public int nearbyCount = 3;

        public void Validate()
        {
            if(!crossings || crossingsSha256 != PcgPlaceSource.Hash(crossings.bytes))
                throw new InvalidOperationException("下车查询缺少匹配的权威桥梁声明。");
            foreach(float v in new[]{footprintRadius,maximumSlope,maximumGroundStep,maximumGroundDistance,nearbyRadius})
                if(float.IsNaN(v)||float.IsInfinity(v)||v<=0)throw new InvalidOperationException("下车查询参数必须为有限正数。");
            if(maximumSlope>60 || nearbyRadius>100 || footprintRadius>5 || nearbyCount<1 || nearbyCount>8)
                throw new InvalidOperationException("下车查询范围或数量超出支持范围。");
        }
    }
}
