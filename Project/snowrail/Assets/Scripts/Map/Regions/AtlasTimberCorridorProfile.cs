using System;
using UnityEngine;
namespace Snowrail.Map.Regions
{
    [CreateAssetMenu(menuName="Snowrail/地区远征/林材运输走廊")]
    public sealed class AtlasTimberCorridorProfile:ScriptableObject
    {
        public bool enabledLayer=true;
        [Header("既有木材来源与地形")]
        [Range(0,1)] public float minimumForest=.45f,maximumSourceSlope=.32f;
        [Range(1,24)] public int maximumCandidates=12;
        [Header("并行线调整须有实际收益")]
        [Range(2,20)] public float nearTrackDistance=18;
        [Min(10)] public float minimumParallelLength=60;
        [Range(.2f,.9f)] public float maximumParallelFraction=.65f;
        [Range(1f,1.35f)] public float maximumLengthRatio=1.20f;
        [Range(0,.08f)] public float maximumGradeIncrease=.035f;
        public void Validate(){
            foreach(float x in new[]{minimumForest,maximumSourceSlope,nearTrackDistance,minimumParallelLength,maximumParallelFraction,maximumLengthRatio,maximumGradeIncrease})
                if(float.IsNaN(x)||float.IsInfinity(x))throw new InvalidOperationException("林材线配置不能使用非有限数值。");
            if(minimumForest<0||minimumForest>1||maximumSourceSlope<0||maximumSourceSlope>1||maximumCandidates<1||maximumCandidates>24||nearTrackDistance<2||nearTrackDistance>20||minimumParallelLength<10||maximumParallelFraction<.2f||maximumParallelFraction>.9f||maximumLengthRatio<1||maximumLengthRatio>1.35f||maximumGradeIncrease<0||maximumGradeIncrease>.08f)
                throw new InvalidOperationException("林材线来源或选线参数超出范围。");
        }
    }
}
